using System.Text;
using UnityEditor;

public static class GameViewSizesList
{
    public static string Main()
    {
        var sb = new StringBuilder();
        var inst = GameViewSizes.instance;
        sb.AppendLine("group: " + inst.currentGroupType);
        var g = inst.currentGroup;
        for (int i = 0; i < g.GetTotalCount(); i++)
        {
            var s = g.GetGameViewSize(i);
            sb.AppendLine($"{i}: {s.baseText} {s.sizeType} {s.width}x{s.height}");
        }
        var gv = EditorWindow.GetWindow<GameView>(false, null, false);
        sb.AppendLine("selected: " + gv.selectedSizeIndex + " target=" + gv.targetSize);
        return sb.ToString();
    }
}
