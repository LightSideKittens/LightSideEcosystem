using System;
using System.IO;
using UnityEngine;
using LightSide.Benchmark;

/// <summary>
/// Delivers a finished in-player test run to CI: writes the JUnit XML to persistentDataPath,
/// routes it through the platform channel (Firebase game-loop on Android/iOS, JS bridge on WebGL)
/// and exits batch-mode players with the pass/fail code. Shared by every runner that produces a
/// <see cref="TestResultCollection"/>.
/// </summary>
public static class TestRunReporter
{
    public static void Report(TestResultCollection results, string logTag)
    {
        var xml = results.ToJUnitXml();

        var xmlPath = Path.Combine(Application.persistentDataPath, "testResults.xml");
        File.WriteAllText(xmlPath, xml);
        Debug.Log($"{logTag} Results saved to: {xmlPath}");

        Console.WriteLine($"TEST_RESULTS_PATH={xmlPath}");

        RunResults.Deliver("results.zip", new[] { ("testResults.xml", xml) });

#if UNITY_WEBGL && !UNITY_EDITOR
        ReportTestResults(JsonUtility.ToJson(new WebGLTestResults
        {
            xml = xml,
            allPassed = results.AllPassed,
            total = results.Total,
            passed = results.Passed,
            failed = results.Failed
        }));
#else
        if (Application.isBatchMode)
        {
            Application.Quit(results.AllPassed ? 0 : 1);
        }
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void ReportTestResults(string json);

    [Serializable]
    private class WebGLTestResults
    {
        public string xml;
        public bool allPassed;
        public int total;
        public int passed;
        public int failed;
    }
#endif
}
