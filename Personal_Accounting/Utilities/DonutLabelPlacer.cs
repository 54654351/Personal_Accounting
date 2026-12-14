namespace Personal_Accounting.Utilities;

/// <summary>圆环一侧的外部标签位置（坐标与图表绘制使用同一单位）。</summary>
public interface IDonutLabelSlot
{
    float DesiredY { get; }
    float FinalY { get; set; }
}

public sealed class DonutLabelPlacement : IDonutLabelSlot
{
    public float DesiredY { get; init; }
    public float FinalY { get; set; }
}

/// <summary>
/// 圆环引线标签纵向排布：上半部只向上调整，下半部只向下调整。
/// 空间足够时按调用方传入的可见文字高度保持行距；顶部/底部实在放不下时允许在边界处紧凑或重叠，
/// 但绝不把标签向圆环中线/圆心方向回推，以免引线向内弯折。
/// </summary>
public static class DonutLabelPlacer
{
    public static void Arrange<T>(
        IList<T> labels,
        float top,
        float bottom,
        float rowHeight,
        float middleCenter) where T : IDonutLabelSlot
    {
        if (labels.Count == 0) return;

        top = Math.Min(top, bottom);
        var upper = labels.Where(s => s.DesiredY <= middleCenter)
            .OrderBy(s => s.DesiredY).ToList();
        var lower = labels.Where(s => s.DesiredY > middleCenter)
            .OrderBy(s => s.DesiredY).ToList();

        ArrangeUpper(upper, top, rowHeight);
        ArrangeLower(lower, bottom, rowHeight);
    }

    private static void ArrangeUpper<T>(IList<T> list, float top, float rowHeight)
        where T : IDonutLabelSlot
    {
        // 从靠近中线的一项向上反推：每项只能停在自身角度位置或更靠上的位置。
        float? previousFinal = null;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            var slot = list[i];
            var y = slot.DesiredY;
            if (previousFinal.HasValue)
                y = Math.Min(y, previousFinal.Value - rowHeight);

            // 顶部空间不足时，最上方几项会在 top 附近紧凑/重叠，而不是向下回挤。
            y = Math.Max(top, y);
            slot.FinalY = y;
            previousFinal = y;
        }
    }

    private static void ArrangeLower<T>(IList<T> list, float bottom, float rowHeight)
        where T : IDonutLabelSlot
    {
        // 从靠近中线的一项向下正推：每项只能停在自身角度位置或更靠下的位置。
        float? previousFinal = null;
        foreach (var slot in list)
        {
            var y = slot.DesiredY;
            if (previousFinal.HasValue)
                y = Math.Max(y, previousFinal.Value + rowHeight);

            // 底部空间不足时，最下方几项会在 bottom 附近紧凑/重叠，而不是向上回挤。
            y = Math.Min(bottom, y);
            slot.FinalY = y;
            previousFinal = y;
        }
    }
}
