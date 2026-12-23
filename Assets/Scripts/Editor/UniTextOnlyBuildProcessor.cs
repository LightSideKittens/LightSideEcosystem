using System;
using LightSide;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

internal sealed class UniTextOnlyBuildProcessor : BuildPlayerProcessor
{
    public override int callbackOrder => -100;

    public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
    {
        var args = Environment.GetCommandLineArgs();
        var enabled = false;
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == "-ciUniTextOnly") enabled = args[i + 1] == "true";
        if (!enabled) return;

        ValidateUniTextOnly();
    }

    private static void ValidateUniTextOnly()
    {
        var settings = LightSideSettingsProvider.Synchronize();
        const LightSideShaderFeature expected = LightSideShaderFeature.Glyphs |
            LightSideShaderFeature.RoundedRectangles;
        var actual = LightSideRenderingSettings.ShaderFeatures;
        using var serializedSettings = new SerializedObject(settings);
        var saved = SavedShaderFeatures(serializedSettings);
        if (actual != expected || saved != expected)
            throw new BuildFailedException($"UniText Only requires {expected}; discovered {actual}, saved {saved}.");

        Debug.Log($"[CI] UniText Only shader profile verified: {actual} ({(int)saved}).");
    }

    private static LightSideShaderFeature SavedShaderFeatures(SerializedObject settings)
    {
        var sections = settings.FindProperty("sections");
        for (var i = 0; i < sections.arraySize; i++)
        {
            var section = sections.GetArrayElementAtIndex(i);
            if (section.managedReferenceValue is LightSideRenderingSettings)
                return (LightSideShaderFeature)section.FindPropertyRelative("shaderFeatures").intValue;
        }
        throw new BuildFailedException("UniText Only requires the rendering section of LightSideSettings.");
    }
}
