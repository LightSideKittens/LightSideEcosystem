using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSide.Promo
{
    /// <summary>
    /// A scene's own colors for the UniGUI theme: the real control prefabs a scene spawns follow them instead of the
    /// project's, so the scene recolors them every frame the way a project would — by setting theme variables on a scope —
    /// without touching the project's settings or assets.
    /// </summary>
    /// <remarks>
    /// Every root it adopts gets a <see cref="UniScope"/> holding the colors written last; whatever below binds a theme
    /// color follows them at once.
    /// </remarks>
    public sealed class ScenePalette
    {
        private readonly Variable[] variables;
        private readonly Color[] written;
        private readonly List<UniScope> scopes = new();

        /// <summary>Takes the color variables of <paramref name="theme"/> as they are in <paramref name="mode"/>, its default when null.</summary>
        public ScenePalette(VariableCollection theme, VariableMode mode = null)
        {
            mode ??= theme.DefaultMode;
            var colors = new List<Variable>();
            foreach (var variable in theme.Variables)
                if (variable.ValueIn(mode) is PropertyValue<Color>)
                    colors.Add(variable);
            variables = colors.ToArray();
            written = new Color[variables.Length];
            for (var i = 0; i < variables.Length; i++) written[i] = ColorIn(variables[i], mode);
        }

        /// <summary>The color <paramref name="variable"/> holds in <paramref name="mode"/>.</summary>
        /// <exception cref="InvalidOperationException">The variable holds no color there.</exception>
        public static Color ColorIn(Variable variable, VariableMode mode)
            => variable.ValueIn(mode) is PropertyValue<Color> color
                ? color.Value
                : throw new InvalidOperationException($"[Promo] '{variable.Name}' holds no color in mode '{mode.Name}'.");

        /// <summary>How many colors the palette holds, in the theme's order.</summary>
        public int Count => variables.Length;

        /// <summary>The color <paramref name="index"/> was last written, or the theme's own before any write.</summary>
        public Color this[int index] => written[index];

        public Color this[string name] => written[IndexOf(name)];

        public string NameOf(int index) => variables[index].Name;

        /// <summary>The variable at <paramref name="index"/>.</summary>
        public Variable VariableAt(int index) => variables[index];

        /// <summary>The position of <paramref name="name"/>, matched case-insensitively.</summary>
        /// <exception cref="ArgumentException">The theme has no such color.</exception>
        public int IndexOf(string name)
        {
            for (var i = 0; i < variables.Length; i++)
                if (string.Equals(variables[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return i;
            throw new ArgumentException($"[Promo] The theme has no color '{name}'.", nameof(name));
        }

        /// <summary>Makes everything under <paramref name="root"/> that binds a theme color follow this palette.</summary>
        public void Adopt(GameObject root)
        {
            var scope = root.GetComponent<UniScope>() ?? root.AddComponent<UniScope>();
            scopes.Add(scope);
            for (var i = 0; i < variables.Length; i++) scope.Set(variables[i], written[i]);
        }

        /// <summary>Paints <paramref name="index"/> <paramref name="color"/>; a color already written changes nothing.</summary>
        public void Write(int index, Color color)
        {
            if (color == written[index]) return;
            written[index] = color;
            foreach (var scope in scopes)
                if (scope != null)
                    scope.Set(variables[index], color);
        }

        /// <summary>
        /// Writes the film's warm livery: every neutral color turned to the hue of <paramref name="theme"/>'s surface at
        /// its own lightness, the accent colors to the theme's orange and the focus ring to its coral.
        /// </summary>
        /// <remarks>
        /// A color counts as neutral below <see cref="NeutralSaturation"/>, which leaves status colors such as danger
        /// and success as they ship; a black color such as a scrim has no hue to turn.
        /// </remarks>
        public void Warm(Theme theme)
        {
            Color.RGBToHSV(theme.Surface, out var warmHue, out _, out _);
            for (var i = 0; i < variables.Length; i++)
            {
                var color = written[i];
                switch (variables[i].Name)
                {
                    case "Accent":
                    case "AccentSoft":
                        color = Theme.Fade(theme.Orange, color.a);
                        break;
                    case "Focus":
                        color = Theme.Fade(theme.Coral, color.a);
                        break;
                    default:
                        Color.RGBToHSV(color, out _, out var saturation, out var value);
                        if (saturation < NeutralSaturation)
                            color = Theme.Fade(
                                Color.HSVToRGB(warmHue, Mathf.Min(saturation * WarmSaturation, MaxWarmth), value), color.a);
                        break;
                }

                Write(i, color);
            }
        }

        private const float NeutralSaturation = 0.35f;
        private const float WarmSaturation = 1.2f;
        private const float MaxWarmth = 0.3f;
    }
}
