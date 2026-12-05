using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using LightSide;
using LightSide.Benchmark;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Logs, as "[DC]" lines, the safe area, the platform's window insets, the software keyboard, the position of the
/// keyboard-avoiding field and the text of every input field whenever one changes. Under a game-loop launch it drives
/// itself: rest, then the keyboard shown and hidden by the UniText field and again by the uGUI field, a screenshot at
/// each step, then hands the log and the screenshots to Test Lab as one archive and finishes.
/// </summary>
public sealed class DeviceCheckProbe : MonoBehaviour
{
    [SerializeField] InputField uguiInput;
    [SerializeField] TMP_InputField tmpInput;
    [SerializeField] RectTransform uniField;
    [SerializeField] Component uniText;
    [SerializeField] UniTextEditable uniEditable;

    readonly StringBuilder journal = new();
    readonly List<(string name, byte[] png)> shots = new();
    Rect lastSafe;
    Rect lastCurrent;
    bool lastVisible;
    Rect lastArea;
    Rect lastUniArea;
    float lastFieldY = float.NaN;
    string lastUni;
    int frame;

    void Start()
    {
        Application.targetFrameRate = 60;
        uguiInput.onValueChanged.AddListener(t => Log($"ugui text '{t}'"));
        tmpInput.onValueChanged.AddListener(t => Log($"tmp text '{t}'"));
        Log($"screen {Screen.width}x{Screen.height} dpi {Screen.dpi} orientation {Screen.orientation} api {SystemInfo.operatingSystem} model {SystemInfo.deviceModel} targetSdk {TargetSdk()}");
        FirebaseTestLabAndroid.Initialize();
        if (FirebaseTestLabAndroid.ScenarioNumber != 0) StartCoroutine(Drive());
    }

    IEnumerator Drive()
    {
        yield return Frames(90);
        Log($"insets rest {Insets()}");
        yield return Shot("01-rest");
        uniEditable.Activate();
        Log("focus uni field");
        yield return Settle(true, UniShown, 360);
        Log($"insets uni keyboard {Insets()}");
        yield return Shot("02-uni-keyboard");
        uniEditable.Deactivate();
        Log("unfocus uni field");
        yield return Settle(false, UniShown, 360);
        Log($"insets uni hidden {Insets()}");
        yield return Shot("03-uni-hidden");
        EventSystem.current?.SetSelectedGameObject(uguiInput.gameObject);
        uguiInput.Select();
        uguiInput.ActivateInputField();
        Log("focus ugui field");
        yield return Settle(true, UnityShown, 360);
        Log($"insets ugui keyboard {Insets()}");
        yield return Shot("04-ugui-keyboard");
        uguiInput.DeactivateInputField();
        EventSystem.current?.SetSelectedGameObject(null);
        Log("unfocus ugui field");
        yield return Settle(false, UnityShown, 360);
        Log($"insets ugui hidden {Insets()}");
        yield return Shot("05-ugui-hidden");
        Finish();
    }

    IEnumerator Frames(int count)
    {
        for (var i = 0; i < count; i++) yield return null;
    }

    static bool UniShown() => UniTextNativeInput.KeyboardArea.height > 0f;
    static bool UnityShown() => TouchScreenKeyboard.visible;

    IEnumerator Settle(bool visible, System.Func<bool> shown, int limit)
    {
        var stable = 0;
        var y = float.NaN;
        for (var i = 0; i < limit; i++)
        {
            yield return null;
            var now = FieldBottom();
            stable = shown() == visible && Mathf.Approximately(now, y) ? stable + 1 : 0;
            y = now;
            if (stable >= 45) yield break;
        }
        Log($"settle {(visible ? "shown" : "hidden")} timed out after {limit} frames");
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        shots.Add((name + ".png", texture.EncodeToPNG()));
        Destroy(texture);
        Log($"screenshot {name}");
    }

    void Finish()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("dc.txt").Open()))
                writer.Write(journal.ToString());
            foreach (var (name, png) in shots)
            {
                using var entry = zip.CreateEntry("screenshots/" + name).Open();
                entry.Write(png, 0, png.Length);
            }
        }
        FirebaseTestLabAndroid.WriteResultsArchive(memory.ToArray(), "devicecheck.zip");
        Log("archive written");
        FirebaseTestLabAndroid.NotifyTestComplete();
    }

    void LateUpdate()
    {
        frame++;
        var safe = Screen.safeArea;
        var current = SafeArea.Current;
        if (safe != lastSafe || current != lastCurrent)
        {
            lastSafe = safe;
            lastCurrent = current;
            Log($"safe Screen.safeArea {R(safe)} SafeArea.Current {R(current)}");
        }
        var visible = TouchScreenKeyboard.visible;
        var area = TouchScreenKeyboard.area;
        if (visible != lastVisible || area != lastArea)
        {
            lastVisible = visible;
            lastArea = area;
            Log($"keyboard visible {visible} area {R(area)}");
        }
        var uniArea = UniTextNativeInput.KeyboardArea;
        if (uniArea != lastUniArea)
        {
            lastUniArea = uniArea;
            Log($"uni keyboard area {R(uniArea)}");
        }
        var y = FieldBottom();
        if (!Mathf.Approximately(y, lastFieldY))
        {
            lastFieldY = y;
            Log($"uni field bottom {y.ToString("F1", CultureInfo.InvariantCulture)} px");
        }
        var uni = uniText != null ? (uniText as UniTextBase)?.Text : null;
        if (uni != lastUni)
        {
            lastUni = uni;
            Log($"uni text '{uni}'");
        }
    }

    float FieldBottom()
    {
        var corners = new Vector3[4];
        uniField.GetWorldCorners(corners);
        return corners[0].y;
    }

    static string TargetSdk()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var info = activity.Call<AndroidJavaObject>("getApplicationInfo");
        return info.Get<int>("targetSdkVersion").ToString(CultureInfo.InvariantCulture);
#else
        return "n/a";
#endif
    }

    static string Insets()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var window = activity.Call<AndroidJavaObject>("getWindow");
        using var decor = window.Call<AndroidJavaObject>("getDecorView");
        using var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets");
        if (insets == null) return "none";
        using var type = new AndroidJavaClass("android.view.WindowInsets$Type");
        string Of(string kind)
        {
            using var value = insets.Call<AndroidJavaObject>("getInsets", type.CallStatic<int>(kind));
            return $"{kind} ({value.Get<int>("left")},{value.Get<int>("top")},{value.Get<int>("right")},{value.Get<int>("bottom")})";
        }
        return $"{Of("systemBars")} {Of("displayCutout")} {Of("ime")} {Of("navigationBars")} {Of("statusBars")}";
#else
        return "n/a";
#endif
    }

    static string R(Rect r) => string.Format(CultureInfo.InvariantCulture, "({0:F0},{1:F0},{2:F0},{3:F0})", r.x, r.y, r.width, r.height);

    void Log(string message)
    {
        var line = $"[DC] f{frame} t{Time.realtimeSinceStartup:F3} {message}";
        journal.AppendLine(line);
        Debug.Log(line);
    }
}
