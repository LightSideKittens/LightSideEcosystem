#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using LightSide;

/// <summary>Compiles the Unicode Character Database files of the <c>Data</c> folder beside this asset into the data file UniText ships.</summary>
public class UnicodeDataGeneratorConfig : ScriptableObject
{
    [Header("Output")] public DefaultAsset outputFolder;
    public string outputFileName = "UnicodeData.bytes";

    [Header("Testing")] public TestData testing = new();


    public void OnGUI()
    {
        EditorGUILayout.LabelField("Unicode Data Generator", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        EditorGUI.BeginChangeCheck();
        outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output Folder", outputFolder, typeof(DefaultAsset), false);
        outputFileName = EditorGUILayout.TextField("Output File Name", outputFileName);
        if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(this);

        EditorGUILayout.Space();

        EditorGUI.BeginDisabledGroup(outputFolder == null);
        if (GUILayout.Button("Generate Unicode Data", GUILayout.Height(30))) GenerateUnicodeData();
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Testing", EditorStyles.boldLabel);
        testing.OnGui();
    }

    private void GenerateUnicodeData()
    {
        var sourceFolder = Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(this)), "Data");
        var outputPath = Path.Combine(AssetDatabase.GetAssetPath(outputFolder), outputFileName);
        UnicodeDataBuilder.Build(sourceFolder, outputPath);
        AssetDatabase.Refresh();
        Debug.Log($"Generated {outputPath} from {sourceFolder}.");
    }
}
#endif
