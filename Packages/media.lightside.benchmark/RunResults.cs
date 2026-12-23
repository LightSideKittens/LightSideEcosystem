using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace LightSide.Benchmark
{
    /// <summary>Hands the results of a finished run to the test service that launched the player.</summary>
    public static class RunResults
    {
        /// <summary>
        /// Delivers <paramref name="files"/> through the game loop of the device and reports the run complete. Does
        /// nothing on platforms without a game loop, whose results CI reads from the persistent data folder.
        /// </summary>
        /// <remarks>
        /// Android collects a single output file per run, so the files travel in one archive with the
        /// <c>Screenshots</c> and <c>Logs</c> folders of the persistent data folder, and the call does not return: the
        /// process ends. iOS collects every file by itself.
        /// </remarks>
        public static void Deliver(string archiveName, IReadOnlyList<(string fileName, string contents)> files)
        {
#if UNITY_IOS && !UNITY_EDITOR
            foreach (var (fileName, contents) in files)
                FirebaseTestLabiOS.WriteResults(fileName, contents);
            FirebaseTestLabiOS.NotifyTestComplete();
            System.Threading.Thread.Sleep(500);
#elif UNITY_ANDROID && !UNITY_EDITOR
            FirebaseTestLabAndroid.WriteResultsArchive(BuildArchive(files), archiveName);
            FirebaseTestLabAndroid.NotifyTestComplete();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static byte[] BuildArchive(IReadOnlyList<(string fileName, string contents)> files)
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                foreach (var (fileName, contents) in files)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(fileName).Open());
                    writer.Write(contents);
                }
                AddFolder(zip, "Screenshots", "*.png", "screenshots/");
                AddFolder(zip, "Logs", "*.log", "logs/");
            }
            return buffer.ToArray();
        }

        /// <summary>The running player still holds its log open for writing, hence the shared read.</summary>
        private static void AddFolder(ZipArchive zip, string folder, string pattern, string entryPrefix)
        {
            var directory = Path.Combine(Application.persistentDataPath, folder);
            if (!Directory.Exists(directory)) return;
            foreach (var path in Directory.GetFiles(directory, pattern))
            {
                using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var entry = zip.CreateEntry(entryPrefix + Path.GetFileName(path)).Open();
                source.CopyTo(entry);
            }
        }
#endif
    }
}
