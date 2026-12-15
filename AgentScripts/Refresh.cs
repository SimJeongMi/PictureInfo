public static class Refresh
{
    public static string Main()
    {
        UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
        return "refreshed";
    }
}
