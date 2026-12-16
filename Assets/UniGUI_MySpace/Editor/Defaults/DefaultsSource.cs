using System;
using System.IO;
using UnityEditor;

namespace UniGUIDefaults
{
    /// <summary>
    /// UniGUI's default prefabs and theme collections as the labs edit them. The package keeps them in hidden folders, which the
    /// asset database never imports, and the Controls and Shapes settings pages copy them into the project with their
    /// GUIDs: a lab edits the project copy and <see cref="Publish"/> copies it back over the package's hidden file.
    /// </summary>
    public static class DefaultsSource
    {
        private const string Controls = "Packages/media.lightside.unigui/Defaults/Controls~/";
        private const string Shapes = "Packages/media.lightside.unigui/Defaults/Shapes~/";
        private const string Values = "Packages/media.lightside.unigui/Defaults/Values~/";

        /// <summary>The package's hidden file of the default prefab or collection named <paramref name="file"/>.</summary>
        public static string Hidden(string file) => file switch
        {
            "Shape" or "World Shape" => Shapes + file + ".prefab",
            _ when IsCollection(file) => Values + file + ".asset",
            GlyphsFile => Controls + file + ".asset",
            _ => Controls + file + ".prefab",
        };

        /// <summary>The default glyph set, kept beside the control prefabs that reference it.</summary>
        public const string GlyphsFile = "UniGUI Glyphs";

        private static bool IsCollection(string file) => file is "UniGUI Theme" or "UniGUI Motion";

        /// <summary>The project copy of the default <paramref name="file"/>, which carries the GUID of its hidden file.</summary>
        public static string Staged(string file)
        {
            var path = AssetDatabase.GUIDToAssetPath(Guid(FileUtil.GetPhysicalPath(Hidden(file))));
            if (string.IsNullOrEmpty(path) || AssetDatabase.GetMainAssetTypeAtPath(path) == null)
                throw new InvalidOperationException(
                    $"[Lab] {file} has no project copy; reload scripts or open the UniGUI settings pages to stage the defaults.");
            return path;
        }

        /// <summary>Where a lab saves the default <paramref name="file"/>: its project copy, or beside its siblings' when the package has none yet.</summary>
        public static string Author(string file)
        {
            if (File.Exists(FileUtil.GetPhysicalPath(Hidden(file)))) return Staged(file);
            var sibling = Staged(IsCollection(file) ? "UniGUI Theme" : file is "Shape" or "World Shape" ? "Shape" : "Button");
            return Path.GetDirectoryName(sibling)?.Replace('\\', '/') + "/" + file + Path.GetExtension(Hidden(file));
        }

        /// <summary>Copies the project copy of <paramref name="file"/> over its hidden file, and its .meta when the package had none.</summary>
        public static void Publish(string file)
        {
            var source = Author(file);
            var target = FileUtil.GetPhysicalPath(Hidden(file));
            File.Copy(source, target, true);
            if (!File.Exists(target + ".meta")) File.Copy(source + ".meta", target + ".meta");
        }

        private static string Guid(string file)
        {
            foreach (var line in File.ReadLines(file + ".meta"))
                if (line.StartsWith("guid: ", StringComparison.Ordinal))
                    return line.Substring(6).Trim();
            throw new InvalidDataException($"[Lab] {file}.meta carries no GUID.");
        }
    }
}
