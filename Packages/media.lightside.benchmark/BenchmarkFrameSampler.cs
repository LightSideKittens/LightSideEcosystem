using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace LightSide.Benchmark
{
    /// <summary>
    /// Per-frame series of one measured window: the <see cref="BenchmarkFrameProbe"/> windows, the <see cref="BenchmarkClock"/>
    /// fill and the main thread's speed during it, the frame interval, managed bytes and objects allocated on every thread, FrameTimingManager CPU and GPU times,
    /// the render counters, the GPU's hardware cycle counters where the player publishes them, and the time of each
    /// requested profiler marker.
    /// </summary>
    /// <remarks>
    /// Needs an installed <see cref="BenchmarkFrameProbe"/>. <see cref="Sample"/> runs once per frame right after
    /// <c>yield return null</c> and records the frame that just completed; sampling allocates nothing. Allocated bytes
    /// come from <see cref="BenchmarkFrameAllocation"/>, so release players report them as unavailable; allocated
    /// objects come from <see cref="BenchmarkObjectAllocation"/>, so only IL2CPP players report them.
    /// FrameTimingManager delivers a frame with a fixed delay of four frames, <see cref="TimingLagFrames"/> calls of
    /// <see cref="Sample"/> after the call that records it; its series holds the sampled frames themselves once
    /// <see cref="FinishTiming"/> has run after the last one, and the window's first frames until then. It reports
    /// nothing unless the player was built with Frame Timing Stats or as a development build, and some drivers
    /// report no GPU time; such series are marked unavailable rather than filled with zeros. Marker series exist only
    /// in development players and the editor, where markers are compiled in; each is the marker's total time in the
    /// frame over every thread. GPU cycle counters come from System Metrics Mali on Mali GPUs, sampled by that package once
    /// a frame after <c>PreLateUpdate</c>, so each value spans one frame interval of the GPU's work; they count only cycles
    /// with work queued and do not depend on the GPU's clock, and stand in for GPU time where the driver reports none.
    /// Memory launches (<see cref="BenchmarkProcessMemory.EnableSampling"/>) sample no GPU cycle counters: while a counter
    /// session lives, the system's GPU memory accounting of the process (Android memtrack, read by
    /// <see cref="BenchmarkProcessMemory.SystemFootprint"/>) reports the session's own allocation instead of the
    /// process's GPU memory, as on the Redmi Note 8 Pro's Mali-G76. The sampler holds a peak window (<see cref="BenchmarkProcessMemory.StartPeak"/>) from
    /// construction to <see cref="Serialize"/>, so no other window may open while it lives; outside memory launches that
    /// window is empty.
    /// </remarks>
    public sealed class BenchmarkFrameSampler : IDisposable
    {
        readonly List<float> frameMs;
        readonly List<float> updateMs;
        readonly List<float> canvasMs;
        readonly List<float> intervalMs;
        readonly List<float> fillMs;
        readonly List<float> clockSpeed;
        readonly List<float> allocatedBytes;
        readonly List<float> allocatedObjects;
        readonly List<float> cpuFrameMs;
        readonly List<float> cpuMainMs;
        readonly List<float> cpuPresentWaitMs;
        readonly List<float> cpuRenderMs;
        readonly List<float> gpuMs;
        readonly Counter[] counters;
        readonly Counter[] gpuCounters;
        readonly Marker[] markers;
        readonly FrameTiming[] timing = new FrameTiming[1];

        static readonly string[] DrawCallKinds =
        {
            "Standard Draw Calls Count", "Standard Instanced Draw Calls Count", "Standard Indirect Draw Calls Count",
            "SRP Batcher Draw Calls Count", "BRG Draw Calls Count", "BRG Indirect Draw Calls Count",
            "Null Geometry Draw Calls Count", "Null Geometry Indirect Draw Calls Count"
        };
        readonly BenchmarkFrameAllocation frameAllocation = new();
        readonly bool frameTimingEnabled;
        ulong lastTimingFrame;
        long totalAllocatedBytes;
        long totalAllocatedObjects;
        int collections;
        int timedFrames;
        readonly long peakStart;

        /// <summary>
        /// Starts the render counters and a recorder for each of <paramref name="markers"/>, reserving
        /// <paramref name="frames"/> samples per series. A marker must already be registered.
        /// </summary>
        public BenchmarkFrameSampler(int frames, params string[] markers)
        {
            frameMs = new List<float>(frames);
            updateMs = new List<float>(frames);
            canvasMs = new List<float>(frames);
            intervalMs = new List<float>(frames);
            fillMs = new List<float>(frames);
            clockSpeed = new List<float>(frames);
            allocatedBytes = new List<float>(frames);
            allocatedObjects = new List<float>(frames);
            cpuFrameMs = new List<float>(frames);
            cpuMainMs = new List<float>(frames);
            cpuPresentWaitMs = new List<float>(frames);
            cpuRenderMs = new List<float>(frames);
            gpuMs = new List<float>(frames);
            frameTimingEnabled = FrameTimingManager.IsFeatureEnabled();
            counters = new[]
            {
                new Counter("drawCalls", frames, CounterFamily.Render, new[] { "Draw Calls Count" }, DrawCallKinds),
                new Counter("setPassCalls", frames, CounterFamily.Render, new[] { "SetPass Calls Count" }),
                new Counter("batches", frames, CounterFamily.Render, new[] { "Batches Count" }),
                new Counter("triangles", frames, CounterFamily.Render, new[] { "Triangles Count" }),
                new Counter("vertices", frames, CounterFamily.Render, new[] { "Vertices Count" })
            };
            gpuCounters = BenchmarkProcessMemory.SamplingEnabled
                ? Array.Empty<Counter>()
                : new[]
                {
                    new Counter("activeCycles", frames, CounterFamily.GpuCycles, new[] { "GPU Cycles" }),
                    new Counter("fragmentCycles", frames, CounterFamily.GpuCycles, new[] { "Fragment Queue Cycles" }),
                    new Counter("nonFragmentCycles", frames, CounterFamily.GpuCycles, new[] { "Non Fragment Queue Cycles" })
                };
            this.markers = new Marker[markers.Length];
            for (var i = 0; i < markers.Length; i++) this.markers[i] = new Marker(markers[i], frames);
            peakStart = BenchmarkProcessMemory.StartPeak();
        }

        /// <summary>
        /// Frames between the frame <see cref="Sample"/> records and the newest one FrameTimingManager has delivered at
        /// that call: its fixed delay of four frames counts from the frame the call runs in, one after the recorded frame.
        /// </summary>
        public const int TimingLagFrames = 3;

        /// <summary>Frames recorded so far.</summary>
        public int Frames => frameMs.Count;

        /// <summary>Records the frame that just completed.</summary>
        public void Sample()
        {
            frameMs.Add((float)BenchmarkFrameProbe.LastFrameMilliseconds);
            updateMs.Add((float)BenchmarkFrameProbe.LastMilliseconds);
            canvasMs.Add((float)BenchmarkFrameProbe.LastCanvasMilliseconds);
            intervalMs.Add(Time.unscaledDeltaTime * 1000f);
            fillMs.Add((float)BenchmarkClock.LastFillMilliseconds);
            AddPositive(clockSpeed, (float)BenchmarkClock.LastFillSpeed);
            if (frameAllocation.Available)
            {
                allocatedBytes.Add(frameAllocation.LastFrameBytes);
                totalAllocatedBytes += frameAllocation.LastFrameBytes;
            }
            if (BenchmarkObjectAllocation.Available)
            {
                allocatedObjects.Add(BenchmarkFrameProbe.LastFrameObjects);
                totalAllocatedObjects += BenchmarkFrameProbe.LastFrameObjects;
            }
            collections += BenchmarkFrameProbe.LastFrameCollections;
            foreach (var counter in counters)
                counter.Sample();
            foreach (var counter in gpuCounters)
                counter.Sample();
            foreach (var marker in markers)
                marker.Sample();
            if (frameMs.Count > TimingLagFrames) ReadTiming();
        }

        /// <summary>
        /// Runs the <see cref="TimingLagFrames"/> frames after the last <see cref="Sample"/> and records FrameTimingManager's
        /// timing of the window's last frames as it delivers them; the sampled workload need not run in them, and no other
        /// series records them. Yields nothing where FrameTimingManager is disabled.
        /// </summary>
        public IEnumerator FinishTiming()
        {
            if (!frameTimingEnabled) yield break;
            for (var i = 0; i < TimingLagFrames; i++)
            {
                yield return null;
                ReadTiming();
            }
        }

        void ReadTiming()
        {
            if (!frameTimingEnabled) return;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0) return;
            var latest = timing[0];
            if (latest.frameStartTimestamp == lastTimingFrame) return;
            lastTimingFrame = latest.frameStartTimestamp;
            timedFrames++;
            AddPositive(cpuFrameMs, (float)latest.cpuFrameTime);
            AddPositive(cpuMainMs, (float)latest.cpuMainThreadFrameTime);
            cpuPresentWaitMs.Add((float)latest.cpuMainThreadPresentWaitTime);
            AddPositive(cpuRenderMs, (float)latest.cpuRenderThreadFrameTime);
            AddPositive(gpuMs, (float)latest.gpuFrameTime);
        }

        /// <summary>
        /// Summaries of every series, raw samples of the timing series when <paramref name="includeSamples"/> is set, the
        /// process memory peak since construction in memory launches, and there, where the player reads its footprint, the
        /// system's read of the process's total memory with graphics as the frames end (<c>systemFootprint</c>; the first
        /// sampler serialized in a process takes it).
        /// </summary>
        public JObject Serialize(bool includeSamples)
        {
            var result = new JObject
            {
                ["frames"] = frameMs.Count,
                ["frameMs"] = BenchmarkStatistics.Summarize(frameMs, includeSamples),
                ["updateMs"] = BenchmarkStatistics.Summarize(updateMs, includeSamples),
                ["canvasMs"] = BenchmarkStatistics.Summarize(canvasMs, includeSamples),
                ["intervalMs"] = BenchmarkStatistics.Summarize(intervalMs, includeSamples),
                ["fillMs"] = BenchmarkStatistics.Summarize(fillMs, includeSamples),
                ["clockSpeed"] = clockSpeed.Count > 0
                    ? BenchmarkStatistics.Summarize(clockSpeed, includeSamples, 4)
                    : Unavailable("No fill ran in these frames: the player does not pace its frames."),
                ["allocatedBytes"] = SerializeAllocation(allocatedBytes, totalAllocatedBytes,
                    BenchmarkFrameAllocation.UnavailableReason),
                ["allocatedObjects"] = SerializeAllocation(allocatedObjects, totalAllocatedObjects,
                    BenchmarkObjectAllocation.UnavailableReason),
                ["gcCollections"] = collections
            };
            var peak = BenchmarkProcessMemory.PeakRecord(peakStart);
            if (peak != null) result["processPeak"] = peak;
            var system = BenchmarkProcessMemory.SystemFootprint();
            if (system != null) result["systemFootprint"] = system;

            if (!frameTimingEnabled)
            {
                result["frameTiming"] = Unavailable(
                    "FrameTimingManager is disabled: the player was built without Frame Timing Stats.");
            }
            else
            {
                result["frameTiming"] = new JObject
                {
                    ["status"] = timedFrames > 0 ? "measured" : "unavailable",
                    ["frames"] = timedFrames
                };
                result["cpuFrameMs"] = Timed(cpuFrameMs, includeSamples, "CPU frame time");
                result["cpuMainMs"] = Timed(cpuMainMs, includeSamples, "main thread time");
                result["cpuPresentWaitMs"] = timedFrames > 0
                    ? BenchmarkStatistics.Summarize(cpuPresentWaitMs, includeSamples)
                    : Unavailable("FrameTimingManager delivered no frame.");
                result["cpuRenderMs"] = Timed(cpuRenderMs, includeSamples, "render thread time");
                result["gpuMs"] = Timed(gpuMs, includeSamples, "GPU time");
            }

            var render = new JObject();
            foreach (var counter in counters)
                render[counter.Key] = counter.Serialize();
            result["render"] = render;
            if (gpuCounters.Length == 0)
            {
                result["gpuCounters"] = Unavailable(
                    "Not sampled in memory launches: a GPU counter session hides the process's GPU memory from the system's accounting.");
            }
            else
            {
                var gpu = new JObject();
                foreach (var counter in gpuCounters)
                    gpu[counter.Key] = counter.Serialize();
                result["gpuCounters"] = gpu;
            }
            if (markers.Length == 0) return result;
            var timings = new JObject();
            foreach (var marker in markers)
                timings[marker.Name] = marker.Serialize(includeSamples);
            result["markers"] = timings;
            return result;
        }

        /// <summary>
        /// Median main-thread CPU of the recorded frames without the <see cref="BenchmarkClock"/> fill: FrameTimingManager's
        /// main-thread time minus the median fill where it delivered at least half of the frames (<paramref name="source"/>
        /// <c>cpuMainMs</c>), else the frame window (<c>frameMs</c>), which starts after the fill and on desktop and web
        /// players holds no display wait.
        /// </summary>
        public double CpuMilliseconds(out string source)
        {
            if (frameTimingEnabled && cpuMainMs.Count * 2 >= frameMs.Count && cpuMainMs.Count > 0)
            {
                source = "cpuMainMs";
                return Math.Round(Median(cpuMainMs) - Median(fillMs), 4);
            }
            source = "frameMs";
            return Median(frameMs);
        }

        static double Median(List<float> series)
        {
            var sorted = new List<float>(series);
            sorted.Sort();
            return Math.Round(BenchmarkStatistics.MedianSorted(sorted), 4);
        }

        /// <summary>Stops the render, marker and allocation recorders.</summary>
        public void Dispose()
        {
            foreach (var counter in counters)
                counter.Dispose();
            foreach (var counter in gpuCounters)
                counter.Dispose();
            foreach (var marker in markers)
                marker.Dispose();
            frameAllocation.Dispose();
        }

        JToken Timed(List<float> series, bool includeSamples, string label)
        {
            if (timedFrames == 0) return Unavailable("FrameTimingManager delivered no frame.");
            if (series.Count * 2 < timedFrames)
                return Unavailable($"The platform reported {label} for {series.Count} of {timedFrames} frames.");
            return BenchmarkStatistics.Summarize(series, includeSamples);
        }

        static JObject SerializeAllocation(List<float> series, long total, string unavailableReason)
        {
            if (series.Count == 0)
                return Unavailable(unavailableReason);
            var summary = BenchmarkStatistics.Summarize(series, false, 0);
            var allocatingFrames = 0;
            foreach (var value in series)
                if (value > 0) allocatingFrames++;
            summary["total"] = total;
            summary["allocatingFrames"] = allocatingFrames;
            summary["scope"] = "frame";
            return summary;
        }

        static void AddPositive(List<float> series, float value)
        {
            if (value > 0f) series.Add(value);
        }

        static JObject Unavailable(string reason) => new()
        {
            ["status"] = "unavailable",
            ["reason"] = reason
        };

        /// <summary>Milliseconds one profiler marker took in each recorded frame.</summary>
        sealed class Marker : IDisposable
        {
            readonly List<float> values;
            ProfilerRecorder recorder;

            public Marker(string name, int frames)
            {
                Name = name;
                values = new List<float>(frames);
                if (Debug.isDebugBuild)
                    recorder = new ProfilerRecorder(name, 1,
                        ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately);
            }

            public string Name { get; }

            public void Sample()
            {
                if (recorder.Valid) values.Add(recorder.LastValue * 1e-6f);
            }

            public JToken Serialize(bool includeSamples)
            {
                if (!Debug.isDebugBuild)
                    return Unavailable("Markers are compiled only into development players and the editor.");
                if (!recorder.Valid) return Unavailable("No marker of this name was registered.");
                return BenchmarkStatistics.Summarize(values, includeSamples);
            }

            public void Dispose() => recorder.Dispose();
        }

        /// <summary>The counters a <see cref="Counter"/> belongs among, listed once a process when a requested one is missing.</summary>
        sealed class CounterFamily
        {
            public static readonly CounterFamily Render = new("Render", d => d.Category.Name == ProfilerCategory.Render.Name);
            public static readonly CounterFamily GpuCycles = new("GPU cycle", d => d.Name.EndsWith(" Cycles", StringComparison.Ordinal));

            readonly string name;
            readonly Predicate<ProfilerRecorderDescription> member;
            bool listed;

            CounterFamily(string name, Predicate<ProfilerRecorderDescription> member)
            {
                this.name = name;
                this.member = member;
            }

            /// <summary>Logs the family's counters the player publishes, once, and only where it publishes any.</summary>
            public void List()
            {
                if (listed) return;
                listed = true;
                var handles = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(handles);
                var found = new List<string>();
                foreach (var handle in handles)
                {
                    var description = ProfilerRecorderHandle.GetDescription(handle);
                    if (member(description)) found.Add(description.Name);
                }
                if (found.Count == 0) return;
                found.Sort(StringComparer.Ordinal);
                Debug.Log($"[BenchmarkFrameSampler] {name} counters this player publishes: {string.Join(", ", found)}");
            }
        }

        /// <summary>
        /// One counter figure: the first alternative the player publishes, summing the counters of an alternative that
        /// splits the figure by kind — Unity 6.5 players report draw calls per submission path and no total. A player
        /// publishing no alternative lists its family's counters once.
        /// </summary>
        sealed class Counter : IDisposable
        {
            readonly string[][] alternatives;
            readonly List<float> values;
            ProfilerRecorder[] recorders = Array.Empty<ProfilerRecorder>();
            string source;

            public Counter(string key, int frames, CounterFamily family, params string[][] alternatives)
            {
                Key = key;
                this.alternatives = alternatives;
                values = new List<float>(frames);
                foreach (var alternative in alternatives)
                {
                    var found = new List<ProfilerRecorder>(alternative.Length);
                    var names = new List<string>(alternative.Length);
                    foreach (var candidate in alternative)
                    {
                        var recorder = new ProfilerRecorder(candidate, 1,
                            ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately);
                        if (recorder.Valid)
                        {
                            found.Add(recorder);
                            names.Add(candidate);
                        }
                        else recorder.Dispose();
                    }
                    if (found.Count == 0) continue;
                    recorders = found.ToArray();
                    source = string.Join(" + ", names);
                    return;
                }
                family.List();
            }

            public string Key { get; }

            public void Sample()
            {
                if (recorders.Length == 0) return;
                long total = 0;
                foreach (var recorder in recorders)
                    total += recorder.LastValue;
                values.Add(total);
            }

            public JToken Serialize()
            {
                if (values.Count == 0)
                {
                    var requested = new List<string>();
                    foreach (var alternative in alternatives)
                        requested.AddRange(alternative);
                    return Unavailable($"The player exposes none of the counters '{string.Join("', '", requested)}'.");
                }
                var summary = BenchmarkStatistics.Summarize(values, false, 0);
                return new JObject
                {
                    ["median"] = summary["median"],
                    ["min"] = summary["min"],
                    ["max"] = summary["max"],
                    ["counter"] = source
                };
            }

            public void Dispose()
            {
                foreach (var recorder in recorders)
                    recorder.Dispose();
            }
        }
    }
}
