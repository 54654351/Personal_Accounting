using Microsoft.Maui.Controls.Shapes;
using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class CalendarPage : ContentPage
{
    private readonly CalendarPageModel _model;
    private bool _cellsBuilt;
    private bool _loading;

    public CalendarPage(CalendarPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        BuildDayCells();

        if (Application.Current is { } app) app.RequestedThemeChanged += OnThemeChanged;

        // 快速来回切 Tab 时避免重复加载叠加
        if (_loading) return;
        _loading = true;
        try
        {
            await _model.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
        finally
        {
            _loading = false;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Application.Current is { } app) app.RequestedThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => _model.RefreshTheme();

    /// <summary>
    /// 42 个日期格子只创建一次，之后翻月/切换选中日仅更新 CalendarDay 的属性，
    /// 由绑定刷新文字与颜色——不再销毁重建控件，切页时省掉整页重新布局。
    /// </summary>
    private void BuildDayCells()
    {
        if (_cellsBuilt) return;
        _cellsBuilt = true;

        for (var i = 0; i < _model.Days.Count; i++)
        {
            var day = _model.Days[i];

            var cell = new Border
            {
                HeightRequest = 58,
                Margin = new Thickness(3, 1),
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                BindingContext = day,
            };
            cell.SetBinding(VisualElement.BackgroundColorProperty, new Binding(nameof(CalendarDay.BackgroundColor)));
            cell.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(CalendarDay.IsVisible)));

            var stack = new VerticalStackLayout
            {
                Padding = new Thickness(0, 4, 0, 0),
                Spacing = 0,
                VerticalOptions = LayoutOptions.Start,
            };
            stack.Add(CellLabel(nameof(CalendarDay.DayText), nameof(CalendarDay.DayColor), 14, bold: true));

            var lunar = CellLabel(nameof(CalendarDay.SubText), nameof(CalendarDay.SubColor), 8.5);
            lunar.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(CalendarDay.ShowLunar)));
            stack.Add(lunar);

            var income = CellLabel(nameof(CalendarDay.IncomeText), nameof(CalendarDay.IncomeColor), 8.5);
            income.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(CalendarDay.HasIncome)));
            stack.Add(income);

            var expense = CellLabel(nameof(CalendarDay.ExpenseText), nameof(CalendarDay.ExpenseColor), 8.5);
            expense.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(CalendarDay.HasExpense)));
            stack.Add(expense);

            cell.Content = stack;

            Grid.SetColumn(cell, i % 7);
            Grid.SetRow(cell, i / 7);
            DaysGrid.Add(cell);
        }
    }

    private static Label CellLabel(string textPath, string colorPath, double fontSize, bool bold = false)
    {
        var label = new Label
        {
            FontSize = fontSize,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            HorizontalTextAlignment = TextAlignment.Center,
            MaxLines = 1,
            LineBreakMode = LineBreakMode.NoWrap,
        };
        label.SetBinding(Label.TextProperty, new Binding(textPath));
        label.SetBinding(Label.TextColorProperty, new Binding(colorPath));
        return label;
    }

    /// <summary>格子高度（58）加上行间距（2），用于把点击位置换算成第几行</summary>
    private const double CellRowHeight = 60;

    /// <summary>
    /// 点击由外层 Grid 统一处理：单元格只负责展示，
    /// 这样左右滑动切月与点击选日不会互相抢手势。
    /// </summary>
    private async void OnGridTapped(object? sender, TappedEventArgs e)
    {
        var point = e.GetPosition(DaysGrid);
        if (point is not { } p || DaysGrid.Width <= 0) return;

        var column = (int)(p.X / (DaysGrid.Width / 7d));
        var row = (int)(p.Y / CellRowHeight);
        if (column is < 0 or > 6 || row is < 0 or > 5) return;

        var index = row * 7 + column;
        if (index >= _model.Days.Count) return;

        var day = _model.Days[index];
        if (!day.IsVisible) return;

        try
        {
            await _model.SelectDayAsync(day);
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private async void OnSwipeLeft(object? sender, SwipedEventArgs e) =>
        await _model.NextMonthCommand.ExecuteAsync(null);

    private async void OnSwipeRight(object? sender, SwipedEventArgs e) =>
        await _model.PrevMonthCommand.ExecuteAsync(null);

    // ---- 年月选择弹层 ----

    private const int FirstYear = 2000;

    private static readonly string[] MonthNames =
        Enumerable.Range(1, 12).Select(m => m.ToString()).ToArray();

    private static string[] YearNames =>
        Enumerable.Range(FirstYear, DateTime.Today.Year + 10 - FirstYear + 1)
            .Select(y => y.ToString())
            .ToArray();

    private void OnMonthTapped(object? sender, TappedEventArgs e)
    {
        YearWheel.SetItems(YearNames, _model.AnchorYear - FirstYear);
        MonthWheel.SetItems(MonthNames, _model.AnchorMonth - 1);

        MonthPickerLayer.IsVisible = true;
        MonthPickerLayer.Opacity = 0;
        _ = MonthPickerLayer.FadeTo(1, 120, Easing.CubicOut);
    }

    private void OnCancelMonthPicker(object? sender, EventArgs e) => HideMonthPicker();

    private void OnDismissMonthPicker(object? sender, TappedEventArgs e) => HideMonthPicker();

    private async void OnConfirmMonthPicker(object? sender, EventArgs e)
    {
        var year = FirstYear + YearWheel.SelectedIndex;
        var month = MonthWheel.SelectedIndex + 1;
        HideMonthPicker();

        try
        {
            await _model.GoToMonthAsync(year, month);
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private void HideMonthPicker()
    {
        if (!MonthPickerLayer.IsVisible) return;
        MonthPickerLayer.IsVisible = false;
        MonthPickerLayer.Opacity = 1;
    }

    private async void OnMoreTapped(object? sender, EventArgs e)
    {
        var choice = await DisplayActionSheet("日历", "取消", null, "上个月", "下个月", "回到今天");
        switch (choice)
        {
            case "上个月":
                await _model.PrevMonthCommand.ExecuteAsync(null);
                break;
            case "下个月":
                await _model.NextMonthCommand.ExecuteAsync(null);
                break;
            case "回到今天":
                await _model.GoTodayCommand.ExecuteAsync(null);
                break;
        }
    }

    private async void OnAddTapped(object? sender, TappedEventArgs e) => await OpenRecordAsync();

    private async void OnAddClicked(object? sender, EventArgs e) => await OpenRecordAsync();

    private static Task OpenRecordAsync() => Shell.Current.GoToAsync("record");
}
