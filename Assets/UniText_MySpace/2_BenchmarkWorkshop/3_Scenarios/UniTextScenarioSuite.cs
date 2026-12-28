using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using LightSide;
using LightSide.Benchmark;
using Newtonsoft.Json.Linq;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using Tooltip = UnityEngine.TooltipAttribute;

/// <summary>A workload measured in one timing launch: its arms are built together and run one at a time in randomized rounds.</summary>
sealed class ScenarioCase
{
    public ScenarioCase(string id, params UniTextScenario[] arms)
    {
        if (arms == null || arms.Length == 0) throw new ArgumentException($"Case '{id}' has no arms.", nameof(arms));
        Id = id;
        Arms = arms;
    }

    public string Id { get; }

    /// <summary>The case's scenarios; the first is UniText's default configuration, the others its twins and variants.</summary>
    public IReadOnlyList<UniTextScenario> Arms { get; }
}

/// <summary>A one-shot case that prices how a control stores its style: its id and the arm it builds in a rig.</summary>
sealed class ControlOneShotCase
{
    readonly Func<ScenarioRig, ControlOneShotArm> createArm;

    public ControlOneShotCase(string id, Func<ScenarioRig, ControlOneShotArm> createArm)
    {
        Id = id;
        this.createArm = createArm;
    }

    public string Id { get; }

    public ControlOneShotArm CreateArm(ScenarioRig rig) => createArm(rig);
}

/// <summary>An arm of a <see cref="ControlOneShotCase"/>.</summary>
abstract class ControlOneShotArm : IBenchmarkOneShotArm, IDisposable
{
    protected ControlOneShotArm(string id) => Id = id;

    public string Id { get; }

    /// <summary>What the arm made and checked, written as rounds pass; the suite stores it under the case's workload.</summary>
    public JObject Workload { get; } = new();

    /// <summary>Copies created or rows rebound by one operation.</summary>
    protected abstract int Load { get; }

    public abstract IEnumerator Prepare();
    public abstract void Operate();
    public abstract bool Committed { get; }
    public abstract IEnumerator Reset();
    public virtual void Dispose() { }

    public void Describe(JObject arm)
    {
        arm["engine"] = "unigui";
        arm["threads"] = JValue.CreateNull();
        arm["style"] = "styled";
        arm["load"] = Load;
        arm["baseline"] = false;
    }
}

/// <summary>
/// UniText in the situations a shipped project meets every frame: a screen full of styled text, text that changes
/// every frame, animated text, typing, scrolling lists, object churn, HUDs, paged screens under masks and world-space
/// labels, plus the memory a create/destroy cycle leaves behind, opening a shop screen and switching its language. The
/// HUD, page, screen, world, shop and language workloads also run with TMP, the language switch with UI Toolkit too.
/// </summary>
/// <remarks>
/// A timing launch measures one case: all its arms are set up in the one rig, then <see cref="BenchmarkRounds"/> runs
/// them in randomized rounds with an in-launch reference, and every arm is captured at <see cref="StillFrame"/> in an
/// untimed pass afterwards. A memory launch measures one arm alone with the process memory sampled. Opening the shop
/// screen and switching its language are one-shot cases (<see cref="ShopScenarios"/>); the cold first open runs first
/// in its launch and its round 0 is each engine's first use in the process.
/// </remarks>
public sealed class UniTextScenarioSuite : MonoBehaviour, IBenchmarkSuite, IIsolatedLaunchSuite
{
    /// <summary>The frame passed to <see cref="UniTextScenario.Step"/> for the stills: a fixed content the same in every arm, never reached by measurement.</summary>
    public const int StillFrame = 1 << 30;

    const int SetupFrameBase = 1 << 28;
    const int ProfileFrameBase = 3 << 20;
    const int SetupFrames = 3;
    const int StillSettleFrames = 3;
    const int MemoryFrames = 120;
    const int MemoryCycles = 40;
    const int MemoryWarmupCycles = 24;
    const int OneShotCommitFrames = 60;
    const int WarmUpImages = 16;
    const string FontProbePrefix = UniTextScenarios.FontFeatureProbeCase + ".tmp.font.";

    [Tooltip("Font stack every scenario text uses, so results never depend on the platform's system fonts.")]
    [SerializeField] UniTextFontStack fontStack;

    [Tooltip("TMP font asset of the font stack's primary font, drawn by the TMP twin of each compared scenario.")]
    [SerializeField] TMP_FontAsset tmpFont;

    [Tooltip("Material preset of the TMP font with outline and underlay, TMP's counterpart of the UniText texts' stroke and shadow.")]
    [SerializeField] Material tmpMaterial;

    [Tooltip("The package's default Text (UniText) prefab, the one GameObject > LightSide > UniText creates.")]
    [SerializeField] GameObject textPrefab;

    [Tooltip("The package's default World Text (UniText) prefab.")]
    [SerializeField] GameObject worldTextPrefab;

    [Tooltip("The package's default Input Field prefab.")]
    [SerializeField] GameObject inputFieldPrefab;

    [Tooltip("The render pipeline's default particle material, the one a new ParticleSystem gets, drawn by the ParticleSystem participants of the particle scenarios.")]
    [SerializeField] Material particleMaterial;

    [Tooltip("Font files of the memory-only TMP font probes, participant counters.240.tmp.font.<name> and its .noFontFeatures twin: the TMP counters of counters.240 drawn with a TMP font asset of the file, made at run time like the primary TMP font asset, without fallbacks.")]
    [SerializeField] TmpFontProbe[] tmpFontProbes;

#if !LIGHTSIDE_NO_UITOOLKIT
    [Tooltip("Panel settings the UI Toolkit arms copy at run time and scale like the scenario canvas; its text settings must name no fallback.")]
    [SerializeField] UnityEngine.UIElements.PanelSettings panelSettings;

    [Tooltip("UXML template holding the Label every UI Toolkit label clones, UI Toolkit's prefab.")]
    [SerializeField] UnityEngine.UIElements.VisualTreeAsset labelTemplate;

    [Tooltip("Font of the UI Toolkit labels: the file of the font stack's primary font.")]
    [SerializeField] Font uiToolkitFont;

    [Tooltip("Fonts the UI Toolkit labels fall back to, in order, for the scripts of the language switch: the files of the font stack's fallbacks.")]
    [SerializeField] Font[] uiToolkitFallbackFonts;
#endif

    [Tooltip("UniGUI's default Button prefab, measured by the controls.button.today scenarios and controls.button.create; empty skips them.")]
    [SerializeField] GameObject buttonPrefab;

    [Tooltip("UniGUI's default Calendar prefab, measured by the controls.calendar.today scenarios; empty skips them.")]
    [SerializeField] GameObject calendarPrefab;

    [Tooltip("UniGUI's default List prefab, measured by controls.list.rebind; empty skips it.")]
    [SerializeField] GameObject listPrefab;

    [Tooltip("UniGUI's default Menu Bar prefab, measured by controls.menubar.create; empty skips it.")]
    [SerializeField] GameObject menuBarPrefab;

    [Tooltip("UniGUI's default Toasts prefab, measured by controls.toasts.create; empty skips it.")]
    [SerializeField] GameObject toastsPrefab;

    [Tooltip("One prefab per control family, each measured by its controls.family.<name>.rest and .pointer scenarios: the family's budget row.")]
    [SerializeField] GameObject[] controlFamilies;

    [Min(2), Tooltip("Rounds per case; every round runs every arm once in a random order. Round 0 is the warm-up round. -benchmarkRounds overrides it for a launch.")]
    [SerializeField] int rounds = 8;

    [Min(0), Tooltip("Stepped frames before each slot's measured frames.")]
    [SerializeField] int settleFrames = 30;

    [Min(10), Tooltip("Measured frames per slot.")]
    [SerializeField] int slotFrames = 60;

    [Min(24), Tooltip("Upper bound of each arm's adaptive warmup; an arm whose main-thread CPU still drifts after it is reported as unsettled.")]
    [SerializeField] int maxWarmupFrames = 180;

    [Tooltip("Keep every frame's sample beside the summaries.")]
    [SerializeField] bool includeSamples = true;

    [Tooltip("After each case's rounds, records as many untimed frames per arm through Prof and ships prof_scenario_{id}.json/.txt to Benchmarks/prof/{runId}/ (device: persistentDataPath). UniText's zones need UNITEXT_PROFILE.")]
    [SerializeField] bool captureProfile;

    readonly Dictionary<string, JObject> results = new();

    public string SuiteId => "scenarios";

    public string Section => "unitextScenarios";

    public string StreamGlobal => "__unitextScenarioRuns";

    public int Scenario => 5;

    /// <summary>The shop cases, the cold first screen first, then every case of the catalog.</summary>
    public IReadOnlyList<string> TimingCases => timingCases ??= ListTimingCases();

    /// <summary>
    /// The empty scene (the memory floor), every arm of every case of the catalog with, per case that has a TMP arm, that
    /// arm again with runtime font features off, then the memory cycles and the hidden-label memory.
    /// </summary>
    public IReadOnlyList<string> MemoryParticipants => memoryParticipants ??= ListMemoryParticipants();

    /// <summary>The arms of <paramref name="caseId"/> and its font-features-off TMP participant, each a memory participant; none for the one-shot shop cases.</summary>
    public IReadOnlyList<string> MemoryParticipantsOf(string caseId)
    {
        if (caseArms == null)
        {
            caseArms = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var scenarioCase in UniTextScenarios.Cases())
            {
                var ids = new List<string>(scenarioCase.Arms.Count + 1);
                foreach (var arm in scenarioCase.Arms)
                    ids.Add(arm.Id);
                var tmp = FirstTmpArm(scenarioCase);
                if (tmp != null) ids.Add(tmp.Id + UniTextScenarios.NoFontFeaturesSuffix);
                caseArms[scenarioCase.Id] = ids;
            }
        }
        if (caseArms.TryGetValue(caseId, out var arms)) return arms;
        return Array.Empty<string>();
    }

    List<string> timingCases;
    List<string> memoryParticipants;
    Dictionary<string, List<string>> caseArms;

    static List<string> ListTimingCases()
    {
        var ids = new List<string>();
        foreach (var shopCase in ShopScenarios.Cases())
            ids.Add(shopCase.Id);
        foreach (var scenarioCase in UniTextScenarios.Cases())
            ids.Add(scenarioCase.Id);
        return ids;
    }

    static List<string> ListMemoryParticipants()
    {
        var ids = new List<string> { BenchmarkRounds.ReferenceArmId };
        foreach (var scenarioCase in UniTextScenarios.Cases())
        {
            foreach (var arm in scenarioCase.Arms)
                ids.Add(arm.Id);
            var tmp = FirstTmpArm(scenarioCase);
            if (tmp != null) ids.Add(tmp.Id + UniTextScenarios.NoFontFeaturesSuffix);
        }
        ids.Add(UniTextScenarios.MemoryId);
        ids.Add(UniTextScenarios.HiddenMemoryId);
        return ids;
    }

    public IEnumerable<KeyValuePair<string, string>> PhaseNotes => new[]
    {
        new KeyValuePair<string, string>("scenarios.method",
            "A timing launch measures one case: every arm (UniText's default, its twins and variants) is set up in one rig and validated, then each is warmed up until its main-thread CPU (FrameTimingManager cpuMainMs, the frame window where it is off) settles, then rounds run: every round visits the in-launch reference (no arm active) and every arm once, in an order drawn from the case's seed, each slot a forced GC, settle frames and measured frames, then the arm's commit and validation check. Round 0 is the warm-up round. Each slot's cpuMs is its median main-thread CPU and names its source. The clock is the launch's (config.clock): every paced frame's main thread starts with a busy-wait that brings its load to one target (metrics.fillMs, excluded from cpuMs and processCpuMs), so every slot loads it alike and starts its work on a running core; on Android 12+ a Performance Hint session over every thread is also told every frame is late. With -benchmarkGates the case also runs <first arm>.aa (the first arm again, an A/A) and <control base>.control, the first arm whose threads is not parallel plus a busy loop per frame whose in-slot time is controlBusyMs: the control's cpuMs minus its base's in the same round recovers it, and a phone's CPU numbers of a case count only where neither the A/A's 95 % interval lies wholly outside 1 within 3 % nor the recovery's wholly outside 1 within 10 %. Engines are compared by their net cpuMs above the reference of the same round, never by raw milliseconds across launches. A memory launch sets up one arm alone and samples the process memory over its setup and frames; its timings are not timing results."),
        new KeyValuePair<string, string>("scenarios.windows",
            "Per frame: frameMs = end of Initialization to start of PresentAfterDraw (it holds the display wait on Android); updateMs = end of Initialization to end of PreLateUpdate; canvasMs = PostLateUpdate.PlayerUpdateCanvases through PostLateUpdate.UIElementsRepaintPanels, where UniText processes canvas and world text and UI Toolkit generates its text, atlas and meshes; intervalMs = unscaledDeltaTime. cpuMainMs and gpuMs come from FrameTimingManager; cpuMainMs excludes the waits for the render thread, the present and the target frame rate. threadCpuMs (Android and Linux players) is the CPU time the render thread, Unity's job workers and LightSide's workers ran per measured frame, from each thread's schedstat. processCpuMs (Android and iOS players) is the CPU time of every thread of the process per measured frame: main, render, Unity job workers, UniText workers, GC, spin-waits included; above the reference it is the total work on phones whose clock is a hint session over all threads."),
        new KeyValuePair<string, string>("scenarios.allocation",
            "allocatedBytes counts managed bytes and allocatedObjects managed objects that every thread allocated inside the frame window; bytes exist in development players only, objects in IL2CPP players, release included. The reference slots are the player's and the harness's own floor."),
        new KeyValuePair<string, string>("scenarios.screenOpen",
            "screenOpen: a one-shot case that opens a shop screen of 20 rows (an icon, a name, a one-line description and a price: 60 labels, 20 images) by one instantiation of a prefab built before the rounds, as a loaded prefab is; screenOpen.600 opens ten such pages side by side, the first on screen. Both open over a bar of three UniText and three TMP labels that is built before the rounds and stays on screen in every slot, untimed; screenOpen.alone opens the 60-label screen with no other text on screen. A slot is fenced on the GPU first; syncMs is the instantiation, frames the completed frames until every label holds glyphs (frames to pixels), workMs the update and canvas windows of those frames, frameTimings FrameTimingManager's series of those frames and the next 8; the screen is destroyed after each slot. screenOpen.cold is the first screen of the process, after a uGUI screen of images so no engine pays for the canvas: round 0 is each engine's first use and the result."),
        new KeyValuePair<string, string>("scenarios.langSwitch",
            "langSwitch: a one-shot case that switches the shop screen from English to German, Japanese or Arabic (60 labels; langSwitch.ja.600 switches 600). Before each slot the arm hides its screen, clears its engine's glyph data (UniText's runtime font data, the dynamic data of TMP's font chain, UI Toolkit's font assets), shows English and waits until every label drew it; the operation sets every label's text (UI Toolkit labels also take the right-to-left direction for Arabic) and commits once every label regenerated: UniText's LayoutCommitted, TMP's text-changed event, UI Toolkit's generateVisualContent. Every slot therefore adds the target language's glyphs. After it the harness checks that every label shows its text and drew glyphs, the same count as in round 0, and records the atlas bytes the engine held before and after (workload.atlas; firstOfEngine marks the engine's first switch in the process, the only one starting from atlases that hold English alone). TMP shapes no Arabic: its Arabic arm is comparable false."),
        new KeyValuePair<string, string>("scenarios.memory",
            "memory.cycles: identical create-process-destroy cycles of paragraphs and labels, a post-GC snapshot before the first cycle and after every cycle. The first warmupCycles fill pools and the managed heap once; growthPerCycleBytes is the difference between the snapshots after the last warm-up cycle and after the last cycle, divided by the cycles between them, and emptyGrowthPerCycleBytes the same for cycles that create no text, run first. Only growth above the empty cycles belongs to the text. Each snapshot also carries the process's own memory where the player reads it: dirty (Android Private_Dirty + SwapPss, Windows PrivateUsage, iOS phys_footprint), clean and pss on Android; no GPU driver memory. " +
            (BenchmarkProcessMemory.Available ? "This player reads them." : "This player reads none: " + BenchmarkProcessMemory.UnavailableReason)),
        new KeyValuePair<string, string>("scenarios.peak",
            "A memory launch's arm carries setupPeak over its setup and metrics.processPeak over its measured frames, both {start, peak, growth} with memory held only inside a frame included (systemInfo.processPeak names the counter). Timing launches sample no memory.")
    };

    public IEnumerator Run(BenchmarkContext context)
    {
        if (fontStack == null || tmpFont == null || tmpMaterial == null || textPrefab == null || worldTextPrefab == null ||
            inputFieldPrefab == null)
            throw new InvalidOperationException(
                $"{nameof(UniTextScenarioSuite)} needs its font stack, TMP font and material and its text, world text and input field prefabs assigned.");
        BenchmarkFrameProbe.Install();
        results.Clear();

        var cases = UniTextScenarios.Cases();
#if LIGHTSIDE_HAS_UNIGUI
        foreach (var control in UniGUIControlScenarios.Create(buttonPrefab, calendarPrefab, controlFamilies))
            cases.Add(new ScenarioCase(control.Id, control));
        foreach (var chart in UniGUIChartScenarios.Create(controlFamilies))
            cases.Add(new ScenarioCase(chart.Id, chart));
#endif
        var fontProbe = context.MeasuresMemory ? FindFontProbe(context.Participant) : -1;
        var probeFont = fontProbe >= 0 ? CreateProbeFont(tmpFontProbes[fontProbe].font) : null;
        var rig = probeFont != null
            ? new ScenarioRig(fontStack, probeFont, probeFont.material, textPrefab, worldTextPrefab, inputFieldPrefab, particleMaterial)
            : new ScenarioRig(fontStack, tmpFont, tmpMaterial, textPrefab, worldTextPrefab, inputFieldPrefab, particleMaterial);
        try
        {
            if (context.MeasuresMemory)
            {
                yield return RunMemoryLaunch(context, rig, cases);
                yield break;
            }

            var shopCases = new List<ShopCase>();
            foreach (var shopCase in ShopScenarios.Cases())
                if (context.Selects(shopCase.Id))
                    shopCases.Add(shopCase);
            var controlCases = new List<ControlOneShotCase>();
#if LIGHTSIDE_HAS_UNIGUI
            foreach (var controlCase in UniGUIControlScenarios.OneShots(buttonPrefab, listPrefab, menuBarPrefab, toastsPrefab))
                if (context.Selects(controlCase.Id))
                    controlCases.Add(controlCase);
#endif
            var selected = new List<ScenarioCase>();
            foreach (var scenarioCase in cases)
                if (context.Selects(scenarioCase.Id))
                    selected.Add(scenarioCase);
            if (shopCases.Count == 0 && selected.Count == 0 && controlCases.Count == 0)
                throw new InvalidOperationException($"No scenario case answers to '{context.Participant}'.");
            PublishConfig(context, shopCases, selected, controlCases);

            foreach (var shopCase in shopCases)
            {
                var record = results[shopCase.Id] = new JObject { ["status"] = "measuring" };
                yield return context.Run($"scenario {shopCase.Id}",
                    () => BenchmarkRecord.Guard(MeasureShopCase(context, rig, shopCase, record), record), null);
                if (!context.Alive) yield break;
            }

            foreach (var scenarioCase in selected)
            {
                var record = results[scenarioCase.Id] = new JObject { ["status"] = "measuring" };
                yield return context.Run($"scenario {scenarioCase.Id}",
                    () => BenchmarkRecord.Guard(MeasureCase(context, rig, scenarioCase, record), record), null);
                if (!context.Alive) yield break;
            }

            foreach (var controlCase in controlCases)
            {
                var record = results[controlCase.Id] = new JObject { ["status"] = "measuring" };
                yield return context.Run($"scenario {controlCase.Id}",
                    () => BenchmarkRecord.Guard(MeasureControlCase(context, rig, controlCase, record), record), null);
                if (!context.Alive) yield break;
            }
        }
        finally
        {
            rig.Dispose();
            if (probeFont != null) DestroyProbeFont(probeFont);
            UniText.UseParallel = true;
            GlyphAtlas.forceSingleThreaded = false;
        }
    }

    public JObject Serialize()
    {
        if (results.Count == 0) return null;
        var section = new JObject();
        foreach (var pair in results)
            section[pair.Key] = pair.Value;
        return section;
    }

    public bool Measured(out string reason)
    {
        reason = null;
        var measured = false;
        foreach (var pair in results)
        {
            var status = (string)pair.Value["status"];
            if (status == "measured")
            {
                measured = true;
                continue;
            }
            reason = $"Scenario '{pair.Key}' ended with status '{status}'.";
            return false;
        }
        return measured;
    }

    void PublishConfig(BenchmarkContext context, List<ShopCase> shopCases, List<ScenarioCase> cases,
        List<ControlOneShotCase> controlCases)
    {
        var ids = new JArray();
        foreach (var shopCase in shopCases)
            ids.Add(shopCase.Id);
        foreach (var scenarioCase in cases)
            ids.Add(scenarioCase.Id);
        foreach (var controlCase in controlCases)
            ids.Add(controlCase.Id);
        context.Config["scenarios"] = new JObject
        {
            ["rounds"] = Rounds,
            ["settleFrames"] = settleFrames,
            ["slotFrames"] = slotFrames,
            ["maxWarmupFrames"] = maxWarmupFrames,
            ["setupFrames"] = SetupFrames,
            ["referenceResolution"] = $"{ScenarioRig.ReferenceWidth}x{ScenarioRig.ReferenceHeight}",
            ["fontStack"] = fontStack.name,
            ["tmpFont"] = tmpFont.name,
            ["tmpMaterial"] = tmpMaterial.name,
            ["cases"] = ids
        };
    }

    /// <summary>The rounds of a case: <c>-benchmarkRounds</c> where the launch gives it, else <see cref="rounds"/>.</summary>
    /// <exception cref="InvalidOperationException">The launch asks for something other than a whole number of at least two rounds.</exception>
    int Rounds
    {
        get
        {
            var asked = BenchmarkLaunch.Value("-benchmarkRounds", "BENCHMARK_ROUNDS");
            if (asked == null) return rounds;
            return int.TryParse(asked, out var count) && count >= 2
                ? count
                : throw new InvalidOperationException($"-benchmarkRounds takes a whole number of at least 2, not '{asked}'.");
        }
    }

    BenchmarkRoundSettings Settings(string caseId, int repeat, bool coldResult = false) => new()
    {
        seed = BenchmarkRounds.Seed(caseId, repeat),
        rounds = Rounds,
        settleFrames = settleFrames,
        measuredFrames = slotFrames,
        maxWarmupFrames = maxWarmupFrames,
        maxCommitFrames = OneShotCommitFrames,
        includeSamples = includeSamples,
        coldResult = coldResult
    };

    IEnumerator MeasureCase(BenchmarkContext context, ScenarioRig rig, ScenarioCase scenarioCase, JObject record)
    {
        yield return context.ThermalSettle();
        var built = new List<UniTextScenario>(scenarioCase.Arms.Count);
        var arms = new List<ScenarioArm>(scenarioCase.Arms.Count);
        try
        {
            var setup = new JObject();
            record["setup"] = setup;
            foreach (var scenario in scenarioCase.Arms)
            {
                UniText.UseParallel = scenario.Parallel;
                var started = Stopwatch.GetTimestamp();
                built.Add(scenario);
                scenario.Setup(rig);
                var setupMs = Round(Milliseconds(started));
                var frames = new JArray();
                for (var i = 0; i < SetupFrames; i++)
                {
                    scenario.Step(SetupFrameBase + i);
                    yield return null;
                    frames.Add(Round(BenchmarkFrameProbe.LastFrameMilliseconds));
                }
                scenario.Validate();
                scenario.SetActive(false);
                setup[scenario.Id] = new JObject { ["setupMs"] = setupMs, ["setupFrameMs"] = frames };
                arms.Add(new ScenarioArm(scenario));
            }

            var caseArms = new List<IBenchmarkArm>(arms);
            yield return BenchmarkRounds.RunFrames(scenarioCase.Id, caseArms, Settings(scenarioCase.Id, context.Repeat), record);

            var workload = new JObject();
            foreach (var arm in arms)
            {
                arm.Activate();
                yield return null;
                var description = new JObject { ["parallel"] = arm.Scenario.Parallel };
                arm.Scenario.Describe(description);
                workload[arm.Id] = description;
                arm.Deactivate();
            }
            record["workload"] = workload;
            record["status"] = "measured";

            foreach (var arm in arms)
            {
                arm.Activate();
                arm.Scenario.Step(StillFrame);
                for (var i = 0; i < StillSettleFrames; i++)
                    yield return null;
                yield return BenchmarkScreenshot.Capture($"scenario-{arm.Id}");
                if (captureProfile) yield return CaptureProfile(arm.Scenario);
                arm.Deactivate();
            }
        }
        finally
        {
            var started = Stopwatch.GetTimestamp();
            foreach (var scenario in built)
            {
                scenario.Teardown();
                scenario.StopCountingCommits();
            }
            rig.Clear();
            record["teardownMs"] = Round(Milliseconds(started));
            UniText.UseParallel = true;
        }
    }

    /// <summary>Measures one arm, the memory cycles or the hidden-label memory alone, with the process memory sampled.</summary>
    IEnumerator RunMemoryLaunch(BenchmarkContext context, ScenarioRig rig, List<ScenarioCase> cases)
    {
        var participant = context.Participant
                          ?? throw new InvalidOperationException("A memory launch measures one participant: name it with -benchmarkParticipant.");
        context.Config["scenarios"] = new JObject
        {
            ["memoryFrames"] = MemoryFrames,
            ["maxWarmupFrames"] = maxWarmupFrames,
            ["setupFrames"] = SetupFrames,
            ["memoryCycles"] = MemoryCycles,
            ["referenceResolution"] = $"{ScenarioRig.ReferenceWidth}x{ScenarioRig.ReferenceHeight}",
            ["fontStack"] = fontStack.name,
            ["participant"] = participant
        };
        var record = results[participant] = new JObject { ["status"] = "measuring" };
        if (string.Equals(participant, UniTextScenarios.MemoryId, StringComparison.OrdinalIgnoreCase))
        {
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureMemoryCycles(context, rig, record), record), null);
            yield break;
        }
        if (string.Equals(participant, BenchmarkRounds.ReferenceArmId, StringComparison.OrdinalIgnoreCase))
        {
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureArmMemory(context, rig, null, null, record), record), null);
            yield break;
        }
        if (string.Equals(participant, UniTextScenarios.HiddenMemoryId, StringComparison.OrdinalIgnoreCase))
        {
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureHiddenMemory(context, rig, record), record), null);
            yield break;
        }
        var noFontFeatures = participant.EndsWith(UniTextScenarios.NoFontFeaturesSuffix, StringComparison.OrdinalIgnoreCase);
        var baseId = noFontFeatures
            ? participant.Substring(0, participant.Length - UniTextScenarios.NoFontFeaturesSuffix.Length)
            : participant;
        var fontProbe = FindFontProbe(participant);
        if (fontProbe >= 0)
        {
            var probe = new FontFeatureProbe(baseId, "font." + tmpFontProbes[fontProbe].name, false, UniTextScenarios.TmpCounters);
            var scenario = probe.Create();
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureArmMemory(context, rig, UniTextScenarios.FontFeatureProbeCase, scenario,
                    record, noFontFeatures, probe), record), null);
            yield break;
        }
        foreach (var probe in UniTextScenarios.FontFeatureProbes)
        {
            if (!string.Equals(probe.Id, baseId, StringComparison.OrdinalIgnoreCase)) continue;
            var scenario = probe.Create();
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureArmMemory(context, rig, UniTextScenarios.FontFeatureProbeCase, scenario,
                    record, noFontFeatures, probe), record), null);
            yield break;
        }
        foreach (var scenarioCase in cases)
        foreach (var scenario in scenarioCase.Arms)
        {
            if (!string.Equals(scenario.Id, baseId, StringComparison.OrdinalIgnoreCase)) continue;
            if (noFontFeatures && scenario != FirstTmpArm(scenarioCase)) continue;
            var caseId = scenarioCase.Id;
            yield return context.Run($"scenario {participant}",
                () => BenchmarkRecord.Guard(MeasureArmMemory(context, rig, caseId, scenario, record, noFontFeatures), record),
                null);
            yield break;
        }
        throw new InvalidOperationException($"No scenario arm answers to memory participant '{participant}'.");
    }

    /// <summary>
    /// Measures the memory of <paramref name="scenario"/>, an arm of <paramref name="caseId"/>, alone; with null the empty
    /// scene the arms are drawn into: the floor. At setup start, setup end and window end it records the managed heap in
    /// <c>managedMemory</c> and, for a TMP arm, its font chain's glyph and font feature tables in <c>tmpFontData</c>. With
    /// <paramref name="noFontFeatures"/> its fonts run with runtime font features off; a <paramref name="probe"/>'s TMP
    /// font may also lose its fallbacks; both are restored afterwards. Either makes the arm not comparable, with its
    /// variant words added.
    /// </summary>
    IEnumerator MeasureArmMemory(BenchmarkContext context, ScenarioRig rig, string caseId, UniTextScenario scenario,
        JObject record, bool noFontFeatures = false, FontFeatureProbe probe = null)
    {
        record["memoryCase"] = caseId;
        if (scenario == null) record["armInfo"] = new JObject { ["control"] = BenchmarkRounds.ReferenceArmId };
        yield return context.ThermalSettle();
        UniText.UseParallel = scenario?.Parallel ?? true;
        var memory = scenario is { MeasuresFootprint: true } ? new BenchmarkMemoryCounters() : null;
        var restoreFallbacks = probe is { NoFallbacks: true } ? TmpFontChain.RemoveFallbacks(rig.TmpFont) : null;
        var restoreFontFeatures = noFontFeatures ? TmpFontChain.DisableFeatures(rig.TmpFont) : null;
        var snapshots = new MemorySnapshots(scenario is { DrawsTmp: true } ? rig.TmpFont : null);
        try
        {
            record["managedMemory"] = snapshots.Managed;
            if (snapshots.Fonts != null) record["tmpFontData"] = snapshots.Fonts;
            JObject before = null;
            if (memory != null)
            {
                yield return BenchmarkMemoryCounters.Settle();
                before = memory.Read();
            }
            snapshots.Take("setupStart");
            var setupPeak = BenchmarkProcessMemory.StartPeak();
            var started = Stopwatch.GetTimestamp();
            scenario?.Setup(rig);
            record["setupMs"] = Round(Milliseconds(started));
            var frame = 0;
            for (var i = 0; i < SetupFrames; i++)
            {
                scenario?.Step(frame++);
                yield return null;
            }
            var setupPeakRecord = BenchmarkProcessMemory.PeakRecord(setupPeak);
            if (setupPeakRecord != null) record["setupPeak"] = setupPeakRecord;
            snapshots.Take("setupEnd");
            if (memory != null)
            {
                yield return BenchmarkMemoryCounters.Settle();
                var after = memory.Read();
                var footprint = new JObject();
                foreach (var pair in after) footprint[pair.Key] = (long)pair.Value - (long)before[pair.Key];
                record["footprint"] = footprint;
            }
            scenario?.Validate();
            if (scenario != null)
            {
                var info = new JObject();
                scenario.DescribeArm(info);
                if (probe != null || noFontFeatures)
                {
                    var variant = (string)info["variant"];
                    if (probe != null) variant = variant == null ? probe.Variant : variant + "." + probe.Variant;
                    if (noFontFeatures)
                        variant = variant == null
                            ? UniTextScenarios.NoFontFeaturesVariant
                            : variant + "." + UniTextScenarios.NoFontFeaturesVariant;
                    info["variant"] = variant;
                    info["comparable"] = false;
                }
                info["control"] = JValue.CreateNull();
                record["armInfo"] = info;
            }

            for (var i = 0; i < maxWarmupFrames; i++)
            {
                scenario?.Step(frame++);
                yield return null;
            }
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (var sampler = new BenchmarkFrameSampler(MemoryFrames, scenario?.Markers ?? Array.Empty<string>()))
            {
                scenario?.ResetCommits();
                scenario?.MeasuringStarts();
                for (var i = 0; i < MemoryFrames; i++)
                {
                    scenario?.Step(frame++);
                    yield return null;
                    sampler.Sample();
                }
                scenario?.MeasuringEnds();
                record["metrics"] = sampler.Serialize(false);
            }
            snapshots.Take("windowEnd");
            var workload = new JObject();
            if (scenario != null)
            {
                scenario.Validate();
                scenario.RequireCommits(MemoryFrames);
                workload["parallel"] = scenario.Parallel;
                scenario.Describe(workload);
            }
            else workload["texts"] = 0;
            record["workload"] = workload;
            record["status"] = "measured";
        }
        finally
        {
            scenario?.Teardown();
            scenario?.StopCountingCommits();
            rig.Clear();
            UniText.UseParallel = true;
            memory?.Dispose();
            snapshots.Dispose();
            restoreFontFeatures?.Invoke();
            restoreFallbacks?.Invoke();
        }
    }

    /// <summary>Index in <see cref="tmpFontProbes"/> of the font probe <paramref name="participant"/> names, with or without the font-features-off suffix; -1 for none.</summary>
    int FindFontProbe(string participant)
    {
        if (participant == null || tmpFontProbes == null) return -1;
        if (participant.EndsWith(UniTextScenarios.NoFontFeaturesSuffix, StringComparison.OrdinalIgnoreCase))
            participant = participant.Substring(0, participant.Length - UniTextScenarios.NoFontFeaturesSuffix.Length);
        for (var i = 0; i < tmpFontProbes.Length; i++)
            if (string.Equals(participant, FontProbePrefix + tmpFontProbes[i].name, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>
    /// A dynamic TMP font asset of <paramref name="font"/> made like the primary TMP font asset: its sampling size,
    /// padding, atlas size and render mode, multi-atlas, no fallbacks, runtime font features as TMP sets a new asset (on).
    /// </summary>
    /// <exception cref="InvalidOperationException">The font is unassigned or its import settings exclude the font data.</exception>
    TMP_FontAsset CreateProbeFont(Font font)
    {
        if (font == null) throw new InvalidOperationException("A TMP font probe of the scenario suite has no font file.");
        var asset = TMP_FontAsset.CreateFontAsset(font, Mathf.RoundToInt(tmpFont.faceInfo.pointSize), tmpFont.atlasPadding,
            tmpFont.atlasRenderMode, tmpFont.atlasWidth, tmpFont.atlasHeight);
        if (asset == null)
            throw new InvalidOperationException($"TMP cannot load '{font.name}'; its import settings must include the font data.");
        asset.name = font.name + " SDF (probe)";
        return asset;
    }

    static void DestroyProbeFont(TMP_FontAsset asset)
    {
        if (asset.atlasTextures != null)
            foreach (var texture in asset.atlasTextures)
                if (texture != null) Destroy(texture);
        if (asset.material != null) Destroy(asset.material);
        Destroy(asset);
    }

    /// <summary>A font file the TMP counters of counters.240 can draw with in a memory-only launch.</summary>
    [Serializable]
    struct TmpFontProbe
    {
        [Tooltip("Word of the participant id counters.240.tmp.font.<name>.")]
        public string name;

        [Tooltip("Font file the probe's TMP font asset is made from; its import settings must include the font data.")]
        public Font font;
    }

    /// <summary>The case's first TMP arm, whose memory the case also measures with runtime font features off; null for a case without TMP.</summary>
    static UniTextScenario FirstTmpArm(ScenarioCase scenarioCase)
    {
        foreach (var arm in scenarioCase.Arms)
            if (arm.DrawsTmp)
                return arm;
        return null;
    }

    /// <summary>
    /// Runs one shop case in one-shot rounds. The cold first screen opens after a uGUI screen of images, so neither
    /// engine pays for the canvas; a case with a UI Toolkit arm gets the scenario panel for its duration.
    /// </summary>
    IEnumerator MeasureShopCase(BenchmarkContext context, ScenarioRig rig, ShopCase shopCase, JObject record)
    {
        yield return context.ThermalSettle();
        if (shopCase.ColdResult)
        {
            var warmUp = rig.CreateRoot("uGUI warm-up");
            for (var i = 0; i < WarmUpImages; i++)
            {
                var image = new GameObject("Image", typeof(RectTransform), typeof(Image)) { layer = 5 }.GetComponent<Image>();
                image.transform.SetParent(warmUp, false);
                UniTextScenarios.PlaceCell(image, i, 4, WarmUpImages / 4);
            }
            for (var i = 0; i < SetupFrames; i++)
                yield return null;
            rig.Clear();
            yield return null;
            record["sinceLaunchSeconds"] = Round(Time.realtimeSinceStartupAsDouble);
            record["player"] = !Application.isEditor;
        }

        List<ShopArm> arms = null;
#if !LIGHTSIDE_NO_UITOOLKIT
        ScenarioPanel panel = null;
#endif
        try
        {
            if (shopCase.PersistentBar)
            {
                var bar = ShopLayout.BuildBar(rig);
                for (var frame = 0; !BarDrawn(bar); frame++)
                {
                    if (frame == OneShotCommitFrames)
                        throw new InvalidOperationException($"The persistent bar of '{shopCase.Id}' did not draw within {OneShotCommitFrames} frames.");
                    yield return null;
                }
                record["persistentBar"] = new JObject
                {
                    ["texts"] = new JArray(ShopLayout.BarTexts),
                    ["unitextLabels"] = ShopLayout.BarTexts.Length,
                    ["tmpLabels"] = ShopLayout.BarTexts.Length
                };
            }
            ShopContext shopContext;
#if !LIGHTSIDE_NO_UITOOLKIT
            if (shopCase.UsesPanel)
            {
                panel = new ScenarioPanel(panelSettings, labelTemplate, uiToolkitFont, uiToolkitFallbackFonts);
                yield return panel.Ready();
                shopContext = new ShopContext(rig, tmpFont, panel);
            }
            else shopContext = new ShopContext(rig, tmpFont);
#else
            shopContext = new ShopContext(rig, tmpFont);
#endif
            arms = shopCase.CreateArms(shopContext);
            var oneShotArms = new List<IBenchmarkOneShotArm>(arms);
            yield return BenchmarkRounds.RunOneShots(shopCase.Id, oneShotArms,
                Settings(shopCase.Id, context.Repeat, shopCase.ColdResult), record);
            var workload = new JObject();
            foreach (var arm in arms)
                workload[arm.Id] = arm.Workload;
            record["workload"] = workload;
            record["status"] = "measured";
        }
        finally
        {
            if (arms != null)
                foreach (var arm in arms)
                    arm.Dispose();
#if !LIGHTSIDE_NO_UITOOLKIT
            panel?.Dispose();
#endif
            rig.Clear();
            UniText.UseParallel = true;
            GlyphAtlas.forceSingleThreaded = false;
        }
    }

    /// <summary>Runs one control case in one-shot rounds; round 0 is its warm-up.</summary>
    IEnumerator MeasureControlCase(BenchmarkContext context, ScenarioRig rig, ControlOneShotCase controlCase, JObject record)
    {
        yield return context.ThermalSettle();
        var arm = controlCase.CreateArm(rig);
        try
        {
            yield return BenchmarkRounds.RunOneShots(controlCase.Id, new List<IBenchmarkOneShotArm> { arm },
                Settings(controlCase.Id, context.Repeat), record);
            record["workload"] = new JObject { [arm.Id] = arm.Workload };
            record["status"] = "measured";
        }
        finally
        {
            arm.Dispose();
            rig.Clear();
        }
    }

    /// <summary>Whether every label of <paramref name="bar"/> holds glyphs.</summary>
    static bool BarDrawn(RectTransform bar)
    {
        foreach (var text in bar.GetComponentsInChildren<UniTextBase>())
            if (text.GlyphCount == 0) return false;
        foreach (var text in bar.GetComponentsInChildren<TMP_Text>())
            if (text.textInfo.characterCount == 0) return false;
        return true;
    }

    /// <summary>Steps <paramref name="scenario"/> through as many untimed frames as a slot measures under a Prof capture and ships the capture.</summary>
    IEnumerator CaptureProfile(UniTextScenario scenario)
    {
        ProfCapture capture;
        try
        {
            ProfCounters.Arm();
            Prof.BeginCapture();
            for (var i = 0; i < slotFrames; i++)
            {
                scenario.Step(ProfileFrameBase + i);
                yield return null;
                Prof.SampleFrame();
                ProfCounters.Sample();
            }
        }
        finally
        {
            capture = Prof.Capturing ? Prof.EndCapture() : null;
            if (ProfCounters.Armed)
            {
                ProfCounters.Disarm();
                if (capture != null) ProfCounters.AttachTo(capture);
            }
        }

        try
        {
            if (capture == null) yield break;
            var run = BenchmarkRun.Id;
            var path = $"prof/{run}/{run}_prof_scenario_{scenario.Id}";
            ProfTransport.Ship(capture.ToText(), path + ".txt");
            ProfTransport.Ship(capture.ToJson(), path + ".json");
        }
        finally
        {
            ProfCounters.Release();
            Prof.ReleaseCaptureBuffers();
        }
    }

    IEnumerator MeasureMemoryCycles(BenchmarkContext context, ScenarioRig rig, JObject record)
    {
        record["memoryCase"] = UniTextScenarios.MemoryId;
        record["armInfo"] = UniTextArmInfo(72, "cycles");
        yield return context.ThermalSettle();
        var paragraphs = UniTextScenarios.Paragraphs(UniTextScenarios.LatinLines, 4, 24);
        var labels = UniTextScenarios.Labels(48);
        using var memory = new BenchmarkMemoryCounters();
        try
        {
            var empty = new JObject[MemoryCycles + 1];
            yield return RunMemoryCycles(rig, memory, empty, null);
            var texts = new JObject[MemoryCycles + 1];
            yield return RunMemoryCycles(rig, memory, texts, root =>
            {
                UniTextScenarios.Grid(rig, root, paragraphs, 4, 6, 20f, 0.5f);
                UniTextScenarios.Grid(rig, root, labels, 4, 12, 24f, 0.5f, 0.5f);
            });

            record["workload"] = new JObject
            {
                ["cycles"] = MemoryCycles,
                ["warmupCycles"] = MemoryWarmupCycles,
                ["paragraphsPerCycle"] = 24,
                ["labelsPerCycle"] = 48
            };
            record["snapshots"] = new JArray(texts);
            record["growthPerCycleBytes"] = GrowthPerCycle(texts);
            record["emptyGrowthPerCycleBytes"] = GrowthPerCycle(empty);
            record["status"] = "measured";
        }
        finally
        {
            rig.Clear();
        }
    }

    /// <summary>Reads <paramref name="snapshots"/> before the first and after every cycle of a screen that <paramref name="fill"/> fills; null fills nothing.</summary>
    static IEnumerator RunMemoryCycles(ScenarioRig rig, BenchmarkMemoryCounters memory, JObject[] snapshots,
        Action<RectTransform> fill)
    {
        yield return BenchmarkMemoryCounters.Settle();
        snapshots[0] = memory.Read();
        for (var cycle = 1; cycle < snapshots.Length; cycle++)
        {
            var root = rig.CreateRoot("MemoryCycle");
            fill?.Invoke(root);
            for (var i = 0; i < SetupFrames; i++)
                yield return null;
            if (cycle == 1 && fill != null) UniTextScenarios.RequireGlyphs(root);
            rig.Clear();
            for (var i = 0; i < SetupFrames; i++)
                yield return null;
            yield return BenchmarkMemoryCounters.Settle();
            snapshots[cycle] = memory.Read();
        }
    }

    static JObject GrowthPerCycle(JObject[] snapshots)
    {
        var growth = new JObject();
        foreach (var pair in snapshots[MemoryCycles])
            growth[pair.Key] = Math.Round(((long)pair.Value - (long)snapshots[MemoryWarmupCycles][pair.Key]) /
                                          (double)(MemoryCycles - MemoryWarmupCycles));
        return growth;
    }

    const int HiddenLabels = 200;
    const float HiddenWaitSeconds = 22f;

    IEnumerator MeasureHiddenMemory(BenchmarkContext context, ScenarioRig rig, JObject record)
    {
        record["memoryCase"] = UniTextScenarios.HiddenMemoryId;
        record["armInfo"] = UniTextArmInfo(HiddenLabels, "hidden");
        yield return context.ThermalSettle();
        var content = UniTextScenarios.Labels(HiddenLabels);
        using var memory = new BenchmarkMemoryCounters();
        var phases = new JArray();
        try
        {
            for (var repeat = 0; repeat < 2; repeat++)
            {
                var root = rig.CreateRoot("HiddenMemory");
                var texts = UniTextScenarios.LabelGrid(rig, ScenarioEngine.UniText, root, content, 8, HiddenLabels / 8, 28f);
                var glyphs = 0;
                for (var i = 0; i < SetupFrames; i++)
                    yield return null;
                UniTextScenarios.RequireGlyphs(root);
                foreach (UniTextBase text in texts) glyphs += text.GlyphCount;
                var renderers = root.GetComponentsInChildren<CanvasRenderer>(true).Length;
                yield return BenchmarkMemoryCounters.Settle();
                var shown = memory.Read();
                foreach (var text in texts) text.gameObject.SetActive(false);
                yield return new WaitForSecondsRealtime(HiddenWaitSeconds);
                yield return BenchmarkMemoryCounters.Settle();
                var hidden = memory.Read();
                rig.Clear();
                yield return new WaitForSecondsRealtime(HiddenWaitSeconds);
                yield return BenchmarkMemoryCounters.Settle();
                var cleared = memory.Read();
                phases.Add(new JObject
                {
                    ["repeat"] = repeat, ["glyphs"] = glyphs, ["renderers"] = renderers, ["shown"] = shown,
                    ["hidden"] = hidden, ["cleared"] = cleared
                });
            }
            record["workload"] = new JObject { ["labels"] = HiddenLabels, ["waitSeconds"] = HiddenWaitSeconds };
            record["phases"] = phases;
            record["status"] = "measured";
        }
        finally
        {
            rig.Clear();
        }
    }

    /// <summary>The descriptor of a memory-only workload drawn by UniText's default configuration.</summary>
    static JObject UniTextArmInfo(int load, string variant) => new()
    {
        ["engine"] = "unitext",
        ["threads"] = "parallel",
        ["style"] = UniTextBenchmarkEnvironment.Plain ? "plain" : "styled",
        ["load"] = load,
        ["baseline"] = false,
        ["variant"] = variant,
        ["control"] = JValue.CreateNull()
    };

    static double Milliseconds(long since) =>
        (Stopwatch.GetTimestamp() - since) * 1000d / Stopwatch.Frequency;

    static double Round(double value) => Math.Round(value, 3);

    /// <summary>
    /// Snapshots at named moments of a memory launch: in <see cref="Managed"/> the managed heap, <c>gcUsedMemory</c> from
    /// the profiler counter (-1 where the player has none) and <c>managedHeapBytes</c> from the garbage collector; in
    /// <see cref="Fonts"/>, for a TMP arm, its font chain's tables (<see cref="TmpFontChain.Tables"/>).
    /// </summary>
    sealed class MemorySnapshots : IDisposable
    {
        readonly TMP_FontAsset tmpFont;
        ProfilerRecorder gcUsed;

        /// <param name="tmpFont">The TMP font of a TMP arm; null for any other participant.</param>
        public MemorySnapshots(TMP_FontAsset tmpFont)
        {
            this.tmpFont = tmpFont;
            gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory", 1);
            if (tmpFont != null) Fonts = new JObject { ["getFontFeaturesAtRuntime"] = TMP_Settings.getFontFeaturesAtRuntime };
        }

        public JObject Managed { get; } = new();

        /// <summary>Null unless the participant draws TMP.</summary>
        public JObject Fonts { get; }

        public void Take(string moment)
        {
            Managed[moment] = new JObject
            {
                ["gcUsedMemory"] = gcUsed.Valid ? gcUsed.CurrentValue : -1,
                ["managedHeapBytes"] = GC.GetTotalMemory(false)
            };
            if (Fonts != null) Fonts[moment] = new JObject { ["fonts"] = TmpFontChain.Tables(tmpFont) };
        }

        public void Dispose() => gcUsed.Dispose();
    }

    /// <summary>A scenario as an arm of its case: <see cref="UniTextScenario.SetActive"/> shows and hides it, its parallel mode is set on activation.</summary>
    sealed class ScenarioArm : IBenchmarkArm
    {
        public ScenarioArm(UniTextScenario scenario) => Scenario = scenario;

        public UniTextScenario Scenario { get; }

        public string Id => Scenario.Id;

        public string[] Markers => Scenario.Markers;

        public void Activate()
        {
            UniText.UseParallel = Scenario.Parallel;
            Scenario.SetActive(true);
        }

        public void Deactivate() => Scenario.SetActive(false);

        public void Step(int frame) => Scenario.Step(frame);

        public void SlotStarts()
        {
            Scenario.ResetCommits();
            Scenario.MeasuringStarts();
        }

        public void SlotEnds(int measuredFrames)
        {
            Scenario.MeasuringEnds();
            Scenario.RequireCommits(measuredFrames);
            Scenario.Validate();
        }

        public void Describe(JObject arm) => Scenario.DescribeArm(arm);
    }
}
