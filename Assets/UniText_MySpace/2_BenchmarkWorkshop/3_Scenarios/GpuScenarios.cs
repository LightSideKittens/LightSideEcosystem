#if LIGHTSIDE_HAS_UNIGUI
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Control prefabs stacked full size on one spot. Plain plans read CPU and draw calls; burn plans put a full-screen
/// fragment load under every slot of the case, reference included, so the frame is GPU-bound past the display cap and
/// the arm's interval over the reference's reads the stack's GPU cost.
/// </summary>
static class GpuScenarios
{
    const int BurnIterations = 90;

    static readonly (string id, string family, int copies, bool burn)[] Plans =
    {
        ("gpu.calendar.1", "Calendar", 1, false),
        ("gpu.calendar.40", "Calendar", 40, false),
        ("gpu.burn.calendar.0", "Calendar", 0, true),
        ("gpu.burn.calendar.40", "Calendar", 40, true),
        ("gpu.burn.calendar.160", "Calendar", 160, true),
    };

    public static IEnumerable<string> CaseIds()
    {
        foreach (var plan in Plans) yield return plan.id;
    }

    public static IEnumerable<ScenarioCase> Create(GameObject[] families)
    {
        foreach (var (id, family, copies, burn) in Plans)
        {
            var prefab = Array.Find(families ?? Array.Empty<GameObject>(), f => f != null && f.name == family)
                         ?? throw new InvalidOperationException($"The suite's family list has no '{family}' prefab.");
            var arm = new Stack(id, prefab, copies, burn);
            yield return new ScenarioCase(arm.Id, arm);
        }
    }

    sealed class Stack : UniTextScenario
    {
        readonly GameObject prefab;
        readonly int copies;
        readonly bool burn;
        readonly List<GameObject> made = new();
        GameObject load;

        public Stack(string id, GameObject prefab, int copies, bool burn) : base(id, true)
        {
            this.prefab = prefab;
            this.copies = copies;
            this.burn = burn;
        }

        protected override int Load => copies;

        protected override string EngineFamily => "unigui";

        protected override string Variant => burn ? "stack+burn" : "stack";

        protected override void Build(ScenarioRig rig)
        {
            if (burn) load = CreateLoad();
            var root = rig.CreateRoot(Id);
            for (var i = 0; i < copies; i++)
            {
                var copy = Object.Instantiate(prefab, root, false);
                var rect = (RectTransform)copy.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                made.Add(copy);
            }
        }

        static GameObject CreateLoad()
        {
            var shader = Resources.Load<Shader>("ProbeBurn");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("Hidden/EvoBench/Burn is not in the build.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat("_Iterations", BurnIterations);
            var go = new GameObject("Burn Load", typeof(RectTransform), typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1000;
            var quad = new GameObject("Quad", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var rect = (RectTransform)quad.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = quad.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.material = material;
            return go;
        }

        public override void Step(int frame)
        {
        }

        public override void Validate()
        {
            foreach (var copy in made)
                if (copy == null || !copy.activeInHierarchy)
                    throw new InvalidOperationException($"A copy in '{Id}' is gone or inactive.");
            if (burn && (load == null || !load.activeInHierarchy))
                throw new InvalidOperationException($"The burn load of '{Id}' is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["prefab"] = prefab.name;
            workload["copies"] = copies;
            workload["burnIterations"] = burn ? BurnIterations : 0;
            workload["rectSize"] = made.Count > 0 ? ((RectTransform)made[0].transform).rect.size.ToString() : "";
            workload["perCopyObjects"] = made.Count > 0 ? made[0].GetComponentsInChildren<Transform>(true).Length : 0;
        }

        public override void Teardown()
        {
            made.Clear();
            if (load != null) Object.Destroy(load);
            load = null;
        }
    }
}
#endif
