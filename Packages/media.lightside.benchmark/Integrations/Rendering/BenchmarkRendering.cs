using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace LightSide.Benchmark
{
    internal static class BenchmarkRendering
    {
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install() => BenchmarkEnvironment.GpuUploadSection = Report;

        /// <summary>
        /// The GPU upload transport as the run left it: <c>notUsed</c> when nothing in the run started it, which the
        /// report leaves unprobed rather than start it now; otherwise its support, with the reason when it is
        /// unsupported, and its counters, with the read error in their place when they cannot be read.
        /// </summary>
        private static JObject Report()
        {
            var availability = GpuUpload.AvailabilityError;
            if (availability == GpuUploadError.NotInitialized)
                return new JObject { ["observation"] = "notUsed" };

            bool rHalfTexture2DArray = GpuUpload.Supports(GraphicsFormat.R16_SFloat,
                TextureDimension.Tex2DArray);
            bool rgbaHalfTexture2DArray = GpuUpload.Supports(GraphicsFormat.R16G16B16A16_SFloat,
                TextureDimension.Tex2DArray);
            bool supported = GpuUpload.IsSupported;
            var obj = new JObject
            {
                ["observation"] = "postRun",
                ["probeMayInitializeBackend"] = false,
                ["supported"] = supported
            };
            if (!supported)
            {
                obj["availabilityError"] = availability.ToString();
                return obj;
            }

            var info = GpuUpload.Info;
            obj["physicalPoolInstalled"] = info.MaxConcurrentSubmissions > 0;
            obj["renderer"] = info.Renderer.ToString();
            obj["abi"] = $"{info.AbiMajor}.{info.AbiMinor}";
            obj["capabilities"] = info.Capabilities.ToString();
            obj["graphicsDeviceEpoch"] = info.GraphicsDeviceEpoch.ToString();
            obj["maxStagingBytes"] = info.MaxStagingBytes.ToString();
            obj["maxConcurrentSubmissions"] = info.MaxConcurrentSubmissions;
            obj["rHalfTexture2DArray"] = rHalfTexture2DArray;
            obj["rgbaHalfTexture2DArray"] = rgbaHalfTexture2DArray;

            if (GpuUpload.TryGetStats(out var stats, out var error))
                obj["stats"] = new JObject
                {
                    ["submissionsAccepted"] = stats.SubmissionsAccepted.ToString(),
                    ["submissionsRejected"] = stats.SubmissionsRejected.ToString(),
                    ["submissionsEncoded"] = stats.SubmissionsEncoded.ToString(),
                    ["duplicateCallbacks"] = stats.DuplicateCallbacks.ToString(),
                    ["staleCallbacks"] = stats.StaleCallbacks.ToString(),
                    ["backpressureCount"] = stats.BackpressureCount.ToString(),
                    ["encodedPayloadBytes"] = stats.EncodedPayloadBytes.ToString(),
                    ["poolNodes"] = stats.PoolNodes.ToString(),
                    ["poolNodesFree"] = stats.PoolNodesFree.ToString(),
                    ["poolNodesInFlight"] = stats.PoolNodesInFlight.ToString(),
                    ["poolStagingCapacityBytes"] = stats.PoolStagingCapacityBytes.ToString(),
                    ["poolStagingFreeBytes"] = stats.PoolStagingFreeBytes.ToString(),
                    ["poolStagingInFlightBytes"] = stats.PoolStagingInFlightBytes.ToString()
                };
            else
                obj["statsError"] = error.ToString();
            return obj;
        }
    }
}
