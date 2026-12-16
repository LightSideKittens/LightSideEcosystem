using System;
using System.Collections.Generic;
using System.Linq;
using LightSide;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UniGUIDefaults
{
    /// <summary>
    /// Writes UniGUI's package defaults: the palette and the settings assets under
    /// <c>Packages/media.lightside.unigui/Defaults</c>, and one prefab per shape and control through its project copy,
    /// published to the package's hidden folders by <see cref="DefaultsSource"/>. Run through the bridge with
    /// <c>invoke</c>; every run rewrites the prefabs in place, keeping their GUIDs; the seed settings asset names no glass
    /// panel, which the Controls page gives its slot while the Effects module compiles.
    /// </summary>
    public static partial class DefaultsBuilder
    {
        private const string Root = "Packages/media.lightside.unigui/Defaults/";
        private const float Radius = 8f;

        /// <summary>The Figma corner smoothing of every rounded rectangle and capsule the kit draws: 0.6, the iOS curve.</summary>
        private const float Smoothing = 0.6f;
        private const float HoverSeconds = 0.12f;
        private const float PressSeconds = 0.08f;
        private const float TravelSeconds = 0.2f;
        private const float ListHeight = 180f;

        private static readonly Color Ink = Hex("E8EBF0");
        private static readonly Color InkDim = Hex("9AA1AE");
        private static readonly Color Scrim = Color.black.Alpha(0.5f);
        private const string PaintTint = ShapeStatePresets.TintMember;
        private static readonly string RectMember = UniShapeBase.StateAccess.Rect.Name;
        private static readonly string CutProgress = CutLayer.StateAccess.Progress.Name;
        private static readonly string ArcEnd = UniShapeBase.StateAccess.Shape.Name + "." + PrimitiveShapeProvider.StateAccess.End.Name;

        private static readonly (string name, Color color)[] Swatches =
        {
            ("Surface", Hex("23262E")),
            ("Raised", Hex("2E323C")),
            ("Inset", Hex("1A1D23")),
            ("Line", Hex("3C414D")),
            ("Accent", Hex("4D8DFF")),
            ("AccentSoft", Hex("4D8DFF").Alpha(0.22f)),
            ("Ink", Ink),
            ("InkDim", InkDim),
            ("Thumb", Hex("EEF0F4")),
            ("OnAccent", Color.white),
            ("Focus", Hex("8AB4FF")),
            ("Scrim", Color.black.Alpha(0.5f)),
            ("Shadow", Color.black.Alpha(0.45f)),
            ("Danger", Hex("FF6B6B")),
            ("Success", Hex("16DF9E")),
            ("Warning", Hex("FFBE3D")),
            ("Player 1", Hex("4DA3FF")),
            ("Player 2", Hex("FF5C7A")),
            ("Player 3", Hex("3DDC84")),
            ("Player 4", Hex("FFC23D")),
        };

        private static readonly (string name, Color color)[] LightSwatches =
        {
            ("Surface", Hex("FFFFFF")),
            ("Raised", Hex("F3F4F7")),
            ("Inset", Hex("E6E8EE")),
            ("Line", Hex("C9CDD6")),
            ("Accent", Hex("2F6BFF")),
            ("AccentSoft", Hex("2F6BFF").Alpha(0.16f)),
            ("Ink", Hex("1D2027")),
            ("InkDim", Hex("5B6270")),
            ("Thumb", Color.white),
            ("OnAccent", Color.white),
            ("Focus", Hex("2F6BFF")),
            ("Scrim", Color.black.Alpha(0.35f)),
            ("Shadow", Color.black.Alpha(0.18f)),
            ("Danger", Hex("D93636")),
            ("Success", Hex("1D9A55")),
            ("Warning", Hex("D7950A")),
            ("Player 1", Hex("1F6FE5")),
            ("Player 2", Hex("D93654")),
            ("Player 3", Hex("1D9A55")),
            ("Player 4", Hex("C98A00")),
        };

        private static Scene stage;

        /// <summary>Writes every default and answers the prefab paths.</summary>
        public static string[] Build() => Run(null);

        /// <summary>Writes the palettes and only the prefabs of the slots named in <paramref name="slots"/>, '|'-separated, and answers their paths.</summary>
        public static string[] BuildOnly(string slots) => Run(new HashSet<string>(slots.Split('|')));

        /// <summary>Writes only the prefabs of the slots named in <paramref name="slots"/>, '|'-separated, leaving the palettes as they are, and answers their paths.</summary>
        public static string[] BuildPrefabs(string slots) => Run(new HashSet<string>(slots.Split('|')), false);

        private static string[] Run(HashSet<string> only, bool palettes = true)
        {
            var written = new List<string>();
            stage = EditorSceneManager.NewPreviewScene();
            try
            {
                if (palettes)
                {
                    ThemeCollection();
                    StateTokens();
                }
                var shapes = only == null ? ShapeSettings(written) : null;
                var gui = GuiSettings();
                var slots = new SerializedObject(gui);
                void Save(string slot, string file, Func<GameObject> build)
                {
                    if (only != null && !only.Contains(slot)) return;
                    var path = DefaultsSource.Author(file);
                    var prefab = Saved(build(), path);
                    DefaultsSource.Publish(file);
                    if (slot != "glassPanel") Slot(slots, slot).objectReferenceValue = prefab;
                    written.Add(path);
                }

                AppSlots(Save);
                GameSlots(Save);
                CoreSlots(Save);
                slots.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gui);
                if (shapes != null) EditorUtility.SetDirty(shapes);
                AssetDatabase.SaveAssets();
                if (palettes) DefaultsSource.Publish(ThemeFile);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
            }
            return written.ToArray();
        }

        /// <summary>
        /// Binds the theme colors of <paramref name="built"/>, pins its managed ids and node identities to
        /// <paramref name="path"/>, saves it there with the file ids its objects held at their places, and destroys it.
        /// </summary>
        private static GameObject Saved(GameObject built, string path)
        {
            BindThemed(built);
            StableIds.Pin(built, path);
            var prefab = StableIds.Save(built, path);
            Object.DestroyImmediate(built);
            return prefab;
        }

        /// <summary>Runs the settings guard of both UniGUI settings assets, which fills their empty references from the defaults.</summary>
        public static string Seed()
        {
            var gui = new LightSideSettingsHome("UniGUI", "media.lightside.unigui").Ensure<UniGUISettings>();
            var shapes = new LightSideSettingsHome("UniGUI", "media.lightside.unigui").WithBackup("UniGUI/Shapes.json").Ensure<UniShapeSettings>();
            return AssetDatabase.GetAssetPath(gui) + " | " + AssetDatabase.GetAssetPath(shapes);
        }

        // ------------------------------------------------------------------ assets

        private static UniShapeSettings ShapeSettings(List<string> written)
        {
            const string path = Root + "UniShapeSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<UniShapeSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<UniShapeSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            var serialized = new SerializedObject(settings);
            var shapePath = DefaultsSource.Author("Shape");
            serialized.FindProperty("shapePrefab").objectReferenceValue = Saved(Box("Shape", null, "Raised", 100f, 100f, Radius).gameObject, shapePath);
            DefaultsSource.Publish("Shape");
            written.Add(shapePath);

            var world = Stage(new GameObject("World Shape", typeof(RectTransform)));
            var rect = (RectTransform)world.transform;
            rect.sizeDelta = new Vector2(100f, 100f);
            rect.localScale = Vector3.one * 0.01f;
            var worldShape = world.AddComponent<UniShapeWorld>();
            Themed(worldShape.Layer<FillLayer>().Paint, "Accent");
            var worldPath = DefaultsSource.Author("World Shape");
            serialized.FindProperty("worldShapePrefab").objectReferenceValue = Saved(world, worldPath);
            DefaultsSource.Publish("World Shape");
            written.Add(worldPath);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return settings;
        }

        private static readonly Type prefabSlot = Type.GetType("LightSide.PrefabSlot, LightSide.Core.Editor", true);

        private static SerializedProperty Slot(SerializedObject settings, string id)
            => (SerializedProperty)prefabSlot.GetMethod("Find").Invoke(null, new object[] { settings, id })
               ?? (SerializedProperty)prefabSlot.GetMethod("Append").Invoke(null, new object[] { settings, id, false });

        private static UniGUISettings GuiSettings()
        {
            const string path = Root + "UniGUISettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<UniGUISettings>(path);
            if (settings != null) return settings;
            settings = ScriptableObject.CreateInstance<UniGUISettings>();
            AssetDatabase.CreateAsset(settings, path);
            return settings;
        }

        // ------------------------------------------------------------------ parts

        private static GameObject Stage(GameObject go)
        {
            SceneManager.MoveGameObjectToScene(go, stage);
            return go;
        }

        private static RectTransform Rect(string name, Transform parent, float width = 100f, float height = 100f)
        {
            var rect = UniGUI.Element(parent, name);
            if (parent == null) Stage(rect.gameObject);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>A shape filled from a palette swatch; decoration unless something makes it a target.</summary>
        private static UniShape Box(string name, Transform parent, string swatch, float width, float height,
            float radius = Radius, ShapeKind kind = ShapeKind.RoundedRect)
            => Shape(Rect(name, parent, width, height), swatch, radius, kind);

        /// <summary>Draws <paramref name="rect"/> itself as <see cref="Box"/> draws a new one.</summary>
        private static UniShape Shape(RectTransform rect, string swatch, float radius = Radius, ShapeKind kind = ShapeKind.RoundedRect)
        {
            var shape = rect.gameObject.AddComponent<UniShape>();
            var primitive = shape.ShapeAs<PrimitiveShapeProvider>();
            primitive.Kind = kind;
            primitive.Radius = radius;
            if (kind is ShapeKind.RoundedRect or ShapeKind.Capsule) primitive.Smoothing = Smoothing;
            shape.RaycastTarget = false;
            if (swatch != null) Themed(shape.Layer<FillLayer>().Paint, swatch);
            else shape.Layer<FillLayer>().Paint.Tint = Color.clear;
            return shape;
        }

        /// <summary>Rounds a star's tips and widens its inner angles, the kit's star look.</summary>
        private static UniShape SoftStar(UniShape star)
        {
            var primitive = star.ShapeAs<PrimitiveShapeProvider>();
            primitive.Rounding = 1.5f;
            primitive.StarSharpness = 0.38f;
            return star;
        }

        private static StrokeLayer Stroke(UniShape shape, string swatch, float width = 1f, float align = -1f, float alpha = 1f)
        {
            var stroke = new StrokeLayer { Width = width, Align = align };
            Themed(stroke.Paint, swatch);
            stroke.Paint.Tint = Color.white.Alpha(alpha);
            shape.Layers.Add(stroke);
            return stroke;
        }

        private static FillLayer Coat(UniShape shape, string swatch, float alpha)
        {
            var coat = new FillLayer();
            Themed(coat.Paint, swatch);
            coat.Paint.Tint = Color.white.Alpha(alpha);
            var index = shape.Layers.Count;
            for (var i = 0; i < shape.Layers.Count; i++)
                if (shape.Layers[i] is StrokeLayer) { index = i; break; }
            shape.Layers.Insert(index, coat);
            return coat;
        }

        private static UniText Label(Transform parent, string text, float size = 15f, Color? color = null,
            HorizontalAlignment align = HorizontalAlignment.Start, float width = 120f, float height = 22f)
        {
            var label = Rect("Label", parent, width, height).gameObject.AddComponent<UniText>();
            label.raycastTarget = false;
            label.FontSize = size;
            label.color = color ?? Ink;
            label.HorizontalAlignment = align;
            label.VerticalAlignment = VerticalAlignment.Middle;
            label.WordWrap = false;
            label.FollowTextScale = true;
            label.Text = text;
            ThemedText(label, (color ?? Ink) == InkDim ? "InkDim" : "Ink");
            return label;
        }

        private static UniText FillLabel(Transform parent, string text, float size = 15f, Color? color = null,
            HorizontalAlignment align = HorizontalAlignment.Center)
        {
            var label = Label(parent, text, size, color, align);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            return label;
        }

        /// <summary>
        /// Lays <paramref name="target"/> out as a row hugging its content and never smaller than its authored size, so the
        /// control grows with its text.
        /// </summary>
        private static ILayoutHost Grow(Component target, float gap, Vector4 padding, LayoutAlign alignX = LayoutAlign.Start)
        {
            var size = ((RectTransform)target.transform).sizeDelta;
            var row = Row(target, gap);
            row.Layout.Padding = padding;
            row.Layout.AlignX = alignX;
            row.Layout.Width = LayoutSize.Hug.WithMin(size.x);
            row.Layout.Height = LayoutSize.Hug.WithMin(size.y);
            return row;
        }

        /// <summary>Makes <paramref name="target"/> take the room its row or column leaves.</summary>
        private static UniLayout Fills(Component target)
        {
            var layout = target.gameObject.AddComponent<UniLayout>();
            layout.Layout.Width = LayoutSize.Fill();
            return layout;
        }

        /// <summary>
        /// Lays <paramref name="target"/> out across its row or column as <paramref name="count"/> equal columns, each as wide as the
        /// widest child, with every child stretched over its cell.
        /// </summary>
        private static void EqualColumns(Component target, int count)
        {
            var grid = Fills(target);
            grid.Layout.Mode = LayoutMode.Grid;
            grid.Layout.Height = LayoutSize.Hug;
            grid.Layout.AlignX = LayoutAlign.Stretch;
            grid.Layout.AlignY = LayoutAlign.Stretch;
            for (var i = 0; i < count; i++) grid.Layout.Columns.Add(GridTrack.Fraction());
        }

        /// <summary>Wraps <paramref name="text"/> across the width its column gives it.</summary>
        private static UniText Wraps(UniText text)
        {
            text.WordWrap = true;
            Fills(text);
            return text;
        }

        /// <summary>Takes <paramref name="part"/> out of its parent's layout: a surface's host, an overlay its anchors place.</summary>
        private static RectTransform Floats(RectTransform part)
        {
            LayoutOf(part).Layout.IgnoreLayout = true;
            return part;
        }

        /// <summary>Names <paramref name="target"/> for screen readers, where no text under it does.</summary>
        private static void Names(Component target, string label) =>
            target.gameObject.AddComponent<AccessibleElement>().Label = label;

        private static ILayoutHost Row(Component target, float gap, LayoutAlign alignY = LayoutAlign.Center)
        {
            var layout = LayoutOf(target);
            layout.Layout.Mode = LayoutMode.Row;
            layout.Layout.Gap = new Vector2(gap, gap);
            layout.Layout.AlignY = alignY;
            layout.Layout.Width = LayoutSize.Hug;
            layout.Layout.Height = LayoutSize.Hug;
            return layout;
        }

        private static ILayoutHost Column(Component target, float gap, Vector4 padding = default)
        {
            var layout = LayoutOf(target);
            layout.Layout.Mode = LayoutMode.Column;
            layout.Layout.Gap = new Vector2(gap, gap);
            layout.Layout.Padding = padding;
            layout.Layout.Width = LayoutSize.Fixed;
            layout.Layout.Height = LayoutSize.Hug;
            return layout;
        }

        /// <summary>The layout of <paramref name="target"/>: the box of the control or layout on it, or a new layout.</summary>
        private static ILayoutHost LayoutOf(Component target)
            => target.TryGetComponent<ILayoutHost>(out var host) ? host : target.gameObject.AddComponent<UniLayout>();

        /// <summary>Makes <paramref name="target"/> a button: the shape on it its background; call it before styling or laying it out.</summary>
        private static UniButton Pressable(Component target, FocusMode mode = FocusMode.Navigable)
        {
            var button = Make<UniButton>(target, mode, out var shape);
            if (shape != null) button.Background = shape;
            return button;
        }

        /// <summary>Makes <paramref name="target"/> a toggle: the shape on it its background; call it before styling or laying it out.</summary>
        private static UniToggle Toggleable(Component target, FocusMode mode = FocusMode.Navigable)
        {
            var toggle = Make<UniToggle>(target, mode, out var shape);
            if (shape != null) toggle.Background = shape;
            return toggle;
        }

        private static T Make<T>(Component target, FocusMode mode, out UniShape shape) where T : Interactable
        {
            var control = target.gameObject.AddComponent<T>();
            control.FocusMode = mode;
            if (target.TryGetComponent(out shape)) shape.RaycastTarget = true;
            return control;
        }

        private static Interactable Interact(Component target, FocusMode mode = FocusMode.Navigable)
        {
            if (!target.TryGetComponent<Interactable>(out var interactable)) interactable = target.gameObject.AddComponent<Interactable>();
            interactable.FocusMode = mode;
            if (target.TryGetComponent<UniShape>(out var shape)) shape.RaycastTarget = true;
            return interactable;
        }

        /// <summary>Hands <paramref name="save"/> the slot, file and recipe of every core control default.</summary>
        private static void CoreSlots(Action<string, string, Func<GameObject>> save)
        {
            save("text", "Text", TextPrefab);
            save("image", "Image", ImagePrefab);
            save("button", "Button", () => Button("Button", "Button").gameObject);
            save("checkbox", "Checkbox", Checkbox);
            save("switchToggle", "Switch", Switch);
            save("radioGroup", "Radio Group", RadioGroup);
            save("slider", "Slider", () => Slider(false));
            save("rangeSlider", "Range Slider", () => Slider(true));
            save("stepper", "Stepper", Stepper);
            save("selector", "Selector", Selector);
            save("rating", "Rating", Rating);
            save("progressBar", "Progress Bar", ProgressBar);
            save("progressRing", "Progress Ring", ProgressRing);
            save("segmentedProgress", "Segmented Progress", SegmentedProgress);
            save("spinner", "Spinner", Spinner);
            save("textField", "Text Field", TextField);
            save("field", "Field", Field);
            save("dropdown", "Dropdown", Dropdown);
            save("tabs", "Tabs", Tabs);
            save("segmented", "Segmented Control", Segmented);
            save("scrollView", "Scroll View", () => ScrollView("Scroll View", false));
            save("list", "List", () => ScrollView("List", true));
            save("accordion", "Accordion", Accordion);
            save("pager", "Pager", Pager);
            save("tooltip", "Tooltip", Tooltip);
            save("popover", "Popover", Popover);
            save("dialog", "Dialog", Dialog);
            save("sheet", "Sheet", Sheet);
            save("contextMenu", "Context Menu", ContextMenu);
            save("toasts", "Toasts", Toasts);
            save("dialogs", "Dialogs", MessageDialogs);
            save("window", "Window", Window);
            save("screens", "Screens", Screens);
            save("colorPicker", "Color Picker", ColorPicker);
            save("glassPanel", "Glass Panel", GlassPanel);
        }

        private static void Rule<T>(UniShape shape, string[] held, StateNodeId node, string member, T value, float seconds)
            => StyleRouting.Style(shape, held, seconds, null, node, member, value);

        /// <summary>
        /// Makes <paramref name="target"/> a choice, inactive while <paramref name="build"/> adds its options so it reads
        /// them once enabled, with the item <paramref name="picked"/> picked; the shape on it is its background.
        /// </summary>
        private static UniChoice Choices(Component target, ChoiceReading reading, long picked, Action<UniChoice> build,
            bool followsFocus = false)
        {
            var go = target.gameObject;
            var active = go.activeSelf;
            go.SetActive(false);
            var choice = Make<UniChoice>(target, FocusMode.Navigable, out var shape);
            if (shape != null) choice.Background = shape;
            choice.Reading = reading;
            choice.Selection.Required = true;
            choice.Selection.FollowsFocus = followsFocus;
            build(choice);
            choice.Selection.Select(picked);
            go.SetActive(active);
            return choice;
        }

        /// <summary>Makes the children of <paramref name="container"/> <paramref name="choice"/>'s views.</summary>
        private static void Options(UniChoice choice, RectTransform container)
        {
            var authored = new SerializedObject(choice);
            authored.FindProperty("options").objectReferenceValue = container;
            authored.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Gives a choice one view per caption: the first made and styled by <paramref name="make"/>, the others copies of it
        /// showing their own caption, so every view answers the one set of item rules its first wrote.
        /// </summary>
        private static void Views(string[] captions, Func<string, Component> make)
        {
            var first = make(captions[0]).gameObject;
            for (var i = 1; i < captions.Length; i++)
            {
                var copy = Object.Instantiate(first, first.transform.parent, false);
                copy.name = captions[i];
                var label = copy.GetComponentInChildren<UniText>(true);
                if (label != null) label.Text = captions[i];
            }
        }

        /// <summary>Adds <typeparamref name="T"/> realizing its items from <paramref name="template"/> to <paramref name="container"/>'s object, the template assigned before it enables.</summary>
        private static T ItemsControl<T>(Component container, RectTransform template) where T : Component
        {
            foreach (var label in template.GetComponentsInChildren<UniText>(true))
                if (label.TryGetComponent<UniLayout>(out var cell) && cell.Layout.Width.Sizing == LayoutSizing.Fill && !cell.Layout.Width.HasMin)
                    cell.Layout.Width = cell.Layout.Width.WithMin(0f);
            var go = container.gameObject;
            var active = go.activeSelf;
            go.SetActive(false);
            var control = go.AddComponent<T>();
            var authored = new SerializedObject(control);
            authored.FindProperty("itemTemplate").objectReferenceValue = template;
            authored.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(active);
            return control;
        }

        private static void Lit(UniShape shape, ShapeLayer layer, string state, Color full)
        {
            Rule(shape, new[] { state }, layer.NodeId, PaintTint, full, HoverSeconds);
        }

        /// <summary>The theme's state layer, shown at its press, keyboard focus and hover opacities, and the ring keyboard focus lights.</summary>
        private static void Respond(UniShape shape, bool ring = true)
        {
            var tokens = UniValuesSettings.Instance;
            StateLayer(shape, (new[] { InteractionStates.Pressed.Name }, tokens.StatePressed),
                (new[] { InteractionStates.FocusVisible.Name }, tokens.StateFocus), (new[] { InteractionStates.Hovered.Name }, tokens.StateHover));
            if (ring) Ring(shape);
        }

        /// <summary>
        /// Lays the theme's state layer over <paramref name="shape"/>, transparent at rest and shown at the opacity of the
        /// token paired with the states its control holds, the first pair held winning.
        /// </summary>
        private static void StateLayer(UniShape shape, params (string[] states, VariableRef opacity)[] shown)
        {
            var (rules, bindings, role) = StyleRouting.For(shape, shape);
            var layer = ShapeStatePresets.StateLayerOf(shape, role, bindings);
            bindings.Bind(ShapeStatePresets.PaintColor(role, layer.NodeId), UniValuesSettings.Instance.StateLayer.Require("the state layer"));
            var tint = new RoleMember(role, layer.NodeId, PaintTint);
            foreach (var (states, opacity) in shown) rules.Add(StateRules.When(states).Write(tint, opacity.Require("the state layer")));
        }

        /// <summary>
        /// A soft accent disc behind a handle that lights while the pointer rests on its control and brightens while it
        /// presses: the grab affordance of a handle a sheen would not show on, the white thumb of a slider.
        /// </summary>
        internal static void Halo(UniShape handle)
        {
            var halo = new FillLayer
            {
                Rect = new RectPlacement
                {
                    anchorMin = Vector2.zero,
                    anchorMax = Vector2.one,
                    pivot = new Vector2(0.5f, 0.5f),
                    sizeDelta = new Vector2(16f, 16f),
                },
            };
            Themed(halo.Paint, "Accent");
            halo.Paint.Tint = Color.white.Alpha(0f);
            handle.Layers.Insert(0, halo);
            Rule(handle, new[] { InteractionStates.Pressed.Name }, halo.NodeId, PaintTint, Color.white.Alpha(0.28f), PressSeconds);
            Rule(handle, new[] { InteractionStates.Hovered.Name }, halo.NodeId, PaintTint, Color.white.Alpha(0.15f), HoverSeconds);
        }

        /// <summary>Gives a segmented control's option a hit area of its own, which its choice reads presses on, and a button's state layer.</summary>
        private static void Option(UniShape part)
        {
            part.RaycastTarget = true;
            Respond(part, false);
        }

        /// <summary>The ring around <paramref name="shape"/> that keyboard focus lights.</summary>
        internal static void Ring(UniShape shape)
            => Lit(shape, Stroke(shape, "Focus", 2f, 1f, 0f), InteractionStates.FocusVisible.Name, Color.white);

        /// <summary>
        /// Fades the whole of <paramref name="control"/> to the theme's disabled opacity while <paramref name="host"/>, the
        /// one it answers to unless named, holds Disabled.
        /// </summary>
        internal static void Fades(Component control, InteractionStateHost host = null)
        {
            var (rules, _, role) = StyleRouting.For(host != null ? (Component)host : control, control.transform);
            rules.Add(StateRules.When(InteractionStates.Disabled.Name).Over(Transition.Eased(DisabledSeconds, Ease.Linear))
                .Write(new RoleMember(role, "opacity"), UniValuesSettings.Instance.StateDisabled.Require("the disabled fade")));
        }

        private const float DisabledSeconds = 0.15f;

        /// <summary>A soft drop shadow in the palette's shadow swatch, behind everything the shape draws.</summary>
        private static ShadowLayer Shadow(float offset, float blur)
        {
            var shadow = new ShadowLayer { Offset = new Vector2(0f, -offset), Blur = blur };
            Themed(shadow.Paint, "Shadow");
            return shadow;
        }

        /// <summary>A tick drawn as two capsules.</summary>
        private static RectTransform Check(Transform parent, float size)
        {
            var box = Rect("Check", parent, size, size);
            Line(box, new Vector2(-0.32f, 0.02f), new Vector2(-0.09f, -0.25f), size, "OnAccent");
            Line(box, new Vector2(-0.09f, -0.25f), new Vector2(0.33f, 0.26f), size, "OnAccent");
            return box;
        }

        private static RectTransform Dash(Transform parent, float size)
        {
            var box = Rect("Dash", parent, size, size);
            Line(box, new Vector2(-0.26f, 0f), new Vector2(0.26f, 0f), size, "OnAccent");
            return box;
        }

        /// <summary>A close mark drawn as two crossing capsules.</summary>
        private static RectTransform Cross(Transform parent, float size)
        {
            var box = Rect("Cross", parent, size, size);
            Line(box, new Vector2(-0.3f, -0.3f), new Vector2(0.3f, 0.3f), size);
            Line(box, new Vector2(-0.3f, 0.3f), new Vector2(0.3f, -0.3f), size);
            return box;
        }

        private static RectTransform Chevron(Transform parent, float size, float degrees)
        {
            var box = Rect("Chevron", parent, size, size);
            Line(box, new Vector2(-0.14f, 0.26f), new Vector2(0.16f, 0f), size);
            Line(box, new Vector2(0.16f, 0f), new Vector2(-0.14f, -0.26f), size);
            box.localEulerAngles = new Vector3(0f, 0f, degrees);
            return box;
        }

        /// <summary>
        /// A capsule laid between two points of <paramref name="box"/>: a layer of the box's one shape while the box draws
        /// nothing but such strokes, else a shape of its own under it.
        /// </summary>
        private static void Line(RectTransform box, Vector2 from, Vector2 to, float size, string swatch = "Ink")
        {
            var thickness = Mathf.Max(1.5f, size * 0.11f);
            var delta = (to - from) * size;
            var place = RectPlacement.Centered(delta.magnitude + thickness, thickness, (from + to) * 0.5f * size);
            place.rotation = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var glyph = Glyph(box);
            if (glyph != null)
            {
                var layer = new FillLayer { Rect = place };
                Themed(layer.Paint, swatch);
                glyph.Layers.Add(layer);
                return;
            }
            var line = Box("Stroke", box, swatch, place.sizeDelta.x, place.sizeDelta.y, 0f, ShapeKind.Capsule);
            line.RectTransform.anchoredPosition = place.anchoredPosition;
            line.RectTransform.localEulerAngles = new Vector3(0f, 0f, place.rotation);
        }

        /// <summary>The shape <paramref name="box"/> draws its strokes with: made on a bare box, kept on one drawing only strokes, none on any other.</summary>
        private static UniShape Glyph(RectTransform box)
        {
            if (box.TryGetComponent<UniShape>(out var drawn))
                return drawn.Layers.All(l => l is FillLayer && !l.Rect.IsFill) ? drawn : null;
            if (box.childCount > 0 || box.GetComponents<Component>().Any(c => c is not RectTransform && c is not RightToLeftMirror)) return null;
            var glyph = Shape(box, null, 0f, ShapeKind.Capsule);
            glyph.Layers.Clear();
            return glyph;
        }

        /// <summary>Lights every stroke of a glyph while the interactable above holds <paramref name="state"/>.</summary>
        private static void Reveal(RectTransform glyph, string state)
        {
            foreach (var part in glyph.GetComponentsInChildren<UniShape>(true))
            foreach (var fill in part.Layers.OfType<FillLayer>().ToList())
            {
                fill.Paint.Tint = Color.white.Alpha(0f);
                Lit(part, fill, state, Color.white);
            }
        }

        /// <summary>Hides every stroke of a glyph while the interactable above holds <paramref name="state"/>.</summary>
        private static void Conceal(RectTransform glyph, string state)
        {
            foreach (var part in glyph.GetComponentsInChildren<UniShape>(true))
            foreach (var fill in part.Layers.OfType<FillLayer>().ToList())
                Lit(part, fill, state, Color.white.Alpha(0f));
        }

        private static UniShapeValue Value(UniShape shape, float value, float max = 1f, float step = 0f) =>
            Value(shape.gameObject, shape, value, max, step);

        private static UniShapeValue Value(GameObject host, UniShape shape, float value, float max = 1f, float step = 0f)
        {
            var held = host.AddComponent<UniShapeValue>();
            held.Shape = shape;
            held.Max = max;
            held.Step = step;
            held.SnapTo(value);
            return held;
        }

        /// <summary>Makes <paramref name="target"/> a range holding <paramref name="value"/> over zero to <paramref name="max"/>; call it before styling or laying it out.</summary>
        private static UniRange Ranged(Component target, float value, float max = 1f, float step = 0f, FocusMode mode = FocusMode.Navigable)
        {
            var range = Make<UniRange>(target, mode, out _);
            range.Max = max;
            range.Step = step;
            range.SnapTo(value);
            return range;
        }

        /// <summary>Has <paramref name="range"/> move a member of its <paramref name="role"/> between two ends as its value crosses its domain.</summary>
        private static void Show<T>(UniRange range, string role, StateNodeId node, string member, T from, T to)
            => range.Display.Add(Binding(role, node, member, from, to));

        /// <summary>Has <paramref name="choice"/> move a member of its <paramref name="role"/> between two ends as the picked item's place crosses the items.</summary>
        private static void Show<T>(UniChoice choice, string role, StateNodeId node, string member, T from, T to)
            => choice.Display.Add(Binding(role, node, member, from, to));

        private static void Bind<T>(UniShapeValue value, StateNodeId node, string member, T from, T to)
            => value.Bindings.Add(Binding(string.Empty, node, member, from, to));

        private static ShapeBinding Binding<T>(string role, StateNodeId node, string member, T from, T to)
        {
            var adapter = PropertyValueAdapters.Get<T>();
            return new ShapeBinding
            {
                Target = new RoleMember(role, node, member),
                From = adapter.Write(from),
                To = adapter.Write(to),
            };
        }

        private static UniButton Button(string name, string caption, Transform parent = null, float width = 140f, float height = 40f)
        {
            var shape = Box(name, parent, "Raised", width, height);
            Stroke(shape, "Line");
            var button = Pressable(shape);
            Respond(shape);
            Fades(shape);
            Grow(shape, 0f, new Vector4(14f, 6f, 14f, 6f), LayoutAlign.Center);
            button.Label = Label(shape.transform, caption, align: HorizontalAlignment.Center);
            return button;
        }

        /// <summary>The Button default placed as a nested instance under <paramref name="parent"/>, its name, caption and size its only overrides.</summary>
        private static UniButton Embedded(string name, string caption, Transform parent, float width = 140f, float height = 40f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DefaultsSource.Staged("Button")), parent);
            go.name = name;
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
            var button = go.GetComponent<UniButton>();
            button.Layout.Width = LayoutSize.Hug.WithMin(width);
            button.Layout.Height = LayoutSize.Hug.WithMin(height);
            button.Label.Text = caption;
            return button;
        }

        private static UniPopup PopupOn(RectTransform host, RectTransform content, PopupPlacement placement, PopupKind kind,
            bool takesFocus = true, bool scrim = false, PopupSide? slidesFrom = null)
        {
            var active = host.gameObject.activeSelf;
            host.gameObject.SetActive(false);
            var popup = host.gameObject.AddComponent<UniPopup>();
            popup.Content = content;
            if (scrim)
            {
                var cover = Box("Scrim", host, null, 0f, 0f, 0f);
                cover.Layer<FillLayer>().Paint.Tint = Scrim;
                Stretch(cover.RectTransform);
                cover.transform.SetAsFirstSibling();
                cover.gameObject.SetActive(false);
                popup.Scrim = cover.RectTransform;
            }
            popup.Placement = placement;
            popup.Kind = kind;
            popup.TakesFocus = takesFocus;
            if (slidesFrom is { } edge) popup.SlideIn(edge);
            else if (placement.Overlays) popup.FadeIn();
            content.gameObject.SetActive(false);
            host.gameObject.SetActive(active);
            return popup;
        }

        private static Invoker InvokerOn(Component source, UniPopup popup, InvokerMode mode)
        {
            var invoker = source.gameObject.AddComponent<UniInvoker>().Invoker;
            invoker.Popup = popup;
            invoker.Mode = mode;
            return invoker;
        }

        private static void Answers(Component source, UniPopup popup, int answer = UniPopup.NoAnswer)
        {
            var invoker = InvokerOn(source, popup, InvokerMode.Command);
            invoker.Command = PopupCommand.Close;
            invoker.Answer = answer;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        // ------------------------------------------------------------------ controls

        /// <summary>A label in the body size and the theme's ink, sized to what it shows by its own layout box.</summary>
        private static GameObject TextPrefab()
        {
            var text = Label(null, "Text");
            text.name = "Text";
            text.gameObject.AddComponent<UniLayout>().Hug();
            return text.gameObject;
        }

        private static GameObject ImagePrefab()
        {
            var image = Rect("Image", null).gameObject.AddComponent<UniImage>();
            image.Sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.Mode = ImageMode.Sliced;
            return image.gameObject;
        }

        private static GameObject Checkbox()
        {
            var root = Box("Checkbox", null, null, 160f, 24f, 4f);
            root.HitTest = ShapeHitTest.Rect;
            var toggle = Toggleable(root);
            Row(root, 10f);
            Fades(root);
            var box = Box("Box", root.transform, "Inset", 20f, 20f, 4f);
            Stroke(box, "Line");
            var coat = Coat(box, "Accent", 0f);
            Lit(box, coat, InteractionStateNames.Mixed, Color.white);
            Lit(box, coat, InteractionStates.Selected.Name, Color.white);
            Respond(box);
            var check = Check(box.transform, 16f);
            foreach (var part in check.GetComponentsInChildren<UniShape>(true))
            foreach (var fill in part.Layers.OfType<FillLayer>().ToList())
                Lit(part, fill, InteractionStateNames.Mixed, Color.white.Alpha(0f));
            Reveal(check, InteractionStates.Selected.Name);
            Reveal(Dash(box.transform, 16f), InteractionStateNames.Mixed);
            toggle.Label = Label(root.transform, "Checkbox", width: 120f);
            return toggle.gameObject;
        }

        private static GameObject Switch()
        {
            var root = Box("Switch", null, null, 180f, 26f, 4f);
            root.HitTest = ShapeHitTest.Rect;
            var toggle = Toggleable(root);
            Row(root, 10f);
            Fades(root);
            toggle.Label = Label(root.transform, "Switch", width: 124f);
            var track = Box("Track", root.transform, "Inset", 46f, 26f, 0f, ShapeKind.Capsule);
            Stroke(track, "Line");
            Lit(track, Coat(track, "Accent", 0f), InteractionStates.Selected.Name, Color.white);
            Respond(track);
            var knob = Box("Knob", track.transform, "Thumb", 46f, 26f, 0f, ShapeKind.Circle);
            knob.Layers.Insert(0, Shadow(1f, 4f));
            Stretch(knob.RectTransform);
            const float travel = 10f;
            knob.Rect = RectPlacement.Centered(20f, 20f, new Vector2(-travel, 0f));
            Rule(knob, new[] { InteractionStates.Selected.Name }, default, RectMember, RectPlacement.Centered(20f, 20f, new Vector2(travel, 0f)), TravelSeconds);
            toggle.Swipe = new ToggleSwipe { Travel = travel * 2f };
            track.gameObject.AddComponent<RightToLeftMirror>();
            return root.gameObject;
        }

        private static GameObject RadioGroup()
        {
            var root = Rect("Radio Group", null, 180f, 100f);
            Choices(root, ChoiceReading.Radio, 0, choice =>
            {
                Column(root, 6f);
                Views(new[] { "First", "Second", "Third" }, caption =>
                {
                    var option = Box(caption, root, null, 180f, 26f, 4f);
                    option.HitTest = ShapeHitTest.Rect;
                    option.RaycastTarget = true;
                    Row(option, 10f);
                    Fades(option);
                    var ring = Box("Ring", option.transform, "Inset", 20f, 20f, 0f, ShapeKind.Circle);
                    Stroke(ring, "Line");
                    Respond(ring);
                    var pip = Box("Pip", ring.transform, "Accent", 10f, 10f, 0f, ShapeKind.Circle);
                    Reveal(pip.RectTransform, InteractionStates.Selected.Name);
                    Label(option.transform, caption, width: 140f);
                    return option;
                });
            }, followsFocus: true);
            return root.gameObject;
        }

        private static GameObject Slider(bool range)
        {
            const float width = 240f;
            var root = Rect(range ? "Range Slider" : "Slider", null, width, 28f);
            var track = Box("Track", root, "Inset", width, 28f, 0f, ShapeKind.Capsule);
            Stretch(track.RectTransform);
            track.Rect = RectPlacement.Strip(6f);
            var bar = Box("Fill", root, "Accent", width, 28f, 0f, ShapeKind.Capsule);
            Stretch(bar.RectTransform);
            bar.Rect = RectPlacement.Strip(6f);
            bar.HitTest = ShapeHitTest.Rect;
            bar.RaycastTarget = true;
            var high = new CutLayer { Mode = CutMode.Cut, Angle = 0f, Progress = 0.6f };
            bar.Layers.Add(high);
            if (!range)
            {
                var value = Ranged(root, 0.6f);
                value.Track = track;
                value.Fill = bar;
                value.Gesture = new DragValueGesture { Area = bar.RectTransform };
                Show(value, ControlRoles.Fill, high.NodeId, CutProgress, 0f, 1f);
                Ride(value, Thumb(root, width, out var from, out var to), from, to);
                Names(value, "Value");
                Fades(root, value);
            }
            else
            {
                var low = new CutLayer { Mode = CutMode.Cut, Angle = 180f, Progress = 0.75f };
                bar.Layers.Add(low);
                UniRange End(float at, StateNodeId node, float zero, float one, string spoken)
                {
                    var thumb = Thumb(root, width, out var from, out var to);
                    var end = Ranged(thumb, at);
                    end.Fill = bar;
                    end.Gesture = new DragValueGesture { Area = bar.RectTransform };
                    Show(end, ControlRoles.Fill, node, CutProgress, zero, one);
                    Ride(end, thumb, from, to);
                    Names(end, spoken);
                    return end;
                }
                var start = End(0.25f, low.NodeId, 1f, 0f, "Minimum");
                var stop = End(0.6f, high.NodeId, 0f, 1f, "Maximum");
                start.Ceiling = stop;
                stop.Floor = start;
                var span = root.gameObject.AddComponent<UniRangeSpan>();
                span.Low = start;
                span.High = stop;
                span.Area = bar.RectTransform;
                Fades(root, start);
            }
            root.gameObject.AddComponent<RightToLeftMirror>();
            return root.gameObject;
        }

        /// <summary>
        /// Makes <paramref name="thumb"/> the handle <paramref name="range"/> moves from <paramref name="from"/> to
        /// <paramref name="to"/>, drawn with its outline, the ring keyboard focus lights and the halo.
        /// </summary>
        private static void Ride(UniRange range, UniShape thumb, RectPlacement from, RectPlacement to)
        {
            range.Handle = thumb;
            Show(range, ControlRoles.Handle, default, RectMember, from, to);
            thumb.RaycastTarget = false;
            Stroke(thumb, "Line");
            var ring = Stroke(thumb, "Focus", 2f, 1f, 0f);
            Lit(thumb, ring, InteractionStates.FocusVisible.Name, Color.white);
            Halo(thumb);
        }

        /// <summary>A knob a range rides, at the near end of its travel <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static UniShape Thumb(RectTransform root, float width, out RectPlacement from, out RectPlacement to)
        {
            const float size = 18f;
            var thumb = Box("Thumb", root, "Thumb", width, 28f, 0f, ShapeKind.Circle);
            thumb.Layers.Insert(0, Shadow(1f, 4f));
            Stretch(thumb.RectTransform);
            RectPlacement End(float side) => new()
            {
                anchorMin = new Vector2(side, 0.5f),
                anchorMax = new Vector2(side, 0.5f),
                pivot = new Vector2(0.5f, 0.5f),
                sizeDelta = new Vector2(size, size),
                anchoredPosition = new Vector2((0.5f - side) * size, 0f),
            };
            from = End(0f);
            to = End(1f);
            thumb.Rect = from;
            return thumb;
        }

        private static GameObject Stepper()
        {
            var root = Box("Stepper", null, "Inset", 132f, 36f);
            Stroke(root, "Line");
            var value = Ranged(root, 1f, 99f, 1f);
            value.Track = root;
            value.KeyAxis = ValueKeys.Both;
            Row(root, 0f);
            Respond(root, true);
            Fades(root);
            value.Decrement = Half(root.transform, "Decrease", false);
            var count = Label(root.transform, "1", 16f, Ink, HorizontalAlignment.Center, 60f, 36f);
            var readout = count.gameObject.AddComponent<UniValueLabel>();
            readout.Value = value;
            readout.From = 0f;
            readout.To = 99f;
            value.Increment = Half(root.transform, "Increase", true);
            return root.gameObject;
        }

        /// <summary>A stepper half: a button repeating while held, drawing its sign; its range stands it disabled at its end.</summary>
        private static UniButton Half(Transform parent, string name, bool far)
        {
            var half = Box(name, parent, null, 36f, 36f);
            var button = Repeater(half);
            Respond(half, false);
            Fades(half);
            var sign = Rect("Sign", half.transform, 14f, 14f);
            Line(sign, new Vector2(-0.4f, 0f), new Vector2(0.4f, 0f), 14f);
            if (far) Line(sign, new Vector2(0f, -0.4f), new Vector2(0f, 0.4f), 14f);
            button.Icon = sign.GetComponent<UniShape>();
            return button;
        }

        /// <summary>Makes <paramref name="target"/> a button that steps a range: no focus of its own, repeating while held.</summary>
        private static UniButton Repeater(Component target)
        {
            var button = Pressable(target, FocusMode.None);
            button.Press.Hold = PressHold.Repeat;
            return button;
        }

        private static GameObject Selector()
        {
            var root = Box("Selector", null, "Inset", 200f, 36f);
            Stroke(root, "Line");
            Choices(root, ChoiceReading.Radio, 2, choice =>
            {
                Respond(root);
                Fades(root);
                Grow(root, 0f, Vector4.zero);
                UniButton Arrow(string name, float degrees)
                {
                    var arrow = Box(name, root.transform, null, 36f, 36f);
                    var button = Pressable(arrow, FocusMode.None);
                    Respond(arrow, false);
                    Fades(arrow);
                    Chevron(arrow.transform, 14f, degrees).gameObject.AddComponent<RightToLeftMirror>();
                    return button;
                }
                choice.Previous = Arrow("Previous", 180f);
                var caption = Label(root.transform, "Normal", align: HorizontalAlignment.Center);
                Fills(caption);
                choice.Label = caption;
                choice.Next = Arrow("Next", 0f);
                foreach (var option in new[] { "Easy", "Normal", "Hard" }) choice.Items.Add(option);
            }, followsFocus: true);
            return root.gameObject;
        }

        /// <summary>
        /// A rating out of five stars: a range stepping in whole stars from none, a click on a star rates up to it and a
        /// click on the star that ends the rating clears it; each star lights while the drawn rating passes it, so the
        /// stars under a resting pointer preview the rating its click gives.
        /// </summary>
        private static GameObject Rating()
        {
            const int stars = 5;
            var root = Box("Rating", null, null, 150f, 26f, 4f);
            var rating = Ranged(root, 3f, stars, 1f);
            rating.Track = root;
            rating.Gesture = new PickValueGesture { MinIsNone = true };
            Row(root, 4f);
            Ring(root);
            Fades(root);
            for (var i = 0; i < stars; i++)
            {
                var star = SoftStar(Box("Star " + (i + 1), root.transform, "Inset", 26f, 26f, 0f, ShapeKind.Star));
                Stroke(star, "Line");
                var mark = Interact(star, FocusMode.None);
                mark.Sources.Add(new ValueStateSource { Value = rating, Stands = ValueStanding.Above, Number = i, State = InteractionStates.Selected.Name });
                Lit(star, Coat(star, "Accent", 0f), InteractionStates.Selected.Name, Color.white);
                Respond(star, false);
            }
            return root.gameObject;
        }

        private static GameObject ProgressBar()
        {
            var root = Box("Progress Bar", null, "Inset", 240f, 8f, 0f, ShapeKind.Capsule);
            var bar = Box("Fill", root.transform, "Accent", 240f, 8f, 0f, ShapeKind.Capsule);
            Stretch(bar.RectTransform);
            var cut = new CutLayer { Mode = CutMode.Cut, Angle = 0f, Progress = 0.4f };
            bar.Layers.Add(cut);
            Bind(Value(root.gameObject, bar, 0.4f), cut.NodeId, CutProgress, 0f, 1f);
            root.gameObject.AddComponent<RightToLeftMirror>();
            return root.gameObject;
        }

        /// <summary>
        /// A progress bar in five capsules: the root holds the value, and each cell's fill follows it with a cut running
        /// from its own start to its own end, so the cells fill one after another.
        /// </summary>
        private static GameObject SegmentedProgress()
        {
            const int cells = 5;
            const float width = 240f, gap = 4f, height = 8f, shown = 0.6f;
            var root = Box("Segmented Progress", null, null, width, height, 0f);
            Row(root, gap);
            var value = Value(root, shown);
            var cellWidth = (width - gap * (cells - 1)) / cells;
            for (var i = 0; i < cells; i++)
            {
                var cell = Box("Cell", root.transform, "Inset", cellWidth, height, 0f, ShapeKind.Capsule);
                var fill = Box("Fill", cell.transform, "Accent", cellWidth, height, 0f, ShapeKind.Capsule);
                Stretch(fill.RectTransform);
                var cut = new CutLayer { Mode = CutMode.Cut, Angle = 0f, Progress = Mathf.Clamp01(shown * cells - i) };
                fill.Layers.Add(cut);
                var follower = Value(fill, shown);
                follower.Source = new FollowValueSource { Leader = value };
                Bind(follower, cut.NodeId, CutProgress, (float)-i, (float)(cells - i));
            }
            root.gameObject.AddComponent<RightToLeftMirror>();
            return root.gameObject;
        }

        private static GameObject ProgressRing()
        {
            var root = Rect("Progress Ring", null, 64f, 64f);
            var groove = Box("Groove", root, "Inset", 64f, 64f, 0f, ShapeKind.Ring);
            Stretch(groove.RectTransform);
            groove.ShapeAs<PrimitiveShapeProvider>().Thickness = 0.14f;
            var arc = Box("Value", root, "Accent", 64f, 64f, 0f, ShapeKind.Arc);
            Stretch(arc.RectTransform);
            var primitive = arc.ShapeAs<PrimitiveShapeProvider>();
            primitive.Thickness = 0.14f;
            primitive.Start = 90f;
            primitive.End = 90f - 0.4f * 359.9f;
            primitive.Cap = EndCap.Round;
            var value = Value(root.gameObject, arc, 0.4f);
            Bind(value, default, ArcEnd, 90f, 90f - 359.9f);
            var percent = FillLabel(root, "40%", 14f);
            var readout = percent.gameObject.AddComponent<UniValueLabel>();
            readout.Value = value;
            readout.To = 100f;
            readout.Format = "{0:0}%";
            return root.gameObject;
        }

        private static GameObject Spinner()
        {
            var arc = Box("Spinner", null, "Accent", 32f, 32f, 0f, ShapeKind.Arc);
            var primitive = arc.ShapeAs<PrimitiveShapeProvider>();
            primitive.Thickness = 0.18f;
            primitive.Start = 90f;
            primitive.End = -150f;
            primitive.Cap = EndCap.Round;
            arc.gameObject.AddComponent<UniSpinner>();
            return arc.gameObject;
        }

        private static GameObject TextField()
        {
            var box = FieldBox("Text Field", null, 240f, 40f);
            FieldRow(box, 10f, 10f);
            Fills(FieldText(box.transform, "Enter text"));
            Refuses(box);
            return box.gameObject;
        }

        /// <summary>
        /// A field: its label over a text field and the message under it. The message shows the text's verdict, one set from
        /// code, or the required message of a required field left empty; the text field wears its own danger edge while the
        /// field holds Invalid on it.
        /// </summary>
        private static GameObject Field()
        {
            var root = Rect("Field", null, 240f, 88f);
            Column(root, 6f);
            var label = Label(root, "Label", 14f, InkDim, width: 240f, height: 20f);
            var box = TextField().GetComponent<UniTextField>();
            box.transform.SetParent(root, false);
            var message = ThemedText(Label(root, string.Empty, 14f, width: 240f, height: 18f), "Danger");
            message.name = "Message";
            root.gameObject.SetActive(false);
            var field = root.gameObject.AddComponent<UniField>();
            field.Input = box;
            field.Label = label;
            field.Message = message;
            field.RequiredMessage = "Required";
            root.gameObject.SetActive(true);
            return root.gameObject;
        }

        private static GameObject Dropdown()
        {
            var head = Box("Dropdown", null, "Raised", 200f, 40f);
            Stroke(head, "Line");
            var dropdown = Make<UniDropdown>(head, FocusMode.Navigable, out _);
            Respond(head);
            Fades(head);
            Grow(head, 8f, new Vector4(12f, 0f, 14f, 0f));
            dropdown.Placeholder = "Choose option";
            var caption = Label(head.transform, "", 15f, Ink, HorizontalAlignment.Start);
            Fills(caption);
            dropdown.Caption = caption;
            Chevron(head.transform, 12f, -90f);

            var host = Floats(Rect("List", head.transform, 200f, ListHeight));
            var content = Box("Content", host, "Surface", 200f, ListHeight);
            Stroke(content, "Line");
            content.RaycastTarget = true;
            content.gameObject.AddComponent<LightSideRectMask>();
            var column = Column(content, 2f, new Vector4(4f, 4f, 4f, 4f));
            column.Layout.Width = LayoutSize.Hug.WithMin(200f);
            column.Layout.Height = LayoutSize.Hug.WithMax(ListHeight);
            content.gameObject.AddComponent<UniScrollView>();
            var item = Box("Item", content.transform, null, 192f, 32f, 6f);
            var itemRow = Row(item, 8f);
            itemRow.Layout.Padding = new Vector4(10f, 4f, 10f, 4f);
            itemRow.Layout.Width = LayoutSize.Fill();
            itemRow.Layout.Height = LayoutSize.Hug.WithMin(32f);
            item.RaycastTarget = true;
            Fills(Label(item.transform, "", 15f, Ink, HorizontalAlignment.Start));
            item.gameObject.SetActive(false);
            ItemsControl<UniList>(content, item.RectTransform);
            Lit(item, Coat(item, "AccentSoft", 0f), InteractionStates.Selected.Name, Color.white);
            Respond(item);
            Fades(item);
            dropdown.List.Popup = PopupOn(host, content.RectTransform,
                new AnchoredPlacement { Side = PopupSide.Below, Align = PopupAlign.Start, Gap = 4f }, PopupKind.Auto);
            foreach (var option in new[] { "Option A", "Option B", "Option C" }) dropdown.Options.Add(new DropdownOption(option));
            dropdown.Value = 0;
            return head.gameObject;
        }

        private static GameObject Tabs()
        {
            var root = Rect("Tabs", null, 320f, 200f);
            var column = Column(root, 8f);
            column.Layout.Width = LayoutSize.Hug.WithMin(320f);
            column.Layout.Height = LayoutSize.Fixed;
            var strip = Box("Strip", root, "Inset", 320f, 36f);
            var pages = Rect("Pages", root, 320f, 156f);
            var stack = pages.gameObject.AddComponent<UniStack>();
            stack.Layout.Mode = LayoutMode.None;
            stack.Layout.Width = LayoutSize.Fill();
            stack.Layout.Height = LayoutSize.Fill();
            stack.History = false;
            for (var i = 0; i < 3; i++)
            {
                var page = Box("Page " + (i + 1), pages, "Surface", 320f, 156f);
                Stretch(page.RectTransform);
                FillLabel(page.transform, "Page " + (i + 1), 15f, InkDim);
                page.gameObject.SetActive(i == 0);
                if (i == 0) stack.Start = page.RectTransform;
            }
            Choices(strip, ChoiceReading.Tabs, 0, choice =>
            {
                Row(strip, 4f).Layout.Padding = new Vector4(4f, 4f, 4f, 4f);
                Views(new[] { "Tab 1", "Tab 2", "Tab 3" }, caption =>
                {
                    var tab = Box(caption, strip.transform, null, 100f, 28f, 6f);
                    tab.RaycastTarget = true;
                    Lit(tab, Coat(tab, "Raised", 0f), InteractionStates.Selected.Name, Color.white);
                    Respond(tab);
                    Fades(tab);
                    Grow(tab, 0f, new Vector4(10f, 2f, 10f, 2f), LayoutAlign.Center);
                    Label(tab.transform, caption, 14f, align: HorizontalAlignment.Center);
                    return tab;
                });
                choice.Source.Kind = new MemberSource(stack);
            });
            return root.gameObject;
        }

        private static GameObject Segmented()
        {
            const int count = 3;
            const float width = 240f;
            const float inset = 4f;
            var root = Box("Segmented Control", null, "Inset", width, 34f);
            Stroke(root, "Line");
            var segment = (width - 2f * inset) / count;
            RectPlacement Seat(int index) => new()
            {
                anchorMin = new Vector2((float)index / count, 0f),
                anchorMax = new Vector2((float)(index + 1) / count, 1f),
                pivot = new Vector2(0.5f, 0.5f),
                sizeDelta = new Vector2(-2f * inset / count, -2f * inset),
                anchoredPosition = new Vector2(inset - inset * (2f * index + 1f) / count, 0f),
            };
            Choices(root, ChoiceReading.Buttons, 0, choice =>
            {
                Ring(root);
                Fades(root);
                Grow(root, 0f, new Vector4(inset, inset, inset, inset));
                var plate = Box("Selection", root.transform, "Raised", width, 34f, 6f);
                Stretch(Floats(plate.RectTransform));
                plate.Rect = Seat(0);
                choice.Indicator = plate;
                Show(choice, ControlRoles.Indicator, default, RectMember, Seat(0), Seat(count - 1));
                var parts = Rect("Parts", root.transform, width - 2f * inset, 26f);
                EqualColumns(parts, count);
                Options(choice, parts);
                Views(new[] { "Option 1", "Option 2", "Option 3" }, caption =>
                {
                    var part = Box(caption, parts, null, segment, 26f, 6f);
                    Grow(part, 0f, new Vector4(10f, 4f, 10f, 4f), LayoutAlign.Center);
                    Option(part);
                    Label(part.transform, caption, 14f, align: HorizontalAlignment.Center);
                    return part;
                });
            }, followsFocus: true);
            return root.gameObject;
        }

        /// <summary>The lines the default list shows until a project writes its own.</summary>
        internal static readonly string[] ListLines =
        {
            "Inbox", "Starred", "Snoozed", "Sent", "Drafts", "Scheduled", "Archive", "Spam", "Trash", "Updates",
            "Promotions", "Social", "Forums", "Receipts", "Travel", "Work", "Family", "Notes",
        };

        private static GameObject ScrollView(string name, bool list)
        {
            var root = Rect(name, null, 280f, 320f);
            var view = Box("Viewport", root, "Surface", 268f, 320f);
            Stretch(view.RectTransform);
            view.RectTransform.offsetMax = new Vector2(-12f, 0f);
            view.RaycastTarget = true;
            view.gameObject.AddComponent<LightSideRectMask>();
            var column = Column(view, 6f, new Vector4(8f, 8f, 8f, 8f));
            column.Layout.Width = LayoutSize.Fixed;
            column.Layout.Height = LayoutSize.Fixed;
            var scroll = view.gameObject.AddComponent<UniScrollView>();
            var bar = Box("Scrollbar", root, "Inset", 8f, 320f, 0f, ShapeKind.Capsule);
            bar.RectTransform.anchorMin = new Vector2(1f, 0f);
            bar.RectTransform.anchorMax = Vector2.one;
            bar.RectTransform.pivot = new Vector2(1f, 0.5f);
            bar.RectTransform.sizeDelta = new Vector2(8f, 0f);
            bar.RectTransform.anchoredPosition = Vector2.zero;
            bar.RaycastTarget = true;
            var thumb = Box("Thumb", bar.transform, "Line", 8f, 40f, 0f, ShapeKind.Capsule);
            thumb.RectTransform.sizeDelta = Vector2.zero;
            Interact(thumb, FocusMode.None);
            Rule(thumb, new[] { InteractionStates.Hovered.Name }, thumb.Layer<FillLayer>().NodeId, PaintTint, Color.white * 1.3f, HoverSeconds);
            var scrollbar = bar.gameObject.AddComponent<UniScrollbar>();
            scrollbar.Thumb = thumb.RectTransform;
            scroll.VerticalScrollbar = scrollbar;
            if (list)
            {
                var item = Box("Item", view.transform, "Raised", 252f, 44f);
                var itemRow = Row(item, 0f);
                itemRow.Layout.Padding = new Vector4(12f, 6f, 12f, 6f);
                itemRow.Layout.Width = LayoutSize.Fill();
                itemRow.Layout.Height = LayoutSize.Hug.WithMin(44f);
                Fills(Label(item.transform, "Item", 15f, Ink, HorizontalAlignment.Start));
                item.RaycastTarget = true;
                item.gameObject.SetActive(false);
                var items = ItemsControl<UniList>(view, item.RectTransform).Items;
                RowLook(item);
                foreach (var line in ListLines) items.Add(line);
                return root.gameObject;
            }
            for (var i = 0; i < 8; i++)
            {
                var row = Box("Row " + (i + 1), view.transform, "Raised", 252f, 44f);
                row.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fill();
            }
            Interact(view);
            Ring(view);
            return root.gameObject;
        }

        private static GameObject Accordion()
        {
            var card = Box("Accordion", null, "Raised", 280f, 100f);
            Stroke(card, "Line");
            var root = card.RectTransform;
            Column(root, 0f);
            var header = Box("Header", root, null, 280f, 40f);
            var toggle = Toggleable(header);
            Respond(header);
            Fades(header);
            var headerRow = Row(header, 8f);
            headerRow.Layout.Padding = new Vector4(12f, 0f, 14f, 0f);
            headerRow.Layout.Width = LayoutSize.Fill();
            headerRow.Layout.Height = LayoutSize.Hug.WithMin(40f);
            toggle.Label = Label(header.transform, "Section", 15f, Ink, HorizontalAlignment.Start);
            Fills(toggle.Label);
            var disclosure = Rect("Disclosure", header.transform, 12f, 12f);
            foreach (var (degrees, open) in new[] { (-90f, false), (90f, true) })
            {
                var chevron = Chevron(disclosure, 12f, degrees);
                if (open) Reveal(chevron, InteractionStates.Selected.Name);
                else Conceal(chevron, InteractionStates.Selected.Name);
            }
            toggle.Value = true;
            var body = Box("Body", root, null, 280f, 100f, 0f);
            body.gameObject.AddComponent<LightSideRectMask>();
            var column = Column(body, 6f, new Vector4(12f, 12f, 12f, 12f));
            column.Layout.Width = LayoutSize.Fill();
            Wraps(Label(body.transform, "Content of the section.", 14f, InkDim, width: 256f));
            toggle.Expands = body.gameObject.AddComponent<UniCollapsible>();
            return root.gameObject;
        }

        private static GameObject Pager()
        {
            var root = Rect("Pager", null, 320f, 200f);
            var view = Box("Pages", root, "Surface", 320f, 180f);
            view.RectTransform.anchorMin = new Vector2(0f, 1f);
            view.RectTransform.anchorMax = Vector2.one;
            view.RectTransform.pivot = new Vector2(0.5f, 1f);
            view.RectTransform.sizeDelta = new Vector2(0f, 180f);
            view.RectTransform.anchoredPosition = Vector2.zero;
            view.RaycastTarget = true;
            view.gameObject.AddComponent<LightSideRectMask>();
            var row = view.gameObject.AddComponent<UniLayout>();
            row.Layout.Mode = LayoutMode.Row;
            row.Layout.Width = LayoutSize.Fixed;
            row.Layout.Height = LayoutSize.Fixed;
            var scroll = view.gameObject.AddComponent<UniScrollView>();
            scroll.Axes = LayoutAxes.Horizontal;
            scroll.Snap = ScrollSnap.Center;
            for (var i = 0; i < 3; i++)
            {
                var page = Box("Page " + (i + 1), view.transform, "Raised", 320f, 180f);
                FillLabel(page.transform, "Page " + (i + 1), 16f, InkDim);
            }
            var keys = Interact(view, FocusMode.Navigable);
            Ring(view);
            Fades(root, keys);
            var pager = view.gameObject.AddComponent<UniPager>();
            var dots = Rect("Dots", root, 60f, 8f);
            dots.anchorMin = dots.anchorMax = new Vector2(0.5f, 0f);
            dots.anchoredPosition = new Vector2(0f, 4f);
            var track = Box("Track", dots, "Inset", 60f, 8f, 0f, ShapeKind.Capsule);
            Stretch(track.RectTransform);
            var dot = Box("Dot", dots, "Accent", 60f, 8f, 0f, ShapeKind.Capsule);
            Stretch(dot.RectTransform);
            dot.Rect = RectPlacement.Centered(20f, 8f, new Vector2(-20f, 0f));
            var value = Value(dot, 0f, 2f);
            value.Source = new FollowValueSource { Leader = pager };
            Bind(value, default, RectMember, RectPlacement.Centered(20f, 8f, new Vector2(-20f, 0f)), RectPlacement.Centered(20f, 8f, new Vector2(20f, 0f)));
            return root.gameObject;
        }

        private static GameObject Tooltip()
        {
            var button = Button("Tooltip", "Hover me");
            var host = Floats(Rect("Tip", button.transform, 160f, 32f));
            var bubble = Box("Content", host, "Surface", 160f, 32f, 6f);
            Stroke(bubble, "Line");
            Grow(bubble, 0f, new Vector4(10f, 6f, 10f, 6f), LayoutAlign.Center);
            Label(bubble.transform, "A helpful hint", 14f, Ink, HorizontalAlignment.Center);
            var surface = PopupOn(host, bubble.RectTransform, new AnchoredPlacement { Side = PopupSide.Above, Gap = 6f },
                PopupKind.Hint, false);
            InvokerOn(button, surface, InvokerMode.Interest);
            return button.gameObject;
        }

        private static GameObject Popover()
        {
            var button = Button("Popover", "Open");
            var host = Floats(Rect("Popover", button.transform, 220f, 120f));
            var panel = Box("Content", host, "Surface", 220f, 120f);
            Stroke(panel, "Line");
            panel.RaycastTarget = true;
            Column(panel, 8f, new Vector4(12f, 12f, 12f, 12f));
            Wraps(Label(panel.transform, "Popover", 15f, Ink, width: 196f));
            Wraps(Label(panel.transform, "Anything goes here.", 14f, InkDim, width: 196f));
            var surface = PopupOn(host, panel.RectTransform, new AnchoredPlacement { Side = PopupSide.Below, Gap = 6f },
                PopupKind.Auto, false);
            InvokerOn(button, surface, InvokerMode.Click);
            return button.gameObject;
        }

        private static GameObject Dialog()
        {
            var host = Rect("Dialog", null, 360f, 180f);
            Stretch(host);
            var panel = Box("Content", host, "Surface", 360f, 180f, 12f);
            Stroke(panel, "Line");
            panel.RaycastTarget = true;
            Column(panel, 12f, new Vector4(20f, 20f, 20f, 20f));
            Wraps(Label(panel.transform, "Dialog title", 18f, Ink, width: 320f, height: 26f));
            Wraps(Label(panel.transform, "A message that asks for a decision.", 14f, InkDim, width: 320f));
            var actions = Rect("Actions", panel.transform, 320f, 40f);
            var row = Row(actions, 8f);
            row.Layout.AlignX = LayoutAlign.End;
            row.Layout.Width = LayoutSize.Fill();
            var surface = PopupOn(host, panel.RectTransform, new SlotPlacement(), PopupKind.Modal, scrim: true);
            Answers(Embedded("Cancel", "Cancel", actions, 100f, 36f), surface);
            var primary = Embedded("OK", "OK", actions, 100f, 36f);
            Answers(primary, surface);
            surface.InitialFocus = (RectTransform)primary.transform;
            return host.gameObject;
        }

        private static GameObject Sheet()
        {
            var host = Rect("Sheet", null, 400f, 240f);
            Stretch(host);
            var panel = Box("Content", host, "Surface", 400f, 240f, 16f);
            var corners = panel.ShapeAs<PrimitiveShapeProvider>();
            corners.UniformRadius = false;
            corners.CornerRadii = new Vector4(16f, 16f, 0f, 0f);
            Stroke(panel, "Line");
            panel.RaycastTarget = true;
            Column(panel, 10f, new Vector4(20f, 20f, 8f, 20f)).Layout.AlignX = LayoutAlign.Center;
            var grabber = Box("Handle", panel.transform, null, 64f, 20f, 4f);
            var bar = Box("Bar", grabber.transform, "Line", 40f, 5f, 0f, ShapeKind.Capsule);
            bar.RectTransform.anchorMin = bar.RectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            Pressable(grabber);
            Respond(grabber);
            Names(grabber, "Close");
            Wraps(Label(panel.transform, "Sheet", 18f, Ink, width: 360f, height: 26f));
            Wraps(Label(panel.transform, "Slides up from the bottom edge; drag it down to put it away.", 14f, InkDim, width: 360f));
            var surface = PopupOn(host, panel.RectTransform,
                new SlotPlacement { Slot = PopupSlot.Bottom, Margin = new Vector2(0f, 0f) }, PopupKind.Modal, scrim: true,
                slidesFrom: PopupSide.Below);
            surface.Swipe = new PopupSwipe();
            Answers(grabber, surface);
            return host.gameObject;
        }

        private static GameObject ContextMenu()
        {
            var area = Box("Context Menu", null, "Surface", 240f, 140f);
            Stroke(area, "Line");
            area.RaycastTarget = true;
            FillLabel(area.transform, "Right-click or hold", 14f, InkDim).WordWrap = true;
            var host = Rect("Menu", area.transform, 160f, 112f);
            var menu = Box("Content", host, "Raised", 160f, 112f);
            Stroke(menu, "Line");
            menu.RaycastTarget = true;
            Column(menu, 2f, new Vector4(4f, 4f, 4f, 4f)).Layout.Width = LayoutSize.Hug.WithMin(160f);
            var surface = PopupOn(host, menu.RectTransform, new AnchoredPlacement { Side = PopupSide.Below, Align = PopupAlign.Start, Gap = 0f },
                PopupKind.Auto);
            foreach (var caption in new[] { "Copy", "Paste", "Delete" })
            {
                var item = Box(caption, menu.transform, null, 152f, 32f, 6f);
                var itemButton = Pressable(item);
                var itemRow = Row(item, 0f);
                itemRow.Layout.Padding = new Vector4(10f, 4f, 10f, 4f);
                itemRow.Layout.Width = LayoutSize.Fill();
                itemRow.Layout.Height = LayoutSize.Hug.WithMin(32f);
                Respond(item);
                Fades(item);
                itemButton.Label = Label(item.transform, caption, 14f, Ink, HorizontalAlignment.Start);
                Fills(itemButton.Label);
                Answers(item, surface);
            }
            InvokerOn(area, surface, InvokerMode.Context);
            Interact(area);
            Ring(area);
            return area.gameObject;
        }

        /// <summary>
        /// The toast presenter: a column at the foot of whatever it is put in, the newest message last, on a neutral template
        /// and four tone variants that differ by the stripe at their start.
        /// </summary>
        private static GameObject Toasts()
        {
            var root = Rect("Toasts", null, 320f, 10f);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 24f);
            var column = Column(root, 8f);
            column.Layout.Width = LayoutSize.Fixed;
            root.gameObject.AddComponent<UniLayoutMotion>().Motion = LayoutMotion.Moving(Transition.Eased(0.2f, Ease.Emphasized));
            var messages = root.gameObject.AddComponent<UniMessages>();
            messages.NewestFirst = false;
            messages.Templates.Add(Toast(root, "Toast", null));
            messages.Templates.Add(Toast(root, "Info", "Accent"));
            messages.Templates.Add(Toast(root, "Success", "Success"));
            messages.Templates.Add(Toast(root, "Warning", "Warning"));
            messages.Templates.Add(Toast(root, "Error", "Danger"));
            return root.gameObject;
        }

        /// <summary>
        /// One toast template: icon, title over text, amount and one action in a raised bubble, a stripe of
        /// <paramref name="tone"/> at its start when it has one. The parts a message rarely fills stand hidden.
        /// </summary>
        private static UniPopup Toast(RectTransform root, string name, string tone)
        {
            var host = Rect(name, root, 320f, 48f);
            Column(host, 0f).Layout.Width = LayoutSize.Fill();
            var bubble = Box("Content", host, "Raised", 320f, 48f);
            Stroke(bubble, "Line");
            bubble.RaycastTarget = true;
            var row = Row(bubble, 10f);
            row.Layout.Padding = new Vector4(tone != null ? 10f : 14f, 8f, 8f, 8f);
            row.Layout.Width = LayoutSize.Fill();
            row.Layout.Height = LayoutSize.Hug.WithMin(48f);
            if (tone != null) Box("Tone", bubble.transform, tone, 4f, 28f, 2f, ShapeKind.Capsule);
            var icon = Rect("Icon", bubble.transform, 24f, 24f).gameObject.AddComponent<UniImage>();
            icon.gameObject.SetActive(false);
            var texts = Rect("Texts", bubble.transform, 200f, 22f);
            Column(texts, 2f).Layout.Width = LayoutSize.Fill();
            var title = Wraps(Label(texts, "Title", 15f, Ink, width: 200f));
            title.name = "Title";
            title.gameObject.SetActive(false);
            var text = Wraps(Label(texts, "Saved", 14f, Ink, width: 200f));
            text.name = "Text";
            var count = Label(bubble.transform, "×2", 14f, InkDim, HorizontalAlignment.End, 36f);
            count.name = "Count";
            count.gameObject.SetActive(false);
            var action = Embedded("Action", "Undo", bubble.transform, 64f, 32f).gameObject;
            var surface = PopupOn(host, bubble.RectTransform, new InPlacePlacement(), PopupKind.Manual, false);
            surface.Timeout = 4f;
            var view = host.gameObject.AddComponent<UniMessageView>();
            view.Title = title;
            view.Text = text;
            view.Icon = icon;
            view.Count = count;
            view.CountFormat = "×{0}";
            view.Action = (RectTransform)action.transform;
            action.SetActive(false);
            host.gameObject.SetActive(false);
            return surface;
        }

        /// <summary>
        /// The dialog presenter: one question at a time over a scrim, centered, with icon, title, text, an entry field for a
        /// message that asks for text, and a button per role — Cancel raised, the ordinary action accent, the destructive one
        /// danger. Escape closes it unanswered; focus moves in and comes back.
        /// </summary>
        private static GameObject MessageDialogs()
        {
            var root = Rect("Dialogs", null, 400f, 260f);
            Stretch(root);
            var messages = root.gameObject.AddComponent<UniMessages>();
            messages.Visible = 1;
            var host = Rect("Dialog", root, 400f, 260f);
            Stretch(host);
            var panel = Box("Content", host, "Surface", 360f, 180f, 12f);
            Stroke(panel, "Line");
            panel.RaycastTarget = true;
            Column(panel, 12f, new Vector4(20f, 20f, 20f, 20f));
            var head = Rect("Head", panel.transform, 320f, 26f);
            Row(head, 10f).Layout.Width = LayoutSize.Fill();
            var icon = Rect("Icon", head, 24f, 24f).gameObject.AddComponent<UniImage>();
            icon.gameObject.SetActive(false);
            var title = Wraps(Label(head, "Dialog title", 18f, Ink, width: 280f, height: 26f));
            title.name = "Title";
            var text = Wraps(Label(panel.transform, "A message that asks for a decision.", 14f, InkDim, width: 320f));
            text.name = "Text";
            var field = FieldBox("Field", panel.transform, 320f, 40f);
            FieldRow(field, 10f, 10f);
            Fills(FieldText(field.transform, "Enter text"));
            field.gameObject.SetActive(false);
            var actions = Rect("Actions", panel.transform, 320f, 40f);
            var row = Row(actions, 8f);
            row.Layout.AlignX = LayoutAlign.End;
            row.Layout.Width = LayoutSize.Fill();
            var cancel = Embedded("Cancel", "Cancel", actions, 100f, 36f).gameObject;
            var action = Filled(Embedded("Action", "OK", actions, 100f, 36f), "Accent").gameObject;
            var destructive = Filled(Embedded("Destructive", "Delete", actions, 100f, 36f), "Danger").gameObject;
            var surface = PopupOn(host, panel.RectTransform, new SlotPlacement(), PopupKind.Modal, scrim: true);
            var view = host.gameObject.AddComponent<UniMessageView>();
            view.Title = title;
            view.Text = text;
            view.Icon = icon;
            view.Field = field.RectTransform;
            view.Cancel = (RectTransform)cancel.transform;
            view.Action = (RectTransform)action.transform;
            view.Destructive = (RectTransform)destructive.transform;
            host.gameObject.SetActive(false);
            messages.Templates.Add(surface);
            return root.gameObject;
        }

        /// <summary>Fills <paramref name="button"/> and its edge with <paramref name="swatch"/> and writes its caption in the ink that stands on it.</summary>
        private static UniButton Filled(UniButton button, string swatch)
        {
            var shape = button.GetComponent<UniShape>();
            Themed(shape.Layer<FillLayer>().Paint, swatch);
            Themed(shape.Layer<StrokeLayer>().Paint, swatch);
            var caption = button.GetComponentInChildren<UniText>(true);
            caption.color = Color.white;
            ThemedText(caption, "OnAccent");
            return button;
        }

        private static GameObject Screens()
        {
            var root = Rect("Screens", null, 360f, 240f);
            var screens = root.gameObject.AddComponent<UniStack>();
            screens.Slides(transition: Transition.Eased(0.35f, Ease.EmphasizedOut));
            root.gameObject.AddComponent<LightSideRectMask>();
            RectTransform Screen(string name, string title, string text)
            {
                var host = Rect(name, root, 360f, 240f);
                Stretch(host);
                var box = host.gameObject.AddComponent<UniLayout>();
                box.Layout.Width = LayoutSize.Fill();
                box.Layout.Height = LayoutSize.Fill();
                var page = Box("Content", host, "Surface", 360f, 240f, 10f);
                Stretch(page.RectTransform);
                page.RaycastTarget = true;
                Column(page, 8f, new Vector4(20f, 20f, 20f, 20f)).Layout.Height = LayoutSize.Fixed;
                Label(page.transform, title, 18f, Ink, width: 320f, height: 26f);
                Wraps(Label(page.transform, text, 14f, InkDim, width: 320f));
                Rect("Spacer", page.transform, 320f, 0f).gameObject.AddComponent<UniLayout>().Layout.Height = LayoutSize.Fill();
                var actions = Row(Rect("Actions", page.transform, 320f, 40f), 8f);
                actions.Layout.Width = LayoutSize.Fixed;
                actions.Layout.AlignX = LayoutAlign.End;
                host.gameObject.SetActive(false);
                return host;
            }
            var home = Screen("Home", "Home", "Each screen slides in over the one before.");
            var details = Screen("Details", "Details", "Back slides it away again.");
            screens.Start = home;
            var push = InvokerOn(Embedded("Next", "Next", home.Find("Content/Actions")), null, InvokerMode.Navigate);
            push.Page = details;
            var back = InvokerOn(Embedded("Back", "Back", details.Find("Content/Actions")), null, InvokerMode.Navigate);
            back.Navigation = StackCommand.Back;
            var play = InvokerOn(Embedded("Play", "Play", home.Find("Content/Actions")), null, InvokerMode.Navigate);
            play.Page = Hud(root);
            return root.gameObject;
        }

        /// <summary>
        /// The HUD page of <paramref name="screens"/>: its page box arranges no children, so each child stays where its anchors
        /// put it, a score in the top left corner and a back button in the top right one.
        /// </summary>
        private static RectTransform Hud(RectTransform screens)
        {
            var page = Rect("HUD", screens, 360f, 240f);
            Stretch(page);
            var box = page.gameObject.AddComponent<UniLayout>();
            box.Layout.Width = LayoutSize.Fill();
            box.Layout.Height = LayoutSize.Fill();
            var score = Label(page, "Score 0", 18f, Ink, width: 140f, height: 26f);
            Pin((RectTransform)score.transform, new Vector2(0f, 1f), new Vector2(16f, -16f));
            var back = Embedded("Back", "Back", page, 100f, 36f);
            Pin((RectTransform)back.transform, new Vector2(1f, 1f), new Vector2(-16f, -16f));
            InvokerOn(back, null, InvokerMode.Navigate).Navigation = StackCommand.Back;
            page.gameObject.SetActive(false);
            return page;
        }

        private static void Pin(RectTransform rect, Vector2 corner, Vector2 offset)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = offset;
        }

        /// <summary>A translucent rounded panel that blurs the Canvas content behind it inside its rect.</summary>
        private static GameObject GlassPanel()
        {
            var panel = Box("Glass Panel", null, "Surface", 320f, 200f, 16f);
            panel.Layer<FillLayer>().Paint.Tint = Color.white.Alpha(0.55f);
            Stroke(panel, "Line", alpha: 0.8f);
            panel.gameObject.AddComponent<UniBackdrop>().Effects.Add(new BlurEffect { Radius = 8f });
            panel.gameObject.AddComponent<UniShapeMask>().ShowShape = true;
            return panel.gameObject;
        }

        private static GameObject ColorPicker()
        {
            var root = Box("Color Picker", null, "Surface", 240f, 362f, 10f);
            Stroke(root, "Line");
            root.RaycastTarget = true;
            var picker = root.gameObject.AddComponent<UniColorPicker>();

            var square = Rect("Square", root.transform, 216f, 160f);
            square.anchorMin = square.anchorMax = new Vector2(0.5f, 1f);
            square.pivot = new Vector2(0.5f, 1f);
            square.anchoredPosition = new Vector2(0f, -12f);
            var shade = Box("Shade", square, null, 216f, 160f, 6f);
            Stretch(shade.RectTransform);
            shade.Layer<FillLayer>().Paint = ShapePaint.Solid(Color.white);
            shade.Layers.Add(new FillLayer { Paint = ShapePaint.Linear(Color.white, Color.white.Alpha(0f), 0f) });
            shade.Layers.Add(new FillLayer { Paint = ShapePaint.Linear(Color.black.Alpha(0f), Color.black, 270f) });
            shade.HitTest = ShapeHitTest.Rect;
            shade.RaycastTarget = true;
            var saturation = Ranged(shade, 1f);
            saturation.Track = shade;
            var brightness = Value(shade, 1f);
            shade.gameObject.AddComponent<AccessibleElement>().Label = "Shade";
            saturation.Gesture = new DragValueGesture { Reading = DragReading.Both, Cross = brightness };
            var marker = Box("Marker", square, null, 16f, 16f, 0f, ShapeKind.Circle);
            marker.Layers.Insert(0, Shadow(0f, 3f));
            Stroke(marker, "Thumb", 2f, 0f);
            var markerRing = Stroke(marker, "Focus", 2f, 1f, 0f);
            StyleRouting.Answers(marker, saturation);
            Lit(marker, markerRing, InteractionStates.FocusVisible.Name, Color.white);
            Halo(marker);

            var hue = Box("Hue", root.transform, null, 216f, 14f, 7f);
            hue.RectTransform.anchorMin = hue.RectTransform.anchorMax = new Vector2(0.5f, 1f);
            hue.RectTransform.pivot = new Vector2(0.5f, 1f);
            hue.RectTransform.anchoredPosition = new Vector2(0f, -184f);
            var stops = new GradientStop[7];
            for (var i = 0; i < 7; i++) stops[i] = new GradientStop(i / 6f, Color.HSVToRGB(i / 6f % 1f, 1f, 1f));
            var spectrum = Paint.Default;
            spectrum.source.kind = PaintSourceKind.Gradient;
            spectrum.source.gradient = new LightSide.Gradient(stops, GradientInterpolation.Linear);
            spectrum.projection.kind = PaintProjectionKind.Linear;
            spectrum.projection.angle = 0f;
            spectrum.projection.scale = 1f;
            hue.Layer<FillLayer>().Paint.Paint = spectrum;
            hue.HitTest = ShapeHitTest.Rect;
            hue.RaycastTarget = true;
            var hueValue = Ranged(hue, 0f);
            hueValue.Track = hue;
            hueValue.Gesture = new DragValueGesture();
            Ride(hueValue, Thumb(hue.RectTransform, 216f, out var hueFrom, out var hueTo), hueFrom, hueTo);
            Names(hueValue, "Hue");

            UniSwatches SwatchRow(string name, float top)
            {
                var row = Rect(name, root.transform, 216f, 22f);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -top);
                row.gameObject.SetActive(false);
                var marks = row.gameObject.AddComponent<UniShapeInstances>();
                var primitive = marks.ShapeAs<PrimitiveShapeProvider>();
                primitive.Kind = ShapeKind.RoundedRect;
                primitive.Radius = 5f;
                primitive.Smoothing = Smoothing;
                marks.Layer<FillLayer>().Paint = ShapePaint.Solid(Color.white);
                Stroke(marks, "Line");
                marks.RaycastTarget = true;
                marks.Travel = 0f;
                marks.HoveredTint = new Color(0.88f, 0.88f, 0.88f, 1f);
                marks.PressedTint = new Color(0.72f, 0.72f, 0.72f, 1f);
                var cursor = Box("Cursor", row, null, 22f, 22f, 6f);
                Stroke(cursor, "Focus", 2f, 1f);
                cursor.gameObject.SetActive(false);
                var swatches = row.gameObject.AddComponent<UniSwatches>();
                var authored = new SerializedObject(swatches);
                authored.FindProperty("marks").objectReferenceValue = marks;
                authored.FindProperty("cursor").objectReferenceValue = cursor.RectTransform;
                authored.ApplyModifiedPropertiesWithoutUndo();
                row.gameObject.SetActive(true);
                return swatches;
            }
            var presetSwatches = SwatchRow("Presets", 210f);
            var recentSwatches = SwatchRow("Recent", 242f);

            var swatch = Box("Swatch", root.transform, null, 40f, 40f, 6f);
            swatch.RectTransform.anchorMin = swatch.RectTransform.anchorMax = new Vector2(0f, 0f);
            swatch.RectTransform.pivot = new Vector2(0f, 0f);
            swatch.RectTransform.anchoredPosition = new Vector2(12f, 12f);
            swatch.Layer<FillLayer>().Paint = ShapePaint.Solid(Color.white);
            var hexBox = FieldBox("Hex", root.transform, 164f, 40f);
            hexBox.RectTransform.anchorMin = hexBox.RectTransform.anchorMax = hexBox.RectTransform.pivot = new Vector2(0f, 0f);
            hexBox.RectTransform.anchoredPosition = new Vector2(64f, 12f);
            var hexField = FieldText(hexBox.transform, "#RRGGBB");
            Stretch((RectTransform)hexField.transform, 10f);
            hexField.Behaviors.Add(new SelectAllOnFocusBehavior());
            var hex = hexField.GetComponent<UniText>();
            hex.Text = "#FF0000";

            picker.Hue = hueValue;
            picker.Saturation = saturation;
            picker.Brightness = brightness;
            picker.HueShape = shade;
            Fades(root);
            picker.Marker = marker.RectTransform;
            picker.Swatch = swatch;
            picker.Hex = hex;
            picker.PresetSwatches = presetSwatches;
            picker.RecentSwatches = recentSwatches;
            foreach (var preset in new[] { "FF5A5F", "FFB400", "FFE45C", "3DDC84", "2EC4B6", "4D8DFF", "8E7CFF", "EEF0F4" })
                picker.Presets.Add(Hex(preset));
            picker.Value = Color.red;
            return root.gameObject;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }
    }
}
