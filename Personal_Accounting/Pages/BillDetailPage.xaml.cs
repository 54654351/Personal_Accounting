using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class BillDetailPage : ContentPage
{
    private readonly BillDetailPageModel _model;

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
}
