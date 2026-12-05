#if LIGHTSIDE_HAS_UNIGUI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using LightSide;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>
/// First-display probes: control grids staged on chosen setup frames of a fresh process, after an optional warm-up shape,
/// so the setup frame times show which frame pays a first-use cost.
/// </summary>
static class HitchScenarios
{
    const int Copies = 40;
    const int SetupFrameBase = 1 << 28;
    const string TextStage = "UniText";

    enum Warm
    {
        None,
        Plain,
        Cut,
        Ui,
        Content,
    }

    static readonly (string id, Warm warm, (int step, string family)[] stages)[] Plans =
    {
        ("hitch.pb", Warm.None, new[] { (2, "Progress Bar") }),
        ("hitch.slider", Warm.None, new[] { (2, "Slider") }),
        ("hitch.cooldown", Warm.None, new[] { (2, "Cooldown") }),
        ("hitch.segmented", Warm.None, new[] { (2, "Segmented Progress") }),
        ("hitch.linechart", Warm.None, new[] { (2, "Line Chart") }),
        ("hitch.calendar", Warm.None, new[] { (2, "Calendar") }),
        ("hitch.content.linechart", Warm.Content, new[] { (2, "Line Chart") }),
        ("hitch.colorpicker", Warm.None, new[] { (2, "Color Picker") }),
        ("hitch.content.colorpicker", Warm.Content, new[] { (2, "Color Picker") }),
        ("hitch.unitext", Warm.None, new[] { (2, TextStage) }),
    };

    public static IEnumerable<string> CaseIds()
    {
        foreach (var plan in Plans) yield return plan.id;
    }

    public static IEnumerable<ScenarioCase> Create(GameObject shape, GameObject[] families)
    {
        foreach (var (id, warm, stages) in Plans)
        {
            var prefabs = new GameObject[stages.Length];
            for (var i = 0; i < stages.Length; i++)
            {
                var name = stages[i].family;
                if (name == TextStage) continue;
                prefabs[i] = Array.Find(families ?? Array.Empty<GameObject>(), f => f != null && f.name == name)
                             ?? throw new InvalidOperationException($"The suite's family list has no '{name}' prefab.");
            }
            var arm = new Probe(id, warm, shape, stages, prefabs);
            yield return new ScenarioCase(arm.Id, arm);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LogShaderCompiles()
    {
        GraphicsSettings.logWhenShaderIsCompiled = true;
        Debug.Log($"[DIAG] logWhenShaderIsCompiled={GraphicsSettings.logWhenShaderIsCompiled} development={Debug.isDebugBuild}");
    }

    static void StartProfiler(string id)
    {
        Profiler.logFile = Application.persistentDataPath + "/" + id;
        Profiler.enableBinaryLog = true;
        Profiler.maxUsedMemory = 256 * 1024 * 1024;
        Profiler.enabled = true;
        Debug.Log($"[DIAG] profiler on file={Profiler.logFile} supported={Profiler.supported} frame={Time.frameCount}");
    }

    static void StopProfiler()
    {
        Profiler.enabled = false;
        Profiler.enableBinaryLog = false;
        Profiler.logFile = "";
        Debug.Log($"[DIAG] profiler off frame={Time.frameCount}");
    }

    static void DumpCanvases(string when)
    {
        var line = new StringBuilder();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas) continue;
            line.Clear();
            line.Append("[DIAG] ").Append(when).Append(" frame=").Append(Time.frameCount).Append(" canvas '").Append(canvas.name)
                .Append("' mode=").Append(canvas.renderMode).Append(" camera=").Append(canvas.worldCamera != null ? canvas.worldCamera.name : "none")
                .Append(" active=").Append(canvas.isActiveAndEnabled).Append(" channels=").Append(canvas.additionalShaderChannels);
            var warm = 0;
            foreach (var renderer in canvas.GetComponentsInChildren<CanvasRenderer>(true))
            {
                if (renderer.name != "LightSide warm-up") continue;
                warm++;
                var material = renderer.materialCount > 0 ? renderer.GetMaterial(0) : null;
                line.Append(" | warm-up material=").Append(material != null ? material.name : "none")
                    .Append(" shader=").Append(material != null && material.shader != null ? material.shader.name : "none")
                    .Append(" keywords=").Append(material != null ? string.Join(",", material.shaderKeywords) : "")
                    .Append(" cull=").Append(renderer.cull).Append(" hasMoved=").Append(renderer.hasMoved)
                    .Append(" active=").Append(renderer.gameObject.activeInHierarchy);
            }
            line.Append(" warmUps=").Append(warm);
            Debug.Log(line.ToString());
        }
    }

    static void DumpRenderers(string when, List<GameObject> copies)
    {
        if (copies.Count == 0) return;
        var first = copies[0];
        var canvas = first.GetComponentInParent<Canvas>();
        var root = canvas != null ? canvas.rootCanvas : null;
        Debug.Log($"[DIAG] {when} frame={Time.frameCount} staged '{first.name}' x{copies.Count} root='{(root != null ? root.name : "none")}' channels={(root != null ? root.additionalShaderChannels.ToString() : "none")}");
        var line = new StringBuilder();
        foreach (var renderer in first.GetComponentsInChildren<CanvasRenderer>(true))
        {
            line.Clear();
            line.Append("[DIAG] ").Append(when).Append(" renderer '").Append(renderer.name).Append("' active=").Append(renderer.gameObject.activeInHierarchy)
                .Append(" cull=").Append(renderer.cull).Append(" materials=").Append(renderer.materialCount);
            for (var i = 0; i < renderer.materialCount; i++)
            {
                var material = renderer.GetMaterial(i);
                line.Append(" | ").Append(i).Append(' ').Append(material != null ? material.name : "none")
                    .Append(" shader=").Append(material != null && material.shader != null ? material.shader.name : "none")
                    .Append(" keywords=").Append(material != null ? string.Join(",", material.shaderKeywords) : "");
            }
            Debug.Log(line.ToString());
        }
    }

    static double Elapsed(long started) => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

    sealed class Probe : UniTextScenario
    {
        readonly Warm warm;
        readonly GameObject shape;
        readonly (int step, string family)[] stages;
        readonly GameObject[] prefabs;
        readonly List<GameObject> copies = new();
        readonly double[] stageMs;
        readonly int[] stagedAt;
        RectTransform root;
        ScenarioRig rig;
        GameObject warmShape;
        double warmMs;
        int count;

        public Probe(string id, Warm warm, GameObject shape, (int step, string family)[] stages, GameObject[] prefabs) : base(id, true)
        {
            this.warm = warm;
            this.shape = shape;
            this.stages = stages;
            this.prefabs = prefabs;
            stageMs = new double[stages.Length];
            stagedAt = new int[stages.Length];
            for (var i = 0; i < stagedAt.Length; i++) stagedAt[i] = -1;
        }

        protected override int Load => Copies * stages.Length;

        protected override string EngineFamily => "unigui";

        protected override string Variant => warm.ToString().ToLowerInvariant();

        protected override void Build(ScenarioRig rig)
        {
            this.rig = rig;
            root = rig.CreateRoot(Id);
            StartProfiler(Id);
            Debug.Log($"[DIAG] build '{Id}' frame={Time.frameCount}");
            if (warm == Warm.None) return;
            if (warm == Warm.Content)
            {
                var began = Stopwatch.GetTimestamp();
                UniShape.WarmUp(root.GetComponentInParent<Canvas>().rootCanvas, prefabs);
                warmMs = Elapsed(began);
                Debug.Log($"[DIAG] UniShape.WarmUp returned in {warmMs:F3} ms frame={Time.frameCount}");
                DumpCanvases("after-warmup");
                return;
            }
            if (warm == Warm.Ui)
            {
                var began = Stopwatch.GetTimestamp();
                LightSideMaterials.WarmUpUi(LightSideMaterials.ShapeUi(LightSideSurfaceTier.Shapes));
                warmMs = Elapsed(began);
                Debug.Log($"[DIAG] WarmUpUi returned in {warmMs:F3} ms frame={Time.frameCount}");
                DumpCanvases("after-warmup");
                return;
            }
            if (shape == null) throw new InvalidOperationException($"'{Id}' needs the suite's Shape prefab.");
            var started = Stopwatch.GetTimestamp();
            warmShape = Object.Instantiate(shape, root, false);
            var rect = (RectTransform)warmShape.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(8f, 8f);
            rect.sizeDelta = new Vector2(4f, 4f);
            if (warm == Warm.Cut)
            {
                var unishape = warmShape.GetComponent<UniShape>()
                               ?? throw new InvalidOperationException("The Shape prefab holds no UniShape.");
                unishape.AddLayer<CutLayer>();
            }
            warmMs = Elapsed(started);
        }

        public override void Step(int frame)
        {
            var setupStep = frame - SetupFrameBase;
            if (setupStep < 0 || setupStep > 64) return;
            if (setupStep <= 8) Debug.Log($"[DIAG] step {setupStep} frame={Time.frameCount} t={Time.realtimeSinceStartupAsDouble:F3}");
            if (setupStep >= 1 && setupStep <= 6)
            {
                DumpCanvases($"step{setupStep}");
                DumpRenderers($"step{setupStep}", copies);
            }
            if (setupStep == 8 && Profiler.enabled) StopProfiler();
            for (var s = 0; s < stages.Length; s++)
            {
                if (stagedAt[s] >= 0 || stages[s].step != setupStep) continue;
                var started = Stopwatch.GetTimestamp();
                var columns = Mathf.CeilToInt(Mathf.Sqrt(Copies * ScenarioRig.ReferenceWidth / ScenarioRig.ReferenceHeight));
                var rows = Mathf.CeilToInt(Copies / (float)columns);
                for (var i = 0; i < Copies; i++)
                {
                    if (i == 0) Debug.Log($"[DIAG] copy1 begin '{stages[s].family}' frame={Time.frameCount}");
                    var copy = stages[s].family == TextStage
                        ? rig.CreateText(root, "Sample 123", TypeStep.Label).gameObject
                        : Object.Instantiate(prefabs[s], root, false);
                    if (i == 0) Debug.Log($"[DIAG] copy1 end '{stages[s].family}' frame={Time.frameCount}");
                    if (i == 1) Debug.Log($"[DIAG] copy2 end '{stages[s].family}' frame={Time.frameCount}");
                    var rect = (RectTransform)copy.transform;
                    var cell = i;
                    rect.anchorMin = rect.anchorMax = new Vector2((cell % columns + 0.5f) / columns, 1f - (cell / columns + 0.5f) / rows);
                    rect.anchoredPosition = new Vector2(0f, s * 24f);
                    copies.Add(copy);
                }
                stageMs[s] = Elapsed(started);
                stagedAt[s] = setupStep;
                count += Copies;
            }
        }

        public override void Validate()
        {
            for (var s = 0; s < stages.Length; s++)
                if (stagedAt[s] < 0)
                    throw new InvalidOperationException($"'{Id}' never staged its {stages[s].family} grid (setup frames too few).");
            foreach (var copy in copies)
                if (copy == null || !copy.activeInHierarchy)
                    throw new InvalidOperationException($"A staged copy in '{Id}' is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["warm"] = warm.ToString().ToLowerInvariant();
            workload["warmMs"] = Math.Round(warmMs, 3);
            var list = new JArray();
            for (var s = 0; s < stages.Length; s++)
                list.Add(new JObject
                {
                    ["family"] = stages[s].family,
                    ["copies"] = Copies,
                    ["setupStep"] = stagedAt[s],
                    ["instantiateEnableMs"] = Math.Round(stageMs[s], 3),
                });
            workload["stages"] = list;
            workload["copies"] = count;
        }

        public override void Teardown()
        {
            if (Profiler.enabled) StopProfiler();
            copies.Clear();
            rig = null;
            warmShape = null;
        }
    }
}
#endif
