#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class CIBuildSettings
{
    private const string MenuRoot = "Tools/LightSide/UniText/CI/";
    private const string BenchmarkScenePath = "Assets/UniText_MySpace/2_BenchmarkWorkshop/1_General/General_BenchmarkTest.unity";
    private const string MotionBenchmarkScenePath = "Assets/MoveIt_MySpace/MoveItBenchmark.unity";
    private const string AnimationBenchmarkScenePath = "Assets/MoveIt_MySpace/MoveItAnimationBenchmark.unity";
    private const string ScenarioBenchmarkScenePath = "Assets/UniText_MySpace/2_BenchmarkWorkshop/3_Scenarios/Scenarios_BenchmarkTest.unity";
    private const string SlideshowScenePath = "Assets/UniText_MySpace/WebGLDemo/BasicUsageWebGL.unity";

    static readonly BuildTargetGroup[] AllTargets =
    {
        BuildTargetGroup.Standalone,
        BuildTargetGroup.Android,
        BuildTargetGroup.iOS,
        BuildTargetGroup.WebGL
    };

    internal const string ConfiguredKey = "CIBuildSettings_Configured";

    static CIBuildSettings()
    {
        if (SessionState.GetBool(ConfiguredKey, false))
            return;

        var args = Environment.GetCommandLineArgs();
        var debugArg = GetCommandLineArg(args, "-ciDebug");
        var benchmarkArg = GetCommandLineArg(args, "-ciBenchmark");
        var slideshowArg = GetCommandLineArg(args, "-ciSlideshow");

        if (debugArg == null && benchmarkArg == null && slideshowArg == null)
            return;

        SessionState.SetBool(ConfiguredKey, true);

        try
        {
            ConfigureBuild();
        }
        catch (Exception e)
        {
            if (Application.isBatchMode)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
            throw;
        }

        UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
    }
    
        public static void ConfigureBuild()
    {
        var args = Environment.GetCommandLineArgs();
        var debugArg = GetCommandLineArg(args, "-ciDebug");
        var benchmarkArg = GetCommandLineArg(args, "-ciBenchmark");
        var slideshowArg = GetCommandLineArg(args, "-ciSlideshow");

        Debug.Log($"[CIBuildSettings] -ciDebug={debugArg ?? "null"}, -ciBenchmark={benchmarkArg ?? "null"}, -ciSlideshow={slideshowArg ?? "null"}");

        if (debugArg == null && benchmarkArg == null && slideshowArg == null)
        {
            Debug.Log("[CIBuildSettings] Not in CI environment, skipping configuration");
            return;
        }

        if (benchmarkArg == "false" && slideshowArg == "false")
        {
            SetBuildScene(debugArg == "true" ? ScenarioBenchmarkScenePath : BenchmarkScenePath);
            EnableBenchmark();
            EnableFrameTimingStats();
            DisableSlideshow();
            DisableDebug();
            ConfigureIOSForDevice();
            SetHighStripping();
            EnableAndroidSymbols();
            ConfigureAndroidArchitectures(args);
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL)
        {
            var diagnosticsPath = Path.GetFullPath("Logs/Clang");
            Directory.CreateDirectory(diagnosticsPath);
            Environment.SetEnvironmentVariable("CLANG_CRASH_DIAGNOSTICS_DIR", diagnosticsPath);
        }

        ConfigureIOSForDevice();
        SetHighStripping();
        SetWebGLExceptions(debugArg == "true");
        if (GetCommandLineArg(args, "-ciWebGPU") == "true")
            SetWebGpuOnly();
        EnableAndroidSymbols();
        ConfigureAndroidArchitectures(args);

        if (benchmarkArg == "true")
        {
            SetBuildScene(BenchmarkSceneFor(GetCommandLineArg(args, "-ciBenchmarkSuite")));
            EnableBenchmark();
            EnableFrameTimingStats();
            DisableSlideshow();
            if (debugArg == "true")
            {
                EnableDebug();
                Debug.Log("[CIBuildSettings] Benchmark build with UNITEXT_DEBUG — diagnostic run, timings are polluted by logging");
            }
            else
            {
                DisableDebug();
            }
            Debug.Log("[CIBuildSettings] Benchmark build configured");
        }
        else
        {
            DisableBenchmark();

            if (slideshowArg == "true")
            {
                SetBuildScene(SlideshowScenePath);
                EnableSlideshow();
                Debug.Log("[CIBuildSettings] Slideshow build configured");
            }
            else
            {
                DisableSlideshow();
                Debug.Log("[CIBuildSettings] Generic build — EditorBuildSettings.scenes left untouched");
            }

            if (debugArg == "true")
                EnableDebug();
            else
                DisableDebug();
        }

        Debug.Log("[CIBuildSettings] Build configured successfully");
    }

    private static string GetCommandLineArg(string[] args, string argName)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == argName)
                return args[i + 1];
        }
        return null;
    }

    [MenuItem(MenuRoot + "Set Build Scene - Benchmark")]
    public static void SetBenchmarkScene() => SetBuildScene(BenchmarkScenePath);

    /// <summary>
    /// Benchmark suites live in the workshop of the package they measure, one scene each; the build
    /// carries exactly the scene the requested suite is in.
    /// </summary>
    private static string BenchmarkSceneFor(string suite) => suite switch
    {
        "motion" => MotionBenchmarkScenePath,
        "animation" => AnimationBenchmarkScenePath,
        "scenarios" => ScenarioBenchmarkScenePath,
        _ => BenchmarkScenePath
    };

    /// <summary>Release players report FrameTimingManager CPU and GPU frame times only with Frame Timing Stats enabled.</summary>
    private static void EnableFrameTimingStats()
    {
        PlayerSettings.enableFrameTimingStats = true;
        Debug.Log("[CIBuildSettings] Frame Timing Stats enabled");
    }

    [MenuItem(MenuRoot + "Set Build Scene - Scenario Benchmark")]
    public static void SetScenarioBenchmarkScene() => SetBuildScene(ScenarioBenchmarkScenePath);

    [MenuItem(MenuRoot + "Set Build Scene - Slideshow")]
    public static void SetSlideshowScene() => SetBuildScene(SlideshowScenePath);

    private static void SetBuildScene(string scenePath)
    {
        SetBuildScenes(scenePath);
    }

    private static void SetBuildScenes(params string[] scenePaths)
    {
        var scenes = new EditorBuildSettingsScene[scenePaths.Length];
        for (int i = 0; i < scenePaths.Length; i++)
        {
            if (!File.Exists(scenePaths[i]))
                throw new FileNotFoundException($"CI build scene not found: {scenePaths[i]}", scenePaths[i]);

            scenes[i] = new EditorBuildSettingsScene(scenePaths[i], true);
        }
        EditorBuildSettings.scenes = scenes;

        Debug.Log($"[CIBuildSettings] Build scenes set to: {string.Join(", ", scenePaths)}");
    }

    [MenuItem(MenuRoot + "Set High Stripping")]
    public static void SetHighStripping()
    {
        foreach (var target in AllTargets)
            SetStrippingLevel(target, ManagedStrippingLevel.High);

        Debug.Log("[CIBuildSettings] Managed Stripping Level set to High for all platforms");
    }

    [MenuItem(MenuRoot + "Enable UNITEXT_DEBUG")]
    public static void EnableDebug()
    {
        SetDefineSymbol("UNITEXT_DEBUG", true);
        SetDefineSymbol("LIGHTSIDE_DEBUG", true);
    }

    [MenuItem(MenuRoot + "Disable UNITEXT_DEBUG")]
    public static void DisableDebug()
    {
        SetDefineSymbol("UNITEXT_DEBUG", false);
        SetDefineSymbol("LIGHTSIDE_DEBUG", false);
    }

    [MenuItem(MenuRoot + "Enable LIGHTSIDE_BENCHMARK")]
    public static void EnableBenchmark() => SetDefineSymbol("LIGHTSIDE_BENCHMARK", true);

    [MenuItem(MenuRoot + "Disable LIGHTSIDE_BENCHMARK")]
    public static void DisableBenchmark() => SetDefineSymbol("LIGHTSIDE_BENCHMARK", false);

    [MenuItem(MenuRoot + "Enable UNITEXT_SLIDESHOW")]
    public static void EnableSlideshow() => SetDefineSymbol("UNITEXT_SLIDESHOW", true);

    [MenuItem(MenuRoot + "Disable UNITEXT_SLIDESHOW")]
    public static void DisableSlideshow() => SetDefineSymbol("UNITEXT_SLIDESHOW", false);

    private static void SetDefineSymbol(string symbol, bool enabled)
    {
        foreach (var target in AllTargets)
        {
            var defines = GetDefines(target);

            if (enabled)
            {
                if (!defines.Contains(symbol))
                {
                    defines = string.IsNullOrEmpty(defines) ? symbol : defines + ";" + symbol;
                    SetDefines(target, defines);
                }
            }
            else
            {
                if (defines.Contains(symbol))
                {
                    defines = defines.Replace(";" + symbol, "").Replace(symbol + ";", "").Replace(symbol, "");
                    SetDefines(target, defines);
                }
            }
        }

        Debug.Log($"[CIBuildSettings] {symbol} {(enabled ? "added to" : "removed from")} all platforms");
    }

    private static void SetStrippingLevel(BuildTargetGroup target, ManagedStrippingLevel level)
    {
#if UNITY_2021_2_OR_NEWER
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.FromBuildTargetGroup(target), level);
#else
        PlayerSettings.SetManagedStrippingLevel(target, level);
#endif
    }

    private static string GetDefines(BuildTargetGroup target)
    {
#if UNITY_2021_2_OR_NEWER
        return PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(target));
#else
        return PlayerSettings.GetScriptingDefineSymbolsForGroup(target);
#endif
    }

    private static void SetDefines(BuildTargetGroup target, string defines)
    {
#if UNITY_2021_2_OR_NEWER
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(target), defines);
#else
        PlayerSettings.SetScriptingDefineSymbolsForGroup(target, defines);
#endif
    }

    /// <summary>CI WebGPU builds list WebGPU as the only Web graphics API, so a browser without WebGPU fails the run instead of falling back to WebGL2.</summary>
    private static void SetWebGpuOnly()
    {
#if UNITY_6000_0_OR_NEWER
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.WebGPU });
        Debug.Log("[CIBuildSettings] Web graphics APIs set to WebGPU only");
#else
        throw new InvalidOperationException("WebGPU builds require Unity 6000 or newer");
#endif
    }

    private static void SetWebGLExceptions(bool withStacktrace)
    {
        var level = withStacktrace
            ? WebGLExceptionSupport.FullWithStacktrace
            : WebGLExceptionSupport.FullWithoutStacktrace;
        PlayerSettings.WebGL.exceptionSupport = level;
        Debug.Log($"[CIBuildSettings] WebGL exceptions set to {level}");
    }

    /// <summary>CI Android builds emit symbols.zip (public symbols for libunity/libil2cpp) so device tombstones from Firebase Test Lab symbolicate without hunting for the exact GameCI editor image.</summary>
    [MenuItem(MenuRoot + "Enable Android Symbols")]
    public static void EnableAndroidSymbols()
    {
#pragma warning disable CS0618
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;
#pragma warning restore CS0618
        Debug.Log("[CIBuildSettings] Android symbols.zip enabled (Public)");
    }

    private static void ConfigureAndroidArchitectures(string[] args)
    {
        PlayerSettings.Android.targetArchitectures = GetCommandLineArg(args, "-ciAndroidArmv7") == "true"
            ? AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64
            : AndroidArchitecture.ARM64;
        Debug.Log($"[CIBuildSettings] Android architectures: {PlayerSettings.Android.targetArchitectures}");
    }

    private static void ConfigureIOSForDevice()
    {
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        Debug.Log("[CIBuildSettings] iOS SDK set to DeviceSDK");
    }
}

/// <summary>
/// Lowers the version stamp of the project's URP global settings to the last version the building editor's URP
/// writes, in CI builds only.
/// </summary>
/// <remarks>
/// The project is saved by a newer Unity than CI builds with, and URP refuses to build when the stamp differs from
/// its own last version, newer included. Runs before URP's own check; URP packages without that stamp are left alone.
/// </remarks>
sealed class CIUrpGlobalSettingsVersion : IPreprocessBuildWithReport
{
    public int callbackOrder => int.MinValue;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!SessionState.GetBool(CIBuildSettings.ConfiguredKey, false)) return;
        var type = Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings, Unity.RenderPipelines.Universal.Runtime");
        var last = type?.GetField("k_LastVersion", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (last == null) return;
        var latest = (int)last.GetRawConstantValue();
        foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            var serialized = new SerializedObject(asset);
            var version = serialized.FindProperty("m_AssetVersion");
            if (version == null || version.intValue <= latest) continue;
            Debug.Log($"[CIBuildSettings] {path}: URP global settings version {version.intValue} lowered to {latest}, the last this editor's URP writes");
            version.intValue = latest;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
