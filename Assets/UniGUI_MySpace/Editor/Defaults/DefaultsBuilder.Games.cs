using System;
using LightSide;
using UnityEngine;

namespace UniGUIDefaults
{
    public static partial class DefaultsBuilder
    {
        private const int WheelItems = 8;

        /// <summary>Writes the game controls' prefabs through <paramref name="save"/>: world marker, minimap, radial menu and tutorial.</summary>
        private static void GameSlots(Action<string, string, Func<GameObject>> save)
        {
            save("worldMarker", "World Marker", WorldMarker);
            save("minimap", "Minimap", Minimap);
            save("radialMenu", "Radial Menu", RadialMenu);
            save("tutorial", "Tutorial", Tutorial);
            save("prompt", "Prompt", Prompt);
        }

        /// <summary>The faces our own vector glyphs give where a controller's short names are words, and directions as arrows.</summary>
        private static readonly (DeviceFamily family, string control, string face)[] GlyphFaces =
        {
            (DeviceFamily.PlayStation, "buttonSouth", "\u2715"),
            (DeviceFamily.PlayStation, "buttonEast", "\u25CB"),
            (DeviceFamily.PlayStation, "buttonWest", "\u25A1"),
            (DeviceFamily.PlayStation, "buttonNorth", "\u25B3"),
            (DeviceFamily.Generic, "leftStick", "L"),
            (DeviceFamily.Generic, "rightStick", "R"),
            (DeviceFamily.Generic, "dpad", "\u271A"),
            (DeviceFamily.Generic, "dpad/up", "\u2191"),
            (DeviceFamily.Generic, "dpad/down", "\u2193"),
            (DeviceFamily.Generic, "dpad/left", "\u2190"),
            (DeviceFamily.Generic, "dpad/right", "\u2192"),
            (DeviceFamily.Keyboard, "upArrow", "\u2191"),
            (DeviceFamily.Keyboard, "downArrow", "\u2193"),
            (DeviceFamily.Keyboard, "leftArrow", "\u2190"),
            (DeviceFamily.Keyboard, "rightArrow", "\u2192"),
        };

        /// <summary>The default glyph set, written to its project copy and published.</summary>
        private static GlyphSet Glyphs()
        {
            var path = DefaultsSource.Author(DefaultsSource.GlyphsFile);
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<GlyphSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<GlyphSet>();
                UnityEditor.AssetDatabase.CreateAsset(set, path);
            }
            set.Glyphs.Clear();
            foreach (var (family, control, face) in GlyphFaces)
                set.Glyphs.Add(new GlyphSet.Glyph { family = family, control = control, face = face });
            UnityEditor.EditorUtility.SetDirty(set);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(set);
            DefaultsSource.Publish(DefaultsSource.GlyphsFile);
            return set;
        }

        /// <summary>A keycap and a round button, one shown at a time with the action's key or button on it, beside a label.</summary>
        private static GameObject Prompt()
        {
            var root = Rect("Prompt", null, 120f, 32f);
            Row(root, 8f);

            var keycap = Box("Keycap", root, "Raised", 28f, 28f, 6f);
            Stroke(keycap, "Line");
            var cap = Row(keycap, 0f);
            cap.Layout.Width = LayoutSize.Hug.WithMin(28f);
            cap.Layout.Height = LayoutSize.Hug.WithMin(28f);
            cap.Layout.AlignX = LayoutAlign.Center;
            cap.Layout.Padding = new Vector4(8f, 0f, 8f, 0f);
            var keycapFace = Label(keycap.transform, "Enter", 14f, null, HorizontalAlignment.Center, 12f, 28f);
            keycapFace.name = "Face";

            var button = Box("Button", root, "Accent", 28f, 28f, 0f, ShapeKind.Circle);
            var buttonFace = FillLabel(button.transform, "A", 14f, align: HorizontalAlignment.Center);
            buttonFace.name = "Face";
            ThemedText(buttonFace, "OnAccent");
            button.gameObject.SetActive(false);

            Label(root, "Confirm", 15f, width: 80f);

            var prompt = root.gameObject.AddComponent<UniPrompt>();
            prompt.Action = "UI/Submit";
            prompt.Glyphs = Glyphs();
            prompt.Keycap = keycap.gameObject;
            prompt.KeycapFace = keycapFace;
            prompt.Button = button.gameObject;
            prompt.ButtonFace = buttonFace;
            return root.gameObject;
        }

        /// <summary>An accent disc that clamps to the edge of its parent with an arrow orbiting it toward the target.</summary>
        private static GameObject WorldMarker()
        {
            var root = Rect("World Marker", null, 32f, 32f);
            var marker = root.gameObject.AddComponent<UniWorldMarker>();
            var icon = Box("Icon", root, "Accent", 32f, 32f, 0f, ShapeKind.Circle);
            icon.Layers.Insert(0, Shadow(2f, 6f));
            Stroke(icon, "OnAccent", 2f);
            var arrow = Box("Arrow", root, "Accent", 14f, 10f, 0f, ShapeKind.Triangle);
            arrow.Layers.Insert(0, Shadow(1f, 4f));
            arrow.RectTransform.pivot = new Vector2(0.5f, -2.2f);
            arrow.RectTransform.anchoredPosition = Vector2.zero;
            marker.Arrow = arrow.RectTransform;
            return root.gameObject;
        }

        /// <summary>A round map with an inner shadow, a bevel and a rim, a heading mark at its center and a rect for markers.</summary>
        private static GameObject Minimap()
        {
            var map = Box("Minimap", null, "Inset", 200f, 200f, 0f, ShapeKind.Circle);
            map.Layers.Insert(0, Shadow(4f, 14f));
            var inner = new InnerShadowLayer { Offset = new Vector2(0f, -3f), Blur = 14f };
            Themed(inner.Paint, "Shadow");
            map.Layers.Add(inner);
            var bevel = new BevelLayer { Width = 6f, Strength = 0.6f };
            bevel.Paint.Tint = Color.white.Alpha(0.5f);
            map.Layers.Add(bevel);
            Stroke(map, "Line", 3f, 1f);
            map.gameObject.AddComponent<UniMinimap>();

            var markers = Rect("Markers", map.transform, 200f, 200f);
            Stretch(markers);
            var heading = Box("Heading", map.transform, "Accent", 14f, 16f, 0f, ShapeKind.Triangle);
            Stroke(heading, "OnAccent", 1.5f);
            return map.gameObject;
        }

        /// <summary>
        /// A wheel of eight items on a disc, a thin arc on the rim turned to the aimed one, opened over a scrim and closed
        /// by picking, by a press outside or by Escape.
        /// </summary>
        /// <summary>How far, in degrees, the radial menu's rim arc stops short of its slice's edges, and how thick it is against its radius.</summary>
        private const float IndicatorGap = 3f;

        private const float IndicatorBand = 0.07f;

        /// <summary>How far inside the disc's edge the radial menu's rim arc runs, clear of the items' ring.</summary>
        private const float IndicatorInset = 8f;

        private static GameObject RadialMenu()
        {
            var host = Rect("Radial Menu", null, 360f, 360f);
            Stretch(host);
            var wheel = Box("Content", host, "Surface", 360f, 360f, 0f, ShapeKind.Circle);
            wheel.Layers.Insert(0, Shadow(6f, 24f));
            Stroke(wheel, "Line");
            wheel.RaycastTarget = true;
            var menu = wheel.gameObject.AddComponent<UniRadialMenu>();
            menu.Radius = 124f;

            var wedge = Box("Indicator", wheel.transform, "Accent", 360f, 360f, 0f, ShapeKind.Arc);
            Stretch(wedge.RectTransform, IndicatorInset);
            var band = wedge.ShapeAs<PrimitiveShapeProvider>();
            var half = 180f / WheelItems - IndicatorGap;
            band.Start = 90f - half;
            band.End = 90f + half;
            band.Thickness = IndicatorBand;
            menu.Indicator = wedge.RectTransform;

            var hub = Box("Hub", wheel.transform, "Raised", 72f, 72f, 0f, ShapeKind.Circle);
            Stroke(hub, "Line");

            var surface = PopupOn(host, wheel.RectTransform, new SlotPlacement(), PopupKind.Auto, scrim: true);
            for (var i = 0; i < WheelItems; i++)
            {
                var item = Box("Item " + (i + 1), wheel.transform, "Raised", 64f, 64f, 0f, ShapeKind.Circle);
                Stroke(item, "Line");
                var itemButton = Pressable(item);
                Lit(item, Coat(item, "Accent", 0f), InteractionStates.Selected.Name, Color.white);
                Respond(item);
                Fades(item);
                itemButton.Label = FillLabel(item.transform, (i + 1).ToString(), 18f);
                Answers(item, surface);
            }
            return host.gameObject;
        }

        /// <summary>
        /// A scrim over the whole canvas with a rounded cutout, and a hint bubble anchored to the lit control with a
        /// message and a next button; Escape skips.
        /// </summary>
        private static GameObject Tutorial()
        {
            var root = Rect("Tutorial", null, 800f, 600f);
            Stretch(root);
            var scrim = Box("Scrim", root, "Scrim", 800f, 600f, 0f);
            Stretch(scrim.RectTransform);
            scrim.RaycastTarget = true;
            var cut = new CutLayer { Mode = CutMode.Shape, Invert = true, Rect = RectPlacement.Centered(160f, 56f) };
            ((PrimitiveShapeProvider)cut.Shape).Radius = 12f;
            scrim.Layers.Add(cut);
            PopupOn(root, scrim.RectTransform, new SlotPlacement { Margin = Vector2.zero }, PopupKind.Manual, false)
                .ClosesOnRequest = true;

            var hintHost = Rect("Hint", root, 260f, 116f);
            var bubble = Box("Content", hintHost, "Raised", 260f, 116f, 10f);
            bubble.Layers.Insert(0, Shadow(4f, 16f));
            Stroke(bubble, "Line");
            bubble.RaycastTarget = true;
            Column(bubble, 10f, new Vector4(16f, 16f, 16f, 16f));
            var message = Wraps(Label(bubble.transform, "Press here to begin.", 14f, Ink, width: 228f, height: 38f));
            message.VerticalAlignment = VerticalAlignment.Top;
            var next = Embedded("Next", "Next", bubble.transform, 96f, 32f);
            var hint = PopupOn(hintHost, bubble.RectTransform, new AnchoredPlacement { Side = PopupSide.Below, Gap = 18f },
                PopupKind.Manual, false);

            var tutorial = root.gameObject.AddComponent<UniTutorial>();
            tutorial.Scrim = scrim;
            tutorial.Hint = hint;
            tutorial.Next = next.GetComponent<Interactable>();
            return root.gameObject;
        }
    }
}
