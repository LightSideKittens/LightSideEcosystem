#if LIGHTSIDE_HAS_UNIGUI
using System;
using LightSide;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Shape workloads of <see cref="UniTextScenarioSuite"/> on the rig's Canvas. A grid of UniShapes, each a rounded
/// rectangle with a shadow, a fill and a stroke drawn as one stack, either resized every frame so every shape rebuilds
/// (<c>shapes.rebuild</c>), left alone (<c>shapes.rest</c>), recolored through its fill's paint every frame
/// (<c>shapes.recolor</c>) or faded through its opacity every frame (<c>shapes.fade</c>); six large translucent rotated
/// shapes with two fills (<c>shapes.zoom</c>); and a grid of shapes each under a styled label (<c>shapes.text</c>).
/// </summary>
/// <remarks>
/// Validation throws when the workload did not run as described: a resized shape's vertices were not dirtied in at least
/// 90 % of the stepped frames; a shape at rest, or recolored or faded through its element row, had its vertices dirtied
/// in a measured frame; or a shape is culled.
/// </remarks>
static class UniShapesScenarios
{
    const int Columns = 24;
    const int Rows = 25;
    const int Shapes = Columns * Rows;
    const int LabelColumns = 16;
    const int LabelRows = 18;
    const int Labelled = LabelColumns * LabelRows;
    const int Large = 6;

    public static ScenarioCase[] Cases() => new[]
    {
        new ScenarioCase("shapes.rebuild", new Grid("shapes.rebuild", Work.Size)),
        new ScenarioCase("shapes.rest", new Grid("shapes.rest", Work.Rest)),
        new ScenarioCase("shapes.recolor", new Grid("shapes.recolor", Work.Recolor)),
        new ScenarioCase("shapes.fade", new Grid("shapes.fade", Work.Fade)),
        new ScenarioCase("shapes.zoom", new Zoom("shapes.zoom")),
        new ScenarioCase("shapes.text", new Text("shapes.text")),
    };

    enum Work
    {
        Size,
        Rest,
        Recolor,
        Fade,
    }

    /// <summary>A shape of the grids: a shadow, a fill and a stroke on one outline, which the edge programs draw as one stack.</summary>
    static UniShape Stacked(RectTransform parent, string name, Vector2 anchor, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        var shape = go.AddComponent<UniShape>();
        shape.Layers.Clear();
        var shadow = shape.AddLayer<ShadowLayer>();
        shadow.Blur = 6f;
        shadow.Offset = new Vector2(3f, -3f);
        shape.AddLayer<FillLayer>();
        shape.AddLayer<StrokeLayer>().Width = 2f;
        go.SetActive(true);
        return shape;
    }

    /// <summary>Counts the measured frames in which each shape's vertices were dirtied.</summary>
    abstract class Counted : UniTextScenario
    {
        protected UniShape[] shapes;
        int[] dirtied;
        protected int steps;
        int measuredFrom = -1;
        int[] dirtiedBefore;

        protected Counted(string id) : base(id, true) { }

        protected void Track(UniShape[] tracked)
        {
            shapes = tracked;
            dirtied = new int[tracked.Length];
            dirtiedBefore = new int[tracked.Length];
            for (var i = 0; i < tracked.Length; i++)
            {
                var index = i;
                tracked[i].Host.VerticesDirtied += () => dirtied[index]++;
            }
        }

        protected override string EngineFamily => "unishapes";

        public override void MeasuringStarts()
        {
            measuredFrom = steps;
            Array.Copy(dirtied, dirtiedBefore, dirtied.Length);
        }

        /// <summary>The frames each shape's vertices were dirtied in since measuring started.</summary>
        protected int MeasuredDirties(int shape) => measuredFrom < 0 ? 0 : dirtied[shape] - dirtiedBefore[shape];

        protected int MeasuredSteps => measuredFrom < 0 ? 0 : steps - measuredFrom;

        /// <summary>The frames each shape's vertices were dirtied in since the first step.</summary>
        protected int SteppedDirties(int shape) => dirtied[shape];

        protected void ResetSteppedDirties() => Array.Clear(dirtied, 0, dirtied.Length);

        protected void ThrowIfCulled()
        {
            for (var i = 0; i < shapes.Length; i++)
                if (shapes[i].CanvasRenderer.cull)
                    throw new InvalidOperationException($"Shape {i} is culled.");
        }

        /// <summary>
        /// Throws when a shape's vertices were dirtied in a measured frame: the workload rebuilds where it should not.
        /// Before measuring starts (the suite validates after the setup frames too) there is nothing to judge.
        /// </summary>
        protected void ThrowIfRebuilt()
        {
            if (MeasuredSteps == 0) return;
            for (var i = 0; i < shapes.Length; i++)
                if (MeasuredDirties(i) != 0)
                    throw new InvalidOperationException($"Shape {i} rebuilt in {MeasuredDirties(i)} of {MeasuredSteps} measured frames.");
        }
    }

    sealed class Grid : Counted
    {
        readonly Work work;
        readonly RectTransform[] rects = new RectTransform[Shapes];
        readonly FillLayer[] fills = new FillLayer[Shapes];

        public Grid(string id, Work work) : base(id) => this.work = work;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            var built = new UniShape[Shapes];
            for (var i = 0; i < Shapes; i++)
            {
                var anchor = new Vector2((i % Columns + 0.5f) / Columns, (i / Columns + 0.5f) / Rows);
                var shape = Stacked(root, "Shape " + i, anchor, new Vector2(29f, 49f));
                built[i] = shape;
                rects[i] = shape.RectTransform;
                fills[i] = shape.Layer<FillLayer>();
            }
            Track(built);
        }

        public override void Step(int frame)
        {
            if (steps == 0) ResetSteppedDirties();
            steps++;
            var odd = (frame & 1) != 0;
            switch (work)
            {
                case Work.Size:
                    var grow = odd ? 2f : 0f;
                    for (var i = 0; i < Shapes; i++) rects[i].sizeDelta = new Vector2(30f + grow + i % 3, 50f + grow);
                    break;
                case Work.Recolor:
                    var color = odd ? new Color(0.25f, 0.55f, 0.95f) : new Color(0.95f, 0.45f, 0.2f);
                    for (var i = 0; i < Shapes; i++) fills[i].Paint.Color = color;
                    break;
                case Work.Fade:
                    var opacity = odd ? 0.6f : 0.8f;
                    for (var i = 0; i < Shapes; i++) shapes[i].Opacity = opacity;
                    break;
            }
        }

        protected override int Load => Shapes;

        public override void Validate()
        {
            ThrowIfCulled();
            if (work != Work.Size)
            {
                ThrowIfRebuilt();
                return;
            }
            for (var i = 0; i < Shapes; i++)
                if (SteppedDirties(i) * 10 < steps * 9)
                    throw new InvalidOperationException($"Shape {i} was dirtied in {SteppedDirties(i)} of {steps} frames.");
        }

        public override void Describe(JObject workload)
        {
            workload["shapes"] = Shapes;
            workload["layers"] = "shadow, fill, stroke";
            workload["change"] = work switch
            {
                Work.Size => "size every frame",
                Work.Recolor => "fill paint color every frame",
                Work.Fade => "opacity 0.6 / 0.8 every frame",
                _ => "none",
            };
        }
    }

    /// <summary>Six large shapes at rest: translucent stacks, a second fill over the first, turned.</summary>
    sealed class Zoom : Counted
    {
        public Zoom(string id) : base(id) { }

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            var built = new UniShape[Large];
            for (var i = 0; i < Large; i++)
            {
                var anchor = new Vector2((i % 3 + 0.5f) / 3f, (i / 3 + 0.5f) / 2f);
                var shape = Stacked(root, "Large " + i, anchor, new Vector2(440f, 300f));
                shape.Color = new Color(1f, 1f, 1f, 0.75f);
                var overlay = new FillLayer();
                overlay.Paint.Color = new Color(0.2f, 0.4f, 1f, 0.3f);
                shape.Layers.Insert(2, overlay);
                shape.RectTransform.localEulerAngles = new Vector3(0f, 0f, 12f * (i - 2.5f));
                built[i] = shape;
            }
            Track(built);
        }

        public override void Step(int frame) => steps++;

        protected override int Load => Large;

        public override void Validate()
        {
            ThrowIfCulled();
            ThrowIfRebuilt();
        }

        public override void Describe(JObject workload)
        {
            workload["shapes"] = Large;
            workload["size"] = "440 x 300, turned";
            workload["layers"] = "shadow, fill, translucent fill, stroke; tint alpha 0.75";
            workload["change"] = "none";
        }
    }

    /// <summary>A grid of shapes at rest, each under a styled label of the rig's default UniText.</summary>
    sealed class Text : Counted
    {
        public Text(string id) : base(id) { }

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            var built = new UniShape[Labelled];
            for (var i = 0; i < Labelled; i++)
            {
                var anchor = new Vector2((i % LabelColumns + 0.5f) / LabelColumns, (i / LabelColumns + 0.5f) / LabelRows);
                var shape = Stacked(root, "Labelled " + i, anchor, new Vector2(52f, 30f));
                var label = rig.CreateText(shape.RectTransform, "Item " + i, 14f);
                var rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                built[i] = shape;
            }
            Track(built);
        }

        public override void Step(int frame) => steps++;

        protected override int Load => Labelled;

        public override void Validate()
        {
            ThrowIfCulled();
            ThrowIfRebuilt();
        }

        public override void Describe(JObject workload)
        {
            workload["shapes"] = Labelled;
            workload["texts"] = Labelled;
            workload["layers"] = "shadow, fill, stroke under a styled label";
            workload["change"] = "none";
        }
    }
}
#endif
