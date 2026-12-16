using System;
using System.Linq;
using LightSide;
using UnityEditor;
using UnityEngine;

namespace UniGUIDefaults
{
    /// <summary>The app-UI defaults: fields, pickers, menus, data views and charts.</summary>
    public static partial class DefaultsBuilder
    {
        private const string HoldsText = ClearAffordanceDecorator.HoldsTextState;
        private const string Revealed = RevealToggleBehavior.RevealedState;

        private static void AppSlots(Action<string, string, Func<GameObject>> save)
        {
            save("searchField", "Search Field", SearchField);
            save("passwordField", "Password Field", PasswordField);
            save("textArea", "Text Area", TextArea);
            save("numberField", "Number Field", NumberField);
            save("tagInput", "Tag Input", TagInput);
            save("comboBox", "Combo Box", ComboBox);
            save("multiDropdown", "Multi-Select Dropdown", MultiDropdown);
            save("chip", "Chip", Chip);
            DateSlots(save);
            save("joystick", "Joystick", Joystick);
            save("cooldown", "Cooldown", Cooldown);
            save("badge", "Badge", Badge);
            save("splitView", "Split View", SplitView);
            save("tree", "Tree", Tree);
            save("table", "Table", Table);
            save("menu", "Menu", Menu);
            save("menuBar", "Menu Bar", MenuBar);
            save("barChart", "Bar Chart", BarChart);
            save("lineChart", "Line Chart", LineChart);
            save("pieChart", "Pie Chart", PieChart);
            save("radarChart", "Radar Chart", RadarChart);
        }

        // ------------------------------------------------------------------ fields

        /// <summary>
        /// A text field's box: the inset, its edge, the focus ring lit while the text inside edits, and the fade while
        /// disabled; it stays inactive until <see cref="FieldText"/> gives the field its text.
        /// </summary>
        private static UniShape FieldBox(string name, Transform parent, float width, float height)
        {
            var box = Box(name, parent, "Inset", width, height);
            box.gameObject.SetActive(false);
            box.gameObject.AddComponent<UniTextField>();
            return FieldLook(box);
        }

        /// <summary>Gives <paramref name="box"/> a field's line, focus ring, fade and focus-within state; an interactive control on it already is kept.</summary>
        private static UniShape FieldLook(UniShape box)
        {
            Stroke(box, "Line");
            var interactable = Interact(box, FocusMode.None);
            Lit(box, Stroke(box, "Focus", 2f, 1f, 0f), InteractionStates.Focused.Name, Color.white);
            Fades(box);
            interactable.Sources.Add(new FocusWithinStateSource());
            return box;
        }

        private static void Refuses(UniShape box) => Lit(box, Stroke(box, "Danger", 2f, 1f, 0f), InteractionStateNames.Invalid, Color.white);

        /// <summary>The editable text of a field with its placeholder; one line unless <paramref name="multiline"/>.</summary>
        private static UniTextEditable FieldText(Transform parent, string hint, bool multiline = false)
        {
            var editable = UniTextSettings.EditableTextPrefab;
            if (editable == null) throw new InvalidOperationException("UniText's editable text prefab slot is empty.");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(editable, parent);
            go.name = "Text";
            var text = go.GetComponent<UniText>();
            text.FontSize = 15f;
            text.FollowTextScale = true;
            text.color = Ink;
            text.VerticalAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Middle;
            text.WordWrap = multiline;
            ThemedText(text, "Ink");
            var field = go.GetComponent<UniTextEditable>();
            text.Text = string.Empty;
            var placeholder = Label(go.transform, hint, 15f, InkDim);
            placeholder.VerticalAlignment = text.VerticalAlignment;
            placeholder.WordWrap = multiline;
            Stretch((RectTransform)placeholder.transform);
            field.Behaviors.Add(new PlaceholderDecorator { Target = placeholder });
            if (!multiline) field.Behaviors.Add(new SingleLineBehavior());
            field.Behaviors.Add(new DefocusOnCancelBehavior());
            if (parent.TryGetComponent<UniTextField>(out var box))
            {
                box.Text = field;
                box.gameObject.SetActive(true);
            }
            return field;
        }

        /// <summary>Keeps a text in a row at the width its rect was authored at, rather than the width of its content.</summary>
        private static UniText Sized(UniText text)
        {
            text.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fixed;
            return text;
        }

        /// <summary>A row inside a field's box, padded at its two ends, as tall as its text needs and never less than the box.</summary>
        private static void FieldRow(UniShape box, float left, float right, float gap = 8f)
        {
            var row = Row(box, gap);
            row.Layout.Width = LayoutSize.Fixed;
            row.Layout.Height = LayoutSize.Hug.WithMin(box.RectTransform.sizeDelta.y);
            row.Layout.Padding = new Vector4(left, 0f, right, 0f);
        }

        private static GameObject SearchField()
        {
            var box = FieldBox("Search Field", null, 240f, 40f);
            FieldRow(box, 12f, 8f);
            var lens = Rect("Search Icon", box.transform, 16f, 16f);
            var glass = Box("Glass", lens, null, 11f, 11f, 0f, ShapeKind.Circle);
            glass.RectTransform.anchoredPosition = new Vector2(-1.5f, 1.5f);
            Stroke(glass, "InkDim", 1.75f, -1f);
            Line(lens, new Vector2(0.18f, -0.18f), new Vector2(0.42f, -0.42f), 16f, "InkDim");
            var field = FieldText(box.transform, "Search");
            Fills(field);

            var clear = Box("Clear", box.transform, null, 20f, 20f, 0f, ShapeKind.Circle);
            var affordance = Interact(clear, FocusMode.None);
            var tokens = UniValuesSettings.Instance;
            StateLayer(clear, (new[] { HoldsText, InteractionStates.Pressed.Name }, tokens.StatePressed),
                (new[] { HoldsText, InteractionStates.Hovered.Name }, tokens.StateHover));
            Reveal(Cross(clear.transform, 12f), HoldsText);
            field.Behaviors.Add(new ClearAffordanceDecorator { Affordance = affordance, ClearsOnCancel = true });
            Refuses(box);
            return box.gameObject;
        }

        private static GameObject PasswordField()
        {
            var box = FieldBox("Password Field", null, 240f, 40f);
            FieldRow(box, 12f, 6f);
            var field = FieldText(box.transform, "Password");
            field.Behaviors.Add(new PasswordBehavior());
            Fills(field);
            Refuses(box);

            var eye = Box("Reveal", box.transform, null, 28f, 28f, 6f);
            Names(eye, "Show password");
            var toggle = Interact(eye);
            Respond(eye);
            Eye(eye.transform);
            var slash = Rect("Slash", eye.transform, 20f, 20f);
            Line(slash, new Vector2(-0.38f, 0.38f), new Vector2(0.38f, -0.38f), 20f, "InkDim");
            Reveal(slash, Revealed);
            field.Behaviors.Add(new RevealToggleBehavior { Affordance = toggle });
            return box.gameObject;
        }

        /// <summary>
        /// An eye: two lids arcing from one pointed corner to the other round an iris — the glyph of a reveal
        /// toggle, struck through while the text shows.
        /// </summary>
        private static RectTransform Eye(Transform parent)
        {
            var eye = Rect("Eye", parent, 20f, 20f);
            foreach (var lower in new[] { false, true })
            {
                var lid = Box(lower ? "Lower Lid" : "Upper Lid", eye, "InkDim", LidRadius * 2f, LidRadius * 2f, 0f, ShapeKind.Arc);
                lid.RectTransform.anchoredPosition = new Vector2(0f, lower ? LidDrop : -LidDrop);
                var arc = lid.ShapeAs<PrimitiveShapeProvider>();
                arc.Thickness = LidThickness;
                arc.Start = lower ? 180f + LidCorner : LidCorner;
                arc.End = lower ? 360f - LidCorner : 180f - LidCorner;
                arc.Cap = EndCap.Round;
            }
            Box("Iris", eye, "InkDim", 6f, 6f, 0f, ShapeKind.Circle);
            return eye;
        }

        /// <summary>
        /// The outer radius and band of the circles the lids are cut from, how far each circle's center stands past
        /// the eye's middle, and the angle off the horizontal where a lid ends, which puts both lids' center lines
        /// through the corners 8 units either side of the middle.
        /// </summary>
        private const float LidRadius = 10f;

        private const float LidThickness = 0.15f;
        private const float LidDrop = 4.64f;
        private const float LidCorner = 30.1f;

        private static GameObject TextArea()
        {
            var box = FieldBox("Text Area", null, 240f, 110f);
            var field = FieldText(box.transform, "Write something", true);
            Stretch((RectTransform)field.transform, 10f);
            Refuses(box);
            return box.gameObject;
        }

        /// <summary>
        /// A number field: a label that scrubs the number when dragged, the typed number in a box, and two arrows that
        /// step it, all moving one value whose domain and step bound what is typed.
        /// </summary>
        private static GameObject NumberField()
        {
            var root = Box("Number Field", null, null, 220f, 36f, 4f);
            var value = Ranged(root, 50f, 100f, 1f, FocusMode.None);
            value.Track = root;
            value.KeyAxis = ValueKeys.None;
            Row(root, 8f);

            var scrub = Box("Label", root.transform, null, 64f, 36f, 4f);
            Interact(scrub, FocusMode.None);
            Respond(scrub, false);
            Grow(scrub, 0f, new Vector4(4f, 0f, 4f, 0f));
            Label(scrub.transform, "Amount", 14f, InkDim, HorizontalAlignment.Start, 64f, 36f);

            var box = FieldBox("Field", root.transform, 140f, 36f);
            FieldRow(box, 10f, 30f);
            var field = FieldText(box.transform, string.Empty);
            Fills(field);
            field.Behaviors.Add(new DecimalFilter { AllowNegative = true });
            field.Behaviors.Add(new SelectAllOnFocusBehavior());
            field.Behaviors.Add(new NumberEntryBehavior { Value = value, Format = "0.##" });
            field.gameObject.AddComponent<AccessibleElement>().Label = "Amount";

            var arrows = Rect("Arrows", root.transform, 26f, 36f);
            arrows.gameObject.AddComponent<UniLayout>().Layout.IgnoreLayout = true;
            arrows.anchorMin = new Vector2(1f, 0f);
            arrows.anchorMax = Vector2.one;
            arrows.pivot = new Vector2(1f, 0.5f);
            arrows.sizeDelta = new Vector2(26f, -4f);
            arrows.anchoredPosition = new Vector2(-2f, 0f);
            UniButton Arrow(string name, float degrees, bool far)
            {
                var arrow = Box(name, arrows, null, 26f, 16f, 4f);
                arrow.RectTransform.anchorMin = new Vector2(0f, far ? 0.5f : 0f);
                arrow.RectTransform.anchorMax = new Vector2(1f, far ? 1f : 0.5f);
                arrow.RectTransform.sizeDelta = Vector2.zero;
                arrow.RectTransform.anchoredPosition = Vector2.zero;
                var button = Repeater(arrow);
                Respond(arrow, false);
                Fades(arrow);
                button.Icon = Chevron(arrow.transform, 10f, degrees).GetComponent<UniShape>();
                return button;
            }
            value.Increment = Arrow("Increase", 90f, true);
            value.Decrement = Arrow("Decrease", -90f, false);
            value.Gesture = new ScrubValueGesture
            {
                Part = scrub.RectTransform,
            };
            return root.gameObject;
        }

        private static RectTransform TagChip(Transform parent, string caption)
        {
            var pill = Box("Tag", parent, "AccentSoft", 60f, 26f, 0f, ShapeKind.Capsule);
            var row = Row(pill, 2f);
            row.Layout.Padding = new Vector4(10f, 0f, 4f, 0f);
            Label(pill.transform, caption, 14f, Ink, HorizontalAlignment.Start, 40f, 20f);
            var remove = Box("Remove", pill.transform, null, 18f, 18f, 0f, ShapeKind.Circle);
            Interact(remove, FocusMode.None);
            Respond(remove, false);
            Cross(remove.transform, 10f);
            return (RectTransform)pill.transform;
        }

        /// <summary>The field box of tags: the tag template and the field in one wrapping row, the field after every tag.</summary>
        private static GameObject TagInput()
        {
            var box = Box("Tag Input", null, "Inset", 280f, 40f);
            var flow = Row(box, 6f);
            flow.Layout.Wrap = true;
            flow.Layout.Width = LayoutSize.Fixed;
            flow.Layout.Height = LayoutSize.Hug.WithMin(40f);
            flow.Layout.Padding = new Vector4(8f, 6f, 8f, 6f);
            var template = TagChip(box.transform, "tag");
            template.gameObject.SetActive(false);
            var field = FieldText(box.transform, "Add a tag");
            var fills = Fills(field);
            fills.Layout.Width = LayoutSize.Fill().WithMin(80f);
            fills.Layout.Order = int.MaxValue;
            field.Behaviors.Add(new TagEntryBehavior());
            var input = ItemsControl<UniTagInput>(box, (RectTransform)template.transform);
            input.Background = box;
            input.Field = field;
            FieldLook(box);
            Refuses(box);
            input.Items.Add("design");
            input.Items.Add("ui");
            return box.gameObject;
        }

        // ------------------------------------------------------------------ choices

        /// <summary>The dropdown with a check box in each row, choosing any number of options and staying open between picks.</summary>
        private static GameObject MultiDropdown()
        {
            var head = Dropdown();
            head.name = "Multi-Select Dropdown";
            var dropdown = head.GetComponent<UniDropdown>();
            dropdown.Selection.Mode = KeySelectionMode.Toggle;
            dropdown.Selection.Clear();
            dropdown.Placeholder = "Choose options";
            var item = head.transform.Find("List/Content/Item");
            var box = Box("Box", item, "Inset", 16f, 16f, 4f);
            box.transform.SetAsFirstSibling();
            Stroke(box, "Line");
            Lit(box, Coat(box, "Accent", 0f), InteractionStates.Selected.Name, Color.white);
            Reveal(Check(box.transform, 13f), InteractionStates.Selected.Name);
            return head;
        }

        private static GameObject Chip()
        {
            var chip = Box("Chip", null, "Raised", 80f, 30f, 0f, ShapeKind.Capsule);
            Stroke(chip, "Line");
            var toggle = Toggleable(chip);
            Lit(chip, Coat(chip, "AccentSoft", 0f), InteractionStates.Selected.Name, Color.white);
            Lit(chip, Stroke(chip, "Accent", 1f, -1f, 0f), InteractionStates.Selected.Name, Color.white);
            Respond(chip);
            Fades(chip);
            var row = Row(chip, 0f);
            row.Layout.Padding = new Vector4(14f, 5f, 14f, 5f);
            var mark = Rect("Mark", chip.transform, 18f, 14f);
            Row(mark, 0f);
            mark.gameObject.AddComponent<LightSideRectMask>();
            var check = Rect("Check", mark, 14f, 14f);
            var checkLayout = check.gameObject.AddComponent<UniLayout>();
            checkLayout.Layout.Width = LayoutSize.Fixed;
            checkLayout.Layout.Height = LayoutSize.Fixed;
            checkLayout.Layout.Margin = new Vector4(0f, 0f, 4f, 0f);
            Line(check, new Vector2(-0.32f, 0.02f), new Vector2(-0.09f, -0.25f), 14f, "Accent");
            Line(check, new Vector2(-0.09f, -0.25f), new Vector2(0.33f, 0.26f), 14f, "Accent");
            Reveal(check, InteractionStates.Selected.Name);
            var collapsible = mark.gameObject.AddComponent<UniCollapsible>();
            collapsible.Axes = LayoutAxes.Horizontal;
            collapsible.Expanded = false;
            toggle.Label = Label(chip.transform, "Chip", 14f, Ink, HorizontalAlignment.Start, 40f, 20f);
            toggle.Expands = collapsible;
            return chip.gameObject;
        }

        // ------------------------------------------------------------------ game and status

        private static GameObject Joystick()
        {
            var root = Rect("Joystick", null, 140f, 140f);
            var pad = Box("Base", root, "Inset", 140f, 140f, 0f, ShapeKind.Circle);
            Stretch(pad.RectTransform);
            Stroke(pad, "Line");
            pad.RaycastTarget = true;
            var knob = Box("Knob", pad.transform, "Thumb", 56f, 56f, 0f, ShapeKind.Circle);
            knob.Layers.Insert(0, Shadow(2f, 6f));
            UniShapeValue Axis()
            {
                var axis = root.gameObject.AddComponent<UniShapeValue>();
                axis.Shape = pad;
                axis.Min = -1f;
                axis.Max = 1f;
                axis.SnapTo(0f);
                axis.TravelSeconds = 0.28f;
                return axis;
            }
            var stick = root.gameObject.AddComponent<UniJoystick>();
            stick.Horizontal = Axis();
            stick.Vertical = Axis();
            stick.Knob = knob.RectTransform;
            stick.Range = 42f;
            return root.gameObject;
        }

        /// <summary>An ability button whose veil sweeps away clockwise while it comes back after a spend.</summary>
        private static GameObject Cooldown()
        {
            var button = Box("Cooldown", null, "Raised", 64f, 64f, 14f);
            Stroke(button, "Line");
            Names(button, "Ability");
            Interact(button);
            Respond(button);
            Fades(button);
            SoftStar(Box("Icon", button.transform, "Accent", 30f, 30f, 0f, ShapeKind.Star));
            var veil = Box("Veil", button.transform, "Scrim", 64f, 64f, 14f);
            Stretch(veil.RectTransform);
            var sweep = new CutLayer { Mode = CutMode.Pie, Progress = 1f, Angle = 90f, Counterclockwise = true };
            veil.Layers.Add(sweep);
            var shown = button.gameObject.AddComponent<UniShapeValue>();
            shown.Shape = veil;
            shown.SnapTo(1f);
            Bind(shown, sweep.NodeId, CutProgress, 1f, 0f);
            var cooldown = button.gameObject.AddComponent<UniCooldown>();
            cooldown.Seconds = 2.5f;
            cooldown.Value = shown;
            return button.gameObject;
        }

        private static GameObject Badge()
        {
            var badge = Box("Badge", null, "Danger", 22f, 20f, 0f, ShapeKind.Capsule);
            var row = Row(badge, 0f);
            row.Layout.Width = LayoutSize.Hug.WithMin(20f);
            row.Layout.Height = LayoutSize.Hug.WithMin(20f);
            row.Layout.AlignX = LayoutAlign.Center;
            row.Layout.Padding = new Vector4(6f, 0f, 6f, 0f);
            var count = Label(badge.transform, "3", 14f, Color.white, HorizontalAlignment.Center, 10f, 20f);
            ThemedText(count, "OnAccent");
            return badge.gameObject;
        }

        // ------------------------------------------------------------------ containers

        // ------------------------------------------------------------------ menus

        /// <summary>A menu popup hosted at <paramref name="parent"/>: a raised column of rows, closed until something opens it.</summary>
        private static (UniPopup surface, RectTransform content) MenuSurface(string name, Transform parent, float width,
            PopupPlacement placement)
        {
            var host = Floats(Rect(name, parent, width, 10f));
            var menu = Box("Content", host, "Raised", width, 10f);
            Stroke(menu, "Line");
            menu.Layers.Insert(0, Shadow(4f, 12f));
            menu.RaycastTarget = true;
            var column = Column(menu, 2f, new Vector4(4f, 4f, 4f, 4f));
            column.Layout.Width = LayoutSize.Hug.WithMin(width);
            column.Layout.Height = LayoutSize.Hug;
            var surface = PopupOn(host, menu.RectTransform, placement, PopupKind.Auto);
            return (surface, menu.RectTransform);
        }

        /// <summary>A menu row: its caption, its shortcut shown at its end, and the menu row component that runs the shortcut and closes the menus on activation.</summary>
        private static UniMenuItem MenuRow(Transform menu, float width, string caption, MenuShortcut shortcut = default,
            System.Func<Component, Interactable> control = null)
        {
            var row = Box(caption, menu, null, width - 8f, 30f, 6f);
            if (control != null) control(row);
            else Interact(row);
            var layout = Row(row, 12f);
            layout.Layout.Padding = new Vector4(30f, 4f, 10f, 4f);
            layout.Layout.Width = LayoutSize.Fill();
            layout.Layout.Height = LayoutSize.Hug.WithMin(30f);
            Respond(row);
            Fades(row);
            Fills(Label(row.transform, caption, 14f, Ink, HorizontalAlignment.Start));
            var item = row.gameObject.AddComponent<UniMenuItem>();
            if (!shortcut.IsSet) return item;
            var keys = Label(row.transform, shortcut.ToString(), 14f, InkDim, HorizontalAlignment.End);
            keys.name = "Shortcut";
            item.ShortcutLabel = keys;
            item.Shortcut = shortcut;
            return item;
        }

        private static void Separator(Transform menu, float width)
        {
            var gap = Rect("Separator", menu, width - 8f, 9f);
            Fills(gap);
            var line = Box("Line", gap, "Line", width - 24f, 1f, 0f);
            line.RectTransform.anchorMin = new Vector2(0f, 0.5f);
            line.RectTransform.anchorMax = new Vector2(1f, 0.5f);
            line.RectTransform.sizeDelta = new Vector2(-16f, 1f);
            line.RectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>A row that turns on and off: the tick before its caption shows while it is on.</summary>
        private static UniToggle CheckRow(Transform menu, float width, string caption, bool on, MenuShortcut shortcut = default)
        {
            var row = MenuRow(menu, width, caption, shortcut, target => Toggleable(target));
            var tick = Check(row.transform, 14f);
            tick.anchorMin = tick.anchorMax = new Vector2(0f, 0.5f);
            tick.anchoredPosition = new Vector2(15f, 0f);
            Floats(tick);
            foreach (var part in tick.GetComponentsInChildren<UniShape>(true))
            foreach (var fill in part.Layers.OfType<FillLayer>())
                Themed(fill.Paint, "Ink");
            Reveal(tick, InteractionStates.Selected.Name);
            var toggle = row.GetComponent<UniToggle>();
            toggle.Value = on;
            return toggle;
        }

        /// <summary>A row opening a submenu beside itself, with the chevron pointing into it.</summary>
        private static RectTransform SubmenuRow(Transform menu, float width, string caption, out UniMenuItem row)
        {
            row = MenuRow(menu, width, caption);
            var shape = row.GetComponent<UniShape>();
            Lit(shape, Coat(shape, "AccentSoft", 0f), InteractionStateNames.Expanded, Color.white);
            row.GetComponent<ILayoutHost>().Layout.Padding = new Vector4(30f, 4f, 28f, 4f);
            var chevron = Chevron(row.transform, 10f, 0f);
            chevron.anchorMin = chevron.anchorMax = new Vector2(1f, 0.5f);
            chevron.anchoredPosition = new Vector2(-14f, 0f);
            Floats(chevron);
            return (RectTransform)row.transform;
        }

        /// <summary>The rows of a menu: actions with their shortcuts, a checkable row, a separator and a submenu.</summary>
        private static void MenuRows(RectTransform menu, float width, string[] actions, MenuShortcut[] shortcuts, bool submenu)
        {
            for (var i = 0; i < actions.Length; i++)
            {
                MenuRow(menu, width, actions[i], shortcuts[i], target => Pressable(target));
            }
            Separator(menu, width);
            CheckRow(menu, width, "Show Grid", true,
                submenu ? new MenuShortcut(KeyCode.G, ShortcutModifiers.Primary | ShortcutModifiers.Shift) : default);
            CheckRow(menu, width, "Snap", false);
            if (!submenu) return;
            Separator(menu, width);
            var at = SubmenuRow(menu, width, "Export", out var opener);
            var (surface, content) = MenuSurface("Submenu", at, width,
                new AnchoredPlacement { Side = PopupSide.Right, Align = PopupAlign.End, Gap = 2f });
            foreach (var format in new[] { "PNG", "SVG", "PDF" }) MenuRow(content, width, format, default, target => Pressable(target));
            opener.gameObject.AddComponent<UniInvoker>().Invoker.Popup = surface;
        }

        /// <summary>A menu button: a menu bar of one title opening its menu below it, whose shortcuts run while the button is on screen.</summary>
        private static GameObject Menu()
        {
            const float width = 200f;
            var button = Box("Menu", null, "Raised", 140f, 40f);
            Stroke(button, "Line");
            Interact(button);
            Lit(button, Coat(button, "AccentSoft", 0f), InteractionStateNames.Expanded, Color.white);
            Respond(button);
            Fades(button);
            FillLabel(button.transform, "Menu");
            button.gameObject.AddComponent<UniMenuBar>();
            var title = button.gameObject.AddComponent<UniMenuItem>();
            var (surface, content) = MenuSurface("Menu", button.transform, width,
                new AnchoredPlacement { Side = PopupSide.Below, Align = PopupAlign.Start, Gap = 4f });
            MenuRows(content, width, new[] { "Cut", "Copy", "Paste" },
                new[] { Keys(KeyCode.X), Keys(KeyCode.C), Keys(KeyCode.V) }, true);
            title.gameObject.AddComponent<UniInvoker>().Invoker.Popup = surface;
            return button.gameObject;
        }

        private static MenuShortcut Keys(KeyCode key) => new(key);

        private static GameObject MenuBar()
        {
            const float width = 200f;
            var bar = Box("Menu Bar", null, "Raised", 360f, 32f);
            Stroke(bar, "Line");
            var row = Row(bar, 2f);
            row.Layout.Width = LayoutSize.Fixed;
            row.Layout.Height = LayoutSize.Hug.WithMin(32f);
            row.Layout.Padding = new Vector4(4f, 0f, 4f, 0f);
            bar.gameObject.AddComponent<UniMenuBar>();
            foreach (var (title, actions, shortcuts) in new[]
                     {
                         ("File", new[] { "New", "Open…", "Save" }, new[] { Keys(KeyCode.N), Keys(KeyCode.O), Keys(KeyCode.S) }),
                         ("Edit", new[] { "Undo", "Redo", "Select All" }, new[] { Keys(KeyCode.Z), Keys(KeyCode.Y), Keys(KeyCode.A) }),
                         ("View", new[] { "Zoom In", "Zoom Out", "Reset Zoom" },
                             new[] { Keys(KeyCode.Equals), Keys(KeyCode.Minus), Keys(KeyCode.Alpha0) }),
                     })
            {
                var item = Box(title, bar.transform, null, 56f, 26f, 6f);
                Interact(item);
                Lit(item, Coat(item, "AccentSoft", 0f), InteractionStateNames.Expanded, Color.white);
                Respond(item);
                Fades(item);
                Grow(item, 0f, new Vector4(10f, 2f, 10f, 2f), LayoutAlign.Center);
                Label(item.transform, title, 14f, align: HorizontalAlignment.Center);
                var opener = item.gameObject.AddComponent<UniMenuItem>();
                var (surface, content) = MenuSurface("Menu", item.transform, width,
                    new AnchoredPlacement { Side = PopupSide.Below, Align = PopupAlign.Start, Gap = 3f });
                MenuRows(content, width, actions, shortcuts, title == "File");
                opener.gameObject.AddComponent<UniInvoker>().Invoker.Popup = surface;
            }
            return bar.gameObject;
        }

        // ------------------------------------------------------------------ charts

        /// <summary>
        /// An axis over <paramref name="plot"/> whose ticks are strips holding a label beyond the plot's edge and a grid
        /// line across it, hidden from screen readers, which hear every row with its label from the chart itself.
        /// </summary>
        private static UniChartAxis Axis(RectTransform plot, UniChart chart, ChartAxisKind kind, bool vertical, bool grid)
        {
            var axis = Rect(vertical ? "Value Axis" : "Category Axis", plot, 10f, 10f);
            Stretch(axis);
            RectTransform tick;
            if (grid)
            {
                var line = Box("Tick", axis, "Line", vertical ? 10f : 1f, vertical ? 1f : 10f, 0f);
                line.Layer<FillLayer>().Paint.Tint = Color.white.Alpha(0.6f);
                tick = line.RectTransform;
            }
            else tick = Rect("Tick", axis, vertical ? 10f : 40f, vertical ? 16f : 10f);
            var label = Label(tick, "0", 14f, InkDim, vertical ? HorizontalAlignment.End : HorizontalAlignment.Center,
                vertical ? 36f : 40f, 18f);
            var rect = (RectTransform)label.transform;
            if (vertical)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-6f, 0f);
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -4f);
            }
            tick.gameObject.SetActive(false);
            var shown = axis.gameObject.AddComponent<UniChartAxis>();
            axis.gameObject.AddComponent<AccessibleElement>().Hidden = true;
            shown.Template = tick;
            shown.Chart = chart;
            shown.Kind = kind;
            shown.Vertical = vertical;
            shown.Ticks = 4;
            return shown;
        }

        /// <summary>The plot area of a chart: the room left of and under it holds the axes' labels.</summary>
        /// <summary>How far in from the right edge a line chart's plot ends, so the last point's label stays inside the chart.</summary>
        private const float LineChartRight = 22f;

        private static RectTransform Plot(RectTransform root, float left, float bottom, float right = 8f)
        {
            var plot = Rect("Plot", root, 10f, 10f);
            Stretch(plot);
            plot.offsetMin = new Vector2(left, bottom);
            plot.offsetMax = new Vector2(-right, -8f);
            return plot;
        }

        /// <summary>
        /// Lets <paramref name="chart"/> follow a point: its own <paramref name="surface"/> becomes a focus stop and a target
        /// over the whole plot, and a cursor stands over the followed point — a crosshair and a dot riding the value when
        /// <paramref name="crosshair"/>, a soft band over the row otherwise — lit while the pointer rests on the chart or
        /// keys focus it, with a tooltip above it showing the row's label and values.
        /// </summary>
        private static void Follows(UniChart chart, UniShape surface, bool crosshair)
        {
            surface.HitTest = ShapeHitTest.Rect;
            Interact(surface);
            Names(surface, "Chart");
            var cursor = Floats(Rect("Cursor", chart.transform, crosshair ? 14f : 30f, 100f));
            var mark = cursor.gameObject.AddComponent<UniChartMark>();
            if (crosshair)
            {
                var line = Box("Crosshair", cursor, null, 1f, 100f, 0f);
                var rect = line.RectTransform;
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(1f, 0f);
                Shows(line, Coat(line, "InkDim", 0f), 0.6f);
                var dot = Box("Dot", cursor, null, 14f, 100f, 0f, ShapeKind.Circle);
                Stretch(dot.RectTransform);
                var low = Spot(0f, 9f);
                dot.Rect = low;
                Shows(dot, Coat(dot, "Accent", 0f), 1f);
                Shows(dot, Stroke(dot, "Surface", 2f, 1f, 0f), 1f);
                var value = dot.gameObject.AddComponent<UniShapeValue>();
                value.Shape = dot;
                Bind(value, default, RectMember, low, Spot(1f, 9f));
                mark.Value = value;
            }
            else
            {
                var band = Box("Band", cursor, null, 30f, 100f, 4f);
                Stretch(band.RectTransform);
                StateLayer(band, (new[] { InteractionStates.Hovered.Name }, UniValuesSettings.Instance.StateHover),
                    (new[] { InteractionStates.FocusVisible.Name }, UniValuesSettings.Instance.StateFocus));
            }

            var host = Floats(Rect("Tip", cursor, 96f, 40f));
            var bubble = Box("Content", host, "Raised", 96f, 40f, 6f);
            Stroke(bubble, "Line");
            Grow(bubble, 2f, new Vector4(10f, 6f, 10f, 6f)).Layout.Mode = LayoutMode.Column;
            mark.Caption = Label(bubble.transform, string.Empty, 14f, InkDim, width: 76f, height: 18f);
            mark.Readout = Label(bubble.transform, string.Empty, 14f, Ink, width: 76f, height: 20f);
            var tip = PopupOn(host, bubble.RectTransform, new AnchoredPlacement { Side = PopupSide.Above, Gap = 4f },
                PopupKind.Hint, false);
            InvokerOn(surface, tip, InvokerMode.Interest).Anchor = cursor;
            chart.Cursor = mark;
        }

        /// <summary>Lights <paramref name="layer"/> of <paramref name="shape"/> to <paramref name="strength"/> of its swatch while the pointer rests on the chart or keys focus it.</summary>
        private static void Shows(UniShape shape, ShapeLayer layer, float strength)
        {
            Lit(shape, layer, InteractionStates.Hovered.Name, Color.white.Alpha(strength));
            Lit(shape, layer, InteractionStates.FocusVisible.Name, Color.white.Alpha(strength));
        }

        /// <summary>A dot of <paramref name="size"/> standing at <paramref name="value"/> up its strip.</summary>
        private static RectPlacement Spot(float value, float size) => new()
        {
            anchorMin = new Vector2(0.5f, value),
            anchorMax = new Vector2(0.5f, value),
            pivot = new Vector2(0.5f, 0.5f),
            sizeDelta = new Vector2(size, size),
        };

        /// <summary>
        /// The mark style of a chart stretched over <paramref name="parent"/>: every point drawn as an instance of one shape
        /// filled from <paramref name="swatch"/> — white when the series' palette colors it — a little darker under the
        /// pointer and pressed.
        /// </summary>
        private static UniShapeInstances Instances(Transform parent, string swatch, float radius = 0f, ShapeKind kind = ShapeKind.RoundedRect)
        {
            var rect = Rect("Marks", parent, 10f, 10f);
            Stretch(rect);
            var marks = rect.gameObject.AddComponent<UniShapeInstances>();
            var primitive = marks.ShapeAs<PrimitiveShapeProvider>();
            primitive.Kind = kind;
            primitive.Radius = radius;
            if (kind is ShapeKind.RoundedRect or ShapeKind.Capsule) primitive.Smoothing = Smoothing;
            marks.RaycastTarget = true;
            if (swatch != null) Themed(marks.Layer<FillLayer>().Paint, swatch);
            else marks.Layer<FillLayer>().Paint = ShapePaint.Solid(Color.white);
            marks.HoveredTint = new Color(0.88f, 0.88f, 0.88f, 1f);
            marks.PressedTint = new Color(0.72f, 0.72f, 0.72f, 1f);
            return marks;
        }

        /// <summary>Writes <paramref name="value"/> into the serialized field <paramref name="field"/> of <paramref name="target"/>.</summary>
        private static void Assign(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var authored = new SerializedObject(target);
            authored.FindProperty(field).objectReferenceValue = value;
            authored.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject BarChart()
        {
            var root = Box("Bar Chart", null, "Surface", 320f, 200f, 10f);
            Stroke(root, "Line");
            var plot = Plot(root.RectTransform, 44f, 28f);
            var surface = Box("Bars", plot, null, 10f, 10f, 0f);
            var bars = surface.RectTransform;
            Stretch(bars);
            var chart = bars.gameObject.AddComponent<UniChart>();
            Assign(chart, "marks", Instances(bars, "Accent"));
            chart.Form = new BarChartForm { Gap = 21f };
            var data = new ChartSeries();
            chart.Series.Add(data);
            chart.Rounded = true;
            foreach (var (label, number) in new[] { ("Mon", 42f), ("Tue", 66f), ("Wed", 38f), ("Thu", 92f), ("Fri", 58f) })
            {
                data.Values.Add(number);
                chart.Labels.Add(label);
            }
            Follows(chart, surface, false);
            Axis(plot, chart, ChartAxisKind.Value, true, true).transform.SetAsFirstSibling();
            Axis(plot, chart, ChartAxisKind.Band, false, false);
            return root.gameObject;
        }

        /// <summary>A shape whose outline is a vector path a path chart draws into, stretched over <paramref name="parent"/>.</summary>
        private static UniShape PathShape(string name, Transform parent, string swatch, bool stroked, float width = 2f)
        {
            var shape = Box(name, parent, swatch, 10f, 10f, 0f);
            Stretch(shape.RectTransform);
            var outline = new VectorShapeProvider();
            outline.Path.Clear();
            outline.Width = width;
            shape.Shape = outline;
            if (!stroked) shape.Layer<FillLayer>().Paint.Tint = Color.white.Alpha(0.22f);
            return shape;
        }

        private static GameObject LineChart()
        {
            var root = Box("Line Chart", null, "Surface", 320f, 200f, 10f);
            Stroke(root, "Line");
            var plot = Plot(root.RectTransform, 44f, 28f, LineChartRight);
            var surface = Box("Series", plot, null, 10f, 10f, 0f);
            var series = surface.RectTransform;
            Stretch(series);
            var area = PathShape("Area", series, "Accent", false);
            var line = PathShape("Line", series, "Accent", true, 2.5f);
            var chart = series.gameObject.AddComponent<UniChart>();
            var marks = Instances(series, "Accent", 0f, ShapeKind.Circle);
            Stroke(marks, "Surface", 2f, 1f);
            Assign(chart, "marks", marks);
            chart.Form = new PathChartForm { PointSize = new Vector2(7f, 7f) };
            var data = new ChartSeries { Line = line, Area = area };
            chart.Series.Add(data);
            chart.Rounded = true;
            chart.Capacity = 60;
            foreach (var (label, number) in new[] { ("Jan", 12f), ("Feb", 19f), ("Mar", 15f), ("Apr", 27f), ("May", 24f), ("Jun", 33f) })
            {
                data.Values.Add(number);
                chart.Labels.Add(label);
            }
            Follows(chart, surface, true);
            Axis(plot, chart, ChartAxisKind.Value, true, true).transform.SetAsFirstSibling();
            Axis(plot, chart, ChartAxisKind.Category, false, false);
            return root.gameObject;
        }

        private static readonly string[] SliceSwatches = { "Accent", "Danger", "InkDim", "Line" };

        private static GameObject PieChart()
        {
            var root = Rect("Pie Chart", null, 160f, 160f);
            var groove = Box("Groove", root, "Inset", 160f, 160f, 0f, ShapeKind.Ring);
            Stretch(groove.RectTransform);
            groove.ShapeAs<PrimitiveShapeProvider>().Thickness = 0.22f;
            var slices = Rect("Slices", root, 160f, 160f);
            Stretch(slices);
            var chart = slices.gameObject.AddComponent<UniChart>();
            chart.FocusMode = FocusMode.None;
            var marks = Instances(slices, null, 0f, ShapeKind.Arc);
            var primitive = marks.ShapeAs<PrimitiveShapeProvider>();
            primitive.Thickness = 0.22f;
            primitive.Start = 90f;
            primitive.End = 90f;
            primitive.Cap = EndCap.Flat;
            Assign(chart, "marks", marks);
            var data = new ChartSeries();
            foreach (var swatch in SliceSwatches) data.Colors.Add(ThemedColor(swatch));
            chart.Series.Add(data);
            chart.Form = new PieChartForm { Gap = 3f / 360f };
            foreach (var (label, number) in new[] { ("Shapes", 48f), ("Text", 27f), ("Effects", 15f), ("Other", 10f) })
            {
                data.Values.Add(number);
                chart.Labels.Add(label);
            }
            var total = FillLabel(root, "100", 22f);
            chart.Total = total;
            chart.TotalFormat = "{0:0}";
            return root.gameObject;
        }

        private static GameObject RadarChart()
        {
            var root = Box("Radar Chart", null, "Surface", 240f, 240f, 10f);
            Stroke(root, "Line");
            var plot = Plot(root.RectTransform, 32f, 24f);
            plot.offsetMax = new Vector2(-32f, -24f);
            var web = PathShape("Web", plot, "Line", true, 1f);
            var area = PathShape("Area", plot, "Accent", false);
            var line = PathShape("Line", plot, "Accent", true, 2f);
            plot.gameObject.SetActive(false);
            var chart = plot.gameObject.AddComponent<UniChart>();
            chart.FocusMode = FocusMode.None;
            chart.Form = new PathChartForm { Layout = PathLayout.Radar, Web = web };
            var labels = Rect("Labels", plot, 10f, 10f);
            Stretch(labels);
            var label = Label(labels, "Axis", 14f, InkDim, HorizontalAlignment.Center, 60f, 18f);
            Floats((RectTransform)label.transform);
            label.gameObject.SetActive(false);
            Assign(chart, "dataLabel", (RectTransform)label.transform);
            plot.gameObject.SetActive(true);
            chart.DataLabelFormat = "{2}";
            var data = new ChartSeries { Area = area, Line = line };
            chart.Series.Add(data);
            chart.Max = 10f;
            foreach (var (axis, number) in new[] { ("Speed", 8f), ("Power", 6f), ("Range", 9f), ("Armor", 4f), ("Agility", 7f) })
            {
                data.Values.Add(number);
                chart.Labels.Add(axis);
            }
            return root.gameObject;
        }
    }
}
