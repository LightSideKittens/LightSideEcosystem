using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightSide;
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
            "UniGUI Glyphs" => Controls + file + ".asset",
            _ => Controls + file + ".prefab",
        };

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

        /// <summary>
        /// Publishes every default the package holds. Answers how many were published, then one line with the reason for
        /// each that was refused.
        /// </summary>
        public static string[] PublishAll()
        {
            var lines = new List<string>();
            var published = 0;
            foreach (var folder in new[] { Controls, Shapes, Values })
            foreach (var path in Directory.GetFiles(FileUtil.GetPhysicalPath(folder)))
            {
                if (Path.GetExtension(path) is not (".prefab" or ".asset")) continue;
                try
                {
                    Publish(Path.GetFileNameWithoutExtension(path));
                    published++;
                }
                catch (InvalidOperationException refusal)
                {
                    lines.Add(refusal.Message);
                }
            }
            lines.Insert(0, $"published {published}, refused {lines.Count}");
            return lines.ToArray();
        }

        /// <summary>Copies the project copy of <paramref name="file"/> over its hidden file, and its .meta when the package had none.</summary>
        /// <exception cref="InvalidOperationException">The default has no project copy, or the copy names a managed type that no longer exists.</exception>
        public static void Publish(string file)
        {
            var source = Author(file);
            var missing = MissingTypes(source);
            if (missing.Length > 0)
                throw new InvalidOperationException(
                    $"[Lab] {file} is not published: its project copy names missing types, which the next migration pass has to convert: {string.Join(", ", missing)}.");
            var target = FileUtil.GetPhysicalPath(Hidden(file));
            File.Copy(source, target, true);
            if (!File.Exists(target + ".meta")) File.Copy(source + ".meta", target + ".meta");
        }

        private static string[] MissingTypes(string path) => UnityYaml.ParseDocuments(File.ReadAllText(path))
            .SelectMany(document => ManagedReferenceReader.Read(document).Values.Select(reference => reference.Type)
                .Concat(document.ManagedReferenceOverrides().Select(reference => reference.Type)))
            .Where(type => type.Class.Length > 0 && Type.GetType(
                (type.Namespace.Length > 0 ? type.Namespace + "." : "") + type.Class.Replace('/', '+') + ", " + type.Assembly) == null)
            .Select(type => type.Identity).Distinct().ToArray();

        private static string Guid(string file)
        {
            foreach (var line in File.ReadLines(file + ".meta"))
                if (line.StartsWith("guid: ", StringComparison.Ordinal))
                    return line.Substring(6).Trim();
            throw new InvalidDataException($"[Lab] {file}.meta carries no GUID.");
        }
    }
}
