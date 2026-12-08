using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using Microsoft.Maui.Graphics;
using Personal_Accounting.Models;

namespace Personal_Accounting.Controls;

/// <summary>图表配色统一从主题资源读取，跟随浅色/深色模式变化。</summary>
internal static class ChartTheme
{
    private static bool IsDark
    {
        get
        {
            var app = Application.Current;
            if (app == null) return false;
            return app.RequestedTheme == AppTheme.Dark
                   || (app.RequestedTheme == AppTheme.Unspecified && app.PlatformAppTheme == AppTheme.Dark);
        }
    }

    private static Color Resource(string key, string fallback)
    {
        if (Application.Current != null
            && Application.Current.Resources.TryGetValue(key, out var value)
            && value is Color color)
            return color;
        return Color.FromArgb(fallback);
    }

    public static Color Grid => IsDark ? Resource("DividerDark", "#24382F") : Resource("Divider", "#E6EBE8");
    public static Color Muted => IsDark ? Resource("TextSecondaryDark", "#9DB0A8") : Resource("TextSecondary", "#7C8A84");
    public static Color Label => IsDark ? Resource("TextPrimaryDark", "#EAF2EE") : Resource("TextPrimary", "#2B2F2D");
    public static Color EmptyRing => IsDark ? Color.FromArgb("#2A3B34") : Color.FromArgb("#3A4A44");
}

/// <summary>手绘柱状图（月/年统计）</summary>
public class BarChartView : GraphicsView, IDrawable
{
    private RectF _plot;
    private float _slotWidth;

    public BarChartView()
    {
        Drawable = this;
        if (Application.Current != null)
            Application.Current.RequestedThemeChanged += (_, _) => Invalidate();
        HeightRequest = 210;
        EndInteraction += OnEndInteraction;
    }

    public static readonly BindableProperty ValuesProperty = BindableProperty.Create(
        nameof(Values), typeof(IList<double>), typeof(BarChartView),
        propertyChanged: (b, o, n) => ((BarChartView)b).Invalidate());

    public static readonly BindableProperty LabelsProperty = BindableProperty.Create(
        nameof(Labels), typeof(IList<string>), typeof(BarChartView),
        propertyChanged: (b, o, n) => ((BarChartView)b).Invalidate());

    public static readonly BindableProperty AccentColorProperty = BindableProperty.Create(
        nameof(AccentColor), typeof(Color), typeof(BarChartView), Color.FromArgb("#67B39F"),
        propertyChanged: (b, o, n) => ((BarChartView)b).Invalidate());

    public static readonly BindableProperty ShowValueLabelsProperty = BindableProperty.Create(
        nameof(ShowValueLabels), typeof(bool), typeof(BarChartView), false,
        propertyChanged: (b, o, n) => ((BarChartView)b).Invalidate());

    public static readonly BindableProperty SelectedIndexProperty = BindableProperty.Create(
        nameof(SelectedIndex), typeof(int), typeof(BarChartView), -1,
        BindingMode.TwoWay, propertyChanged: (b, o, n) => ((BarChartView)b).Invalidate());

    public IList<double>? Values
    {
        get => (IList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IList<string>? Labels
    {
        get => (IList<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    public Color AccentColor
    {
        get => (Color)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    public bool ShowValueLabels
    {
        get => (bool)GetValue(ShowValueLabelsProperty);
        set => SetValue(ShowValueLabelsProperty, value);
    }

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var values = Values;
        var labels = Labels;
        var bottom = 22f;
        var top = ShowValueLabels ? 20f : 8f;
        _plot = new RectF(rect.X + 6, rect.Y + top, rect.Width - 12, rect.Height - top - bottom);

        // 网格
        canvas.StrokeSize = 1;
        canvas.StrokeColor = ChartTheme.Grid;
        for (var i = 0; i <= 2; i++)
        {
            var y = _plot.Y + _plot.Height * i / 2f;
            canvas.DrawLine(_plot.X, y, _plot.Right, y);
        }

        if (values == null || values.Count == 0 || values.All(v => v <= 0))
        {
            canvas.FontColor = ChartTheme.Muted;
            canvas.FontSize = 12;
            canvas.DrawString("暂无数据", rect.X, rect.Y + rect.Height / 2 - 10, rect.Width, 20,
                Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }

        var max = values.Max();
        var count = values.Count;
        _slotWidth = _plot.Width / count;
        var barWidth = Math.Max(3f, _slotWidth * 0.55f);

        var baseColor = AccentColor;
        var dimColor = baseColor.WithAlpha(0.85f);
        var selectedColor = baseColor;

        for (var i = 0; i < count; i++)
        {
            var value = values[i];
            if (value <= 0) continue;

            var h = (float)(value / max) * (_plot.Height - 4);
            var x = _plot.X + i * _slotWidth + (_slotWidth - barWidth) / 2;
            var y = _plot.Bottom - h;
            var isSelected = i == SelectedIndex;

            canvas.FillColor = isSelected ? selectedColor : dimColor;
            canvas.FillRoundedRectangle(x, y, barWidth, h, barWidth / 5f);

            if (ShowValueLabels && count <= 14)
            {
                canvas.FontColor = ChartTheme.Muted;
                canvas.FontSize = 9;
                canvas.DrawString(FormatShort(value), x - _slotWidth * 0.6f, y - 16, barWidth + _slotWidth * 1.2f, 14,
                    Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Center);
            }
        }

        if (labels != null && labels.Count == count)
        {
            var step = count <= 12 ? 1 : count <= 31 ? 5 : Math.Max(1, count / 6);
            canvas.FontSize = 9;
            canvas.FontColor = ChartTheme.Muted;
            for (var i = 0; i < count; i++)
            {
                var isLast = i == count - 1;
                if (i % step != 0 && !isLast) continue;
                var x = _plot.X + i * _slotWidth;
                canvas.DrawString(labels[i], x - 10, _plot.Bottom + 4, _slotWidth + 20, 16,
                    Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Top);
            }
        }
    }

    private void OnEndInteraction(object? sender, TouchEventArgs e)
    {
        if (Values == null || _slotWidth <= 0) return;
        var point = e.Touches.FirstOrDefault();
        var index = (int)Math.Floor((point.X - _plot.X) / _slotWidth);
        if (index < 0 || index >= Values.Count) return;
        SelectedIndex = index == SelectedIndex ? -1 : index;
    }

    private static string FormatShort(double value)
    {
        if (value >= 10000) return (value / 10000).ToString("0.##") + "万";
        return value.ToString("0.##");
    }
}

/// <summary>手绘折线/面积图（自定义区间、资产走势）</summary>
public class LineChartView : GraphicsView, IDrawable
{
    public LineChartView()
    {
        Drawable = this;
        if (Application.Current != null)
            Application.Current.RequestedThemeChanged += (_, _) => Invalidate();
        HeightRequest = 200;
    }

    public static readonly BindableProperty ValuesProperty = BindableProperty.Create(
        nameof(Values), typeof(IList<double>), typeof(LineChartView),
        propertyChanged: (b, o, n) => ((LineChartView)b).Invalidate());

    public static readonly BindableProperty LabelsProperty = BindableProperty.Create(
        nameof(Labels), typeof(IList<string>), typeof(LineChartView),
        propertyChanged: (b, o, n) => ((LineChartView)b).Invalidate());

    public static readonly BindableProperty AccentColorProperty = BindableProperty.Create(
        nameof(AccentColor), typeof(Color), typeof(LineChartView), Color.FromArgb("#67B39F"),
        propertyChanged: (b, o, n) => ((LineChartView)b).Invalidate());

    public static readonly BindableProperty IsAreaProperty = BindableProperty.Create(
        nameof(IsArea), typeof(bool), typeof(LineChartView), true,
        propertyChanged: (b, o, n) => ((LineChartView)b).Invalidate());

    public IList<double>? Values
    {
        get => (IList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IList<string>? Labels
    {
        get => (IList<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    public Color AccentColor
    {
        get => (Color)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    public bool IsArea
    {
        get => (bool)GetValue(IsAreaProperty);
        set => SetValue(IsAreaProperty, value);
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var values = Values;
        var plot = new RectF(rect.X + 6, rect.Y + 10, rect.Width - 12, rect.Height - 32);

        canvas.StrokeSize = 1;
        canvas.StrokeColor = ChartTheme.Grid;
        for (var i = 0; i <= 3; i++)
        {
            var y = plot.Y + plot.Height * i / 3f;
            canvas.DrawLine(plot.X, y, plot.Right, y);
        }

        if (values == null || values.Count == 0)
        {
            canvas.FontColor = ChartTheme.Muted;
            canvas.FontSize = 12;
            canvas.DrawString("暂无数据", rect.X, rect.Y + rect.Height / 2 - 10, rect.Width, 20,
                Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }

        var max = values.Max();
        var min = Math.Min(0, values.Min());
        if (Math.Abs(max - min) < 0.001) max = min + 1;

        var count = values.Count;
        var stepX = count > 1 ? plot.Width / (count - 1) : 0;
        var points = new PointF[count];
        for (var i = 0; i < count; i++)
        {
            var ratio = (float)((values[i] - min) / (max - min));
            points[i] = new PointF(plot.X + stepX * i, plot.Bottom - ratio * (plot.Height - 6));
        }

        if (IsArea && count > 1)
        {
            var area = new PathF();
            area.MoveTo(points[0].X, plot.Bottom);
            foreach (var p in points) area.LineTo(p.X, p.Y);
            area.LineTo(points[^1].X, plot.Bottom);
            area.Close();
            canvas.FillColor = AccentColor.WithAlpha(0.18f);
            canvas.FillPath(area);
        }

        if (count > 1)
        {
            var path = new PathF();
            path.MoveTo(points[0].X, points[0].Y);
            for (var i = 1; i < count; i++) path.LineTo(points[i].X, points[i].Y);
            canvas.StrokeColor = AccentColor;
            canvas.StrokeSize = 2.5f;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(path);
        }

        if (count <= 40)
        {
            canvas.FillColor = AccentColor;
            foreach (var p in points) canvas.FillCircle(p.X, p.Y, 2.6f);
        }

        var labels = Labels;
        if (labels != null && labels.Count == count)
        {
            var labelStep = count <= 7 ? 1 : Math.Max(1, count / 5);
            canvas.FontSize = 9;
            canvas.FontColor = ChartTheme.Muted;
            for (var i = 0; i < count; i++)
            {
                if (i % labelStep != 0 && i != count - 1) continue;
                var x = points[i].X;
                canvas.DrawString(labels[i], x - 20, plot.Bottom + 5, 40, 16,
                    Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Top);
            }
        }
    }
}

/// <summary>手绘环形图（支出占比）：3D 双环 + 外部引线标签</summary>
public class DonutChartView : GraphicsView, IDrawable
{
    private sealed class LabelSlot
    {
        public string Name = "";
        public string Value = "";
        public float RingX;
        public float RingY;
        public float ElbowX;
        public bool Right;
        public float DesiredY;
        public float FinalY;
    }

    private float _rotation;
    private float? _lastTouchAngle;

    public DonutChartView()
    {
        Drawable = this;
        if (Application.Current != null)
            Application.Current.RequestedThemeChanged += (_, _) => Invalidate();
        HeightRequest = 180;
        StartInteraction += OnStartInteraction;
        DragInteraction += OnDragInteraction;
        EndInteraction += OnInteractionEnded;
        CancelInteraction += OnInteractionEnded;
    }

    public static readonly BindableProperty SegmentsProperty = BindableProperty.Create(
        nameof(Segments), typeof(IList<DonutSegment>), typeof(DonutChartView),
        propertyChanged: OnSegmentsChanged);

    private static void OnSegmentsChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (DonutChartView)bindable;
        if (oldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= view.OnSegmentsCollectionChanged;
        if (newValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += view.OnSegmentsCollectionChanged;
        view.Invalidate();
    }

    private void OnSegmentsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Invalidate();

    public static readonly BindableProperty ShowAmountsProperty = BindableProperty.Create(
        nameof(ShowAmounts), typeof(bool), typeof(DonutChartView), false,
        propertyChanged: (b, o, n) => ((DonutChartView)b).Invalidate());

    public static readonly BindableProperty FilterSmallProperty = BindableProperty.Create(
        nameof(FilterSmall), typeof(bool), typeof(DonutChartView), false,
        propertyChanged: (b, o, n) => ((DonutChartView)b).Invalidate());

    public static readonly BindableProperty ShowLabelsProperty = BindableProperty.Create(
        nameof(ShowLabels), typeof(bool), typeof(DonutChartView), false,
        propertyChanged: (b, o, n) => ((DonutChartView)b).Invalidate());

    public static readonly BindableProperty AllowRotationProperty = BindableProperty.Create(
        nameof(AllowRotation), typeof(bool), typeof(DonutChartView), false);

    /// <summary>是否支持手指拖拽旋转</summary>
    public bool AllowRotation
    {
        get => (bool)GetValue(AllowRotationProperty);
        set => SetValue(AllowRotationProperty, value);
    }

    private void OnStartInteraction(object? sender, TouchEventArgs e)
    {
        if (!AllowRotation || Width <= 0 || Height <= 0 || e.Touches.Length == 0) return;

        SetParentIntercept(true);
        _lastTouchAngle = GetTouchAngle(e.Touches[0]);
    }

    private void OnDragInteraction(object? sender, TouchEventArgs e)
    {
        if (!AllowRotation || e.Touches.Length == 0 || _lastTouchAngle is not float last) return;

        var angle = GetTouchAngle(e.Touches[0]);
        var delta = angle - last;
        if (delta > 180f) delta -= 360f;
        else if (delta < -180f) delta += 360f;

        _rotation += delta;
        _lastTouchAngle = angle;
        Invalidate();
    }

    private void OnInteractionEnded(object? sender, EventArgs e)
    {
        _lastTouchAngle = null;
        SetParentIntercept(false);
    }

    private float GetTouchAngle(PointF point)
    {
        var cx = (float)Width / 2f;
        var cy = (float)Height / 2f + 8f;
        return MathF.Atan2(point.Y - cy, point.X - cx) * 180f / MathF.PI;
    }

    private void SetParentIntercept(bool disallow)
    {
#if ANDROID
        if (Handler?.PlatformView is Android.Views.View native && native.Parent != null)
            native.Parent.RequestDisallowInterceptTouchEvent(disallow);
#endif
    }

    public IList<DonutSegment>? Segments
    {
        get => (IList<DonutSegment>?)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    /// <summary>标签显示金额（true）还是占比（false）</summary>
    public bool ShowAmounts
    {
        get => (bool)GetValue(ShowAmountsProperty);
        set => SetValue(ShowAmountsProperty, value);
    }

    /// <summary>过滤占比小于 1% 的分类</summary>
    public bool FilterSmall
    {
        get => (bool)GetValue(FilterSmallProperty);
        set => SetValue(FilterSmallProperty, value);
    }

    /// <summary>是否在环形外绘制引线标签</summary>
    public bool ShowLabels
    {
        get => (bool)GetValue(ShowLabelsProperty);
        set => SetValue(ShowLabelsProperty, value);
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var all = Segments?.Where(s => s.Value > 0).OrderByDescending(s => s.Value).ToList() ?? new List<DonutSegment>();
        var total = all.Sum(s => s.Value);
        if (all.Count == 0 || total <= 0)
        {
            DrawEmpty(canvas, rect);
            return;
        }

        var visible = FilterSmall
            ? all.Where(s => s.Value / total * 100.0 >= 1.0).ToList()
            : all;
        if (visible.Count == 0)
        {
            DrawEmpty(canvas, rect);
            return;
        }

        var cx = rect.Center.X;
        var cy = rect.Center.Y + (ShowLabels ? 8f : 0f);
        var radius = ShowLabels
            ? Math.Min(rect.Width * 0.185f, rect.Height * 0.28f)
            : Math.Min(rect.Width * 0.30f, rect.Height * 0.38f);
        var thickness = radius * 0.52f;
        var outerEdge = radius + thickness * 0.28f;

        var labelColor = ChartTheme.Label;
        var lineColor = ChartTheme.Muted;

        canvas.StrokeLineCap = LineCap.Butt;

        var start = -90f + _rotation;
        var innerEdge = outerEdge - thickness;
        var brightInner = outerEdge - thickness * 0.55f;
        foreach (var segment in visible)
        {
            var sweep = (float)(segment.Value / total * 360.0);
            var gap = Math.Min(1.2f, sweep * 0.12f);
            var a1 = start + gap / 2f;
            var a2 = start + sweep - gap / 2f;
            if (a2 <= a1)
            {
                start += sweep;
                continue;
            }

            var baseColor = ParseColor(segment.Color);

            // 内侧暗环（3D 厚度感）+ 外侧亮环
            FillRingSegment(canvas, cx, cy, outerEdge, innerEdge, a1, a2, Darken(baseColor, 0.72f));
            FillRingSegment(canvas, cx, cy, outerEdge, brightInner, a1, a2, baseColor);

            start += sweep;
        }

        if (!ShowLabels) return;

        // 计算引线标签位置：拐点沿扇形角度径向外延，水平线长度固定，文字紧跟线端（不做左右列对齐）
        var slots = new List<LabelSlot>();
        start = -90f + _rotation;
        const float lead = 10f;   // 斜线段径向长度
        const float horiz = 12f;  // 水平段长度
        foreach (var segment in visible)
        {
            var sweep = (float)(segment.Value / total * 360.0);
            var mid = (start + sweep / 2f) * MathF.PI / 180f;
            var dirX = MathF.Cos(mid);
            var dirY = MathF.Sin(mid);
            var right = dirX >= 0;
            var valueText = ShowAmounts ? FormatAmount(segment.Value) : segment.Percent.ToString("0.0") + "%";

            slots.Add(new LabelSlot
            {
                Name = segment.Label,
                Value = valueText,
                RingX = cx + dirX * (outerEdge + 1),
                RingY = cy + dirY * (outerEdge + 1),
                ElbowX = cx + dirX * (outerEdge + lead),
                Right = right,
                DesiredY = cy + dirY * (outerEdge + lead),
            });
            start += sweep;
        }

        const float labelFont = 8.5f;
        const float blockGap = 15f;
        var rightSlots = slots.Where(s => s.Right).ToList();
        var leftSlots = slots.Where(s => !s.Right).ToList();
        Spread(rightSlots, rect.Top + 12, rect.Bottom - 12, blockGap);
        Spread(leftSlots, rect.Top + 12, rect.Bottom - 12, blockGap);
        LiftUpperLabels(rightSlots, cy, rect.Top + 12);
        LiftUpperLabels(leftSlots, cy, rect.Top + 12);

        canvas.FontSize = labelFont;
        foreach (var slot in slots)
        {
            // 引线只弯折一次：斜线段（圆环 → 拐点）+ 水平段（拐点 → 文字旁）
            var lineEndX = slot.ElbowX + (slot.Right ? horiz : -horiz);
            canvas.StrokeSize = 1;
            canvas.StrokeColor = lineColor;
            canvas.DrawLine(slot.RingX, slot.RingY, slot.ElbowX, slot.FinalY);
            canvas.DrawLine(slot.ElbowX, slot.FinalY, lineEndX, slot.FinalY);

            // 单行「名称 数值」：右侧文字起点、左侧文字终点紧贴水平线末端
            var available = slot.Right
                ? rect.Right - 2 - (lineEndX + 2)
                : (lineEndX - 2) - (rect.Left + 2);
            if (available <= 8) continue;

            var valueWidth = Measure(slot.Value, labelFont);
            var nameWidth = Math.Max(available - valueWidth - labelFont * 0.5f, labelFont * 1.5f);
            var text = Fit(slot.Name, labelFont, nameWidth) + " " + slot.Value;
            var textWidth = Measure(text, labelFont);
            var textX = slot.Right ? lineEndX + 2 : lineEndX - 2 - textWidth;

            canvas.FontColor = labelColor;
            canvas.DrawString(text, textX, slot.FinalY - 8, textWidth + 1, 16,
                Microsoft.Maui.Graphics.HorizontalAlignment.Left, VerticalAlignment.Center);
        }
    }

    private static void DrawEmpty(ICanvas canvas, RectF rect)
    {
        var size = Math.Min(rect.Width, rect.Height) * 0.55f;
        var radius = size / 2;
        FillRingSegment(canvas, rect.Center.X, rect.Center.Y, radius, radius * 0.55f, -90, 270,
            ChartTheme.EmptyRing);

        canvas.FontColor = ChartTheme.Muted;
        canvas.FontSize = 12;
        canvas.DrawString("暂无数据", rect.X, rect.Center.Y - 10, rect.Width, 20,
            Microsoft.Maui.Graphics.HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <summary>上半部标签密集时整体向上抬，避免被挤到圆环上</summary>
    private static void LiftUpperLabels(List<LabelSlot> list, float cy, float minY)
    {
        var upper = list.Where(s => s.DesiredY < cy - 4).ToList();
        if (upper.Count == 0) return;

        var shift = upper.Max(s => s.FinalY - s.DesiredY);
        if (shift <= 0) return;

        var minFinal = upper.Min(s => s.FinalY);
        shift = Math.Min(shift, Math.Max(0, minFinal - minY));
        foreach (var slot in upper) slot.FinalY -= shift;
    }

    /// <summary>用多边形填充绘制扇环（角度制，0=三点钟方向，顺时针）</summary>
    private static void FillRingSegment(ICanvas canvas, float cx, float cy,
        float outerRadius, float innerRadius, float startAngle, float endAngle, Color color)
    {
        if (endAngle <= startAngle || outerRadius <= innerRadius) return;

        var steps = Math.Max(2, (int)((endAngle - startAngle) / 3f));
        var path = new PathF();
        for (var i = 0; i <= steps; i++)
        {
            var angle = (startAngle + (endAngle - startAngle) * i / steps) * MathF.PI / 180f;
            var x = cx + MathF.Cos(angle) * outerRadius;
            var y = cy + MathF.Sin(angle) * outerRadius;
            if (i == 0) path.MoveTo(x, y);
            else path.LineTo(x, y);
        }

        for (var i = steps; i >= 0; i--)
        {
            var angle = (startAngle + (endAngle - startAngle) * i / steps) * MathF.PI / 180f;
            var x = cx + MathF.Cos(angle) * innerRadius;
            var y = cy + MathF.Sin(angle) * innerRadius;
            path.LineTo(x, y);
        }

        path.Close();
        canvas.FillColor = color;
        canvas.FillPath(path);
    }

    /// <summary>按最小间距上下错开同一侧的标签，避免重叠</summary>
    private static void Spread(List<LabelSlot> list, float minY, float maxY, float gap)
    {
        if (list.Count == 0) return;
        list.Sort((a, b) => a.DesiredY.CompareTo(b.DesiredY));

        var cursor = minY;
        foreach (var slot in list)
        {
            slot.FinalY = Math.Max(slot.DesiredY, cursor);
            cursor = slot.FinalY + gap;
        }

        var limit = maxY;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            list[i].FinalY = Math.Min(list[i].FinalY, limit);
            limit = list[i].FinalY - gap;
        }

        cursor = minY;
        foreach (var slot in list)
        {
            slot.FinalY = Math.Max(slot.FinalY, cursor);
            cursor = slot.FinalY + gap;
        }
    }

    private static Color ParseColor(string value) =>
        Color.FromArgb(string.IsNullOrEmpty(value) ? "#67B39F" : value);

    private static Color Darken(Color color, float factor) =>
        new(color.Red * factor, color.Green * factor, color.Blue * factor, color.Alpha);

    private static string FormatAmount(double cents) =>
        (cents / 100.0).ToString("0.##", CultureInfo.InvariantCulture);

    private static float CharWidth(char ch, float fontSize)
    {
        if (ch <= 0x7F) return ch == ' ' ? fontSize * 0.30f : fontSize * 0.56f;
        return fontSize;
    }

    private static float Measure(string text, float fontSize)
    {
        var width = 0f;
        foreach (var ch in text) width += CharWidth(ch, fontSize);
        return width;
    }

    /// <summary>按估算宽度截断并加省略号</summary>
    private static string Fit(string text, float fontSize, float maxWidth)
    {
        if (Measure(text, fontSize) <= maxWidth) return text;

        var result = new StringBuilder();
        var width = 0f;
        var ellipsisWidth = fontSize;
        foreach (var ch in text)
        {
            var charWidth = CharWidth(ch, fontSize);
            if (width + charWidth + ellipsisWidth > maxWidth) break;
            result.Append(ch);
            width += charWidth;
        }

        return result.Append('…').ToString();
    }
}

/// <summary>卡片右上角的装饰性植物插画</summary>
public class PlantDecorationView : GraphicsView, IDrawable
{
    public static readonly BindableProperty TintProperty = BindableProperty.Create(
        nameof(Tint), typeof(Color), typeof(PlantDecorationView), Colors.White);

    /// <summary>插画色调（浅色卡片上传入薄荷绿，深色卡片可传深绿）</summary>
    public Color Tint
    {
        get => (Color)GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    public PlantDecorationView()
    {
        Drawable = this;
        if (Application.Current != null)
            Application.Current.RequestedThemeChanged += (_, _) => Invalidate();
        InputTransparent = true;
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == TintProperty.PropertyName) Invalidate();
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var w = rect.Width;
        var h = rect.Height;
        var tint = Tint ?? Colors.White;

        canvas.FillColor = tint.WithAlpha(0.20f);
        canvas.FillCircle(w * 0.82f, h * 0.28f, h * 0.38f);
        canvas.FillCircle(w * 0.98f, h * 0.62f, h * 0.26f);

        DrawLeaf(canvas, w * 0.70f, h * 0.86f, h * 0.34f, 24f, tint.WithAlpha(0.42f));
        DrawLeaf(canvas, w * 0.86f, h * 0.92f, h * 0.28f, 62f, tint.WithAlpha(0.34f));
        DrawLeaf(canvas, w * 0.96f, h * 0.50f, h * 0.22f, 8f, tint.WithAlpha(0.38f));
    }

    private static void DrawLeaf(ICanvas canvas, float x, float y, float length, float angle, Color color)
    {
        canvas.SaveState();
        canvas.Rotate(angle, x, y);
        var path = new PathF();
        path.MoveTo(x, y);
        path.QuadTo(x + length * 0.42f, y - length * 0.58f, x, y - length);
        path.QuadTo(x - length * 0.42f, y - length * 0.58f, x, y);
        path.Close();
        canvas.FillColor = color;
        canvas.FillPath(path);
        canvas.RestoreState();
    }
}
