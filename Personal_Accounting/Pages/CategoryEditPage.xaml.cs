using Microsoft.Maui.Layouts;
using Personal_Accounting.PageModels;
using Personal_Accounting.Resources;

namespace Personal_Accounting.Pages;

public partial class CategoryEditPage : ContentPage
{
    private readonly CategoryEditPageModel _model;

    /// <summary>图标格只建一次；夜间图标与主图标共用同一片网格，靠上方两行切换目标</summary>
    private bool _iconsBuilt;
    private bool _editingDark;

    public CategoryEditPage(CategoryEditPageModel model)
    {
        InitializeComponent();
        _model = model;
        BindingContext = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }

        UpdateIconTarget();

        // 图标格有近两百个格子：等页面切换动画结束后再建，避免和转场抢主线程造成「点进去卡一下」
        if (!_iconsBuilt)
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(120), BuildIconGrid);
    }

    // ---- 图标目标切换 ----

    private void OnPickMainIcon(object? sender, TappedEventArgs e)
    {
        _editingDark = false;
        UpdateIconTarget();
    }

    private void OnPickDarkIcon(object? sender, TappedEventArgs e)
    {
        _editingDark = true;
        UpdateIconTarget();
    }

    private void UpdateIconTarget()
    {
        var primary = Application.Current?.Resources.TryGetValue("Primary", out var p) == true && p is Color c
            ? c
            : Color.FromArgb("#67B39F");

        MainIconRow.Stroke = _editingDark ? Colors.Transparent : primary;
        DarkIconRow.Stroke = _editingDark ? primary : Colors.Transparent;
        MainIconCheck.IsVisible = !_editingDark;
        DarkIconCheck.IsVisible = _editingDark;
        IconHint.Text = _editingDark
            ? "点选下方图标设为夜间图标，再点一次可取消"
            : "点选下方图标替换主图标";
    }

    private void OnEmojiTapped(string emoji)
    {
        if (_editingDark)
            _model.DarkIcon = _model.DarkIcon == emoji ? "" : emoji;
        else
            _model.Icon = emoji;
    }

    // ---- 图标网格 ----

    private void BuildIconGrid()
    {
        if (_iconsBuilt) return;
        _iconsBuilt = true;

        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var groupColor = Color.FromArgb(dark ? "#7E938C" : "#8C9A94");

        // 只用一个 FlexLayout 承载全部分组：分组标题占满一行，减少几十次换行测量
        var flex = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
        };

        foreach (var (group, icons) in EmojiLibrary.Groups)
        {
            var title = new Label
            {
                Text = group,
                FontSize = 12,
                TextColor = groupColor,
                Margin = new Thickness(2, 10, 0, 2),
            };
            FlexLayout.SetBasis(title, new FlexBasis(1f, isRelative: true));
            flex.Children.Add(title);

            foreach (var emoji in icons)
                flex.Children.Add(BuildEmojiCell(emoji));
        }

        IconHost.Children.Add(flex);
    }

    private View BuildEmojiCell(string emoji)
    {
        var cell = new Label
        {
            Text = emoji,
            FontSize = 22,
            WidthRequest = 44,
            HeightRequest = 44,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => OnEmojiTapped(emoji);
        cell.GestureRecognizers.Add(tap);
        return cell;
    }

    private async void OnCancel(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
