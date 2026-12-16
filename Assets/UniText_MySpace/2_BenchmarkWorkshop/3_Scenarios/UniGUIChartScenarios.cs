#if LIGHTSIDE_HAS_UNIGUI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using LightSide;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Chart workloads of <see cref="UniTextScenarioSuite"/>: copies of the Line Chart and Bar Chart control prefabs holding
/// many rows, their marks drawn as data, at rest and with every value changing each frame.
/// </summary>
/// <remarks>Ids read <c>charts.&lt;line|bars&gt;.&lt;rest|live&gt;</c>; <c>live</c> writes a new wave into every series each frame.</remarks>
static class UniGUIChartScenarios
{
    const int Copies = 10;
    const int LineRows = 200;
    const int BarRows = 50;

    public static IEnumerable<UniTextScenario> Create(GameObject[] families)
    {
        var line = Array.Find(families ?? Array.Empty<GameObject>(), family => family != null && family.name == "Line Chart");
        var bars = Array.Find(families ?? Array.Empty<GameObject>(), family => family != null && family.name == "Bar Chart");
        foreach (var live in new[] { false, true })
        {
            var work = live ? "live" : "rest";
            if (line != null) yield return new Chart($"charts.line.{work}", line, LineRows, live);
            if (bars != null) yield return new Chart($"charts.bars.{work}", bars, BarRows, live);
        }
    }

    sealed class Chart : UniTextScenario
    {
        readonly GameObject prefab;
        readonly int rows;
        readonly bool live;
        readonly List<GameObject> copies = new();
        readonly List<UniChart> charts = new();
        readonly List<float> values = new();
        double instantiateMs;
        double enableMs;
        double reenableMs;

        public Chart(string id, GameObject prefab, int rows, bool live) : base(id, true)
        {
            this.prefab = prefab;
            this.rows = rows;
            this.live = live;
        }

        public override bool MeasuresFootprint => true;

        protected override int Load => Copies;

        protected override string EngineFamily => "unigui";

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            var holder = new GameObject("chart template");
            holder.SetActive(false);
            var source = Object.Instantiate(prefab, holder.transform, false);
            Wave(0f);
            var chart = source.GetComponentInChildren<UniChart>(true);
            chart.Labels.Clear();
            chart.Positions.Clear();
            chart.Series[0].Values.ReplaceAll(values);

            var columns = Mathf.CeilToInt(Mathf.Sqrt(Copies * ScenarioRig.ReferenceWidth / ScenarioRig.ReferenceHeight));
            var gridRows = Mathf.CeilToInt(Copies / (float)columns);
            var started = Stopwatch.GetTimestamp();
            for (var i = 0; i < Copies; i++) copies.Add(Object.Instantiate(source, root, false));
            instantiateMs = Elapsed(started);
            Object.Destroy(holder);
            for (var i = 0; i < Copies; i++)
            {
                var rect = (RectTransform)copies[i].transform;
                rect.anchorMin = rect.anchorMax = new Vector2((i % columns + 0.5f) / columns, 1f - (i / columns + 0.5f) / gridRows);
                rect.anchoredPosition = Vector2.zero;
                charts.Add(copies[i].GetComponentInChildren<UniChart>(true));
            }

            started = Stopwatch.GetTimestamp();
            root.gameObject.SetActive(true);
            enableMs = Elapsed(started);
            root.gameObject.SetActive(false);
            started = Stopwatch.GetTimestamp();
            root.gameObject.SetActive(true);
            reenableMs = Elapsed(started);
        }

        public override void Step(int frame)
        {
            if (!live) return;
            Wave(frame * 0.05f);
            for (var i = 0; i < charts.Count; i++) charts[i].Series[0].Values.ReplaceAll(values);
        }

        public override void Validate()
        {
            foreach (var chart in charts)
            {
                if (chart == null || !chart.isActiveAndEnabled) throw new InvalidOperationException($"A copy of '{prefab.name}' is gone or inactive.");
                var shown = chart.Marks != null ? chart.Marks.Shown : 0;
                if (shown != rows) throw new InvalidOperationException($"'{prefab.name}' shows {shown} marks for {rows} rows ({Id}).");
            }
        }

        public override void Describe(JObject workload)
        {
            workload["prefab"] = prefab.name;
            workload["copies"] = Copies;
            workload["rows"] = rows;
            workload["work"] = live ? "live" : "rest";
            workload["instantiateMs"] = Math.Round(instantiateMs, 3);
            workload["enableMs"] = Math.Round(enableMs, 3);
            workload["reenableMs"] = Math.Round(reenableMs, 3);
            var copy = copies[0];
            var components = copy.GetComponentsInChildren<Component>(true);
            int renderers = 0, texts = 0;
            foreach (var component in components)
            {
                if (component is CanvasRenderer) renderers++;
                else if (component is UniText) texts++;
            }
            workload["perCopy"] = new JObject
            {
                ["gameObjects"] = copy.GetComponentsInChildren<Transform>(true).Length,
                ["components"] = components.Length,
                ["canvasRenderers"] = renderers,
                ["texts"] = texts,
            };
        }

        void Wave(float phase)
        {
            values.Clear();
            for (var i = 0; i < rows; i++) values.Add(50f + 40f * Mathf.Sin(i * 0.3f + phase));
        }

        static double Elapsed(long started) => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
    }
}
#endif
