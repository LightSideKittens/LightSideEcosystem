#if LIGHTSIDE_HAS_UNIGUI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using LightSide;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Imported SVG drawings and image effects on the rig's Canvas: <c>svg.&lt;drawing&gt;.&lt;label|card|award&gt;</c> shows
/// one drawing at three sizes, its arms drawing it directly or letting it choose its own way; <c>svg.&lt;drawing&gt;.grow</c>
/// scales it every frame and <c>svg.&lt;drawing&gt;.layer</c> recolors one of its shapes; <c>svg.inventory</c> fills a
/// screen with one drawing or with all of them; <c>effects.blur</c> animates an even and a progressive blur against the
/// same effect at rest, and <c>effects.color</c> stacks as many color operations as one pass holds and one neutral one
/// more; <c>shapes.button.&lt;size&gt;</c> compares opaque, translucent, masked and recolored buttons;
/// <c>icons.create</c> finds project icons by name and creates one or all of them; <c>lottie.views</c> plays copies of one clip, different clips, and copies sought to another frame every frame, and
/// <c>lottie.world</c> plays them on quads in the world.
/// </summary>
/// <remarks>
/// The drawings are the prefabs, and the clips the Lottie assets, under <c>Resources/UniGUIDrawings</c>, put there by the
/// build that measures them; without them there are no SVG and no Lottie cases. Validation throws when an arm that must draw directly presented an image.
/// </remarks>
static class UniGUIDrawingScenarios
{
    const string Folder = "UniGUIDrawings";
    const string SurfaceName = "SVG surface";

    public static IEnumerable<ScenarioCase> Cases()
    {
        var drawings = Resources.LoadAll<GameObject>(Folder);
        Array.Sort(drawings, (a, b) => string.CompareOrdinal(a.name, b.name));
        foreach (var drawing in drawings)
        {
            var id = "svg." + drawing.name;
            yield return Sizes(id + ".label", drawing, 48f, 24, Change.None);
            yield return Sizes(id + ".card", drawing, 180f, 8, Change.None);
            yield return Sizes(id + ".award", drawing, 640f, 1, Change.None);
            yield return Sizes(id + ".grow", drawing, 160f, 1, Change.Grow);
            yield return Sizes(id + ".layer", drawing, 180f, 8, Change.Layer);
        }
        if (drawings.Length > 1)
            yield return new ScenarioCase("svg.inventory",
                new Drawings("svg.inventory.same", new[] { drawings[0] }, 64f, 96, true, Change.None),
                new Drawings("svg.inventory.many", drawings, 64f, 96, true, Change.None));
        var icons = new List<UniIcon>();
        foreach (var drawing in drawings)
            if (drawing.TryGetComponent<UniIcon>(out var icon)) icons.Add(icon);
        if (icons.Count > 1)
            yield return new ScenarioCase("icons.create",
                new Icons("icons.create.same", new[] { icons[0] }),
                new Icons("icons.create.many", icons.ToArray()));
        yield return new ScenarioCase("effects.blur",
            new Blurred("effects.blur.rest", BlurMode.Uniform, false),
            new Blurred("effects.blur.uniform", BlurMode.Uniform, true),
            new Blurred("effects.blur.progressive", BlurMode.Progressive, true));
        yield return new ScenarioCase("effects.color",
            new Colored("effects.color.full", OperationsPerPass),
            new Colored("effects.color.neutral", OperationsPerPass + 1));
        foreach (var size in new[] { 199f, 201f })
        {
            var id = "shapes.button." + size;
            yield return new ScenarioCase(id, 
                new Buttons(id + ".opaque", size, Look.Opaque), new Buttons(id + ".translucent", size, Look.Translucent),
                new Buttons(id + ".masked", size, Look.Masked), new Buttons(id + ".palette", size, Look.Palette));
        }
        var clips = Resources.LoadAll<LottieAsset>(Folder);
        Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
        if (clips.Length > 1)
        {
            yield return new ScenarioCase("lottie.views",
                new Clips("lottie.views.same", new[] { clips[0] }, false),
                new Clips("lottie.views.many", clips, false),
                new Clips("lottie.views.seek", clips, true));
            yield return new ScenarioCase("lottie.world",
                new Clips("lottie.world.same", new[] { clips[0] }, false, true),
                new Clips("lottie.world.many", clips, false, true));
        }
    }

    enum Change { None, Grow, Layer }

    enum Look { Opaque, Translucent, Masked, Palette }

    /// <summary>The color operations the effect renderer draws in one pass.</summary>
    const int OperationsPerPass = 16;

    static ScenarioCase Sizes(string id, GameObject drawing, float size, int copies, Change change) => new(id,
        new Drawings(id + ".direct", new[] { drawing }, size, copies, false, change),
        new Drawings(id + ".auto", new[] { drawing }, size, copies, true, change));

    static RectTransform Place(RectTransform rect, int index, int count, float size)
    {
        var columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        var rows = Mathf.CeilToInt(count / (float)columns);
        rect.anchorMin = rect.anchorMax = new Vector2((index % columns + 0.5f) / columns, (index / columns + 0.5f) / rows);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }

    sealed class Drawings : UniTextScenario
    {
        readonly GameObject[] prefabs;
        readonly float size;
        readonly int copies;
        readonly bool chooses;
        readonly Change change;
        readonly List<RectTransform> placed = new();
        readonly List<float> fits = new();
        readonly List<UniShape> recolored = new();
        string drawn;
        int images;

        public Drawings(string id, GameObject[] prefabs, float size, int copies, bool chooses, Change change) : base(id, true)
        {
            this.prefabs = prefabs;
            this.size = size;
            this.copies = copies;
            this.chooses = chooses;
            this.change = change;
        }

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unishapes";

        protected override string Variant => prefabs.Length > 1 ? "many" : chooses ? "auto" : "direct";

        protected override int Load => copies;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            for (var i = 0; i < copies; i++)
            {
                var copy = Object.Instantiate(prefabs[i % prefabs.Length], root, false);
                if (!chooses)
                    foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                        if (behaviour.GetType().Name == "SvgArtwork") behaviour.enabled = false;
                var rect = (RectTransform)copy.transform;
                var own = rect.rect.size;
                var fit = size / Mathf.Max(own.x, own.y);
                Place(rect, i, copies, size);
                rect.sizeDelta = own;
                rect.localScale = new Vector3(fit, fit, 1f);
                placed.Add(rect);
                fits.Add(fit);
                if (change == Change.Layer) recolored.Add(copy.GetComponentInChildren<UniShape>(true));
            }
            root.gameObject.SetActive(true);
        }

        public override void Step(int frame)
        {
            foreach (var shape in recolored) shape.Color = (frame & 1) == 0 ? Color.white : new Color(1f, 0.8f, 0.6f, 1f);
            if (change != Change.Grow) return;
            var scale = 1f + 2f * Mathf.PingPong(frame / 60f, 1f);
            for (var i = 0; i < placed.Count; i++) placed[i].localScale = new Vector3(fits[i] * scale, fits[i] * scale, 1f);
        }

        public override void MeasuringEnds()
        {
            images = Images();
            foreach (var behaviour in placed[0].GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour.GetType().Name == "SvgArtwork" && behaviour.enabled)
                    drawn = behaviour.GetType().GetProperty("Drawing", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(behaviour) as string;
        }

        int Images()
        {
            var count = 0;
            foreach (var rect in placed)
                foreach (var renderer in rect.GetComponentsInChildren<CanvasRenderer>())
                    if (renderer.name == SurfaceName && renderer.materialCount > 0) count++;
            return count;
        }

        public override void Validate()
        {
            foreach (var rect in placed)
                if (rect == null || !rect.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("A drawing is gone or inactive.");
            if (!chooses && Images() > 0) throw new InvalidOperationException("A drawing meant to draw directly presents an image.");
        }

        public override void Describe(JObject workload)
        {
            workload["drawings"] = prefabs.Length;
            workload["copies"] = copies;
            workload["size"] = size;
            workload["shapes"] = placed.Count == 0 ? 0 : placed[0].GetComponentsInChildren<UniShape>(true).Length;
            workload["shownAsImage"] = images;
            workload["drawnAs"] = chooses ? drawn ?? "unknown" : "direct";
            workload["change"] = change switch
            {
                Change.Grow => "scale 1 to 3 and back every frame",
                Change.Layer => "the color of one shape every frame",
                _ => "none",
            };
        }

        public override void Teardown()
        {
            placed.Clear();
            fits.Clear();
            recolored.Clear();
        }
    }

    /// <summary>A screen of icons created from project definitions, each looked up by name first.</summary>
    sealed class Icons : UniTextScenario
    {
        const int Count = 96;

        readonly UniIcon[] definitions;
        readonly UniIcon[] shown = new UniIcon[Count];
        double firstFindMs, nextFindsMs, createMs;
        int found;

        public Icons(string id, UniIcon[] definitions) : base(id, true) => this.definitions = definitions;

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unigui";

        protected override string Variant => definitions.Length > 1 ? "many" : "same";

        protected override int Load => Count;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            var started = Stopwatch.GetTimestamp();
            found = IconCatalog.Find(definitions[0].name) != null ? 1 : 0;
            firstFindMs = Elapsed(started);
            started = Stopwatch.GetTimestamp();
            for (var i = 1; i < Count; i++)
                if (IconCatalog.Find(definitions[i % definitions.Length].name) != null) found++;
            nextFindsMs = Elapsed(started);
            started = Stopwatch.GetTimestamp();
            for (var i = 0; i < Count; i++)
            {
                shown[i] = UniGUI.Icon.Create(root, definitions[i % definitions.Length], 64f);
                Place((RectTransform)shown[i].transform, i, Count, 64f);
            }
            createMs = Elapsed(started);
        }

        static double Elapsed(long started) => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

        public override void Validate()
        {
            foreach (var icon in shown)
                if (icon == null || !icon.isActiveAndEnabled) throw new InvalidOperationException("An icon is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["icons"] = Count;
            workload["definitions"] = definitions.Length;
            workload["foundByName"] = found;
            workload["firstFindMs"] = Math.Round(firstFindMs, 3);
            workload["nextFindsMs"] = Math.Round(nextFindsMs, 3);
            workload["createMs"] = Math.Round(createMs, 3);
            workload["change"] = "none";
        }
    }

    /// <summary>Square buttons of a shadow and a fill, at the rig's reference size.</summary>
    sealed class Buttons : UniTextScenario
    {
        const int Count = 24;

        readonly float size;
        readonly Look look;
        readonly UniShape[] shapes = new UniShape[Count];
        readonly FillLayer[] fills = new FillLayer[Count];

        public Buttons(string id, float size, Look look) : base(id, true)
        {
            this.size = size;
            this.look = look;
        }

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unishapes";

        protected override string Variant => look.ToString().ToLowerInvariant();

        protected override int Load => Count;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            if (look == Look.Masked) root.gameObject.AddComponent<LightSideRectMask>();
            for (var i = 0; i < Count; i++)
            {
                var button = new GameObject("Button " + i, typeof(RectTransform)) { layer = 5 };
                button.transform.SetParent(root, false);
                Place((RectTransform)button.transform, i, Count, size);
                var shape = shapes[i] = button.AddComponent<UniShape>();
                shape.Layers.Clear();
                var shadow = shape.AddLayer<ShadowLayer>();
                shadow.Blur = 8f;
                shadow.Offset = new Vector2(0f, -4f);
                fills[i] = shape.AddLayer<FillLayer>();
                fills[i].Paint.Color = new Color(0.2f, 0.45f, 0.95f, look == Look.Translucent ? 0.75f : 1f);
            }
            root.gameObject.SetActive(true);
        }

        public override void Step(int frame)
        {
            if (look != Look.Palette) return;
            var color = (frame & 1) == 0 ? new Color(0.2f, 0.45f, 0.95f, 1f) : new Color(0.95f, 0.45f, 0.2f, 1f);
            foreach (var fill in fills) fill.Paint.Color = color;
        }

        public override void Validate()
        {
            foreach (var shape in shapes)
                if (shape == null || !shape.isActiveAndEnabled || shape.GetComponent<CanvasRenderer>().cull)
                    throw new InvalidOperationException("A button is gone, inactive or culled.");
        }

        public override void Describe(JObject workload)
        {
            workload["shapes"] = Count;
            workload["size"] = size;
            workload["layers"] = "shadow, fill";
            workload["change"] = look == Look.Palette ? "the fill color of every button every frame" : "none";
        }
    }

    /// <summary>Playing Lottie views, on the Canvas or on quads in the world.</summary>
    sealed class Clips : UniTextScenario
    {
        const int Count = 24;

        readonly LottieAsset[] clips;
        readonly bool seeks;
        readonly bool world;
        readonly MonoBehaviour[] views = new MonoBehaviour[Count];
        readonly LottiePlayback[] playbacks = new LottiePlayback[Count];

        public Clips(string id, LottieAsset[] clips, bool seeks, bool world = false) : base(id, true)
        {
            this.clips = clips;
            this.seeks = seeks;
            this.world = world;
        }

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unilottie";

        protected override string Variant => seeks ? "seek" : clips.Length > 1 ? "many" : "same";

        protected override int Load => Count;

        protected override void Build(ScenarioRig rig)
        {
            var root = world ? rig.CreateWorldRoot(Id) : rig.CreateRoot(Id);
            for (var i = 0; i < Count; i++)
            {
                if (world)
                {
                    var quad = new GameObject("Quad " + i).AddComponent<UniLottieWorld>();
                    quad.transform.SetParent(root, false);
                    quad.transform.localPosition = new Vector3(i % 4 - 1.5f, i / 4 - 2.5f, 0f);
                    quad.Playback.Asset = clips[i % clips.Length];
                    quad.Playback.Loop = true;
                    views[i] = quad;
                    playbacks[i] = quad.Playback;
                    continue;
                }
                var view = UniLottie.Create(clips[i % clips.Length], (RectTransform)root);
                view.gameObject.layer = 5;
                Place((RectTransform)view.transform, i, Count, 180f);
                views[i] = view;
                playbacks[i] = view.Playback;
            }
        }

        public override void Step(int frame)
        {
            if (!seeks) return;
            for (var i = 0; i < Count; i++) playbacks[i].SeekProgress((frame * 7 + i * 11) % 100 / 100f);
        }

        public override void Validate()
        {
            foreach (var view in views)
                if (view == null || !view.isActiveAndEnabled) throw new InvalidOperationException("A Lottie view is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["views"] = Count;
            workload["clips"] = Mathf.Min(clips.Length, Count);
            workload["change"] = seeks ? "another frame every frame" : "playback";
        }
    }

    /// <summary>One shape under a stack of color operations, the ones past a full pass mixed in at zero.</summary>
    sealed class Colored : UniTextScenario
    {
        readonly int operations;
        UniEffects effects;

        public Colored(string id, int operations) : base(id, true) => this.operations = operations;

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unieffects";

        protected override string Variant => operations > OperationsPerPass ? "neutral" : "full";

        protected override int Load => 1;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            var panel = new GameObject("Panel", typeof(RectTransform)) { layer = 5 };
            panel.transform.SetParent(root, false);
            Place((RectTransform)panel.transform, 0, 1, 720f);
            panel.AddComponent<UniShape>();
            effects = panel.AddComponent<UniEffects>();
            for (var i = 0; i < operations; i++)
                effects.Effects.Add(new ColorAdjustmentEffect { Amount = i < OperationsPerPass ? 0.1f : 0f });
            root.gameObject.SetActive(true);
        }

        public override void Validate()
        {
            if (effects == null || !effects.isActiveAndEnabled) throw new InvalidOperationException("The effect is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["operations"] = operations;
            workload["passes"] = effects.PassCount;
            workload["textureBytes"] = effects.AllocatedBytes;
            workload["change"] = "none";
        }
    }

    /// <summary>A panel of 12 shapes and labels under one blur.</summary>
    sealed class Blurred : UniTextScenario
    {
        const int Items = 12;

        readonly BlurMode mode;
        readonly bool animates;
        UniEffects effects;
        BlurEffect blur;

        public Blurred(string id, BlurMode mode, bool animates) : base(id, true)
        {
            this.mode = mode;
            this.animates = animates;
        }

        public override bool MeasuresFootprint => true;

        protected override string EngineFamily => "unieffects";

        protected override string Variant => animates ? VariantWord(mode) : "rest";

        protected override int Load => 1;

        protected override void Build(ScenarioRig rig)
        {
            var root = rig.CreateRoot(Id);
            root.gameObject.SetActive(false);
            var panel = new GameObject("Panel", typeof(RectTransform)) { layer = 5 };
            panel.transform.SetParent(root, false);
            Place((RectTransform)panel.transform, 0, 1, 720f);
            for (var i = 0; i < Items; i++)
            {
                var item = new GameObject("Item " + i, typeof(RectTransform)) { layer = 5 };
                item.transform.SetParent(panel.transform, false);
                var rect = Place((RectTransform)item.transform, i, Items, 150f);
                item.AddComponent<UniShape>();
                rig.CreateText(rect, "Item " + i, 28f);
            }
            effects = panel.AddComponent<UniEffects>();
            blur = new BlurEffect { Mode = mode, Radius = 8f };
            effects.Effects.Add(blur);
            root.gameObject.SetActive(true);
        }

        public override void Step(int frame)
        {
            if (animates) blur.Radius = 8f + Mathf.PingPong(frame * 0.25f, 16f);
        }

        public override void Validate()
        {
            if (effects == null || !effects.isActiveAndEnabled) throw new InvalidOperationException("The effect is gone or inactive.");
        }

        public override void Describe(JObject workload)
        {
            workload["items"] = Items;
            workload["mode"] = VariantWord(mode);
            workload["passes"] = effects.PassCount;
            workload["textureBytes"] = effects.AllocatedBytes;
            workload["source"] = $"{effects.SourceSize.x} x {effects.SourceSize.y}";
            workload["change"] = animates ? "radius 8 to 24 and back every frame" : "none";
        }
    }
}
#endif
