using System.Text;
using UnityEditor;
using UnityEngine;
using Unity.InferenceEngine;

public static class InspectModel
{
    public static string Main()
    {
        AssetDatabase.Refresh();
        var asset = AssetDatabase.LoadAssetAtPath<ModelAsset>("Assets/Resources/Models/blaze_face_short_range.onnx");
        if (asset == null) return "ModelAsset not found";
        var model = ModelLoader.Load(asset);
        var sb = new StringBuilder();
        foreach (var i in model.inputs) sb.AppendLine($"IN  {i.name} {i.dataType} {i.shape}");
        foreach (var o in model.outputs) sb.AppendLine($"OUT {o.name} idx={o.index}");
        var fonts = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/NotoSansKR-Regular.otf");
        sb.AppendLine("font: " + (fonts != null ? fonts.name : "null"));
        return sb.ToString();
    }
}
