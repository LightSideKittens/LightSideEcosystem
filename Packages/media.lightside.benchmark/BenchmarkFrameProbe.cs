using System;
using System.Diagnostics;
using UnityEngine.LowLevel;

namespace LightSide.Benchmark
{
    /// <summary>
    /// Stopwatch windows over the player loop, refreshed every frame once installed.
    /// The update window runs from the end of <c>Initialization</c> to the end of <c>PreLateUpdate</c>:
    /// the frame's script and engine work, with rendering, present and frame pacing left outside. It must
    /// close before <c>PostLateUpdate</c> — that is where the display wait lives, and a window spanning it
    /// reads the refresh interval instead of the work, which on a paced device hides everything cheaper than
    /// one frame. It covers every participant that ticks in Update or LateUpdate; work scheduled into
    /// <c>PostLateUpdate</c> goes unseen.
    /// The canvas window spans <c>PostLateUpdate.PlayerUpdateCanvases</c>, where <c>Canvas.preWillRenderCanvases</c>
    /// and <c>Canvas.willRenderCanvases</c> run (uGUI layout and every text engine that rebuilds there), through
    /// <c>PostLateUpdate.UIElementsRepaintPanels</c>, where UI Toolkit generates its text, fills its atlas and builds its
    /// meshes. Unity 2022.3 has no such system and repaints UI Toolkit outside the window, so there the window holds
    /// none of UI Toolkit's text work.
    /// The frame window runs from the end of <c>Initialization</c> to the start of
    /// <c>PostLateUpdate.PresentAfterDraw</c>: all main-thread work of the frame including render submission.
    /// Desktop players wait for the previous present outside it; Android (Vulkan) players wait inside it, so there it
    /// reads the refresh interval and FrameTimingManager's main-thread time is the frame's work.
    /// </summary>
    /// <remarks>
    /// Every value describes the most recent frame whose window closed, so a coroutine reading after
    /// <c>yield return null</c> sees the frame in which it last ran.
    /// </remarks>
    public static class BenchmarkFrameProbe
    {
        internal struct StartMarker { }
        private struct EndMarker { }
        private struct CanvasStartMarker { }
        private struct CanvasEndMarker { }
        private struct FrameEndMarker { }

        private static long startTimestamp;
        private static long canvasTimestamp;
        private static int startCollections;
        private static long startObjects;
        private static bool installed;

        /// <summary>Milliseconds the update window of the most recently completed frame spanned.</summary>
        public static double LastMilliseconds { get; private set; }

        /// <summary>Milliseconds the canvas window of the most recently completed frame spanned.</summary>
        public static double LastCanvasMilliseconds { get; private set; }

        /// <summary>Milliseconds the frame window of the most recently completed frame spanned.</summary>
        public static double LastFrameMilliseconds { get; private set; }

        /// <summary>Garbage collections that completed inside the frame window of the most recently completed frame.</summary>
        public static int LastFrameCollections { get; private set; }

        /// <summary>
        /// Managed objects every thread allocated inside the frame window of the most recently completed frame; zero
        /// where <see cref="BenchmarkObjectAllocation"/> is unavailable.
        /// </summary>
        public static long LastFrameObjects { get; private set; }

        /// <summary>Adds the probe's markers to the current player loop; a second call while installed does nothing.</summary>
        public static void Install()
        {
            if (installed) return;
#if UNITY_6000_0_OR_NEWER
            var canvasEnd = LoopSystem(PlayerLoop.GetCurrentPlayerLoop(), typeof(UnityEngine.PlayerLoop.PostLateUpdate),
                "UIElementsRepaintPanels");
#else
            var canvasEnd = typeof(UnityEngine.PlayerLoop.PostLateUpdate.PlayerUpdateCanvases);
#endif
            CoreLoop.AddLoopSystem(typeof(UnityEngine.PlayerLoop.Initialization), null, true, typeof(StartMarker), BeginFrame);
            CoreLoop.AddLoopSystem(typeof(UnityEngine.PlayerLoop.PreLateUpdate), null, true, typeof(EndMarker), EndUpdate);
            CoreLoop.AddLoopSystem(typeof(UnityEngine.PlayerLoop.PostLateUpdate),
                typeof(UnityEngine.PlayerLoop.PostLateUpdate.PlayerUpdateCanvases), false,
                typeof(CanvasStartMarker), BeginCanvas);
            CoreLoop.AddLoopSystem(typeof(UnityEngine.PlayerLoop.PostLateUpdate), canvasEnd, true,
                typeof(CanvasEndMarker), EndCanvas);
            CoreLoop.AddLoopSystem(typeof(UnityEngine.PlayerLoop.PostLateUpdate),
                typeof(UnityEngine.PlayerLoop.PostLateUpdate.PresentAfterDraw), false,
                typeof(FrameEndMarker), EndFrame);
            installed = true;
        }

        /// <summary>Removes the probe's markers from the current player loop.</summary>
        public static void Uninstall()
        {
            if (!installed) return;
            CoreLoop.RemoveLoopSystem(typeof(StartMarker));
            CoreLoop.RemoveLoopSystem(typeof(EndMarker));
            CoreLoop.RemoveLoopSystem(typeof(CanvasStartMarker));
            CoreLoop.RemoveLoopSystem(typeof(CanvasEndMarker));
            CoreLoop.RemoveLoopSystem(typeof(FrameEndMarker));
            installed = false;
        }

        private static void BeginFrame()
        {
            startCollections = GC.CollectionCount(0);
            startObjects = BenchmarkObjectAllocation.Count;
            startTimestamp = Stopwatch.GetTimestamp();
        }

        private static void EndUpdate() => LastMilliseconds = Since(startTimestamp);

        private static void BeginCanvas() => canvasTimestamp = Stopwatch.GetTimestamp();

        private static void EndCanvas() => LastCanvasMilliseconds = Since(canvasTimestamp);

        private static void EndFrame()
        {
            LastFrameMilliseconds = Since(startTimestamp);
            LastFrameCollections = GC.CollectionCount(0) - startCollections;
            LastFrameObjects = BenchmarkObjectAllocation.Count - startObjects;
        }

        private static double Since(long timestamp) =>
            (Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;

        /// <summary>The type of a phase's player loop system found by name, for systems whose type Unity keeps internal.</summary>
        static Type LoopSystem(PlayerLoopSystem root, Type phaseType, string name)
        {
            foreach (var phase in root.subSystemList)
                if (phase.type == phaseType && phase.subSystemList != null)
                    foreach (var child in phase.subSystemList)
                        if (child.type != null && child.type.Name == name)
                            return child.type;
            throw new InvalidOperationException($"The player loop is missing {phaseType.Name}.{name}.");
        }
    }
}
