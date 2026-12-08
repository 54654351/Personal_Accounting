using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class SmartKeywordEditPage : ContentPage
{
    private readonly SmartKeywordEditPageModel _model;
    private bool _loaded;

    public SmartKeywordEditPage(SmartKeywordEditPageModel model)
    {
        InitializeComponent();
        _model = model;
        BindingContext = model;

        Picker.CategorySelected += OnCategorySelected;
        Picker.Cancelled += (_, _) => { };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;

        try
        {
            await _model.LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
            return;
        }

        // 新增时直接把光标放进关键词输入框
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(180), () => KeywordEntry.Focus());
    }

    private void OnPickCategory(object? sender, TappedEventArgs e)
    {
        Picker.Show(_model.Categories, _model.LedgerId, _model.CategoryId);
    }

    private void OnCategorySelected(object? sender, long categoryId) => _model.SetCategory(categoryId);

    private async void OnClose(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    private async void OnSave(object? sender, EventArgs e)
    {
        try
        {
            if (!await _model.SaveAsync()) return;
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await DisplayAlert("保存失败", ex.Message, "好");
        }
    }
}
