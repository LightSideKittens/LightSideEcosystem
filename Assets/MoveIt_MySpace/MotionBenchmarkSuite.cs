using System;
using System.Collections;
using System.Collections.Generic;
using LightSide.Benchmark;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>Publishes the motion-engine comparison to the shared benchmark runner.</summary>
public sealed partial class MotionBenchmark : IBenchmarkSuite
{
    readonly Dictionary<string, JObject> cells = new();
    JObject results;

    public string SuiteId => "motion";

    public string Section => "motionBenchmarks";

    public string StreamGlobal => "__moveitMotionRuns";

    public int Scenario => 4;

    public IEnumerable<KeyValuePair<string, string>> PhaseNotes => new[]
    {
        new KeyValuePair<string, string>("motion",
            "The headline of a workload is metrics.updateMs, the main thread's work from the end of Initialization to the end of PreLateUpdate, over long finite, non-looping motions; subtract the same engine's emptyFrame. Each cell: thermal settle, setup, adaptive warmup until the mean updateMs of consecutive 12-frame windows agrees within 5% (or 0.05 ms), settle frames, then the measured frames without marker recorders. An engine that publishes markers then has them recorded over a second window of the same motions (markers), so the recorders cannot affect the headline."),
        new KeyValuePair<string, string>("motion.order",
            "Workloads run in workload-major order and the engines' order reverses on every other workload. BENCHMARK_PARTICIPANT selects one engine: heap, compiled code and warmed allocators outlive a suite but not a process, so an equal comparison gives every engine a process of its own."),
        new KeyValuePair<string, string>("motion.validation",
            "A short separate context proves the sequence topology by crossing two ordered child boundaries before the measured one is created. Every non-empty workload must change its outputs during warmup, and live counts, topology and outputs are validated after warmup and after each measured window, outside the windows."),
        new KeyValuePair<string, string>("motion.creation",
            "Creation separates the first batch of an adapter session, which is not process-cold, from warm recycled batches of the same prepared context. timePerCreation is microseconds per motion of the create calls alone, with no marker recorded; gcBytesPerCreation is the creating frame's managed bytes per motion. stopCalls is microseconds per motion of the calls ending a warm batch; deferredTeardown is the next frame's update beyond an idle frame, per motion."),
        new KeyValuePair<string, string>("motion.peak",
            "Each workload carries setupPeak over its motions' creation and metrics.processPeak over its headline measured frames, and creation carries processPeak over all its batches, each {start, peak, growth} with memory held only inside a frame included (systemInfo.processPeak names the counter).")
    };

    public IEnumerator Run(BenchmarkContext context)
    {
        results = null;
        cells.Clear();
        ValidateConfiguration();
        var selected = SelectWorkloads();
        var measured = new List<MotionBenchmarkAdapter>(adapters.Length);
        var engines = new JObject();
        foreach (var adapter in adapters)
        {
            if (!context.Measures(adapter.Name)) continue;
            measured.Add(adapter);
            engines.Add(adapter.Name, new JObject
            {
                ["adapterType"] = adapter.GetType().FullName,
                ["metadata"] = SerializeMetadata(adapter.Metadata),
                ["workloads"] = new JObject()
            });
        }
        if (measured.Count == 0)
            throw new InvalidOperationException($"No motion adapter answers to participant '{context.Participant}'.");

        results = new JObject { ["config"] = SerializeConfig(measured, selected), ["engines"] = engines };
        BenchmarkFrameProbe.Install();
        try
        {
            for (int w = 0; w < selected.Count; w++)
                for (int position = 0; position < measured.Count; position++)
                {
                    var adapter = measured[(w & 1) == 0 ? position : measured.Count - 1 - position];
                    var key = WorkloadKey(selected[w]);
                    var spec = CreateSpec(selected[w]);
                    var record = new JObject { ["status"] = "measuring", ["spec"] = SerializeSpec(spec) };
                    cells.Add($"{key}.{adapter.Name}", record);
                    if (selected[w] == MotionBenchmarkWorkload.Creation) engines[adapter.Name]["creation"] = record;
                    else engines[adapter.Name]["workloads"][key] = record;

                    var unsupported = adapter.UnsupportedReason(spec);
                    if (unsupported != null)
                    {
                        record["status"] = "unsupported";
                        record["reason"] = unsupported;
                        continue;
                    }
                    yield return context.Run($"motion {key}.{adapter.Name}",
                        () => BenchmarkRecord.Guard(Measure(context, adapter, spec, record), record), null);
                    if (!context.Alive) yield break;
                }
        }
        finally
        {
            DestroyTargets();
        }
    }

    public JObject Serialize() => results;

    public bool Measured(out string reason)
    {
        reason = null;
        var measured = false;
        foreach (var cell in cells)
        {
            var status = (string)cell.Value["status"];
            if (status == "measured") measured = true;
            else if (status != "unsupported")
            {
                reason = $"Motion cell '{cell.Key}' ended with status '{status}'.";
                return false;
            }
        }
        return measured;
    }

    JObject SerializeConfig(List<MotionBenchmarkAdapter> measured, List<MotionBenchmarkWorkload> selected)
    {
        var adapterOrder = new JArray();
        foreach (var adapter in measured) adapterOrder.Add(adapter.Name);
        var workloadOrder = new JArray();
        foreach (var workload in selected) workloadOrder.Add(WorkloadKey(workload));
        return new JObject
        {
            ["sharedMotionCount"] = sharedMotionCount,
            ["keyedFloatCount"] = keyedFloatCount,
            ["distinctTransformCount"] = distinctTransformCount,
            ["sequenceCount"] = sequenceCount,
            ["sequenceLength"] = sequenceLength,
            ["steadyMotionDurationSeconds"] = steadyMotionDuration,
            ["warmupFrames"] = warmupFrames,
            ["measuredFrames"] = measuredFrames,
            ["settleFrames"] = settleFrames,
            ["settleGarbage"] = settleGarbage,
            ["measurePhaseDetail"] = measurePhaseDetail,
            ["creationBatchSize"] = creationBatchSize,
            ["creationWarmupBatches"] = creationWarmupBatches,
            ["creationSamples"] = creationSamples,
            ["adapterOrder"] = adapterOrder,
            ["workloadOrder"] = workloadOrder,
            ["timeScale"] = Time.timeScale
        };
    }

    static JObject SerializeMetadata(in MotionBenchmarkAdapterMetadata metadata) => new()
    {
        ["engineVersion"] = metadata.EngineVersion,
        ["sourceRevision"] = metadata.SourceRevision,
        ["integration"] = metadata.Integration,
        ["capacityPolicy"] = metadata.CapacityPolicy,
        ["handleRetention"] = metadata.HandleRetention
    };

    static JObject SerializeSpec(in MotionBenchmarkSpec spec) => new()
    {
        ["workload"] = spec.Workload.ToString(),
        ["motionCount"] = spec.MotionCount,
        ["childMotionCount"] = spec.ChildMotionCount,
        ["sequenceRootCount"] = spec.SequenceRootCount,
        ["totalLiveMotionCoreCount"] = spec.TotalLiveCoreCount,
        ["transformCount"] = spec.TransformCount,
        ["sequenceCount"] = spec.SequenceCount,
        ["sequenceLength"] = spec.SequenceLength,
        ["durationSeconds"] = spec.DurationSeconds,
        ["from"] = spec.From,
        ["to"] = spec.To,
        ["ease"] = spec.Ease.ToString(),
        ["clock"] = spec.Clock.ToString(),
        ["updatePhase"] = spec.UpdatePhase.ToString(),
        ["cycles"] = spec.Cycles,
        ["cycleMode"] = spec.CycleMode.ToString(),
        ["topology"] = spec.Topology.ToString(),
        ["essential"] = spec.Essential
    };
}
