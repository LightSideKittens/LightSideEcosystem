using LightSide;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class DeviceCheckScene : IProcessSceneWithReport
{
    public const string Path = "Assets/DeviceCheck/DeviceCheck.unity";
    const string UniFieldPrefab = "Packages/media.lightside.unitext/Defaults/Editing/InputField - UniText.prefab";

    public int callbackOrder => 0;

    public static void SaveEmpty()
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, Path);
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || scene.path != Path) return;
        Populate(scene);
    }

    static void Populate(Scene scene)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UniFieldPrefab);
        if (prefab == null) throw new BuildFailedException($"Device check: {UniFieldPrefab} is not loadable at scene processing.");
        var camera = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
        camera.transform.position = new Vector3(0f, 0f, -10f);
        SceneManager.MoveGameObjectToScene(camera, scene);
        SceneManager.MoveGameObjectToScene(new GameObject("EventSystem", typeof(LightSideEventSystem)), scene);

        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))
            { layer = LayerMask.NameToLayer("UI") };
        SceneManager.MoveGameObjectToScene(canvasObject, scene);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        var canvas = (RectTransform)canvasObject.transform;

        var resources = new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
        };
        var ugui = DefaultControls.CreateInputField(resources);
        ugui.name = "UInput";
        Place(ugui.transform, canvas, 0.5f, 1f, -300f, 260f, 120f);
        foreach (var text in ugui.GetComponentsInChildren<Text>(true)) text.fontSize = 44;

        var tmpResources = new TMP_DefaultControls.Resources { inputField = resources.inputField };
        var tmp = TMP_DefaultControls.CreateInputField(tmpResources);
        tmp.name = "TmpInput";
        Place(tmp.transform, canvas, 0.5f, 1f, -480f, 260f, 120f);
        foreach (var text in tmp.GetComponentsInChildren<TMP_Text>(true)) text.fontSize = 44;

        var root = new GameObject("AvoidKeyboardRoot", typeof(RectTransform), typeof(UniLayout)) { layer = canvasObject.layer };
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(canvas, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
        var box = new SerializedObject(root.GetComponent<UniLayout>());
        box.FindProperty("layout.avoidKeyboard").boolValue = true;
        box.FindProperty("layout.mode").intValue = 2;
        box.FindProperty("layout.alignX").intValue = 1;
        box.FindProperty("layout.alignY").intValue = 2;
        box.FindProperty("layout.padding").vector4Value = new Vector4(0f, 300f, 0f, 0f);
        box.ApplyModifiedPropertiesWithoutUndo();

        var field = Object.Instantiate(prefab);
        field.name = "UniField";
        var fieldRect = (RectTransform)field.transform;
        fieldRect.SetParent(rootRect, false);
        fieldRect.anchorMin = new Vector2(0.5f, 0f);
        fieldRect.anchorMax = new Vector2(0.5f, 0f);
        fieldRect.pivot = new Vector2(0.5f, 0f);
        fieldRect.anchoredPosition = new Vector2(0f, 120f);
        fieldRect.sizeDelta = new Vector2(800f, 120f);

        var probe = new GameObject("Probe", typeof(DeviceCheckProbe));
        SceneManager.MoveGameObjectToScene(probe, scene);
        var so = new SerializedObject(probe.GetComponent<DeviceCheckProbe>());
        so.FindProperty("uguiInput").objectReferenceValue = ugui.GetComponent<InputField>();
        so.FindProperty("tmpInput").objectReferenceValue = tmp.GetComponent<TMP_InputField>();
        so.FindProperty("uniField").objectReferenceValue = fieldRect;
        so.FindProperty("uniText").objectReferenceValue = field.GetComponentInChildren<UniTextBase>(true);
        so.FindProperty("uniEditable").objectReferenceValue = field.GetComponentInChildren<UniTextEditable>(true);
        so.ApplyModifiedPropertiesWithoutUndo();

        Debug.Log($"[DeviceCheckScene] populated {Path} at build; root avoids keyboard: {new SerializedObject(root.GetComponent<UniLayout>()).FindProperty("layout.avoidKeyboard").boolValue}");
    }


    static void Place(Transform child, RectTransform parent, float anchorX, float anchorY, float y, float width, float height)
    {
        var rect = (RectTransform)child;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(anchorX, anchorY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(width * 3f, height);
    }
}
