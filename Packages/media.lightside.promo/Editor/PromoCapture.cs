using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LightSide.Promo
{
    /// <summary>
    /// The capture commands: every frame of the open scene's reel as a PNG sequence, or a sample of them tiled into one
    /// contact sheet, both rendered by <see cref="FilmRenderer"/>.
    /// </summary>
    /// <remarks>
    /// Deliberately does not use Unity Recorder: <see cref="FilmRenderer"/> steps the reel through its own time, so a
    /// capture is the same film however fast the machine is. Encoding to a video is ffmpeg's job, outside Unity.
    /// <para>
    /// A command enters Play Mode, where the kit's controls run, renders a few frames an editor frame, and leaves Play
    /// Mode when it is done, fails, or is canceled.
    /// </para>
    /// <para>
    /// The contact sheet is the point. A reviewer — human or otherwise — who cannot watch a video can still read one
    /// tiled still, and every shot in this repository that shipped unreviewed shipped broken.
    /// </para>
    /// <para>
    /// Row 0 of a <see cref="Texture2D"/> is its bottom row, so the sheet's first tile is written to its last row
    /// and the grid still reads top-left to bottom-right.
    /// </para>
    /// </remarks>
    internal static class PromoCapture
    {
        private const int SheetColumns = 4;
        private const int SheetTiles = 12;
        private const int SheetTileWidth = 480;
        private const int FramesPerStep = 30;
        private const string OutputRoot = "Recordings/Promo";

        /// <summary>The menu command to run once Play Mode is entered, kept over the domain reload that may come with it.</summary>
        private const string PendingKey = "LightSide.Promo.Capture";

        private static IEnumerator<object> running;

        [InitializeOnLoadMethod]
        private static void Hook() => EditorApplication.playModeStateChanged += OnPlayMode;

        [MenuItem(PromoMenu.Tools.CaptureFrames, false, 30)]
        private static void CaptureFrames() => Begin(PromoMenu.Tools.CaptureFrames);

        [MenuItem(PromoMenu.Tools.ContactSheet, false, 31)]
        private static void ContactSheet() => Begin(PromoMenu.Tools.ContactSheet);

        private static void Begin(string command)
        {
            if (running != null) return;

            var reel = PromoSceneCommands.FindReel();
            if (!reel)
            {
                Debug.LogWarning("No Reel in the open scene. Run " + PromoMenu.Tools.CreateReel + " first.");
                return;
            }

            var canvas = reel.GetComponentInParent<Canvas>();
            if (!canvas || !canvas.worldCamera)
            {
                Debug.LogWarning("The reel's canvas has no camera; there is nothing to render from.");
                return;
            }

            if (EditorApplication.isPlaying)
            {
                Run(command);
                return;
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                Debug.LogWarning("A capture runs in Play Mode, which the project's compile errors keep closed.");
                return;
            }

            SessionState.SetString(PendingKey, command);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) End();
            if (change != PlayModeStateChange.EnteredPlayMode) return;

            var command = SessionState.GetString(PendingKey, string.Empty);
            SessionState.EraseString(PendingKey);
            if (command.Length > 0) Run(command);
        }

        private static void Run(string command)
        {
            var reel = PromoSceneCommands.FindReel();
            var directory = Path.Combine(Directory.GetCurrentDirectory(), OutputRoot);
            Directory.CreateDirectory(directory);
            running = command == PromoMenu.Tools.ContactSheet ? Sheet(reel, directory) : Frames(reel, directory);
            EditorApplication.update += Step;
        }

        private static void Step()
        {
            var more = false;
            try
            {
                more = running.MoveNext();
            }
            finally
            {
                if (!more)
                {
                    End();
                    EditorApplication.ExitPlaymode();
                }
            }
        }

        private static void End()
        {
            if (running == null) return;
            running.Dispose();
            running = null;
            EditorApplication.update -= Step;
            EditorUtility.ClearProgressBar();
            EditorApplication.isPaused = false;
        }

        private static IEnumerator<object> Frames(Reel reel, string directory)
        {
            var count = reel.FrameCount;
            var next = 0;
            while (next < count)
            {
                if (EditorUtility.DisplayCancelableProgressBar("Promo", $"Frame {next + 1} / {count}", next / (float)count)) break;
                FilmRenderer.Frames(reel, next, FramesPerStep, 1, reel.CaptureScale, directory, out next);
                yield return null;
            }

            WriteCueSheet(reel, directory);
            var size = reel.FrameSize * reel.CaptureScale;
            Debug.Log($"Promo: {next} of {count} frames at {size.x}x{size.y} -> {directory}");
        }

        private static IEnumerator<object> Sheet(Reel reel, string directory)
        {
            var last = reel.FrameCount - 1;
            var rows = Mathf.CeilToInt(SheetTiles / (float)SheetColumns);
            var tile = new Vector2Int(SheetTileWidth, Mathf.RoundToInt(SheetTileWidth * reel.FrameSize.y / (float)reel.FrameSize.x));
            var sheet = new Texture2D(tile.x * SheetColumns, tile.y * rows, TextureFormat.RGB24, false);
            try
            {
                for (var i = 0; i < SheetTiles; i++)
                {
                    var corner = new Vector2Int(i % SheetColumns * tile.x, (rows - 1 - i / SheetColumns) * tile.y);
                    FilmRenderer.Render(reel, Mathf.RoundToInt(i * last / (float)(SheetTiles - 1)), 1, 1, tile,
                        (_, shot) => sheet.SetPixels(corner.x, corner.y, tile.x, tile.y, shot.GetPixels()), out _);
                    yield return null;
                }

                var path = Path.Combine(directory, "contact.png");
                File.WriteAllBytes(path, sheet.EncodeToPNG());
                Debug.Log($"Promo: contact sheet -> {path}");
            }
            finally
            {
                ObjectUtils.SafeDestroy(sheet);
            }
        }

        /// <summary>
        /// Writes the reel's cues beside the frames, as <c>seconds,frame,name</c>.
        /// </summary>
        /// <remarks>
        /// The audio track is laid against this outside Unity. A frame-stepped capture runs faster or slower than a
        /// clock by definition, so there is no sound to record while it runs.
        /// </remarks>
        private static void WriteCueSheet(Reel reel, string directory)
        {
            var cues = reel.CueSheet();
            if (cues.Count == 0) return;

            var text = new StringBuilder("seconds,frame,name\n");
            for (var i = 0; i < cues.Count; i++)
                text.Append(cues[i].At.ToString("0.000", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(Mathf.RoundToInt(cues[i].At * reel.Fps))
                    .Append(',')
                    .Append(cues[i].Name)
                    .Append('\n');

            File.WriteAllText(Path.Combine(directory, "cues.csv"), text.ToString());
        }
    }
}
