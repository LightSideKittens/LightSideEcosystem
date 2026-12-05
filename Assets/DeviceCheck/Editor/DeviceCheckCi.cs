public static class DeviceCheckCi
{
    public static void Prepare()
    {
        DeviceCheckScene.Build();
        UnityEditor.AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("[DeviceCheckCi] canvas built in the migrated shape: one enabled GraphicRaycaster");
    }
}
