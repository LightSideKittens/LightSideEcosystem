using System;
using System.Collections.Generic;
using LightSide;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniGUIDefaults
{
    /// <summary>The window, split view, tree and table defaults.</summary>
    public static partial class DefaultsBuilder
    {
        private const string TreePayload = "Tree Node";
        private const string ColumnPayload = "Table Column";

        /// <summary>
        /// A window: title bar with minimize, maximize and close buttons, content with a resize grip, invisible handles on
        /// every edge and corner, and the snap preview laid over the half a release would fill.
        /// </summary>
        private static GameObject Window()
        {
            const float width = 320f, height = 220f, title = 34f, edge = 6f, corner = 12f;
            var root = Box("Window", null, "Surface", width, height, 10f);
            Stroke(root, "Line");
            root.RaycastTarget = true;
            var window = root.gameObject.AddComponent<UniWindow>();

            var preview = Box("Snap Preview", root.transform, "AccentSoft", width, height, 10f);
            Stroke(preview, "Accent", 2f);
            preview.gameObject.SetActive(false);
            window.SnapPreview = preview.RectTransform;

            var bar = Box("Title Bar", root.transform, "Raised", width, title, 0f);
            var barCorners = bar.ShapeAs<PrimitiveShapeProvider>();
            barCorners.UniformRadius = false;
            barCorners.CornerRadii = new Vector4(10f, 10f, 0f, 0f);
            bar.RectTransform.anchorMin = new Vector2(0f, 1f);
            bar.RectTransform.anchorMax = Vector2.one;
            bar.RectTransform.pivot = new Vector2(0.5f, 1f);
            bar.RectTransform.sizeDelta = new Vector2(0f, title);
            bar.RectTransform.anchoredPosition = Vector2.zero;
            bar.RaycastTarget = true;
            bar.gameObject.AddComponent<UniWindowHandle>().Part = WindowPart.Move;
            var titleRow = Row(bar, 0f);
            titleRow.Layout.Padding = new Vector4(12f, 0f, 0f, 0f);
            titleRow.Layout.Width = LayoutSize.Fixed;
            titleRow.Layout.Height = LayoutSize.Hug.WithMin(title);
            Fills(Label(bar.transform, "Window", 14f, Ink, HorizontalAlignment.Start));

            var minimize = Caption("Minimize", bar.transform, title);
            var dash = Rect("Dash", minimize.transform, 14f, 14f);
            Line(dash, new Vector2(-0.3f, -0.15f), new Vector2(0.3f, -0.15f), 14f);
            var lift = Rect("Restore", minimize.transform, 14f, 14f);
            Square(lift, 10f, Vector2.zero);
            Conceal(dash, UniWindow.MinimizedState);
            Reveal(lift, UniWindow.MinimizedState);
            window.MinimizeButton = minimize;

            var maximize = Caption("Maximize", bar.transform, title);
            var full = Rect("Full", maximize.transform, 14f, 14f);
            Square(full, 11f, Vector2.zero);
            var back = Rect("Restore", maximize.transform, 14f, 14f);
            Square(back, 8f, new Vector2(2f, 2f));
            Square(back, 8f, new Vector2(-1.5f, -1.5f));
            Conceal(full, UniWindow.MaximizedState);
            Reveal(back, UniWindow.MaximizedState);
            window.MaximizeButton = maximize;

            var close = Caption("Close", bar.transform, title);
            Cross(close.transform, 14f);
            window.CloseButton = close;

            var content = Rect("Content", root.transform, width, height - title);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = Vector2.zero;
            content.offsetMax = new Vector2(0f, -title);
            FillLabel(content, "Window content", 14f, InkDim);
            var grip = Box("Resize", content, null, 16f, 16f, 0f);
            grip.RectTransform.anchorMin = grip.RectTransform.anchorMax = grip.RectTransform.pivot = new Vector2(1f, 0f);
            grip.RectTransform.anchoredPosition = Vector2.zero;
            grip.RaycastTarget = true;
            grip.gameObject.AddComponent<UniWindowHandle>().Part = WindowPart.BottomRight;
            var dots = Rect("Dots", grip.transform, 16f, 16f);
            Line(dots, new Vector2(-0.1f, -0.35f), new Vector2(0.35f, 0.1f), 16f, "Line");
            Line(dots, new Vector2(0.15f, -0.35f), new Vector2(0.35f, -0.15f), 16f, "Line");
            window.Content = content.gameObject;

            Handle(root, "Left Edge", WindowPart.Left, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, corner), new Vector2(edge, -corner));
            Handle(root, "Right Edge", WindowPart.Right, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-edge, corner), new Vector2(0f, -corner));
            Handle(root, "Top Edge", WindowPart.Top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(corner, -edge * 0.5f), new Vector2(-corner, 0f));
            Handle(root, "Bottom Edge", WindowPart.Bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(corner, 0f), new Vector2(-corner, edge));
            Handle(root, "Top Left", WindowPart.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -corner * 0.5f), new Vector2(corner * 0.5f, 0f));
            Handle(root, "Top Right", WindowPart.TopRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-corner * 0.5f, -corner * 0.5f), Vector2.zero);
            Handle(root, "Bottom Left", WindowPart.BottomLeft, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(corner, corner));
            return root.gameObject;
        }

        /// <summary>A caption button of a window's title bar: square, lit by hover and press, faded while disabled.</summary>
        private static UniButton Caption(string name, Transform parent, float size)
        {
            var button = Box(name, parent, null, size, size, 0f);
            Names(button, name);
            var pressable = Pressable(button);
            Respond(button);
            Fades(button);
            return pressable;
        }

        /// <summary>A square outline of <paramref name="size"/> centered at <paramref name="offset"/> in a glyph box, drawn as four filled strokes so states can show and hide it.</summary>
        private static void Square(RectTransform box, float size, Vector2 offset)
        {
            var glyph = box.rect.width;
            var half = size * 0.5f / glyph;
            var at = offset / glyph;
            Line(box, at + new Vector2(-half, half), at + new Vector2(half, half), glyph);
            Line(box, at + new Vector2(half, half), at + new Vector2(half, -half), glyph);
            Line(box, at + new Vector2(half, -half), at + new Vector2(-half, -half), glyph);
            Line(box, at + new Vector2(-half, -half), at + new Vector2(-half, half), glyph);
        }

        /// <summary>An invisible handle along an edge or at a corner of a window that resizes it when dragged.</summary>
        private static void Handle(UniShape window, string name, WindowPart part, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var handle = Box(name, window.transform, null, 10f, 10f, 0f);
            handle.RaycastTarget = true;
            var rect = handle.RectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            handle.gameObject.AddComponent<UniWindowHandle>().Part = part;
        }

        /// <summary>
        /// Three panes and the two dividers between them; dragging a divider, or its arrow keys, moves it, a resize
        /// cursor shows over it, and each pane keeps a minimum width.
        /// </summary>
        private static GameObject SplitView()
        {
            const float width = 600f, height = 260f, grip = 12f;
            var root = Rect("Split View", null, width, height);
            var row = Row(root, 0f);
            row.Layout.Width = LayoutSize.Fixed;
            row.Layout.Height = LayoutSize.Fixed;
            row.Layout.AlignY = LayoutAlign.Stretch;
            var view = root.gameObject.AddComponent<UniSplitView>();
            view.enabled = false;
            string[] titles = { "First pane", "Second pane", "Third pane" };
            float[] at = { 0.3f, 0.65f };
            for (var i = 0; i < titles.Length; i++)
            {
                if (i > 0) view.Dividers.Add(Divider(root, i - 1, titles.Length - 1, grip, height, at[i - 1]));
                var pane = Box(titles[i], root, "Surface", (width - 2f * grip) / 3f, height, 0f);
                var layout = pane.gameObject.AddComponent<UniLayout>();
                layout.Layout.Width = LayoutSize.Fill().WithMin(80f);
                layout.Layout.Height = LayoutSize.Fill();
                FillLabel(pane.transform, titles[i], 14f, InkDim);
                view.Panes.Add(layout);
            }
            view.enabled = true;
            return root.gameObject;
        }

        /// <summary>
        /// The divider at <paramref name="index"/> of <paramref name="count"/>: a track from half a divider past the dividers
        /// before it to half a divider short of it and the dividers after it, so its middle stays under the pointer.
        /// </summary>
        private static UniRange Divider(RectTransform root, int index, int count, float grip, float height, float at)
        {
            var track = Rect($"Track {index + 1}", root, 0f, height);
            Floats(track);
            track.anchorMin = Vector2.zero;
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(grip * (index + 0.5f), 0f);
            track.offsetMax = new Vector2(-grip * (count - index - 0.5f), 0f);

            var divider = Box($"Divider {index + 1}", root, null, grip, height, 0f);
            divider.RaycastTarget = true;
            var split = Ranged(divider, at);
            split.Track = divider;
            split.Layout.Width = LayoutSize.Fixed;
            split.Layout.Height = LayoutSize.Fill();
            Names(divider, "Divider");
            Ringed(divider, null);
            Fades(divider);
            var line = Box("Line", divider.transform, "Line", 2f, height, 0f);
            line.RectTransform.anchorMin = new Vector2(0.5f, 0f);
            line.RectTransform.anchorMax = new Vector2(0.5f, 1f);
            line.RectTransform.sizeDelta = new Vector2(2f, -16f);
            var accent = Coat(line, "Accent", 0f);
            Rule(line, new[] { InteractionStates.Hovered.Name }, accent.NodeId, PaintTint, Color.white.Alpha(0.7f), HoverSeconds);
            Rule(line, new[] { InteractionStates.Pressed.Name }, accent.NodeId, PaintTint, Color.white, PressSeconds);
            Rule(line, new[] { InteractionStates.FocusVisible.Name }, accent.NodeId, PaintTint, Color.white, HoverSeconds);
            var knob = Box("Grip", divider.transform, "Line", 4f, 28f, 0f, ShapeKind.Capsule);
            Lit(knob, Coat(knob, "Accent", 0f), InteractionStates.FocusVisible.Name, Color.white);

            split.KeyAxis = ValueKeys.Horizontal;
            split.Cursor = CursorType.ColResize;
            split.Gesture = new DragValueGesture { Area = track };
            return split;
        }

        /// <summary>A scrolling column a list of rows fills, with its scrollbar: the body of the tree and the table.</summary>
        private static UniShape ListBody(RectTransform root, float top, float width, float height)
        {
            var view = Box("Rows", root, "Surface", width - 12f, height - top, 0f);
            view.RectTransform.anchorMin = Vector2.zero;
            view.RectTransform.anchorMax = Vector2.one;
            view.RectTransform.offsetMin = Vector2.zero;
            view.RectTransform.offsetMax = new Vector2(-12f, -top);
            view.RaycastTarget = true;
            view.gameObject.AddComponent<LightSideRectMask>();
            var column = Column(view, 2f, new Vector4(4f, 4f, 4f, 4f));
            column.Layout.Width = LayoutSize.Fixed;
            column.Layout.Height = LayoutSize.Fixed;
            var scroll = view.gameObject.AddComponent<UniScrollView>();
            var bar = Box("Scrollbar", root, "Inset", 8f, height - top, 0f, ShapeKind.Capsule);
            bar.RectTransform.anchorMin = new Vector2(1f, 0f);
            bar.RectTransform.anchorMax = Vector2.one;
            bar.RectTransform.pivot = new Vector2(1f, 0.5f);
            bar.RectTransform.offsetMin = new Vector2(-8f, 0f);
            bar.RectTransform.offsetMax = new Vector2(0f, -top);
            bar.RaycastTarget = true;
            var thumb = Box("Thumb", bar.transform, "Line", 8f, 40f, 0f, ShapeKind.Capsule);
            thumb.RectTransform.sizeDelta = Vector2.zero;
            Interact(thumb, FocusMode.None);
            var scrollbar = bar.gameObject.AddComponent<UniScrollbar>();
            scrollbar.Thumb = thumb.RectTransform;
            scroll.VerticalScrollbar = scrollbar;
            return view;
        }

        /// <summary>The row template of a list laying its parts out in a line: a hit area for the items it shows.</summary>
        private static UniShape ListRow(Transform parent, float width, float gap, Vector4 padding)
        {
            var row = Box("Row", parent, null, width, 30f, 6f);
            var layout = Row(row, gap);
            layout.Layout.Width = LayoutSize.Fill();
            layout.Layout.Height = LayoutSize.Hug.WithMin(30f);
            layout.Layout.Padding = padding;
            row.RaycastTarget = true;
            return row;
        }

        /// <summary>The look of a list's rows: lit while chosen, answering hover, press and focus; the list holds the rules.</summary>
        private static void RowLook(UniShape row)
        {
            Lit(row, Coat(row, "AccentSoft", 0f), InteractionStates.Selected.Name, Color.white);
            Respond(row);
            Fades(row);
        }

        /// <summary>
        /// A tree of folders and files: rows with a disclosure, an icon and a caption, selected one or many at a time,
        /// moved by dragging them, with a marker where a release lands.
        /// </summary>
        private static GameObject Tree()
        {
            const float width = 260f, height = 280f;
            var root = Rect("Tree", null, width, height);
            var view = ListBody(root, 0f, width, height);
            var row = ListRow(view.transform, width - 20f, 6f, new Vector4(6f, 0f, 8f, 0f));
            var disclosure = Box("Disclosure", row.transform, null, 20f, 20f, 4f);
            disclosure.RaycastTarget = true;
            var closed = Chevron(disclosure.transform, 10f, 0f);
            var open = Chevron(disclosure.transform, 10f, -90f);
            open.name = closed.name + " 2";
            var icon = Rect("Icon", row.transform, 16f, 16f).gameObject.AddComponent<UniImage>();
            icon.Color = InkDim;
            icon.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fixed;
            var label = Label(row.transform, "Node", 14f, Ink, HorizontalAlignment.Start, 160f, 22f);
            label.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fill();
            var hidden = Label(row.transform, "0", 12f, InkDim, HorizontalAlignment.End, 24f, 22f);
            hidden.name = ControlRoles.HiddenSelection;
            hidden.gameObject.SetActive(false);
            var carry = row.gameObject.AddComponent<DragSource>();
            carry.PayloadTag = TreePayload;
            row.gameObject.SetActive(false);
            var tree = ItemsControl<UniTreeView>(view, row.RectTransform);
            RowLook(row);
            StateLayer(row, (new[] { Carried }, UniValuesSettings.Instance.StatePressed));
            Respond(disclosure);
            Conceal(closed, UniTreeView.ExpandedState);
            Conceal(closed, UniTreeView.LeafState);
            Reveal(open, UniTreeView.ExpandedState);

            var target = view.gameObject.AddComponent<DropTarget>();
            target.Action = DropAction.Insert;
            target.Rules = new DropRule[] { new TagDropRule { Tags = new[] { TreePayload } } };

            var marker = Box("Drop Marker", root, "AccentSoft", width, 2f, 3f);
            Stroke(marker, "Accent", 2f);
            marker.gameObject.SetActive(false);

            tree.Selection.Mode = KeySelectionMode.Multiple;
            tree.DropMarker = marker.RectTransform;
            var folder = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var file = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            foreach (var (text, depth, expanded) in new[]
                     {
                         ("Assets", 0, true), ("Art", 1, true), ("Icons", 2, false), ("Play.svg", 3, false),
                         ("Stop.svg", 3, false), ("Sprites", 2, false), ("Hero.png", 3, false), ("Audio", 1, false),
                         ("Theme.ogg", 2, false), ("Scenes", 1, true), ("Menu.unity", 2, false), ("Level 1.unity", 2, false),
                         ("Scripts", 1, false), ("Player.cs", 2, false), ("Packages", 0, false), ("UniGUI", 1, false),
                     })
                tree.Nodes.Add(new TreeNode(tree.Nodes.Count, text, depth, expanded, text.Contains(".") ? file : folder));
            return root.gameObject;
        }

        private const string Carried = InteractionStateNames.Dragging;

        private static readonly (string title, float width, bool editable)[] TableColumns =
        {
            ("Name", 140f, true), ("Level", 64f, false), ("Score", 72f, false), ("Status", 64f, false), ("Action", 76f, false),
        };

        /// <summary>
        /// A table of players: a header that sorts, resizes and reorders its columns, rows selected one or many at a
        /// time, a name edited in place, a status icon and a button in each row.
        /// </summary>
        private static GameObject Table()
        {
            const float head = 30f, height = 280f;
            var width = 24f;
            foreach (var column in TableColumns) width += column.width;
            var root = Rect("Table", null, width, height);
            var header = Box("Header", root, "Raised", width - 12f, head, 0f);
            header.RectTransform.anchorMin = new Vector2(0f, 1f);
            header.RectTransform.anchorMax = Vector2.one;
            header.RectTransform.pivot = new Vector2(0.5f, 1f);
            header.RectTransform.offsetMin = new Vector2(0f, -head);
            header.RectTransform.offsetMax = new Vector2(-12f, 0f);
            header.RaycastTarget = true;
            var headerRow = Row(header, 0f);
            headerRow.Layout.Width = LayoutSize.Fixed;
            headerRow.Layout.Height = LayoutSize.Fixed;
            headerRow.Layout.Padding = new Vector4(4f, 0f, 4f, 0f);
            header.gameObject.AddComponent<UniLayoutMotion>().Motion = LayoutMotion.Snappy;
            var sort = header.gameObject.AddComponent<UniTableHeader>();
            var reorder = header.gameObject.AddComponent<DropTarget>();
            reorder.Action = DropAction.Insert;
            reorder.Rules = new DropRule[] { new TagDropRule { Tags = new[] { ColumnPayload } } };
            foreach (var (title, columnWidth, editable) in TableColumns)
            {
                var cell = Box(title, header.transform, null, columnWidth, head, 0f);
                var cellLayout = cell.gameObject.AddComponent<UniLayout>();
                cellLayout.Layout.Width = LayoutSize.Fixed;
                cellLayout.Layout.Height = LayoutSize.Fill();
                var interactable = Interact(cell);
                Respond(cell);
                StateLayer(cell, (new[] { Carried }, UniValuesSettings.Instance.StatePressed));
                var caption = FillLabel(cell.transform, title, 14f, InkDim, HorizontalAlignment.Start);
                ((RectTransform)caption.transform).offsetMin = new Vector2(8f, 0f);
                ((RectTransform)caption.transform).offsetMax = new Vector2(-22f, 0f);
                var caret = Chevron(cell.transform, 8f, 90f);
                caret.anchorMin = caret.anchorMax = new Vector2(1f, 0.5f);
                caret.anchoredPosition = new Vector2(-14f, 0f);
                Conceal(caret, UniTableHeader.DescendingState);
                Reveal(caret, InteractionStates.Selected.Name);
                var down = Chevron(cell.transform, 8f, -90f);
                down.anchorMin = down.anchorMax = new Vector2(1f, 0.5f);
                down.anchoredPosition = new Vector2(-14f, 0f);
                Reveal(down, UniTableHeader.DescendingState);
                var carry = cell.gameObject.AddComponent<DragSource>();
                carry.PayloadTag = ColumnPayload;
                var resize = Box("Resize", cell.transform, null, 8f, head, 0f);
                resize.RaycastTarget = true;
                resize.RectTransform.anchorMin = new Vector2(1f, 0f);
                resize.RectTransform.anchorMax = Vector2.one;
                resize.RectTransform.pivot = new Vector2(1f, 0.5f);
                resize.RectTransform.offsetMin = new Vector2(-8f, 6f);
                resize.RectTransform.offsetMax = new Vector2(0f, -6f);
                var rule = Box("Line", resize.transform, "Line", 1f, head, 0f);
                rule.RectTransform.anchorMin = new Vector2(1f, 0f);
                rule.RectTransform.anchorMax = Vector2.one;
                rule.RectTransform.pivot = new Vector2(1f, 0.5f);
                rule.RectTransform.offsetMin = new Vector2(-1f, 0f);
                rule.RectTransform.offsetMax = Vector2.zero;
                resize.gameObject.AddComponent<UniColumnResize>();
                sort.Columns.Add(new TableColumn(interactable, columnWidth, editable));
            }
            sort.Column = -1;

            var view = ListBody(root, head + 2f, width, height);
            var row = ListRow(view.transform, width - 20f, 0f, new Vector4(4f, 0f, 0f, 0f));
            var dot = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            foreach (var (title, columnWidth, _) in TableColumns)
            {
                if (title == "Status")
                {
                    var cell = Rect(title, row.transform, columnWidth, 30f);
                    cell.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fixed;
                    var image = Rect("Icon", cell, 14f, 14f).gameObject.AddComponent<UniImage>();
                                        ((RectTransform)image.transform).anchorMin = ((RectTransform)image.transform).anchorMax = new Vector2(0f, 0.5f);
                    ((RectTransform)image.transform).anchoredPosition = new Vector2(15f, 0f);
                    image.Color = InkDim;
                    var icons = cell.gameObject.AddComponent<UniTableIconCell>();
                    icons.Image = image;
                    icons.Icons.Add(new TableIcon("Online", dot, Hex("16DF9E")));
                    icons.Icons.Add(new TableIcon("Away", dot, Hex("FFBE3D")));
                    icons.Icons.Add(new TableIcon("Offline", dot, InkDim.Alpha(0.45f)));
                }
                else if (title == "Action")
                {
                    var cell = Rect(title, row.transform, columnWidth, 30f);
                    cell.gameObject.AddComponent<UniLayout>().Layout.Width = LayoutSize.Fixed;
                    var button = Box("Button", cell, "Raised", columnWidth - 12f, 22f, 6f);
                    button.RectTransform.anchoredPosition = new Vector2(-2f, 0f);
                    var pressable = Pressable(button);
                    Respond(button);
                    Fades(button);
                    var text = FillLabel(button.transform, "Invite", 14f, Ink);
                    pressable.Label = text;
                    cell.gameObject.AddComponent<UniTableButtonCell>().Caption = text;
                }
                else
                {
                    var text = Sized(Label(row.transform, title, 14f, Ink, HorizontalAlignment.Start, columnWidth, 30f));
                    text.name = title;
                    text.Padding = new Vector4(8f, 0f, 4f, 0f);
                }
            }
            row.gameObject.SetActive(false);
            var table = ItemsControl<UniTable>(view, row.RectTransform);
            RowLook(row);

            var field = FieldBox("Editor", root, 140f, 30f);
            var editing = FieldText(field.transform, string.Empty);
            FieldRow(field, 8f, 8f);
            Fills(editing.GetComponent<UniText>());
            field.GetComponent<UniLayout>().Layout.IgnoreLayout = true;
            field.gameObject.SetActive(false);

            table.Header = sort;
            table.Selection.Mode = KeySelectionMode.Multiple;
            table.Editor = field.RectTransform;
            foreach (var (name, level, score, status) in new[]
                     {
                         ("Aurora", "12", "8450", "Online"), ("Bastion", "7", "3120", "Away"), ("Cinder", "15", "9875", "Online"),
                         ("Dune", "3", "640", "Offline"), ("Ember", "9", "5210", "Online"), ("Frost", "11", "7730", "Away"),
                         ("Gale", "5", "1990", "Offline"), ("Harbor", "14", "9020", "Online"), ("Iris", "8", "4480", "Away"),
                         ("Juniper", "6", "2575", "Online"),
                     })
                table.Rows.Add(new TableRow(name, level, score, status, "Invite"));
            return root.gameObject;
        }
    }
}
