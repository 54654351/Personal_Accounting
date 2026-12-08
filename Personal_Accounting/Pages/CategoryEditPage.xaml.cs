using Microsoft.Maui.Layouts;
using Personal_Accounting.PageModels;
using Personal_Accounting.Resources;

namespace Personal_Accounting.Pages;

public partial class CategoryEditPage : ContentPage
{
    private readonly CategoryEditPageModel _model;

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
            if (IconGridMain.Children.Count == 0)
                BuildIconGrids();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private void BuildIconGrids()
    {
        IconGridMain.Children.Clear();
        IconGridDark.Children.Clear();

        foreach (var (group, icons) in EmojiLibrary.Groups)
        {
            IconGridMain.Children.Add(BuildGroup(group, icons, true));
            IconGridDark.Children.Add(BuildGroup(group, icons, false));
        }
    }

    private View BuildGroup(string group, string[] icons, bool forMain)
    {
        var stack = new VerticalStackLayout { Spacing = 2 };
        stack.Children.Add(new Label
        {
            Text = group,
            FontSize = 12,
            TextColor = Colors.Gray,
            Margin = new Thickness(0, 6, 0, 2),
        });

        var flex = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            JustifyContent = FlexJustify.Start,
            AlignItems = FlexAlignItems.Center,
        };

        foreach (var emoji in icons)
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
            tap.Tapped += (_, _) =>
            {
                if (forMain) _model.Icon = emoji;
                else _model.DarkIcon = _model.DarkIcon == emoji ? "" : emoji;
            };
            cell.GestureRecognizers.Add(tap);
            flex.Children.Add(cell);
        }

        stack.Children.Add(flex);
        return stack;
    }

    private async void OnCancel(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
