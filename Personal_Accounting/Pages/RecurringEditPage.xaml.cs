using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class RecurringEditPage : ContentPage
{
    private readonly RecurringEditPageModel _model;

    public RecurringEditPage(RecurringEditPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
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
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e)
    {
        var discard = await DisplayAlert("放弃编辑？", "未保存的修改将丢失", "放弃", "继续编辑");
        if (discard) await Shell.Current.GoToAsync("..");
    }
}
