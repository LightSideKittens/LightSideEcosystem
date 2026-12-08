using System;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;

namespace LightSide.Benchmark
{
    /// <summary>
    /// CPU time the process has run on all its threads — main, render, Unity's job workers, engine worker pools, GC —
    /// from <c>clock_gettime(CLOCK_PROCESS_CPUTIME_ID)</c> in Android and iOS players.
    /// </summary>
    /// <remarks>
    /// The clock counts every nanosecond a thread of the process runs, spin-waits of worker pools included, and keeps
    /// the time of threads that have exited. Its difference over a window is the window's total CPU work only while every
    /// thread runs at one clock (<see cref="BenchmarkClock"/>'s hint session); under a free governor, threads on slower
    /// cores take more time for the same work.
    /// </remarks>
    public static class BenchmarkProcessCpu
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const int ClockProcessCpuTimeId = 2;

        struct TimeSpec
        {
            public IntPtr seconds;
            public IntPtr nanoseconds;
        }

        [DllImport("c", SetLastError = true)]
        static extern int clock_gettime(int clockId, out TimeSpec time);

        /// <summary>Why this player reads no process CPU time; null where it does.</summary>
        public static string UnavailableReason => null;

        /// <summary>Nanoseconds of CPU time the process has run on all its threads since it started.</summary>
        /// <exception cref="InvalidOperationException">The clock could not be read.</exception>
        public static long Nanoseconds()
        {
            if (clock_gettime(ClockProcessCpuTimeId, out var time) != 0)
                throw new InvalidOperationException($"clock_gettime(CLOCK_PROCESS_CPUTIME_ID) failed with errno {Marshal.GetLastWin32Error()}.");
            return (long)time.seconds * 1_000_000_000L + (long)time.nanoseconds;
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern long LightSideBenchmarkProcessCpuNanoseconds();

        /// <summary>Why this player reads no process CPU time; null where it does.</summary>
        public static string UnavailableReason => null;

        /// <summary>Nanoseconds of CPU time the process has run on all its threads since it started.</summary>
        /// <exception cref="InvalidOperationException">The clock could not be read.</exception>
        public static long Nanoseconds()
        {
            var nanoseconds = LightSideBenchmarkProcessCpuNanoseconds();
            if (nanoseconds < 0)
                throw new InvalidOperationException("clock_gettime(CLOCK_PROCESS_CPUTIME_ID) failed.");
            return nanoseconds;
        }
#else
        /// <summary>Why this player reads no process CPU time; null where it does.</summary>
        public static string UnavailableReason => "Process CPU time is read in Android and iOS players only.";

        /// <summary>Nanoseconds of CPU time the process has run on all its threads since it started.</summary>
        /// <exception cref="NotSupportedException">The player reads no process CPU time (<see cref="UnavailableReason"/>).</exception>
        public static long Nanoseconds() => throw new NotSupportedException(UnavailableReason);
#endif

        /// <summary>Whether this player reads process CPU time.</summary>
        public static bool Available => UnavailableReason == null;

        /// <summary>The clock a result's <c>processCpuMs</c> comes from, or why there is none.</summary>
        public static JObject Describe() => Available
            ? new JObject { ["status"] = "measured", ["source"] = "clock_gettime(CLOCK_PROCESS_CPUTIME_ID)" }
            : new JObject { ["status"] = "unavailable", ["reason"] = UnavailableReason };
    }

    /// <summary>
    /// CPU time the render thread, Unity's job workers and LightSide's worker pool run over a window, from each thread's
    /// <c>/proc/self/task/&lt;tid&gt;/schedstat</c> in Android and Linux players.
    /// </summary>
    /// <remarks>
    /// A thread's schedstat counts the nanoseconds it ran: a thread blocked on another counts nothing, a spin-wait counts in
    /// full, and time on a slower core counts as it ran. <see cref="Find"/> lists the threads by the names Unity and LightSide
    /// give them, reading every thread's name and allocating, so it runs outside measured frames; <see cref="Start"/> reads
    /// only the found threads' counters and allocates nothing. FrameTimingManager's render-thread frame time does not hold
    /// the render thread's work: on Vulkan Android it stays under a millisecond while the thread runs tens of milliseconds
    /// a frame.
    /// </remarks>
    internal sealed class BenchmarkThreadCpu
    {
        static readonly string[] RolePrefixes = { "UnityGfxDevice", "Job.Worker", "LightSideWorker" };
        static readonly string[] RoleKeys = { "render", "jobWorkers", "lightSideWorkers" };

        readonly byte[][] paths;
        readonly int[] roles;
        readonly long[] started;

        BenchmarkThreadCpu(byte[][] paths, int[] roles)
        {
            this.paths = paths;
            this.roles = roles;
            started = new long[paths.Length];
        }

#if (UNITY_ANDROID || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
        static readonly byte[] Buffer = new byte[128];

        internal static string UnavailableReason => null;

        internal static BenchmarkThreadCpu Find()
        {
            var paths = new System.Collections.Generic.List<byte[]>();
            var roles = new System.Collections.Generic.List<int>();
            foreach (var task in System.IO.Directory.GetDirectories("/proc/self/task"))
            {
                string name;
                try { name = System.IO.File.ReadAllText(task + "/comm"); }
                catch (System.IO.IOException) { continue; }
                var role = Array.FindIndex(RolePrefixes, prefix => name.StartsWith(prefix, StringComparison.Ordinal));
                if (role < 0) continue;
                paths.Add(System.Text.Encoding.ASCII.GetBytes(task + "/schedstat\0"));
                roles.Add(role);
            }
            return new BenchmarkThreadCpu(paths.ToArray(), roles.ToArray());
        }

        static long Read(byte[] path)
        {
            var fd = BenchmarkProcessMemory.open(path, 0);
            if (fd < 0) return -1;
            var count = (int)(long)BenchmarkProcessMemory.read(fd, Buffer, (UIntPtr)(uint)Buffer.Length);
            BenchmarkProcessMemory.close(fd);
            var nanoseconds = 0L;
            var digits = 0;
            for (; digits < count && Buffer[digits] >= (byte)'0' && Buffer[digits] <= (byte)'9'; digits++)
                nanoseconds = nanoseconds * 10 + (Buffer[digits] - (byte)'0');
            return digits > 0 ? nanoseconds : -1;
        }
#else
        internal static string UnavailableReason => "Per-thread CPU time is read in Android and Linux players only.";

        internal static BenchmarkThreadCpu Find() => throw new NotSupportedException(UnavailableReason);

        static long Read(byte[] path) => throw new NotSupportedException(UnavailableReason);
#endif

        internal static bool Available => UnavailableReason == null;

        /// <summary>Opens the window.</summary>
        /// <exception cref="InvalidOperationException">A found thread exited.</exception>
        internal void Start()
        {
            for (var i = 0; i < paths.Length; i++)
                started[i] = Ran(i);
        }

        /// <summary>Milliseconds per frame each role's threads ran since <see cref="Start"/>; a role with no thread is absent.</summary>
        /// <exception cref="InvalidOperationException">A found thread exited.</exception>
        internal JObject Close(int frames)
        {
            var ran = new long[RoleKeys.Length];
            var threads = new int[RoleKeys.Length];
            for (var i = 0; i < paths.Length; i++)
            {
                ran[roles[i]] += Ran(i) - started[i];
                threads[roles[i]]++;
            }
            var result = new JObject();
            for (var role = 0; role < RoleKeys.Length; role++)
                if (threads[role] > 0)
                    result[RoleKeys[role]] = Math.Round(ran[role] / 1e6 / frames, 4);
            return result;
        }

        long Ran(int thread)
        {
            var ran = Read(paths[thread]);
            if (ran < 0)
                throw new InvalidOperationException($"A {RoleKeys[roles[thread]]} thread exited around a measured window, so the window's {RoleKeys[roles[thread]]} time is unknown.");
            return ran;
        }

        internal static JObject Describe() => Available
            ? new JObject { ["status"] = "measured", ["source"] = "/proc/self/task/<tid>/schedstat by thread name", ["roles"] = new JObject
                {
                    ["render"] = RolePrefixes[0] + "*", ["jobWorkers"] = RolePrefixes[1] + "*", ["lightSideWorkers"] = RolePrefixes[2] + "*"
                } }
            : new JObject { ["status"] = "unavailable", ["reason"] = UnavailableReason };
    }
}
