using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.LowLevel;

namespace LightSide.Benchmark
{
    /// <summary>
    /// The CPU clock state a timing run measures under: every paced frame's main thread starts with a busy wait that makes
    /// the frame outlast its interval (the fill), and with <c>-benchmarkClock hint</c> (the default) an Android Performance Hint session where the device grants
    /// one (Android 12+) is told every frame is late; with <c>none</c> or without a session the governor alone sets the
    /// clocks. <see cref="Start"/> also prices <see cref="Busy"/> at the settled clock.
    /// </summary>
    /// <remarks>
    /// A phone sets the main thread's clock from how frames load it: a frame that leaves the thread waiting for the display
    /// reads as light, and the system lowers the clock, or caps it, while frames still finish in time, whatever share of
    /// the interval the thread is busy; a frame that outlasts its interval keeps the thread busy and runs at the highest
    /// clock the system allows. Light and heavy arms would run at different clocks. The fill runs at the end of
    /// <c>Initialization</c>, before every measured window; <see cref="FillFor"/> sizes it per slot to
    /// <see cref="LoadMilliseconds"/> minus the arm's own work, and never below <see cref="MinimumFillMilliseconds"/>: every
    /// frame of every slot outlasts its interval, the next starts without waiting, and every arm runs at the ceiling the
    /// system sets. The fill waits a fixed time, not a fixed amount of work, so a frame outlasts its interval at every
    /// clock. A frame-aware governor (MediaTek FPSGO) clocks the chain of threads a frame waits on, which ends at the
    /// render thread: a frame whose GPU part outlasts its CPU part leaves the render thread waiting for the GPU, the main
    /// thread drops off the chain and its clock falls however busy it is. The GPU governor lowers the GPU clock until the
    /// GPU part fills about 0.8 of the frame period, so the CPU part must outlast the GPU part at the highest GPU clock;
    /// the load spans two intervals, which covers arms whose GPU part at that clock stays under about 0.8 of the load.
    /// Outlasting the interval keeps the thread busy only on players that start a late frame's successor at once;
    /// WebGL players get no fill, since a browser starts frames at its own ticks and a frame that outlasts one may wait
    /// for the next. The fill's time per frame is <see cref="LastFillMilliseconds"/> and its running total
    /// <see cref="FillTicks"/>; main-thread and process CPU are read without it.
    /// A frame's interval is at least the refresh interval, far above the 1 ms target, so every frame reads late and the
    /// session holds the highest boost the system grants whatever a slot's own work is.
    /// The session covers the main thread from <see cref="Start"/> and every thread of the process from each
    /// <see cref="CoverProcessThreads"/>, so worker threads an engine waits on run under the same boost as the main thread.
    /// <see cref="Busy"/> runs a fixed number of iterations, so its time measured inside a slot against
    /// <see cref="Milliseconds"/> tells how fast the main thread ran there relative to the calibration.
    /// </remarks>
    public static class BenchmarkClock
    {
        struct ClockMarker { }
        struct FillMarker { }

        const double HintTargetMilliseconds = 1d;
        const int LoadIntervals = 2;
        const double OverrunMilliseconds = 2d;
        const double UnpacedIntervalMilliseconds = 4d;
        const double MinimumFillMilliseconds = 1d;
        const double ChunkMilliseconds = 0.01;
        const double SpinWindowMilliseconds = 5d;
        const int SpinWindows = 8;
        const double CalibrationWarmupMilliseconds = 100d;
        const int CalibrationProbes = 8;
        const long CalibrationIterations = 200_000;

        static bool hintRequested = true;
        static string mode;
        static string freeReason;
        static double nanosecondsPerIteration;
        static bool started;
        static bool installed;
        static string failure;
        static double sink;
        static bool fillInstalled;
        static string fillReason;
        static double frameIntervalMilliseconds;
        static long fillTicksPerFrame;
        static long fillChunkIterations;
        static long[] fillChunkTicks = new long[512];

        /// <summary>
        /// The milliseconds of fill plus update and canvas work every paced frame is brought to: two frame intervals plus
        /// 2 ms; 0 where the fill is not installed.
        /// </summary>
        internal static double LoadMilliseconds { get; private set; }

        /// <summary>
        /// Sizes the fill from the next frame on for an arm doing <paramref name="workMilliseconds"/> of update and canvas
        /// work per frame: a busy wait of the load target minus that work, at least <see cref="MinimumFillMilliseconds"/>;
        /// nothing where the fill is not installed.
        /// </summary>
        internal static void FillFor(double workMilliseconds) =>
            SetFill(LoadMilliseconds > 0 ? Math.Max(MinimumFillMilliseconds, LoadMilliseconds - workMilliseconds) : 0d);

        /// <summary>Turns the fill off from the next frame on.</summary>
        internal static void StopFilling() => SetFill(0d);

        static void SetFill(double milliseconds) => fillTicksPerFrame = (long)(milliseconds * Stopwatch.Frequency / 1000d);

        /// <summary>Milliseconds the fill took in the most recently completed frame; zero where it did not run.</summary>
        internal static double LastFillMilliseconds { get; private set; }

        /// <summary>
        /// How fast the main thread's core ran during the fill of the most recently completed frame, as a share of the
        /// speed <see cref="Start"/> priced <see cref="Busy"/> at: the speed of the fill's median 0.01 ms chunk; zero where
        /// the fill did not run.
        /// </summary>
        /// <remarks>
        /// A phone that caps its clocks under load (a thermal daemon lowering the big cluster's ceiling) changes this from
        /// one frame to the next; the fill runs right before the frame's measured work on the same thread, so it reads the
        /// clock that work ran at. Threads an arm left running share the core with the fill and stretch the chunks they
        /// preempt; the median chunk runs undisturbed, so their share of the core does not read as a slower clock.
        /// </remarks>
        internal static double LastFillSpeed { get; private set; }

        /// <summary>Stopwatch ticks the fill has taken since <see cref="Start"/>.</summary>
        internal static long FillTicks { get; private set; }

        /// <summary>Sets the mode from a <c>-benchmarkClock</c> value: null, empty or <c>hint</c> asks for a hint session, <c>none</c> leaves the clock free.</summary>
        /// <exception cref="InvalidOperationException">The clock is running (<see cref="Start"/> without <see cref="Stop"/>).</exception>
        /// <exception cref="ArgumentException">The value is neither <c>hint</c> nor <c>none</c>.</exception>
        public static void Configure(string value)
        {
            if (started) throw new InvalidOperationException("The clock mode cannot change while the clock runs.");
            if (string.IsNullOrEmpty(value) || value.Equals("hint", StringComparison.OrdinalIgnoreCase))
                hintRequested = true;
            else if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                hintRequested = false;
            else
                throw new ArgumentException($"Unknown clock mode '{value}': use hint or none.");
        }

        /// <summary>
        /// Prices <see cref="Busy"/> at the current clock and starts the configured mode; call once the clock has settled. A
        /// device that grants no hint session runs free, and <see cref="Describe"/> names why.
        /// </summary>
        /// <exception cref="InvalidOperationException">The clock is already running.</exception>
        public static void Start()
        {
            if (started) throw new InvalidOperationException("The clock is already running.");
            started = true;
            Calibrate();
            InstallFill();
            freeReason = hintRequested ? OpenHintSession() : "-benchmarkClock none";
            mode = freeReason == null ? "hint" : "none";
            if (freeReason != null) return;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            BenchmarkFrameProbe.Insert(ref loop, typeof(UnityEngine.PlayerLoop.Update),
                typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate), false, typeof(ClockMarker), ReportFrame);
            PlayerLoop.SetPlayerLoop(loop);
            installed = true;
        }

        /// <summary>
        /// Extends the hint session to every thread the process runs now, the threads an engine created while its arms were
        /// built included; returns how many it covers, 0 when the clock runs free.
        /// </summary>
        /// <exception cref="InvalidOperationException">The device granted the main thread a session but refuses one for the process's threads.</exception>
        public static int CoverProcessThreads() => mode == "hint" ? CoverThreads() : 0;

        /// <summary>Removes the per-frame report and closes the hint session; the calibration stays until the next <see cref="Start"/>.</summary>
        public static void Stop()
        {
            started = false;
            failure = null;
            mode = null;
            if (fillInstalled)
            {
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                BenchmarkFrameProbe.Remove(ref loop, typeof(UnityEngine.PlayerLoop.Initialization), typeof(FillMarker));
                PlayerLoop.SetPlayerLoop(loop);
                fillInstalled = false;
            }
            StopFilling();
            LoadMilliseconds = 0;
            LastFillMilliseconds = 0;
            LastFillSpeed = 0;
            if (installed)
            {
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                BenchmarkFrameProbe.Remove(ref loop, typeof(UnityEngine.PlayerLoop.Update), typeof(ClockMarker));
                PlayerLoop.SetPlayerLoop(loop);
                installed = false;
            }
            CloseHintSession();
        }

        /// <summary>Throws when the per-frame report failed since <see cref="Start"/>; measured windows must not outlive such a failure.</summary>
        /// <exception cref="InvalidOperationException">The report failed.</exception>
        public static void ThrowOnFailure()
        {
            if (failure != null) throw new InvalidOperationException(failure);
        }

        /// <summary>Iterations of <see cref="Busy"/> that take <paramref name="milliseconds"/> at the calibrated clock.</summary>
        /// <exception cref="InvalidOperationException"><see cref="Start"/> has not run.</exception>
        public static long Iterations(double milliseconds)
        {
            if (nanosecondsPerIteration <= 0) throw new InvalidOperationException("The clock is not calibrated: BenchmarkClock.Start has not run in this process.");
            return Math.Max(1L, (long)Math.Round(milliseconds * 1e6 / nanosecondsPerIteration));
        }

        /// <summary>Milliseconds <paramref name="iterations"/> of <see cref="Busy"/> took at the calibrated clock.</summary>
        /// <exception cref="InvalidOperationException"><see cref="Start"/> has not run.</exception>
        public static double Milliseconds(long iterations)
        {
            if (nanosecondsPerIteration <= 0) throw new InvalidOperationException("The clock is not calibrated: BenchmarkClock.Start has not run in this process.");
            return iterations * nanosecondsPerIteration / 1e6;
        }

        /// <summary>Fixed arithmetic work whose cost changes only with the clock and the core it runs on.</summary>
        public static void Busy(long iterations)
        {
            var accumulator = 0d;
            for (long i = 1; i <= iterations; i++)
                accumulator += 1d / i;
            sink = accumulator;
        }

        /// <summary>
        /// Keeps the calling thread busy for at least <paramref name="milliseconds"/> and returns its speed in each of the
        /// last eight 5 ms windows, as a share of the speed <see cref="Start"/> priced <see cref="Busy"/> at: the speed
        /// work started right after it runs at.
        /// </summary>
        /// <remarks>
        /// A governor raises a core's clock with the load it has seen lately, up to the ceiling the system allows; after a
        /// spin long enough to reach that ceiling, work that follows runs at it however light the frames before were, and
        /// more work added after the spin cannot speed up what follows it.
        /// </remarks>
        /// <exception cref="InvalidOperationException"><see cref="Start"/> has not run.</exception>
        internal static float[] Spin(double milliseconds)
        {
            var chunk = Iterations(ChunkMilliseconds);
            var windowTicks = (long)(SpinWindowMilliseconds * Stopwatch.Frequency / 1000d);
            var windows = Math.Max(SpinWindows, (int)Math.Ceiling(milliseconds / SpinWindowMilliseconds));
            var speeds = new float[SpinWindows];
            for (var window = 0; window < windows; window++)
            {
                var begin = Stopwatch.GetTimestamp();
                var deadline = begin + windowTicks;
                var chunks = 0L;
                long now;
                do
                {
                    Busy(chunk);
                    chunks++;
                    now = Stopwatch.GetTimestamp();
                } while (now < deadline);
                speeds[window % SpinWindows] = (float)(Milliseconds(chunks * chunk) / ((now - begin) * 1000d / Stopwatch.Frequency));
            }
            return speeds;
        }

        /// <summary>
        /// The requested and the running mode, why the clock runs free where it does, the hint target, the fill and the
        /// calibration, as results publish them.
        /// </summary>
        public static JObject Describe()
        {
            var description = new JObject
            {
                ["requested"] = hintRequested ? "hint" : "none",
                ["mode"] = mode,
                ["nanosecondsPerIteration"] = Math.Round(nanosecondsPerIteration, 4),
                ["fill"] = fillInstalled
                    ? new JObject
                    {
                        ["frameIntervalMs"] = Math.Round(frameIntervalMilliseconds, 3),
                        ["loadMs"] = Math.Round(LoadMilliseconds, 3)
                    }
                    : new JObject { ["status"] = "none", ["reason"] = fillReason }
            };
            if (mode == "hint") description["hintTargetMs"] = HintTargetMilliseconds;
            else description["reason"] = freeReason;
            return description;
        }

        static void InstallFill()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                fillReason = "A browser starts frames at its own ticks, and a frame that outlasts one may wait for the next.";
                return;
            }
            frameIntervalMilliseconds = FrameIntervalMilliseconds();
            if (frameIntervalMilliseconds < UnpacedIntervalMilliseconds)
            {
                fillReason = frameIntervalMilliseconds > 0
                    ? $"Frames are paced every {frameIntervalMilliseconds:0.###} ms, shorter than a frame's own work, so none waits."
                    : "Frames are not paced: the main thread waits for no display.";
                return;
            }
            fillReason = null;
            LoadMilliseconds = LoadIntervals * frameIntervalMilliseconds + OverrunMilliseconds;
            fillChunkIterations = Iterations(ChunkMilliseconds);
            StopFilling();
            FillTicks = 0;
            BenchmarkFrameProbe.Install();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            BenchmarkFrameProbe.Insert(ref loop, typeof(UnityEngine.PlayerLoop.Initialization),
                typeof(BenchmarkFrameProbe.StartMarker), false, typeof(FillMarker), Fill);
            PlayerLoop.SetPlayerLoop(loop);
            fillInstalled = true;
        }

        /// <summary>
        /// The interval frames are paced at: mobile players at the target frame rate capped by the display, other players at
        /// the display divided by the vertical-sync count, or at the target frame rate without one; 0 when frames run
        /// unpaced.
        /// </summary>
        static double FrameIntervalMilliseconds()
        {
            var refresh = Screen.currentResolution.refreshRateRatio.value;
            var target = Application.targetFrameRate;
            double rate;
            if (Application.isMobilePlatform)
                rate = Math.Min(target > 0 ? target : 30, refresh);
            else if (QualitySettings.vSyncCount > 0)
                rate = refresh / QualitySettings.vSyncCount;
            else
                rate = target;
            return rate > 0 ? 1000d / rate : 0d;
        }

        static void Fill()
        {
            if (fillTicksPerFrame == 0)
            {
                LastFillMilliseconds = 0;
                LastFillSpeed = 0;
                return;
            }
            var begin = Stopwatch.GetTimestamp();
            var deadline = begin + fillTicksPerFrame;
            var previous = begin;
            var chunks = 0;
            long now;
            do
            {
                Busy(fillChunkIterations);
                now = Stopwatch.GetTimestamp();
                if (chunks == fillChunkTicks.Length) Array.Resize(ref fillChunkTicks, chunks * 2);
                fillChunkTicks[chunks++] = now - previous;
                previous = now;
            } while (now < deadline);
            FillTicks += now - begin;
            LastFillMilliseconds = (now - begin) * 1000d / Stopwatch.Frequency;
            Array.Sort(fillChunkTicks, 0, chunks);
            LastFillSpeed = Milliseconds(fillChunkIterations) / (fillChunkTicks[chunks / 2] * 1000d / Stopwatch.Frequency);
        }

        static void Calibrate()
        {
            var warmupEnd = Stopwatch.GetTimestamp() + (long)(CalibrationWarmupMilliseconds * Stopwatch.Frequency / 1000d);
            while (Stopwatch.GetTimestamp() < warmupEnd)
                Busy(CalibrationIterations);
            var fastest = double.MaxValue;
            for (var i = 0; i < CalibrationProbes; i++)
            {
                var begin = Stopwatch.GetTimestamp();
                Busy(CalibrationIterations);
                fastest = Math.Min(fastest, (Stopwatch.GetTimestamp() - begin) * 1e9 / Stopwatch.Frequency);
            }
            nanosecondsPerIteration = fastest / CalibrationIterations;
        }

        static void ReportFrame() => ReportWork(Time.unscaledDeltaTime * 1000d);

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject hintManager;
        static AndroidJavaObject hintSession;
        static IntPtr reportMethod;
        static readonly jvalue[] reportArguments = new jvalue[1];

        static string OpenHintSession()
        {
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            var apiLevel = version.GetStatic<int>("SDK_INT");
            if (apiLevel < 31)
                return $"Performance Hint sessions need Android 12 (API 31); this device runs API {apiLevel}.";
            using var context = new AndroidJavaClass("android.content.Context");
            var serviceName = context.GetStatic<string>("PERFORMANCE_HINT_SERVICE");
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            hintManager = activity.Call<AndroidJavaObject>("getSystemService", serviceName);
            if (hintManager == null)
                return "The device offers no PerformanceHintManager.";
            using var process = new AndroidJavaClass("android.os.Process");
            hintSession = CreateSession(new[] { process.CallStatic<int>("myTid") });
            if (hintSession == null)
            {
                hintManager.Dispose();
                hintManager = null;
                return "The device grants no Performance Hint session.";
            }
            var sessionClass = AndroidJNI.GetObjectClass(hintSession.GetRawObject());
            reportMethod = AndroidJNI.GetMethodID(sessionClass, "reportActualWorkDuration", "(J)V");
            AndroidJNI.DeleteLocalRef(sessionClass);
            return null;
        }

        static AndroidJavaObject CreateSession(int[] threads) =>
            hintManager.Call<AndroidJavaObject>("createHintSession", threads, (long)Math.Round(HintTargetMilliseconds * 1e6));

        static int CoverThreads()
        {
            for (var attempt = 0; ; attempt++)
            {
                var threads = ProcessThreads();
                var session = CreateSession(threads);
                if (session != null)
                {
                    hintSession.Call("close");
                    hintSession.Dispose();
                    hintSession = session;
                    return threads.Length;
                }
                if (attempt == 1)
                    throw new InvalidOperationException($"The device granted the main thread a Performance Hint session but refuses one for the process's {threads.Length} threads.");
            }
        }

        static int[] ProcessThreads()
        {
            var directories = Directory.GetDirectories("/proc/self/task");
            var threads = new int[directories.Length];
            for (var i = 0; i < directories.Length; i++)
                threads[i] = int.Parse(Path.GetFileName(directories[i]), CultureInfo.InvariantCulture);
            return threads;
        }

        static void ReportWork(double milliseconds)
        {
            if (failure != null) return;
            reportArguments[0].j = Math.Max(1L, (long)(milliseconds * 1e6));
            AndroidJNI.CallVoidMethod(hintSession.GetRawObject(), reportMethod, reportArguments);
            var exception = AndroidJNI.ExceptionOccurred();
            if (exception == IntPtr.Zero) return;
            AndroidJNI.ExceptionClear();
            AndroidJNI.DeleteLocalRef(exception);
            failure = "The Performance Hint session rejected a work report; the clock state of the frames after it is unknown.";
        }

        static void CloseHintSession()
        {
            if (hintSession == null) return;
            hintSession.Call("close");
            hintSession.Dispose();
            hintSession = null;
            hintManager.Dispose();
            hintManager = null;
            reportMethod = IntPtr.Zero;
        }
#else
        static string OpenHintSession() => "Performance Hint sessions exist only in Android players.";

        static int CoverThreads() =>
            throw new InvalidOperationException("A hint session runs only in Android players.");

        static void ReportWork(double milliseconds) { }

        static void CloseHintSession() { }
#endif
    }
}
