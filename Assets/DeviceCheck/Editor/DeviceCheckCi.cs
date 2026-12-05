public static class DeviceCheckCi
{
    public static void Prepare()
    {
        DeviceCheckScene.SaveEmpty();
        UnityEditor.AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("[DeviceCheckCi] empty device-check scene saved; content is added while the build processes it");
    }
}
