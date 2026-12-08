namespace Personal_Accounting.Controls;

/// <summary>
/// 滚轮选择列：固定行高、滚动停止后自动吸附到最近一项，中间一项放大加粗。
/// 只用于弹层里的年/月选择，所以刻意做得很轻——一个 ScrollView 加若干 Label。
/// </summary>
public sealed class WheelPicker : ContentView
{
    private const double ItemHeight = 40;
    private const double ViewHeight = 160;

    private readonly ScrollView _scroll;
    private readonly VerticalStackLayout _stack;
    private readonly List<Label> _labels = new();

    /// <summary>吸附动画期间忽略滚动回调，避免自激</summary>
    private bool _snapping;
    private IDispatcherTimer? _settleTimer;

    public WheelPicker()
    {
        HeightRequest = ViewHeight;

        _stack = new VerticalStackLayout
        {
            Spacing = 0,
            Padding = new Thickness(0, (ViewHeight - ItemHeight) / 2),
        };

        _scroll = new ScrollView
        {
            Orientation = ScrollOrientation.Vertical,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never,
            Content = _stack,
        };
        _scroll.Scrolled += OnScrolled;
        Content = _scroll;
    }

    /// <summary>当前选中项下标</summary>
    public int SelectedIndex { get; private set; }

    /// <summary>填充候选值；selected 会被夹到合法范围</summary>
    public void SetItems(IReadOnlyList<string> values, int selected)
    {
        _stack.Children.Clear();
        _labels.Clear();

        foreach (var value in values)
        {
            var label = new Label
            {
                Text = value,
                FontSize = 16,
                HeightRequest = ItemHeight,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.NoWrap,
            };
            _labels.Add(label);
            _stack.Children.Add(label);
        }

        SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, values.Count - 1));
        ApplyStyle();

        // 首次布局前 ScrollToAsync 无效，等一帧再定位
        var target = SelectedIndex * ItemHeight;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(60), async () =>
        {
            try
            {
                await _scroll.ScrollToAsync(0, target, false);
            }
            catch
            {
                // 弹层已关闭时忽略
            }
        });
    }

    private void OnScrolled(object? sender, ScrolledEventArgs e)
    {
        if (_snapping || _labels.Count == 0) return;

        var index = Math.Clamp((int)Math.Round(e.ScrollY / ItemHeight), 0, _labels.Count - 1);
        if (index != SelectedIndex)
        {
            SelectedIndex = index;
            ApplyStyle();
        }

        RestartSettle();
    }

    private void RestartSettle()
    {
        _settleTimer ??= CreateTimer();
        _settleTimer.Stop();
        _settleTimer.Start();
    }

    private IDispatcherTimer CreateTimer()
    {
        var timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(110);
        timer.IsRepeating = false;
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            await SnapAsync();
        };
        return timer;
    }

    private async Task SnapAsync()
    {
        if (_labels.Count == 0) return;

        var target = SelectedIndex * ItemHeight;
        var current = _scroll.ScrollY;
        if (Math.Abs(current - target) < 0.5) return;

        _snapping = true;
        try
        {
            await _scroll.ScrollToAsync(0, target, true);
        }
        catch
        {
            // 关闭弹层时会抛，忽略
        }
        finally
        {
            // 动画约 250ms，之后再放行滚动回调
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(320), () => _snapping = false);
        }
    }

    private void ApplyStyle()
    {
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var primary = Color.FromArgb(dark ? "#EAF2EE" : "#2B2F2D");
        var secondary = Color.FromArgb(dark ? "#93A69E" : "#8C9A94");

        for (var i = 0; i < _labels.Count; i++)
        {
            var distance = Math.Abs(i - SelectedIndex);
            var label = _labels[i];
            label.FontSize = distance == 0 ? 20 : distance == 1 ? 16 : 14;
            label.FontAttributes = distance == 0 ? FontAttributes.Bold : FontAttributes.None;
            label.TextColor = distance <= 1 ? primary : secondary;
            label.Opacity = distance == 0 ? 1 : distance == 1 ? 0.55 : 0.3;
        }
    }
}
