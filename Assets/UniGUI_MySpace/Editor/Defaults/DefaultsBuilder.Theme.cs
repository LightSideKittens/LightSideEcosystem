using System;
using System.Linq;
using LightSide;
using UnityEditor;
using UnityEngine;

namespace UniGUIDefaults
{
    public static partial class DefaultsBuilder
    {
        private const string ThemeFile = "UniGUI Theme";
        private const string SettingsSeed = "Packages/media.lightside.unigui/Defaults/UniValuesSettings.asset";

        /// <summary>
        /// The state-layer tokens: the layer's color (the mode's ink at full opacity), the tints that show it on hover,
        /// focus and press (white at Material 3's opacities), and the opacity of a refused control.
        /// </summary>
        private static readonly (string field, string name)[] StateTokenNames =
        {
            ("stateLayer", "State Layer"),
            ("stateHover", "State Hover"),
            ("stateFocus", "State Focus"),
            ("statePressed", "State Pressed"),
            ("stateDisabled", "State Disabled"),
        };

        private static VariableCollection theme;

        /// <summary>Writes the theme collection: a Dark and a Light mode, one color variable per swatch, ids kept across rewrites.</summary>
        private static VariableCollection ThemeCollection()
        {
            var path = DefaultsSource.Author(ThemeFile);
            var collection = AssetDatabase.LoadAssetAtPath<VariableCollection>(path);
            if (collection == null)
            {
                collection = ScriptableObject.CreateInstance<VariableCollection>();
                collection.DefaultMode.Name = "Dark";
                collection.AddMode("Light");
                AssetDatabase.CreateAsset(collection, path);
            }
            var colors = PropertyValueAdapters.Get<Color>();
            var dark = collection.FindModeByName("Dark") ?? throw new InvalidOperationException($"[Lab] {path} has no Dark mode.");
            var light = collection.FindModeByName("Light") ?? throw new InvalidOperationException($"[Lab] {path} has no Light mode.");
            foreach (var (name, color) in Swatches)
            {
                var lightColor = Array.Find(LightSwatches, entry => entry.name == name).color;
                var variable = collection.FindByName(name);
                if (variable == null)
                {
                    var cells = new PropertyValue[collection.Modes.Count];
                    cells[collection.IndexOf(dark)] = colors.Write(color);
                    cells[collection.IndexOf(light)] = colors.Write(lightColor);
                    collection.Add(new Variable(name, cells));
                    continue;
                }
                ((PropertyValue<Color>)variable.ValueIn(dark)).Value = color;
                ((PropertyValue<Color>)variable.ValueIn(light)).Value = lightColor;
            }
            var ink = Array.Find(Swatches, entry => entry.name == "Ink").color;
            var lightInk = Array.Find(LightSwatches, entry => entry.name == "Ink").color;
            Token(collection, dark, light, "State Layer", ink.Alpha(1f), lightInk.Alpha(1f));
            Token(collection, dark, light, "State Hover", Color.white.Alpha(0.08f), Color.white.Alpha(0.08f));
            Token(collection, dark, light, "State Focus", Color.white.Alpha(0.1f), Color.white.Alpha(0.1f));
            Token(collection, dark, light, "State Pressed", Color.white.Alpha(0.1f), Color.white.Alpha(0.1f));
            Token(collection, dark, light, "State Disabled", 0.38f, 0.38f);
            EditorUtility.SetDirty(collection);
            return theme = collection;
        }

        private static void Token<T>(VariableCollection collection, VariableMode dark, VariableMode light, string name, T darkValue, T lightValue)
        {
            var values = PropertyValueAdapters.Get<T>();
            var variable = collection.FindByName(name);
            if (variable == null)
            {
                var cells = new PropertyValue[collection.Modes.Count];
                cells[collection.IndexOf(dark)] = values.Write(darkValue);
                cells[collection.IndexOf(light)] = values.Write(lightValue);
                collection.Add(new Variable(name, cells));
                return;
            }
            ((PropertyValue<T>)variable.ValueIn(dark)).Value = darkValue;
            ((PropertyValue<T>)variable.ValueIn(light)).Value = lightValue;
        }

        /// <summary>
        /// Names the theme's state-layer tokens in the package's seed of the values settings and in the project's copy, and
        /// lets the player's dark-scheme preference pick the theme's mode at their root: Dark while it holds, else Light.
        /// </summary>
        private static void StateTokens()
        {
            var seed = AssetDatabase.LoadAssetAtPath<UniValuesSettings>(SettingsSeed)
                       ?? throw new InvalidOperationException($"[Lab] {SettingsSeed} is missing.");
            var dark = theme.FindModeByName("Dark").Id;
            var light = theme.FindModeByName("Light").Id;
            foreach (var settings in new[] { seed, UniValuesSettings.Instance })
            {
                var serialized = new SerializedObject(settings);
                foreach (var (field, name) in StateTokenNames)
                {
                    var variable = theme.FindByName(name);
                    serialized.FindProperty(field + ".collection").objectReferenceValue = theme;
                    serialized.FindProperty(field + ".id").stringValue = variable.Id;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var pick = settings.Root.Modes.FirstOrDefault(m => m.Collection == theme);
                if (pick?.Source is not PreferenceModeSource { Preference: PlayerPreference.DarkScheme } follows
                    || follows.WhenOn != dark || follows.WhenOff != light)
                    settings.Root.SetModeSource(theme, new PreferenceModeSource { WhenOn = dark, WhenOff = light });
                EditorUtility.SetDirty(settings);
            }
        }

        private static Variable ThemeVariable(string name)
        {
            theme ??= AssetDatabase.LoadAssetAtPath<VariableCollection>(DefaultsSource.Staged(ThemeFile));
            return theme.FindByName(name) ?? throw new ArgumentException($"[Lab] The theme has no color '{name}'.", nameof(name));
        }

        private static Color ThemeColor(string name) => Array.Find(Swatches, entry => entry.name == name).color;

        /// <summary>Gives <paramref name="paint"/> the theme color <paramref name="name"/> as its base, bound when the prefab is saved.</summary>
        private static ShapePaint Themed(ShapePaint paint, string name)
        {
            paint.Color = ThemeColor(name);
            return ThemeBinding.Paint(paint, name);
        }

        /// <summary>A chart palette color holding the theme color <paramref name="name"/>, bound when the prefab is saved.</summary>
        private static ChartColor ThemedColor(string name) => ThemeBinding.Chart(new ChartColor { Color = ThemeColor(name) }, name);

        /// <summary>Colors <paramref name="text"/> with the theme color <paramref name="name"/>, bound when the prefab is saved.</summary>
        private static UniText ThemedText(UniText text, string name)
        {
            text.color = ThemeColor(name);
            return ThemeBinding.Text(text, name);
        }

        /// <summary>Writes the theme color <paramref name="color"/>, or the text's own, at <paramref name="opacity"/> while its control holds <paramref name="state"/>.</summary>
        private static void ThemedTextRule(UniText text, string state, float seconds, Ease ease, float opacity, string color = null)
            => ThemeBinding.TextRule(text, state, seconds, ease, opacity, color);

        /// <summary>Binds every themed paint, text and chart color under <paramref name="root"/> to its theme variable and writes its text rules.</summary>
        private static void BindThemed(GameObject root) => ThemeBinding.Bind(root, ThemeVariable);
    }
}
