using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class StatsPage : ContentPage
{
    private readonly StatsPageModel _model;

    public StatsPage(StatsPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            await DisplayAlert("加载失败", ex.Message, "好");
        }
    }

    private void OnPeriodClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: PeriodOption option }) return;
        _model.SelectPeriodCommand.Execute(option);
    }
}
