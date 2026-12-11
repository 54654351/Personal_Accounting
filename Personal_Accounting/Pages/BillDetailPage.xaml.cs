using Microsoft.Maui.Controls.Shapes;
using Personal_Accounting.PageModels;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Pages;

public partial class BillDetailPage : ContentPage
{
    private readonly BillDetailPageModel _model;

    /// <summary>日历弹层里 42 个复用格子：只在首次打开时创建，翻月/选中只改属性。</summary>
    private sealed class DayCell
    {
        public Border Root = null!;
        public Border Circle = null!;
        public Label Number = null!;
        public Label Lunar = null!;
        public DateTime Date;
        public bool InMonth;
    }

    private readonly List<DayCell> _cells = new(42);
    private DateTime _pickerAnchor;
    private DateTime _pickerSelected;
    private bool _cellsBuilt;
    private bool _timeExpanded = true;

    private static readonly Color SelectedBg = Color.FromArgb("#67B39F");

    public BillDetailPage(BillDetailPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _model.LoadAsync();
    }

    // ---------------- 账单日期日历弹层 ----------------

    private void OnDateRowTapped(object? sender, TappedEventArgs e)
    {
        if (_model.Id <= 0) return;
        var current = _model.OccurredAt == default ? DateTime.Now : _model.OccurredAt;

        _pickerAnchor = new DateTime(current.Year, current.Month, 1);
        _pickerSelected = current.Date;

        HourWheel.SetItems(Enumerable.Range(0, 24).Select(i => i.ToString("00")).ToList(), current.Hour);
        MinuteWheel.SetItems(Enumerable.Range(0, 60).Select(i => i.ToString("00")).ToList(), current.Minute);

        _timeExpanded = true;
        PickerTimeRow.IsVisible = true;
        PickerTimeArrow.Text = Fonts.FluentUI.chevron_down_24_regular;

        EnsureCells();
        RefreshPickerMonth();
        BuildDays();
        DatePickerLayer.IsVisible = true;
    }

    private void EnsureCells()
    {
        if (_cellsBuilt) return;
        _cellsBuilt = true;

        for (var i = 0; i < 42; i++)
        {
            var number = new Label
            {
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
            };
            var circle = new Border
            {
                WidthRequest = 34,
                HeightRequest = 34,
                Padding = 0,
                StrokeThickness = 0,
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Center,
                StrokeShape = new RoundRectangle { CornerRadius = 17 },
                Content = number,
            };
            var lunar = new Label
            {
                FontSize = 9,
                Margin = new Thickness(0, 1, 0, 0),
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.NoWrap,
            };
            var stack = new VerticalStackLayout
            {
                Spacing = 0,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
            };
            stack.Children.Add(circle);
            stack.Children.Add(lunar);

            var root = new Border
            {
                WidthRequest = 42,
                HeightRequest = 48,
                Padding = 0,
                StrokeThickness = 0,
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Content = stack,
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += OnDayCellTapped;
            root.GestureRecognizers.Add(tap);

            Grid.SetRow(root, i / 7);
            Grid.SetColumn(root, i % 7);
            PickerDaysGrid.Children.Add(root);

            _cells.Add(new DayCell { Root = root, Circle = circle, Number = number, Lunar = lunar });
        }
    }

    private void RefreshPickerMonth()
    {
        PickerMonthLabel.Text = $"{_pickerAnchor.Month}月";
        PickerYearLabel.Text = _pickerAnchor.Year.ToString();
    }

    private void BuildDays()
    {
        var first = new DateTime(_pickerAnchor.Year, _pickerAnchor.Month, 1);
        var start = first.AddDays(-(int)first.DayOfWeek); // 周日为一周首日
        for (var i = 0; i < _cells.Count; i++)
        {
            var date = start.AddDays(i);
            var cell = _cells[i];
            cell.Date = date.Date;
            cell.InMonth = date.Month == _pickerAnchor.Month && date.Year == _pickerAnchor.Year;
            cell.Root.IsVisible = cell.InMonth;
            cell.Number.Text = date.Day.ToString();
            cell.Lunar.Text = FestivalText(date) ?? LunarHelper.GetShortLunarText(date);
            ApplyCellStyle(cell);
        }
    }

    private void ApplyCellStyle(DayCell cell)
    {
        var selected = cell.InMonth && cell.Date == _pickerSelected.Date;
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        cell.Circle.BackgroundColor = selected ? SelectedBg : Colors.Transparent;
        cell.Number.TextColor = selected ? Colors.White : Color.FromArgb(dark ? "#EAF2EE" : "#2B2F2D");
        cell.Number.FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
        cell.Lunar.TextColor = selected
            ? Color.FromArgb(dark ? "#8FD3BE" : "#4E9B87")
            : Color.FromArgb(dark ? "#7E8E88" : "#9AA5A1");
    }

    private void OnDayCellTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Border root) return;
        var cell = _cells.FirstOrDefault(c => ReferenceEquals(c.Root, root));
        if (cell == null || !cell.InMonth) return;
        _pickerSelected = cell.Date;
        foreach (var c in _cells) ApplyCellStyle(c);
    }

    private void OnPickerPrevMonth(object? sender, TappedEventArgs e)
    {
        _pickerAnchor = _pickerAnchor.AddMonths(-1);
        RefreshPickerMonth();
        BuildDays();
    }

    private void OnPickerNextMonth(object? sender, TappedEventArgs e)
    {
        _pickerAnchor = _pickerAnchor.AddMonths(1);
        RefreshPickerMonth();
        BuildDays();
    }

    private void OnToggleTimeRow(object? sender, TappedEventArgs e)
    {
        _timeExpanded = !_timeExpanded;
        PickerTimeRow.IsVisible = _timeExpanded;
        PickerTimeArrow.Text = _timeExpanded
            ? Fonts.FluentUI.chevron_down_24_regular
            : Fonts.FluentUI.chevron_right_24_regular;
    }

    private void OnDatePickerDismiss(object? sender, TappedEventArgs e) => DatePickerLayer.IsVisible = false;
    private void OnDatePickerCancel(object? sender, EventArgs e) => DatePickerLayer.IsVisible = false;

    private async void OnDatePickerConfirm(object? sender, EventArgs e)
    {
        DatePickerLayer.IsVisible = false;
        try
        {
            var date = _pickerSelected.Date;
            var hour = Math.Clamp(HourWheel.SelectedIndex, 0, 23);
            var minute = Math.Clamp(MinuteWheel.SelectedIndex, 0, 59);
            await _model.SetOccurredAtAsync(new DateTime(date.Year, date.Month, date.Day, hour, minute, 0));
        }
        catch (Exception ex)
        {
            await DisplayAlert("修改失败", ex.Message, "好");
        }
    }

    /// <summary>常见公历节日优先于农历/节气显示，贴合参考图的日历副标题。</summary>
    private static string? FestivalText(DateTime d) => (d.Month, d.Day) switch
    {
        (1, 1) => "元旦",
        (2, 14) => "情人节",
        (3, 8) => "妇女节",
        (5, 1) => "劳动节",
        (6, 1) => "儿童节",
        (10, 1) => "国庆节",
        (12, 24) => "平安夜",
        (12, 25) => "圣诞节",
        _ => null,
    };
}
