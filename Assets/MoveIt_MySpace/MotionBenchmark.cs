using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using LightSide;
using LightSide.Benchmark;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>Standardized workloads and creation probes for directly integrated motion engines.</summary>
public sealed partial class MotionBenchmark : MonoBehaviour
{
    const int settleFrames = 5;
    const int sequenceProbeMaxSequences = 4;
    const float sequenceProbeTimeoutSeconds = 10f;

    /// <summary>
    /// Seconds one probe child lasts. Fixed rather than derived from the last frame's delta: a device
    /// whose screen slept, or any single slow frame, would otherwise hand the probe a duration so short
    /// that every participant's motions finish before the first validation and the workload reads as a
    /// failure of the engines rather than of the moment it was measured in.
    /// </summary>
    const float sequenceProbeChildSeconds = 0.25f;
    const float from = 0f;
    const float to = 1f;
    /// <summary>
    /// What the suite runs, in declaration order. <see cref="MotionBenchmarkWorkload.SingleTransformPosition"/>
    /// is deliberately absent: one motion costs far less than the spread between two consecutive frames,
    /// so it separates no participant from any other and only lengthens the run.
    /// </summary>
    static readonly MotionBenchmarkWorkload[] workloads =
    {
        MotionBenchmarkWorkload.EmptyFrame,
        MotionBenchmarkWorkload.Creation,
        MotionBenchmarkWorkload.SharedTransformPosition,
        MotionBenchmarkWorkload.KeyedManagedFloats,
        MotionBenchmarkWorkload.DistinctTransformPositions,
        MotionBenchmarkWorkload.Sequences
    };

    [SerializeField] Transform sharedTransform;
    [SerializeField] Transform distinctTransformPrefab;
    [SerializeField] Transform contextRoot;
    [SerializeReference, TypeSelector] MotionBenchmarkAdapter[] adapters =
    {
        new LightSideMotionBenchmarkAdapter(),
        new PrimeTweenMotionBenchmarkAdapter(),
        new LitMotionMotionBenchmarkAdapter()
    };
    [SerializeField, Min(1)] int sharedMotionCount = 100_000;
    [SerializeField, Min(1)] int keyedFloatCount = 64_000;
    [SerializeField, Min(1)] int distinctTransformCount = 50_000;
    [SerializeField, Min(1)] int sequenceCount = 4_096;
    [SerializeField, Min(3)] int sequenceLength = 8;
    [SerializeField, Min(1f)] float steadyMotionDuration = 3_600f;
    /// <summary>Upper bound on warmup; the window opens as soon as the frame's work settles inside it.</summary>
    [SerializeField, Min(1)] int warmupFrames = 60;
    [SerializeField, Min(1)] int measuredFrames = 120;
    [SerializeField, Min(1)] int creationBatchSize = 4_096;
    [SerializeField, Min(1)] int creationWarmupBatches = 3;
    [SerializeField, Min(1)] int creationSamples = 32;

    /// <summary>
    /// Whether a full collection precedes every timed window. On, no collection can land inside a
    /// measured window; off, iteration is faster and the median absorbs the occasional collection that
    /// does. The creation workload collects either way.
    /// </summary>
    [SerializeField] bool settleGarbage = true;

    /// <summary>
    /// Whether the detail pass runs. It measures a second window purely to fill the per-phase markers,
    /// and only an engine that publishes markers has one — so leaving it on lengthens this project's own
    /// runs and no competitor's. Headline numbers are unaffected either way.
    /// </summary>
    [SerializeField] bool measurePhaseDetail = true;

    [SerializeField, Tooltip("Workloads to run, in suite order; empty runs every workload.")]
    MotionBenchmarkWorkload[] workloadFilter = { };

    /// <summary>
    /// The distinct-transform targets, built once a run and handed to every participant in turn. Building them
    /// per step costs more than the workload it surrounds and charges each participant for Unity's object
    /// lifecycle, which no motion engine owns.
    /// </summary>
    readonly List<Transform> targetPool = new();

    List<MotionBenchmarkWorkload> SelectWorkloads()
    {
        var kept = new List<MotionBenchmarkWorkload>(workloads.Length);
        foreach (var workload in workloads)
            if (workloadFilter.Length == 0 || Array.IndexOf(workloadFilter, workload) >= 0)
                kept.Add(workload);
        if (kept.Count == 0)
            throw new InvalidOperationException(
                "MotionBenchmark workload filter selects none of the suite's workloads.");
        return kept;
    }

    IEnumerator Measure(BenchmarkContext context, MotionBenchmarkAdapter adapter, MotionBenchmarkSpec spec,
        JObject record)
    {
        yield return context.ThermalSettle();
        yield return Settle();
        if (spec.Workload == MotionBenchmarkWorkload.Sequences)
        {
            yield return ProbeSequences(adapter);
            yield return Settle();
        }
        yield return spec.Workload == MotionBenchmarkWorkload.Creation
            ? MeasureCreation(adapter, spec, record)
            : MeasureWorkload(adapter, spec, record);
        record["status"] = "measured";
    }

    IEnumerator ProbeSequences(MotionBenchmarkAdapter adapter)
    {
        int probeSequences = Math.Min(sequenceCount, sequenceProbeMaxSequences);
        var spec = CreateSpec(MotionBenchmarkWorkload.Sequences, checked(probeSequences * sequenceLength),
            probeSequences, sequenceProbeChildSeconds);
        var values = new float[spec.MotionCount];
        var position = sharedTransform.position;
        var live = adapter.Start(new MotionBenchmarkRequest(spec, sharedTransform, null, values));
        try
        {
            yield return ObserveSequences(adapter.Name, live, spec, values);
        }
        finally
        {
            Release(live.Dispose, position);
        }
    }

    static IEnumerator ObserveSequences(string engine, MotionBenchmarkContext live, MotionBenchmarkSpec spec,
        float[] values)
    {
        live.Validate();
        if (ValidateSequenceOrder(values, spec) != -1)
            throw new InvalidOperationException($"Motion adapter '{engine}' advanced the sequence probe before its first Update boundary.");

        double deadline = Time.realtimeSinceStartupAsDouble + sequenceProbeTimeoutSeconds;
        while (true)
        {
            yield return null;
            live.Validate();
            if (ValidateSequenceOrder(values, spec) >= 2)
                yield break;
            if (Time.realtimeSinceStartupAsDouble >= deadline)
                throw new TimeoutException($"Motion adapter '{engine}' did not cross two ordered sequence child boundaries within {sequenceProbeTimeoutSeconds:F0} seconds.");
        }
    }

    static int ValidateSequenceOrder(float[] values, in MotionBenchmarkSpec spec)
    {
        int minimumProgress = int.MaxValue;
        for (int sequence = 0; sequence < spec.SequenceCount; sequence++)
        {
            int progress = -1;
            bool suffixStarted = false;
            int offset = sequence * spec.SequenceLength;
            for (int child = 0; child < spec.SequenceLength; child++)
            {
                float value = values[offset + child];
                if (float.IsNaN(value) || value < spec.From - 0.0001f || value > spec.To + 0.0001f)
                    throw new InvalidOperationException($"Sequence probe {sequence} child {child} produced {value} outside [{spec.From}, {spec.To}].");
                bool atStart = Mathf.Approximately(value, spec.From);
                bool atEnd = Mathf.Approximately(value, spec.To);
                if (!suffixStarted && atEnd)
                {
                    progress = child;
                    continue;
                }
                if (!suffixStarted && !atStart)
                {
                    progress = child;
                    suffixStarted = true;
                    continue;
                }
                suffixStarted = true;
                if (!atStart)
                    throw new InvalidOperationException($"Sequence probe {sequence} advanced child {child} before every preceding child reached its end value.");
            }
            minimumProgress = Math.Min(minimumProgress, progress);
        }
        return minimumProgress;
    }

    IEnumerator MeasureWorkload(MotionBenchmarkAdapter adapter, MotionBenchmarkSpec spec, JObject record)
    {
        var request = new MotionBenchmarkRequest(spec, sharedTransform,
            spec.Workload == MotionBenchmarkWorkload.DistinctTransformPositions ? AcquireDistinctTargets() : null,
            spec.Workload is MotionBenchmarkWorkload.KeyedManagedFloats or MotionBenchmarkWorkload.Sequences
                ? new float[spec.MotionCount]
                : null);
        var position = sharedTransform.position;
        var setupPeak = BenchmarkProcessMemory.StartPeak();
        var setupStarted = Stopwatch.GetTimestamp();
        var live = adapter.Start(request);
        try
        {
            live.CaptureOutputBaseline();
            record["setupMs"] = Milliseconds(setupStarted);
            if (BenchmarkProcessMemory.PeakRecord(setupPeak) is { } peak) record["setupPeak"] = peak;
            yield return MeasureFrames(adapter, live, record);
        }
        finally
        {
            var collections = GC.CollectionCount(0);
            record["teardownMs"] = Release(live.Dispose, position);
            record["teardownCollections"] = GC.CollectionCount(0) - collections;
        }
    }

    IEnumerator MeasureFrames(MotionBenchmarkAdapter adapter, MotionBenchmarkContext live, JObject record)
    {
        yield return null;
        var steady = new BenchmarkSteadyState();
        while (!steady.Settled && steady.Frames < warmupFrames)
        {
            yield return null;
            steady.Observe((float)BenchmarkFrameProbe.LastMilliseconds);
        }
        record["warmup"] = new JObject { ["frames"] = steady.Frames, ["settled"] = steady.Settled };
        live.Validate();
        live.ValidateAdvancement();

        yield return Settle();
        using (var sampler = new BenchmarkFrameSampler(measuredFrames))
        {
            yield return SampleFrames(sampler);
            yield return sampler.FinishTiming();
            var metrics = sampler.Serialize(true);
            live.Validate();
            record["metrics"] = metrics;
        }

        if (!measurePhaseDetail || adapter.ProfilerMarkers.Length == 0) yield break;
        using (var sampler = new BenchmarkFrameSampler(measuredFrames, adapter.ProfilerMarkers))
        {
            yield return SampleFrames(sampler);
            live.Validate();
            record["markers"] = sampler.Serialize(true)["markers"];
        }
    }

    IEnumerator SampleFrames(BenchmarkFrameSampler sampler)
    {
        yield return null;
        for (int i = 0; i < measuredFrames; i++)
        {
            yield return null;
            sampler.Sample();
        }
    }

    IEnumerator MeasureCreation(MotionBenchmarkAdapter adapter, MotionBenchmarkSpec spec, JObject record)
    {
        var position = sharedTransform.position;
        var batch = adapter.PrepareCreation(new MotionBenchmarkRequest(spec, sharedTransform, null, null));
        try
        {
            var peak = BenchmarkProcessMemory.StartPeak();
            yield return MeasureBatches(batch, spec.MotionCount, position, record);
            if (BenchmarkProcessMemory.PeakRecord(peak) is { } peakRecord) record["processPeak"] = peakRecord;
        }
        finally
        {
            Release(batch.Dispose, position);
        }
    }

    IEnumerator MeasureBatches(MotionBenchmarkCreationContext batch, int batchSize, Vector3 position, JObject record)
    {
        using var frameAllocation = new BenchmarkFrameAllocation();
        var times = new List<float>(creationSamples);
        var bytes = new List<float>(creationSamples);
        var stopCalls = new List<float>(creationSamples);
        var deferredTeardown = new List<float>(creationSamples);
        Collect();
        yield return null;

        var microseconds = TimeBatch(batch, batchSize);
        yield return null;
        AddSample();
        record["firstBatch"] = SerializeCreation(times, bytes);
        times.Clear();
        bytes.Clear();
        Release(batch.ClearBatch, position);
        yield return null;

        for (int i = 0; i < creationWarmupBatches; i++)
        {
            batch.CreateBatch();
            batch.ValidateBatch();
            Release(batch.ClearBatch, position);
            yield return null;
        }

        Collect();
        yield return null;

        for (int i = 0; i < creationSamples; i++)
        {
            microseconds = TimeBatch(batch, batchSize);
            yield return null;
            AddSample();
            stopCalls.Add((float)(Release(batch.ClearBatch, position) * 1_000.0 / batchSize));
            yield return null;
            yield return null;
            var cleanupFrame = BenchmarkFrameProbe.LastMilliseconds;
            yield return null;
            var idleFrame = BenchmarkFrameProbe.LastMilliseconds;
            deferredTeardown.Add((float)((cleanupFrame - idleFrame) * 1_000.0 / batchSize));
        }
        record["warmRecycled"] = SerializeCreation(times, bytes);
        record["stopCalls"] = BenchmarkStatistics.Summarize(stopCalls, true, 6);
        record["deferredTeardown"] = BenchmarkStatistics.Summarize(deferredTeardown, true, 6);

        void AddSample()
        {
            batch.ValidateBatch();
            times.Add(microseconds);
            if (frameAllocation.Available) bytes.Add((float)(frameAllocation.LastFrameBytes / (double)batchSize));
        }
    }

    /// <summary>
    /// Creates one batch and returns its microseconds per creation. Allocates nothing: the frame it runs in is the
    /// batch's allocation sample.
    /// </summary>
    static float TimeBatch(MotionBenchmarkCreationContext batch, int batchSize)
    {
        long started = Stopwatch.GetTimestamp();
        batch.CreateBatch();
        long finished = Stopwatch.GetTimestamp();
        return (float)((finished - started) * 1_000_000.0 / Stopwatch.Frequency / batchSize);
    }

    static JObject SerializeCreation(List<float> times, List<float> bytes) => new()
    {
        ["timePerCreation"] = BenchmarkStatistics.Summarize(times, true, 6),
        ["gcBytesPerCreation"] = bytes.Count > 0
            ? BenchmarkStatistics.Summarize(bytes, true, 6)
            : new JObject { ["status"] = "unavailable", ["reason"] = BenchmarkFrameAllocation.UnavailableReason }
    };

    /// <summary>
    /// Ends live motions through <paramref name="release"/>, puts the shared target back at <paramref name="position"/>
    /// and returns the milliseconds the release took.
    /// </summary>
    /// <exception cref="BenchmarkCleanupException">The release failed; motions may still be live, so the suite cannot go on.</exception>
    double Release(Action release, Vector3 position)
    {
        try
        {
            var started = Stopwatch.GetTimestamp();
            release();
            return Milliseconds(started);
        }
        catch (Exception exception)
        {
            throw new BenchmarkCleanupException("Motion benchmark cleanup failed.", exception);
        }
        finally
        {
            sharedTransform.position = position;
        }
    }

    /// <summary>Every target at the prefab's pose, so a participant never inherits where the previous one left them.</summary>
    IReadOnlyList<Transform> AcquireDistinctTargets()
    {
        while (targetPool.Count < distinctTransformCount)
            targetPool.Add(Instantiate(distinctTransformPrefab, contextRoot, false));
        var origin = distinctTransformPrefab.localPosition;
        foreach (var target in targetPool)
            target.localPosition = origin;
        return targetPool;
    }

    void DestroyTargets()
    {
        foreach (var target in targetPool)
            if (target != null)
                Destroy(target.gameObject);
        targetPool.Clear();
    }

    static double Milliseconds(long since) =>
        (Stopwatch.GetTimestamp() - since) * 1000d / Stopwatch.Frequency;

    IEnumerator Settle()
    {
        if (settleGarbage) Collect();
        for (int i = 0; i < settleFrames; i++)
            yield return null;
    }

    static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    int MotionCount(MotionBenchmarkWorkload workload) => workload switch
    {
        MotionBenchmarkWorkload.EmptyFrame => 0,
        MotionBenchmarkWorkload.SingleTransformPosition => 1,
        MotionBenchmarkWorkload.SharedTransformPosition => sharedMotionCount,
        MotionBenchmarkWorkload.KeyedManagedFloats => keyedFloatCount,
        MotionBenchmarkWorkload.DistinctTransformPositions => distinctTransformCount,
        MotionBenchmarkWorkload.Sequences => checked(sequenceCount * sequenceLength),
        MotionBenchmarkWorkload.Creation => creationBatchSize,
        _ => throw new ArgumentOutOfRangeException(nameof(workload), workload, null)
    };

    int TransformCount(MotionBenchmarkWorkload workload) => workload switch
    {
        MotionBenchmarkWorkload.EmptyFrame => 0,
        MotionBenchmarkWorkload.SingleTransformPosition => 1,
        MotionBenchmarkWorkload.SharedTransformPosition => 1,
        MotionBenchmarkWorkload.DistinctTransformPositions => distinctTransformCount,
        MotionBenchmarkWorkload.Creation => 1,
        _ => 0
    };

    static string WorkloadKey(MotionBenchmarkWorkload workload)
    {
        var name = workload.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    MotionBenchmarkSpec CreateSpec(MotionBenchmarkWorkload workload) =>
        CreateSpec(workload, MotionCount(workload), sequenceCount, steadyMotionDuration);

    MotionBenchmarkSpec CreateSpec(MotionBenchmarkWorkload workload, int motionCount, int sequences,
        float durationSeconds) => new(
        workload,
        motionCount,
        TransformCount(workload),
        workload == MotionBenchmarkWorkload.Sequences ? sequences : 0,
        workload == MotionBenchmarkWorkload.Sequences ? sequenceLength : 0,
        durationSeconds,
        from,
        to,
        MotionBenchmarkEase.Linear,
        MotionBenchmarkClock.Scaled,
        MotionBenchmarkUpdatePhase.Update,
        1,
        MotionBenchmarkCycleMode.Restart,
        Topology(workload),
        true);

    static MotionBenchmarkTopology Topology(MotionBenchmarkWorkload workload) => workload switch
    {
        MotionBenchmarkWorkload.EmptyFrame => MotionBenchmarkTopology.Empty,
        MotionBenchmarkWorkload.SingleTransformPosition => MotionBenchmarkTopology.IndependentDistinctTargets,
        MotionBenchmarkWorkload.SharedTransformPosition => MotionBenchmarkTopology.IndependentSharedSink,
        MotionBenchmarkWorkload.KeyedManagedFloats => MotionBenchmarkTopology.IndependentKeyedSinks,
        MotionBenchmarkWorkload.DistinctTransformPositions => MotionBenchmarkTopology.IndependentDistinctTargets,
        MotionBenchmarkWorkload.Sequences => MotionBenchmarkTopology.SequentialChains,
        MotionBenchmarkWorkload.Creation => MotionBenchmarkTopology.IndependentSharedSink,
        _ => throw new ArgumentOutOfRangeException(nameof(workload), workload, null)
    };

    void ValidateConfiguration()
    {
        if (sharedTransform == null)
            throw new InvalidOperationException("MotionBenchmark requires a shared transform.");
        if (distinctTransformPrefab == null)
            throw new InvalidOperationException("MotionBenchmark requires a distinct-transform prefab.");
        if (contextRoot == null)
            throw new InvalidOperationException("MotionBenchmark requires a context root.");
        if (!sharedTransform.gameObject.activeInHierarchy)
            throw new InvalidOperationException("MotionBenchmark shared transform must be active in the hierarchy.");
        if (!contextRoot.gameObject.activeInHierarchy)
            throw new InvalidOperationException("MotionBenchmark context root must be active in the hierarchy.");
        if (!distinctTransformPrefab.gameObject.activeSelf)
            throw new InvalidOperationException("MotionBenchmark distinct-transform prefab must be active.");
        if (distinctTransformPrefab == sharedTransform)
            throw new InvalidOperationException("MotionBenchmark shared transform and distinct-transform prefab must be different objects.");
        if (distinctTransformPrefab == contextRoot || contextRoot.IsChildOf(distinctTransformPrefab))
            throw new InvalidOperationException("MotionBenchmark distinct-transform prefab cannot contain the context root.");
        ValidateBareTransform(sharedTransform, "shared transform");
        ValidateBareTransform(distinctTransformPrefab, "distinct-transform prefab");
        ValidateBareTransform(contextRoot, "context root");
        foreach (var adapter in adapters)
            if (adapter == null)
                throw new InvalidOperationException("MotionBenchmark adapter slots cannot be null.");
        if (sharedMotionCount <= 0 || keyedFloatCount <= 0 || distinctTransformCount <= 0 ||
            sequenceCount <= 0 || sequenceLength < 3 || creationBatchSize <= 0 ||
            creationWarmupBatches <= 0 || creationSamples <= 0 || warmupFrames <= 0 || measuredFrames <= 0)
            throw new InvalidOperationException("MotionBenchmark counts and sample sizes must be positive, and every sequence must contain at least three children.");
        if (float.IsNaN(steadyMotionDuration) || float.IsInfinity(steadyMotionDuration) || steadyMotionDuration <= 0f)
            throw new InvalidOperationException("MotionBenchmark duration must be finite and positive.");
        if (float.IsNaN(Time.timeScale) || float.IsInfinity(Time.timeScale) || Time.timeScale <= 0f)
            throw new InvalidOperationException("MotionBenchmark requires a finite positive Time.timeScale.");
    }

    static void ValidateBareTransform(Transform target, string role)
    {
        if (target.childCount != 0 || target.GetComponents<Component>().Length != 1)
            throw new InvalidOperationException($"MotionBenchmark {role} must contain only one Transform and no children.");
    }
}

/// <summary>Identifies a standardized benchmark workload supplied to an engine adapter.</summary>
public enum MotionBenchmarkWorkload
{
    /// <summary>No live motion; establishes the scene and player frame baseline.</summary>
    EmptyFrame,
    /// <summary>One position motion writing one transform.</summary>
    SingleTransformPosition,
    /// <summary>Many position motions composited onto one transform.</summary>
    SharedTransformPosition,
    /// <summary>Keyed float motions writing distinct slots in one managed array.</summary>
    KeyedManagedFloats,
    /// <summary>One position motion for every distinct transform.</summary>
    DistinctTransformPositions,
    /// <summary>Repeated timelines containing multiple managed float motions.</summary>
    Sequences,
    /// <summary>Batches used only to measure creation time and managed allocation.</summary>
    Creation
}

/// <summary>Curve shape every engine must represent identically.</summary>
public enum MotionBenchmarkEase
{
    /// <summary>Constant-rate interpolation from the authored start to end value.</summary>
    Linear
}

/// <summary>Time domain that advances the workload.</summary>
public enum MotionBenchmarkClock
{
    /// <summary>Unity game time affected by <see cref="Time.timeScale"/>.</summary>
    Scaled
}

/// <summary>Unity player phase in which the workload advances.</summary>
public enum MotionBenchmarkUpdatePhase
{
    /// <summary>The script Update phase.</summary>
    Update
}

/// <summary>Behavior after a workload cycle completes.</summary>
public enum MotionBenchmarkCycleMode
{
    /// <summary>Returns to the authored start before another cycle.</summary>
    Restart
}

/// <summary>Ownership and sink arrangement an adapter must reproduce.</summary>
public enum MotionBenchmarkTopology
{
    /// <summary>No motions and no sinks.</summary>
    Empty,
    /// <summary>Independent motions competing for one sink.</summary>
    IndependentSharedSink,
    /// <summary>Independent motions writing keyed slots in one container.</summary>
    IndependentKeyedSinks,
    /// <summary>Independent motions writing separate transform targets.</summary>
    IndependentDistinctTargets,
    /// <summary>Independent timelines whose children run one after another.</summary>
    SequentialChains
}

/// <summary>Complete immutable semantics and dimensions of one comparable workload.</summary>
public readonly struct MotionBenchmarkSpec
{
    internal MotionBenchmarkSpec(MotionBenchmarkWorkload workload, int motionCount, int transformCount,
        int sequenceCount, int sequenceLength, float durationSeconds, float from, float to,
        MotionBenchmarkEase ease, MotionBenchmarkClock clock, MotionBenchmarkUpdatePhase updatePhase,
        int cycles, MotionBenchmarkCycleMode cycleMode, MotionBenchmarkTopology topology, bool essential)
    {
        Workload = workload;
        MotionCount = motionCount;
        TransformCount = transformCount;
        SequenceCount = sequenceCount;
        SequenceLength = sequenceLength;
        DurationSeconds = durationSeconds;
        From = from;
        To = to;
        Ease = ease;
        Clock = clock;
        UpdatePhase = updatePhase;
        Cycles = cycles;
        CycleMode = cycleMode;
        Topology = topology;
        Essential = essential;
    }

    /// <summary>The operation shape the adapter must create.</summary>
    public MotionBenchmarkWorkload Workload { get; }

    /// <summary>Number of requested independent motions, sequence children, or creations in a batch.</summary>
    public int MotionCount { get; }

    /// <summary>Number of motions owned as children by sequence roots.</summary>
    public int ChildMotionCount => Workload == MotionBenchmarkWorkload.Sequences ? MotionCount : 0;

    /// <summary>Number of live roots that own sequence children.</summary>
    public int SequenceRootCount => Workload == MotionBenchmarkWorkload.Sequences ? SequenceCount : 0;

    /// <summary>Total live MoveItCore population created by the workload or creation batch.</summary>
    public int TotalLiveCoreCount => checked(MotionCount + SequenceRootCount);

    /// <summary>Number of transform sinks written by the workload.</summary>
    public int TransformCount { get; }

    /// <summary>Number of independent timelines in the sequence workload.</summary>
    public int SequenceCount { get; }

    /// <summary>Number of children chained into every sequence.</summary>
    public int SequenceLength { get; }

    /// <summary>Finite seconds occupied by every motion or sequence child.</summary>
    public float DurationSeconds { get; }

    /// <summary>Scalar start value, mapped componentwise for position workloads.</summary>
    public float From { get; }

    /// <summary>Scalar end value, mapped componentwise for position workloads.</summary>
    public float To { get; }

    /// <summary>Curve shape applied to every motion.</summary>
    public MotionBenchmarkEase Ease { get; }

    /// <summary>Time domain that advances every root.</summary>
    public MotionBenchmarkClock Clock { get; }

    /// <summary>Unity player phase that advances every root.</summary>
    public MotionBenchmarkUpdatePhase UpdatePhase { get; }

    /// <summary>Finite number of passes over each motion or sequence.</summary>
    public int Cycles { get; }

    /// <summary>Behavior between cycles.</summary>
    public MotionBenchmarkCycleMode CycleMode { get; }

    /// <summary>Ownership and sink arrangement the adapter must reproduce.</summary>
    public MotionBenchmarkTopology Topology { get; }

    /// <summary>Whether accessibility policy must leave the workload running.</summary>
    public bool Essential { get; }

    internal string UnsupportedBaselineTimingReason()
    {
        if (Ease != MotionBenchmarkEase.Linear) return $"Unsupported ease: {Ease}.";
        if (Clock != MotionBenchmarkClock.Scaled) return $"Unsupported clock: {Clock}.";
        if (UpdatePhase != MotionBenchmarkUpdatePhase.Update)
            return $"Unsupported update phase: {UpdatePhase}.";
        if (Cycles != 1) return $"Unsupported cycle count: {Cycles}.";
        return CycleMode != MotionBenchmarkCycleMode.Restart ? $"Unsupported cycle mode: {CycleMode}." : null;
    }
}

/// <summary>Immutable engine identity and preparation policy stored with every result.</summary>
public readonly struct MotionBenchmarkAdapterMetadata
{
    /// <summary>Creates the provenance record an adapter guarantees for its engine integration.</summary>
    public MotionBenchmarkAdapterMetadata(string engineVersion, string sourceRevision, string integration,
        string capacityPolicy, string handleRetention)
    {
        EngineVersion = engineVersion;
        SourceRevision = sourceRevision;
        Integration = integration;
        CapacityPolicy = capacityPolicy;
        HandleRetention = handleRetention;
    }

    /// <summary>Engine package or assembly version.</summary>
    public string EngineVersion { get; }

    /// <summary>Commit, package lock identity, or explicit reference to the enclosing run revision.</summary>
    public string SourceRevision { get; }

    /// <summary>How the harness calls the engine without measured-path discovery.</summary>
    public string Integration { get; }

    /// <summary>Capacity reservation and pool preparation applied before measurement.</summary>
    public string CapacityPolicy { get; }

    /// <summary>How every returned handle is consumed during creation measurement.</summary>
    public string HandleRetention { get; }
}

/// <summary>Immutable specification and prepared targets for one adapter invocation.</summary>
public readonly struct MotionBenchmarkRequest
{
    internal MotionBenchmarkRequest(in MotionBenchmarkSpec spec, Transform sharedTransform,
        IReadOnlyList<Transform> distinctTransforms, float[] managedValues)
    {
        Spec = spec;
        SharedTransform = sharedTransform;
        DistinctTransforms = distinctTransforms;
        ManagedValues = managedValues;
    }

    /// <summary>Complete semantics and dimensions the adapter must reproduce.</summary>
    public MotionBenchmarkSpec Spec { get; }

    /// <summary>The single position target shared by the shared-transform and creation cases.</summary>
    public Transform SharedTransform { get; }

    /// <summary>Unique position targets for the distinct-transform case.</summary>
    public IReadOnlyList<Transform> DistinctTransforms { get; }

    /// <summary>Mutable keyed destinations for managed-float and sequence cases.</summary>
    public float[] ManagedValues { get; }
}

/// <summary>
/// Direct integration point for a motion engine. Implementations create their native motions before sampling;
/// no discovery, reflection, or delegate translation occurs in the measured frame path.
/// </summary>
[Serializable]
public abstract class MotionBenchmarkAdapter
{
    /// <summary>Stable result key used to compare this adapter across runs.</summary>
    public abstract string Name { get; }

    /// <summary>Engine identity and preparation policies serialized with every result.</summary>
    public abstract MotionBenchmarkAdapterMetadata Metadata { get; }

    /// <summary>Exact elapsed-time markers sampled in a detail pass separate from the headline frame pass.</summary>
    public virtual string[] ProfilerMarkers => Array.Empty<string>();

    /// <summary>Returns a precise reason when the adapter cannot represent a workload, or null when it can.</summary>
    public virtual string UnsupportedReason(in MotionBenchmarkSpec spec) => null;

    /// <summary>Creates and starts the complete requested workload.</summary>
    public abstract MotionBenchmarkContext Start(in MotionBenchmarkRequest request);

    /// <summary>Prepares reusable storage for warmed creation batches without creating measured motions yet.</summary>
    public abstract MotionBenchmarkCreationContext PrepareCreation(in MotionBenchmarkRequest request);
}

/// <summary>Owns one live workload and must synchronously stop it when disposed.</summary>
public abstract class MotionBenchmarkContext : IDisposable
{
    /// <summary>Verifies live count, topology, and current outputs without running inside a sampled frame.</summary>
    public abstract void Validate();

    /// <summary>Captures workload outputs immediately before warmup for later advancement validation.</summary>
    public abstract void CaptureOutputBaseline();

    /// <summary>Verifies that every non-empty workload produced an observable output change during warmup.</summary>
    public abstract void ValidateAdvancement();

    /// <summary>Stops every motion and releases adapter-owned workload state.</summary>
    public abstract void Dispose();
}

/// <summary>Owns reusable state for isolated creation batches.</summary>
public abstract class MotionBenchmarkCreationContext : IDisposable
{
    /// <summary>Creates exactly the requested batch without performing cleanup.</summary>
    public abstract void CreateBatch();

    /// <summary>Verifies that the complete requested batch is live without altering it.</summary>
    public abstract void ValidateBatch();

    /// <summary>Synchronously stops and releases the current batch while retaining reusable harness storage.</summary>
    public abstract void ClearBatch();

    /// <summary>Releases any live batch and all adapter-owned creation state.</summary>
    public abstract void Dispose();
}

internal static class MotionBenchmarkValidation
{
    internal static void RequireRange(Vector3 value, in MotionBenchmarkSpec spec, string engine,
        string role = "position", int index = -1)
    {
        RequireRange(value.x, spec, engine, $"{role} x", index);
        RequireRange(value.y, spec, engine, $"{role} y", index);
        RequireRange(value.z, spec, engine, $"{role} z", index);
    }

    internal static void RequireRange(float value, in MotionBenchmarkSpec spec, string engine,
        string role, int index = -1)
    {
        float min = Mathf.Min(spec.From, spec.To);
        float max = Mathf.Max(spec.From, spec.To);
        if (float.IsNaN(value) || float.IsInfinity(value) || value < min - 0.0001f || value > max + 0.0001f)
            throw new InvalidOperationException(index < 0
                ? $"{engine} {role} produced {value} outside [{min}, {max}]."
                : $"{engine} {role} {index} produced {value} outside [{min}, {max}].");
    }

    internal static void RequireEqual(Vector3 actual, Vector3 expected, string engine,
        string role, int index = -1)
    {
        if (!IsFinite(actual) || !IsFinite(expected) ||
            (actual - expected).sqrMagnitude > 0.00000001f)
            throw new InvalidOperationException(index < 0
                ? $"{engine} {role} wrote {actual} instead of {expected}."
                : $"{engine} {role} {index} wrote {actual} instead of {expected}.");
    }

    internal static void RequireEqual(float actual, float expected, string engine,
        string role, int index = -1)
    {
        if (!Mathf.Approximately(actual, expected))
            throw new InvalidOperationException(index < 0
                ? $"{engine} {role} was {actual} instead of {expected}."
                : $"{engine} {role} {index} was {actual} instead of {expected}.");
    }

    internal static void RequireEqual(double actual, double expected, string engine,
        string role, int index = -1)
    {
        double tolerance = Math.Max(0.000001d, Math.Abs(expected) * 0.000001d);
        if (double.IsNaN(actual) || double.IsInfinity(actual) || Math.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException(index < 0
                ? $"{engine} {role} was {actual} instead of {expected}."
                : $"{engine} {role} {index} was {actual} instead of {expected}.");
    }

    internal static void RequireChanged(Vector3 actual, Vector3 initial, string engine,
        string role, int index = -1)
    {
        if ((actual - initial).sqrMagnitude == 0f)
            throw new InvalidOperationException(index < 0
                ? $"{engine} {role} did not advance during warmup."
                : $"{engine} {role} {index} did not advance during warmup.");
    }

    internal static void RequireChanged(float actual, float initial, string engine,
        string role, int index)
    {
        if (actual == initial)
            throw new InvalidOperationException($"{engine} {role} {index} did not advance during warmup.");
    }

    static bool IsFinite(Vector3 value) =>
        !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
        !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
        !float.IsNaN(value.z) && !float.IsInfinity(value.z);
}

internal sealed class MotionBenchmarkOutputProbe
{
    readonly MotionBenchmarkRequest request;
    readonly string engine;
    readonly Vector3 emptyPosition;
    Vector3 sharedBaseline;
    Vector3[] distinctBaselines;
    float[] managedBaselines;
    bool baselineCaptured;

    internal MotionBenchmarkOutputProbe(in MotionBenchmarkRequest request, string engine)
    {
        this.request = request;
        this.engine = engine;
        emptyPosition = request.SharedTransform.position;
    }

    internal void CaptureBaseline(int motionCount)
    {
        switch (request.Spec.Workload)
        {
            case MotionBenchmarkWorkload.EmptyFrame:
            case MotionBenchmarkWorkload.SingleTransformPosition:
            case MotionBenchmarkWorkload.SharedTransformPosition:
                sharedBaseline = request.SharedTransform.position;
                break;
            case MotionBenchmarkWorkload.KeyedManagedFloats:
            case MotionBenchmarkWorkload.Sequences:
                managedBaselines = new float[request.ManagedValues.Length];
                Array.Copy(request.ManagedValues, managedBaselines, managedBaselines.Length);
                break;
            case MotionBenchmarkWorkload.DistinctTransformPositions:
                distinctBaselines = new Vector3[motionCount];
                for (int i = 0; i < motionCount; i++)
                    distinctBaselines[i] = request.DistinctTransforms[i].position;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Spec.Workload, null);
        }
        baselineCaptured = true;
    }

    internal void ValidateCurrent(int motionCount)
    {
        switch (request.Spec.Workload)
        {
            case MotionBenchmarkWorkload.EmptyFrame:
                MotionBenchmarkValidation.RequireEqual(request.SharedTransform.position, emptyPosition,
                    engine, "empty-frame shared target");
                return;
            case MotionBenchmarkWorkload.SingleTransformPosition:
            case MotionBenchmarkWorkload.SharedTransformPosition:
                MotionBenchmarkValidation.RequireRange(request.SharedTransform.position,
                    request.Spec, engine);
                return;
            case MotionBenchmarkWorkload.KeyedManagedFloats:
            case MotionBenchmarkWorkload.Sequences:
                for (int i = 0; i < motionCount; i++)
                    MotionBenchmarkValidation.RequireRange(request.ManagedValues[i], request.Spec,
                        engine, "managed value", i);
                return;
            case MotionBenchmarkWorkload.DistinctTransformPositions:
                for (int i = 0; i < motionCount; i++)
                    MotionBenchmarkValidation.RequireRange(request.DistinctTransforms[i].position,
                        request.Spec, engine, "position", i);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Spec.Workload, null);
        }
    }

    internal void ValidateAdvancement(int motionCount, int sequenceCount)
    {
        if (!baselineCaptured)
            throw new InvalidOperationException($"{engine} output baseline was not captured before warmup.");
        switch (request.Spec.Workload)
        {
            case MotionBenchmarkWorkload.EmptyFrame:
                return;
            case MotionBenchmarkWorkload.SingleTransformPosition:
            case MotionBenchmarkWorkload.SharedTransformPosition:
                MotionBenchmarkValidation.RequireChanged(request.SharedTransform.position, sharedBaseline,
                    engine, "shared-transform output");
                return;
            case MotionBenchmarkWorkload.KeyedManagedFloats:
                for (int i = 0; i < motionCount; i++)
                    MotionBenchmarkValidation.RequireChanged(request.ManagedValues[i], managedBaselines[i],
                        engine, "managed value", i);
                return;
            case MotionBenchmarkWorkload.DistinctTransformPositions:
                for (int i = 0; i < motionCount; i++)
                    MotionBenchmarkValidation.RequireChanged(request.DistinctTransforms[i].position,
                        distinctBaselines[i], engine, "distinct-transform output", i);
                return;
            case MotionBenchmarkWorkload.Sequences:
                for (int i = 0; i < sequenceCount; i++)
                {
                    int activeChild = i * request.Spec.SequenceLength;
                    MotionBenchmarkValidation.RequireChanged(request.ManagedValues[activeChild],
                        managedBaselines[activeChild], engine, "sequence active output", i);
                }
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Spec.Workload, null);
        }
    }
}

/// <summary>Direct adapter for the LightSide motion engine.</summary>
[Serializable]
public sealed class LightSideMotionBenchmarkAdapter : MotionBenchmarkAdapter
{
    static readonly string[] markers =
    {
        "LightSide.MoveIt.Total",
        "LightSide.MoveIt.Advance",
        "LightSide.MoveIt.AdvanceWait",
        "LightSide.MoveIt.Apply",
        "LightSide.MoveIt.Write",
        "LightSide.MoveIt.Compose",
        "LightSide.MoveIt.Resolve",
        "LightSide.MoveIt.JobSchedule",
        "LightSide.MoveIt.WriteWait",
        "LightSide.MoveIt.PropertyBlocks",
        "LightSide.MoveIt.Notices",
        "LightSide.MoveIt.SinkFrame",
        "LightSide.MoveIt.Graphs",
        "LightSide.MoveIt.Cues",
        "LightSide.MoveIt.Mutations",
        "LightSide.MoveIt.Retire",
        "LightSide.MoveIt.Sequence",
        "LightSide.MoveIt.SequenceChildren"
    };

    /// <inheritdoc/>
    public override string Name => "lightSide";

    /// <inheritdoc/>
    public override MotionBenchmarkAdapterMetadata Metadata => new(
        typeof(MoveIt).Assembly.GetName().Version?.ToString() ?? "unknown",
        "run.meta.commit",
        "directPublicApi",
        "creationBatchScope",
        "preallocatedMotionHandleArray");

    /// <inheritdoc/>
    public override string[] ProfilerMarkers => markers;

    /// <inheritdoc/>
    public override string UnsupportedReason(in MotionBenchmarkSpec spec) => spec.UnsupportedBaselineTimingReason();

    /// <inheritdoc/>
    public override MotionBenchmarkContext Start(in MotionBenchmarkRequest request)
    {
        var timing = CreateTiming(request.Spec);
        return request.Spec.Workload switch
        {
            MotionBenchmarkWorkload.EmptyFrame => LightSideContext.ForMotions(request),
            MotionBenchmarkWorkload.SingleTransformPosition => StartShared(request, timing),
            MotionBenchmarkWorkload.SharedTransformPosition => StartShared(request, timing),
            MotionBenchmarkWorkload.KeyedManagedFloats => StartKeyed(request, timing),
            MotionBenchmarkWorkload.DistinctTransformPositions => StartDistinct(request, timing),
            MotionBenchmarkWorkload.Sequences => StartSequences(request, timing),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Spec.Workload, null)
        };
    }

    /// <inheritdoc/>
    public override MotionBenchmarkCreationContext PrepareCreation(in MotionBenchmarkRequest request)
    {
        if (request.Spec.Workload != MotionBenchmarkWorkload.Creation)
            throw new ArgumentException("A creation context requires the creation workload.", nameof(request));
        MoveIt.Prewarm(request.Spec.MotionCount, request.Spec.TransformCount);
        return new LightSideCreationContext(request.SharedTransform, request.Spec,
            CreateTiming(request.Spec));
    }

    static MoveItTiming CreateTiming(in MotionBenchmarkSpec spec)
    {
        var timing = MoveItTiming.Of(spec.DurationSeconds, EasingType.Linear);
        timing.Clock = PlaybackClock.Scaled;
        timing.UpdatePhase = MoveItUpdatePhase.Update;
        timing.Cycles = spec.Cycles;
        timing.CycleMode = MotionCycle.Restart;
        timing.Essential = spec.Essential;
        return timing;
    }

    static MotionBenchmarkContext StartShared(in MotionBenchmarkRequest request, in MoveItTiming timing)
    {
        var context = LightSideContext.ForMotions(request);
        var from = Vector3.one * request.Spec.From;
        var to = Vector3.one * request.Spec.To;
        try
        {
            using (MoveIt.Batch(request.Spec.MotionCount, 1))
                for (int i = 0; i < request.Spec.MotionCount; i++)
                    context.Add(MoveIt.Drive(request.SharedTransform, MoveItTransformChannel.Position,
                        from, to, timing));
            return context;
        }
        catch (Exception exception)
        {
            DisposeAfterStartFailure(context, exception);
            throw;
        }
    }

    static MotionBenchmarkContext StartKeyed(in MotionBenchmarkRequest request, in MoveItTiming timing)
    {
        var context = LightSideContext.ForMotions(request);
        try
        {
            using (MoveIt.Batch(request.Spec.MotionCount))
                for (int i = 0; i < request.Spec.MotionCount; i++)
                    context.Add(MoveIt.To(request.ManagedValues, i, request.Spec.From, request.Spec.To,
                        timing));
            return context;
        }
        catch (Exception exception)
        {
            DisposeAfterStartFailure(context, exception);
            throw;
        }
    }

    static MotionBenchmarkContext StartDistinct(in MotionBenchmarkRequest request, in MoveItTiming timing)
    {
        var context = LightSideContext.ForMotions(request);
        var from = Vector3.one * request.Spec.From;
        var to = Vector3.one * request.Spec.To;
        try
        {
            using (MoveIt.Batch(request.Spec.MotionCount, request.Spec.MotionCount))
                for (int i = 0; i < request.Spec.MotionCount; i++)
                    context.Add(MoveIt.Drive(request.DistinctTransforms[i], MoveItTransformChannel.Position,
                        from, to, timing));
            return context;
        }
        catch (Exception exception)
        {
            DisposeAfterStartFailure(context, exception);
            throw;
        }
    }

    static MotionBenchmarkContext StartSequences(in MotionBenchmarkRequest request, in MoveItTiming timing)
    {
        var context = LightSideContext.ForSequences(request);
        try
        {
            int key = 0;
            using (MoveIt.Batch(request.Spec.MotionCount + request.Spec.SequenceCount))
                for (int i = 0; i < request.Spec.SequenceCount; i++)
                {
                    var sequence = MoveItSequence.Create();
                    context.Add(sequence);
                    for (int child = 0; child < request.Spec.SequenceLength; child++, key++)
                    {
                        var motion = MoveIt.To(request.ManagedValues, key, request.Spec.From,
                            request.Spec.To, timing);
                        context.Add(motion);
                        sequence.Chain(motion);
                    }
                }
            return context;
        }
        catch (Exception exception)
        {
            DisposeAfterStartFailure(context, exception);
            throw;
        }
    }

    static void DisposeAfterStartFailure(MotionBenchmarkContext context, Exception primary)
    {
        try
        {
            context.Dispose();
        }
        catch (Exception cleanup)
        {
            throw new BenchmarkCleanupException("MoveIt adapter setup cleanup failed.",
                new AggregateException(primary, cleanup));
        }
    }

    sealed class LightSideContext : MotionBenchmarkContext
    {
        readonly MotionBenchmarkRequest request;
        readonly MoveIt[] motions;
        readonly MoveItSequence[] sequences;
        readonly MotionBenchmarkOutputProbe output;
        int motionCount;
        int sequenceCount;

        LightSideContext(in MotionBenchmarkRequest request, MoveIt[] motions, MoveItSequence[] sequences)
        {
            this.request = request;
            this.motions = motions;
            this.sequences = sequences;
            output = new MotionBenchmarkOutputProbe(request, "LightSide");
        }

        internal static LightSideContext ForMotions(in MotionBenchmarkRequest request) =>
            new(request, new MoveIt[request.Spec.MotionCount], null);

        internal static LightSideContext ForSequences(in MotionBenchmarkRequest request) =>
            new(request, new MoveIt[request.Spec.MotionCount], new MoveItSequence[request.Spec.SequenceCount]);

        internal void Add(MoveIt motion) => motions[motionCount++] = motion;

        internal void Add(MoveItSequence sequence) => sequences[sequenceCount++] = sequence;

        public override void CaptureOutputBaseline() => output.CaptureBaseline(motionCount);

        public override void Validate()
        {
            if (motionCount != request.Spec.MotionCount)
                throw new InvalidOperationException($"LightSide created {motionCount} of {request.Spec.MotionCount} requested motions.");
            if (sequenceCount != request.Spec.SequenceCount)
                throw new InvalidOperationException($"LightSide created {sequenceCount} of {request.Spec.SequenceCount} requested sequences.");

            for (int i = 0; i < motionCount; i++)
                if (!motions[i].IsAlive)
                    throw new InvalidOperationException($"LightSide motion {i} ended before the validation boundary.");
            for (int i = 0; i < sequenceCount; i++)
                if (!sequences[i].IsAlive)
                    throw new InvalidOperationException($"LightSide sequence {i} ended before the validation boundary.");

            output.ValidateCurrent(motionCount);
            switch (request.Spec.Workload)
            {
                case MotionBenchmarkWorkload.EmptyFrame:
                    break;
                case MotionBenchmarkWorkload.SingleTransformPosition:
                case MotionBenchmarkWorkload.SharedTransformPosition:
                    ValidateShared();
                    break;
                case MotionBenchmarkWorkload.KeyedManagedFloats:
                    ValidateManaged();
                    break;
                case MotionBenchmarkWorkload.DistinctTransformPositions:
                    ValidateDistinct();
                    break;
                case MotionBenchmarkWorkload.Sequences:
                    ValidateSequences();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(request), request.Spec.Workload, null);
            }
        }

        public override void ValidateAdvancement() =>
            output.ValidateAdvancement(motionCount, sequenceCount);

        void ValidateShared()
        {
            var actual = request.SharedTransform.position;
            for (int i = 0; i < motionCount; i++)
                MotionBenchmarkValidation.RequireEqual(motions[i].Value<Vector3>(), actual,
                    "LightSide", "shared-transform motion", i);
        }

        void ValidateManaged()
        {
            for (int i = 0; i < motionCount; i++)
            {
                float actual = request.ManagedValues[i];
                MotionBenchmarkValidation.RequireEqual(motions[i].Value<float>(), actual,
                    "LightSide", "managed motion", i);
            }
        }

        void ValidateDistinct()
        {
            for (int i = 0; i < motionCount; i++)
            {
                var actual = request.DistinctTransforms[i].position;
                MotionBenchmarkValidation.RequireEqual(motions[i].Value<Vector3>(), actual,
                    "LightSide", "distinct-transform motion", i);
            }
        }

        void ValidateSequences()
        {
            float expectedDuration = request.Spec.DurationSeconds * request.Spec.SequenceLength;
            for (int i = 0; i < sequenceCount; i++)
            {
                MotionBenchmarkValidation.RequireEqual(sequences[i].ContentDuration, expectedDuration,
                    "LightSide", "sequence content duration", i);
                MotionBenchmarkValidation.RequireEqual(sequences[i].Duration, expectedDuration,
                    "LightSide", "sequence total duration", i);
            }
            ValidateManaged();
        }

        /// <summary>
        /// Ends every motion the workload started. Each is stopped through a direct call: a method group
        /// closed over a handle allocates a delegate and boxes the handle, which would charge this
        /// participant an allocation per motion that the others never pay.
        /// </summary>
        public override void Dispose()
        {
            Exception failure = null;
            if (sequences != null)
            {
                for (int i = sequenceCount - 1; i >= 0; i--)
                {
                    var sequence = sequences[i];
                    sequences[i] = null;
                    try
                    {
                        sequence.Stop();
                    }
                    catch (Exception exception)
                    {
                        failure = failure == null ? exception : new AggregateException(failure, exception);
                    }
                }
            }
            for (int i = motionCount - 1; i >= 0; i--)
            {
                var motion = motions[i];
                motions[i] = default;
                try
                {
                    motion.Stop();
                }
                catch (Exception exception)
                {
                    failure = failure == null ? exception : new AggregateException(failure, exception);
                }
            }
            motionCount = 0;
            sequenceCount = 0;
            if (failure != null)
                throw failure;
        }
    }

    sealed class LightSideCreationContext : MotionBenchmarkCreationContext
    {
        readonly Transform target;
        readonly MoveIt[] motions;
        readonly MoveItTiming timing;
        readonly MotionBenchmarkSpec spec;
        int count;

        internal LightSideCreationContext(Transform target, in MotionBenchmarkSpec spec, in MoveItTiming timing)
        {
            this.target = target;
            motions = new MoveIt[spec.MotionCount];
            this.timing = timing;
            this.spec = spec;
        }

        public override void CreateBatch()
        {
            if (count != 0)
                throw new InvalidOperationException("The previous creation batch is still live.");
            try
            {
                using (MoveIt.Batch(motions.Length, 1))
                    for (; count < motions.Length; count++)
                        motions[count] = MoveIt.Drive(target, MoveItTransformChannel.Position,
                            Vector3.one * spec.From, Vector3.one * spec.To, timing);
            }
            catch (Exception primary)
            {
                try
                {
                    ClearBatch();
                }
                catch (Exception cleanup)
                {
                    throw new BenchmarkCleanupException("LightSide creation setup cleanup failed.",
                        new AggregateException(primary, cleanup));
                }
                throw;
            }
        }

        public override void ValidateBatch()
        {
            if (count != spec.MotionCount)
                throw new InvalidOperationException($"LightSide created {count} of {spec.MotionCount} requested motions.");
            for (int i = 0; i < count; i++)
                if (!motions[i].IsAlive)
                    throw new InvalidOperationException($"LightSide creation motion {i} ended before cleanup.");
        }

        public override void ClearBatch()
        {
            Exception failure = null;
            for (int i = count - 1; i >= 0; i--)
            {
                var motion = motions[i];
                motions[i] = default;
                try
                {
                    motion.Stop();
                }
                catch (Exception exception)
                {
                    failure = failure == null ? exception : new AggregateException(failure, exception);
                }
            }
            count = 0;
            if (failure != null)
                throw failure;
        }

        public override void Dispose() => ClearBatch();
    }
}
