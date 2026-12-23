using UnityEditor;
using UnityEngine;

namespace LightSide.Promo
{
    /// <summary>Builds the UniGUI reel into the open scene, as a rig of its own.</summary>
    /// <remarks>
    /// The UniShapes livery, captured at twice the frame's resolution. The film's windows are recorded at a higher
    /// editor scale than any card shows them at, so a 1920 × 1080 layout rendered at 3840 × 2160 only ever resamples a
    /// captured window down.
    /// </remarks>
    public static class PromoGuiCommands
    {
        [MenuItem(PromoMenu.Tools.CreateGuiReel, false, 14)]
        private static void CreateGuiReel()
        {
            var reel = PromoRig.Create(PromoMenu.GuiReelObjectName, "Create Promo UniGUI Reel", out var reelRect);
            if (!reel) return;

            reel.Theme = new ShapesTheme();
            var serialized = new SerializedObject(reel);
            serialized.FindProperty("captureScale").intValue = 2;
            serialized.FindProperty("shutter").floatValue = 0.5f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var input = new SerializedObject(reel.gameObject.AddComponent<LightSideEventSystem>());
            input.FindProperty("ignoreApplicationFocus").boolValue = true;
            input.ApplyModifiedPropertiesWithoutUndo();

            WireKit(Add<GuiOpeningScene>("00 Opening", 3.6f, new Cut()));
            var shapes = Add<GuiShapesScene>("01 Shapes", 50.5f, new Cut());
            PromoRig.Wire(shapes, "photo", Load<Texture2D>($"{Samples}/Effects/UIShowcase/Generated/ShowcasePicture.png"));
            WireKit(Add<GuiEffectsScene>("015 Effects", 24f, new ZoomThrough { Seconds = 0.6f }));
            Add<GuiTextScene>("02 Text", 18.8f, new ZoomThrough { Seconds = 0.6f });
            var motion = Add<GuiMotionScene>("025 Motion", 21.8f, new Cut());
            WireKit(motion);
            WireAll(motion, "reactions", Lottie("AnimatedEmojis", "❤️", "😂", "🔥", "😮", "😢", "👍"));
            WireAll(motion, "rewards", Lottie("AnimatedEmojis", "🎉", "⭐"));
            WireAll(motion, "icons", Lottie("Icons", "ic_pin", "ic_mute", "ic_save_to_gallery", "copy", "gift", "ic_delete"));
            WireAll(motion, "monkey", Lottie("Icons", "tsv_setup_monkey_idle1", "tsv_monkey_close", "tsv_setup_monkey_peek"));
            WireKit(Add<GuiThemeScene>("03 Theme", 9.8f, new Cut()));
            var styles = Add<GuiStylesScene>("035 Styles", 37.8f, new Cut());
            foreach (var (field, face) in StyleFaces)
                PromoRig.Wire(styles, field, Load<UniTextFont>($"{Fonts}/{face}.asset"));
            var controls = Add<GuiControlsScene>("04 Controls", 101.96632f, new Cut());
            WireKit(controls);
            WireAll(controls, "items", System.Array.FindAll(
                AssetDatabase.LoadAllAssetsAtPath($"{Samples}/GUI/Inventory/Icons/ItemIcons.png"), asset => asset is Sprite));
            WireKit(Add<GuiLayoutScene>("042 Layout", 31.8f, new Push { Seconds = 0.5f }));
            WireKit(Add<GuiScreensScene>("046 Screens", 17f, new Cut()));
            Add<GuiSpeedScene>("045 Speed", 4.6f, new ZoomThrough { Seconds = 0.6f });
            WireKit(Add<GuiFinaleScene>("05 Finale", 7.1f, new ZoomThrough { Seconds = 0.6f }));

            PromoRig.Wire(reel, "theme.displayFace", Load<UniTextFont>($"{Fonts}/Promo/FiraSans-ExtraBold.asset"));
            PromoRig.Wire(reel, "theme.bodyFace", Load<UniTextFont>($"{Fonts}/Promo/FiraSans-Medium.asset"));

            PromoRig.Finish(reel);

            T Add<T>(string name, float seconds, SlideTransition enter) where T : Slide
            {
                var slide = PromoRig.AddSlide<T>(reelRect, name, seconds, enter);
                slide.PushIn = 0f;
                return slide;
            }
        }

        /// <summary>
        /// Points a scene that shows the kit at the shipped UniGUI theme and every control prefab, in name order, where
        /// the UniGUI installer lays them out.
        /// </summary>
        /// <exception cref="System.InvalidOperationException">The project has no UniGUI controls installed.</exception>
        public static void WireKit(Slide scene)
        {
            var serialized = new SerializedObject(scene);
            serialized.FindProperty("themeColors").objectReferenceValue = Load<VariableCollection>($"{UniGuiFolder}/UniGUI Theme.asset");
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { $"{UniGuiFolder}/Controls" });
            var paths = new System.Collections.Generic.List<string>();
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Substring(0, path.LastIndexOf('/')) == $"{UniGuiFolder}/Controls") paths.Add(path);
            }

            if (paths.Count == 0)
                throw new System.InvalidOperationException($"[Promo] No control prefabs in {UniGuiFolder}/Controls; install UniGUI's controls first.");
            paths.Sort(System.StringComparer.Ordinal);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            WireAll(scene, "kit", paths.ConvertAll(path => (Object)Load<GameObject>(path)));
        }

        private static void WireAll(Slide scene, string field, System.Collections.Generic.IReadOnlyList<Object> assets)
        {
            var serialized = new SerializedObject(scene);
            var list = serialized.FindProperty(field);
            list.arraySize = assets.Count;
            for (var i = 0; i < assets.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Object[] Lottie(string folder, params string[] names) =>
            System.Array.ConvertAll(names, name => (Object)Load<LottieAsset>($"{Samples}/Lottie/{folder}/{name}.unilottie"));

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path)
            ?? throw new System.InvalidOperationException($"[Promo] No {typeof(T).Name} at {path}.");

        private const string UniGuiFolder = "Assets/UniGUI";
        private const string Samples = "Packages/media.lightside.unigui/Samples";
        private const string Fonts = "Assets/Fonts";

        private static readonly (string field, string face)[] StyleFaces =
        {
            ("candyFace", "Dosis-VariableFont_wght"), ("glossyFace", "Promo/lilitaone/LilitaOne-Regular"),
            ("neonFace", "Promo/tiltneon/TiltNeon[XROT,YROT]"), ("scifiFace", "Promo/orbitron/Orbitron[wght]"),
            ("retroFace", "Promo/pressstart2p/PressStart2P-Regular"), ("epicFace", "Promo/cinzel/Cinzel[wght]"),
            ("roundFace", "Nunito-VariableFont_wght"), ("techFace", "UniText/Saira-VariableFont_wdth,wght"),
            ("plainFace", "Promo/FiraSans-Medium")
        };
    }
}
