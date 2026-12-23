using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace LightSide.Promo
{
    /// <summary>
    /// Renders a reel's frames in Play Mode, with motion blur where the picture moves fast when the reel has a shutter.
    /// </summary>
    /// <remarks>
    /// Blur is temporal supersampling: a frame whose picture differs enough from the previous frame's is rendered again
    /// at evenly spaced moments across the reel's shutter (<see cref="Reel.Shutter"/>), which opens at the frame's own
    /// time, and those samples are averaged in linear light. How many samples a frame gets follows how much its picture
    /// changed, so still frames cost one render and a whip gets enough samples to read as a streak rather than as copies.
    /// <para>
    /// Every render moves forward in reel time: the frame's own render is the shutter's first sample. Controls that keep
    /// state between frames — eased transitions, open surfaces, anything driven by real input events — then only ever
    /// continue, across calls as well: Play Mode is held paused, so nothing moves between calls, and a call picks up
    /// where the last left off. A call starts them from rest only at the reel's first frame, on another reel or size,
    /// or when the player ran a frame since the last call. The camera keeps rendering into the frame and the canvas
    /// keeps the frame's scale after a call, so nothing lays out again for the editor's window between calls.
    /// </para>
    /// <para>
    /// A call ends early, after the frame it is on, once it holds too much graphics memory, and the next call goes on from
    /// the frame it reports.
    /// </para>
    /// </remarks>
    public static class FilmRenderer
    {
        private static RenderTexture target;
        private static RenderTexture sum;
        private static RenderTexture probe;
        private static Texture2D probeRead;
        private static Color32[] previous;
        private static int previousFrame = int.MinValue;
        private static Material accumulate;

        /// <summary>
        /// Graphics memory one call may come to hold before it stops after the frame it is on. D3D12 frees GPU memory and
        /// Unity its unused temporary render textures only when an editor frame ends, so every render of a call keeps its
        /// scratch memory until the call returns — the surfaces of effects whose sources change size from one render to
        /// the next included.
        /// </summary>
        private const long MaxHeldBytes = 1536L * 1024 * 1024;

        private const int ProbeWidth = 240;
        private const int ProbeHeight = 135;

        /// <summary>Mean luma difference to the previous frame's probe, out of 255, below which a frame is not blurred.</summary>
        private const float StillDifference = 0.25f;

        /// <summary>Samples per unit of that difference, and the most a frame may get.</summary>
        private const float SamplesPerDifference = 2f;

        private const int MaxSamples = 32;

        static FilmRenderer() => EditorLifecycle.UnmanagedCleaning += Release;

        /// <summary>
        /// Writes every <paramref name="stride"/>-th frame of the <paramref name="count"/> frames from
        /// <paramref name="from"/> to <paramref name="folder"/> as <c>f_00000.png</c>, <paramref name="scale"/> pixels to a
        /// point, and reports what it did.
        /// </summary>
        /// <param name="next">The frame the next call goes on from; at or past the last one asked for when the call wrote them all.</param>
        /// <exception cref="InvalidOperationException">The editor is not in Play Mode, or a slide of the reel is not built.</exception>
        public static string Frames(Reel reel, int from, int count, int stride, int scale, string folder, out int next)
        {
            Directory.CreateDirectory(folder);
            var writer = new PngWriter();
            try
            {
                return Render(reel, from, count, stride, reel.FrameSize * scale,
                           (frame, texture) => writer.Write(texture, Path.Combine(folder, $"f_{frame:D5}.png")), out next) +
                       $", waited {writer.Waited.ElapsedMilliseconds} ms for the PNG writers";
            }
            finally
            {
                writer.Finish();
            }
        }

        /// <summary>
        /// Renders frames as <see cref="Frames"/> does, <paramref name="size"/> large, handing each to
        /// <paramref name="take"/>; the texture carries the next frame after it returns.
        /// </summary>
        internal static string Render(Reel reel, int from, int count, int stride, Vector2Int size, Action<int, Texture2D> take,
            out int next)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException(
                    "Film frames render in Play Mode: UniGUI controls such as the calendar, the wheel pickers and state fades only run while playing.");
            var canvas = reel.GetComponentInParent<Canvas>();
            var camera = canvas.worldCamera;
            Prepare(size);

            EditorApplication.isPaused = true;
            reel.Playing = false;
            if (from == 0) reel.Rebuild();
            if (from == 0 || reel != posedReel || size != posedSize || Time.frameCount != posedFrame) posed = float.NaN;
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            var end = Mathf.Min(reel.FrameCount, from + count);
            var frameTime = 1f / reel.Fps;
            var shutter = reel.Shutter;
            next = from;
            var clock = Stopwatch.StartNew();
            var rendered = 0;
            var blurred = 0;
            var mostSamples = 1;
            var memoryAtStart = Profiler.GetAllocatedMemoryForGraphicsDriver();
            var mostHeld = 0L;
            var shooting = new Stopwatch();
            var reading = new Stopwatch();
            try
            {
                canvas.scaleFactor = size.x / (float)reel.FrameSize.x;
                for (; next < end && mostHeld < MaxHeldBytes; next += stride)
                {
                    var frame = next;
                    var time = frame * frameTime;
                    shooting.Start();
                    if (shutter > 0f && previousFrame != frame - 1)
                    {
                        Shoot(reel, camera, time - frameTime);
                        previous = Probe();
                    }

                    Shoot(reel, camera, time);
                    var samples = 1;
                    if (shutter > 0f)
                    {
                        var current = Probe();
                        samples = SamplesFor(Difference(previous, current));
                        previous = current;
                        previousFrame = frame;
                    }

                    if (samples > 1)
                    {
                        accumulate.SetFloat(WeightId, 1f);
                        Graphics.Blit(target, sum, accumulate);
                        for (var i = 1; i < samples; i++)
                        {
                            Shoot(reel, camera, time + i / (float)samples * shutter * frameTime);
                            accumulate.SetFloat(WeightId, 1f / (i + 1));
                            Graphics.Blit(target, sum, accumulate);
                        }

                        Graphics.Blit(sum, target);
                        blurred++;
                        mostSamples = Mathf.Max(mostSamples, samples);
                    }

                    shooting.Stop();
                    reading.Start();
                    RenderTexture.active = target;
                    texture.ReadPixels(new Rect(0f, 0f, size.x, size.y), 0, 0, false);
                    reading.Stop();
                    take(frame, texture);
                    rendered++;
                    mostHeld = Math.Max(mostHeld, Profiler.GetAllocatedMemoryForGraphicsDriver() - memoryAtStart);
                }
            }
            finally
            {
                RenderTexture.active = null;
                posedReel = reel;
                posedSize = size;
                posedFrame = Time.frameCount;
                ObjectUtils.SafeDestroy(texture);
            }

            var each = rendered == 0 ? 0 : clock.ElapsedMilliseconds / rendered;
            var share = rendered == 0 ? 1 : rendered;
            return $"rendered {from}..{next - stride} of {reel.FrameCount} at {size.x}x{size.y}, {each} ms a frame " +
                   $"(posing and rendering {shooting.ElapsedMilliseconds / share}, reading back {reading.ElapsedMilliseconds / share}), " +
                   $"{blurred} blurred, up to {mostSamples} samples, held {mostHeld / (1024 * 1024)} MB";
        }

        private static void Prepare(Vector2Int size)
        {
            if (target == null || target.width != size.x || target.height != size.y)
            {
                Release();
                target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32) { name = "FilmRender" };
                sum = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGBHalf) { name = "FilmShutter" };
                previousFrame = int.MinValue;
            }

            if (probe == null)
            {
                probe = new RenderTexture(ProbeWidth, ProbeHeight, 0, RenderTextureFormat.ARGB32) { name = "FilmProbe" };
                probeRead = new Texture2D(ProbeWidth, ProbeHeight, TextureFormat.RGBA32, false);
            }

            if (accumulate == null)
                accumulate = new Material(Shader.Find("Hidden/FilmAccumulate")
                                          ?? throw new InvalidOperationException("Hidden/FilmAccumulate is missing."));
        }

        private static void Release()
        {
            if (target) target.Release();
            if (sum) sum.Release();
            if (probe) probe.Release();
            ObjectUtils.SafeDestroy(target);
            ObjectUtils.SafeDestroy(sum);
            ObjectUtils.SafeDestroy(probe);
            ObjectUtils.SafeDestroy(probeRead);
            ObjectUtils.SafeDestroy(accumulate);
            target = sum = probe = null;
            probeRead = null;
            accumulate = null;
        }

        private static void Shoot(Reel reel, Camera camera, float seconds)
        {
            camera.targetTexture = target;
            Advance(reel, Mathf.Max(0f, seconds));
            RequireBuilt(reel);
            foreach (var other in Camera.allCameras)
                if (other != camera && other.targetTexture != null) other.Render();
            camera.Render();
        }

        private static void RequireBuilt(Reel reel)
        {
            for (var i = 0; i < reel.transform.childCount; i++)
                if (reel.transform.GetChild(i).TryGetComponent<Slide>(out var slide) && !slide.IsBuilt)
                    throw new InvalidOperationException(
                        $"[Promo] '{slide.name}' ({slide.GetType().Name}) is not built, so the film would have a hole; the console holds its error.");
        }

        /// <summary>
        /// Brings the reel and every control in it to <paramref name="seconds"/>: the reel posed and the core loop
        /// ticked in short steps of reel time, so a control eases between its states — a switch sliding on, a chart's
        /// bars growing — exactly as it would at that moment of playback.
        /// </summary>
        /// <remarks>
        /// Controls keep their own transition state, so a frame is a function of the time alone only if that state is.
        /// Moving forward a little continues from the last moment; any other move starts again from rest
        /// <see cref="PreRoll"/> earlier, where every transition still running at <paramref name="seconds"/> has not yet
        /// begun. The two paths agree to within one <see cref="Step"/> of a transition's progress.
        /// </remarks>
        private static void Advance(Reel reel, float seconds)
        {
            if (!(seconds >= posed && seconds - posed <= PreRoll))
            {
                posed = Mathf.Max(0f, seconds - PreRoll);
                reel.Seek(posed);
                Tick(SettleStep);
            }

            while (posed < seconds)
            {
                var next = Mathf.Min(seconds, posed + Step);
                reel.Seek(next);
                Tick(next - posed);
                posed = next;
            }
        }

        /// <summary>
        /// Runs one frame <paramref name="seconds"/> long as the player would: the core loop's frame advanced, its update
        /// phases ticked, and the canvases updated, so what the kit drives from the canvas update — layout motion, scroll
        /// glides, captures — moves by that frame too.
        /// </summary>
        private static void Tick(float seconds)
        {
            delta ??= typeof(CoreLoop).GetProperty(nameof(CoreLoop.DeltaTime));
            unscaled ??= typeof(CoreLoop).GetProperty(nameof(CoreLoop.UnscaledDeltaTime));
            frame ??= typeof(CoreLoop).GetProperty(nameof(CoreLoop.Frame));
            tick ??= typeof(Phase).GetMethod("Tick",
                BindingFlags.Instance | BindingFlags.NonPublic);
            frame.SetValue(null, CoreLoop.Frame + 1);
            delta.SetValue(null, seconds);
            unscaled.SetValue(null, seconds);
            tick.Invoke(CoreLoop.Updating, null);
            tick.Invoke(CoreLoop.LateUpdating, null);
            Canvas.ForceUpdateCanvases();
        }

        private static PropertyInfo delta;
        private static PropertyInfo unscaled;
        private static PropertyInfo frame;
        private static MethodInfo tick;

        /// <summary>The reel time the controls were last brought to; NaN until a render call starts from rest.</summary>
        private static float posed = float.NaN;

        /// <summary>The reel, frame size and player frame the last call left the controls at, which a call continues from.</summary>
        private static Reel posedReel;

        private static Vector2Int posedSize;
        private static int posedFrame = -1;

        /// <summary>A step long enough that every control state arrives: the rest a pre-roll starts from.</summary>
        private const float SettleStep = 10f;

        /// <summary>How far before a frame a render starting from rest begins: longer than any control transition.</summary>
        private const float PreRoll = 0.6f;

        private const float Step = 1f / 120f;

        /// <summary>The last shot, scaled down to the probe's size and read back.</summary>
        private static Color32[] Probe()
        {
            Graphics.Blit(target, probe);
            RenderTexture.active = probe;
            probeRead.ReadPixels(new Rect(0f, 0f, ProbeWidth, ProbeHeight), 0, 0, false);
            probeRead.Apply(false);
            return probeRead.GetPixels32();
        }

        private static float Difference(Color32[] a, Color32[] b)
        {
            long total = 0;
            for (var i = 0; i < a.Length; i++)
            {
                var la = a[i].r * 54 + a[i].g * 183 + a[i].b * 19;
                var lb = b[i].r * 54 + b[i].g * 183 + b[i].b * 19;
                total += Mathf.Abs(la - lb);
            }

            return total / 256f / a.Length;
        }

        private static int SamplesFor(float difference) => difference < StillDifference
            ? 1
            : Mathf.Clamp(Mathf.CeilToInt(difference * SamplesPerDifference), 3, MaxSamples);

        private static readonly int WeightId = Shader.PropertyToID("_Weight");

        /// <summary>
        /// Compresses frames to PNG and writes them on worker threads, at most one frame per core the editor's own
        /// threads leave free, so the next frame renders while earlier ones compress.
        /// </summary>
        /// <remarks>
        /// A frame's pixels are copied out of the readback texture before <see cref="Write"/> returns, so the texture can
        /// take the next frame at once. <see cref="Finish"/> waits for every file and throws the first failure.
        /// </remarks>
        private sealed class PngWriter
        {
            private static readonly ConcurrentBag<byte[]> buffers = new();
            private readonly SemaphoreSlim slots = new(Mathf.Max(1, Environment.ProcessorCount - 4));
            private readonly List<Task> writes = new();

            /// <summary>The time the render loop spent waiting for a free writer or for the last files.</summary>
            public Stopwatch Waited { get; } = new();

            public void Write(Texture2D texture, string path)
            {
                Waited.Start();
                slots.Wait();
                Waited.Stop();
                var pixels = texture.GetRawTextureData<byte>();
                if (!buffers.TryTake(out var bytes) || bytes.Length != pixels.Length) bytes = new byte[pixels.Length];
                pixels.CopyTo(bytes);
                var format = texture.graphicsFormat;
                var width = (uint)texture.width;
                var height = (uint)texture.height;
                writes.Add(Task.Run(() =>
                {
                    try
                    {
                        File.WriteAllBytes(path, ImageConversion.EncodeArrayToPNG(bytes, format, width, height));
                    }
                    finally
                    {
                        buffers.Add(bytes);
                        slots.Release();
                    }
                }));
            }

            public void Finish()
            {
                Waited.Start();
                try
                {
                    Task.WaitAll(writes.ToArray());
                }
                catch (AggregateException failure)
                {
                    ExceptionDispatchInfo.Capture(failure.InnerExceptions[0]).Throw();
                }
                finally
                {
                    Waited.Stop();
                    writes.Clear();
                }
            }
        }
    }
}
