using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class RecordPage : ContentPage
{
    private readonly RecordPageModel _model;

    public RecordPage(RecordPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _model.InitializeAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert("提示", ex.Message, "好");
        }
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");

    private async void OnDeleteTapped(object sender, TappedEventArgs e)
    {
        if (_model.DeleteCommand.CanExecute(null))
            await _model.DeleteCommand.ExecuteAsync(null);
    }

    private void OnExpenseTapped(object sender, TappedEventArgs e) => _model.SelectTypeCommand.Execute("expense");

    private void OnIncomeTapped(object sender, TappedEventArgs e) => _model.SelectTypeCommand.Execute("income");

    private void OnTransferTapped(object sender, TappedEventArgs e) => _model.SelectTypeCommand.Execute("transfer");

    private void OnAccountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not CollectionView cv) return;
        if (e.CurrentSelection.FirstOrDefault() is AccountOption option)
        {
            cv.SelectedItem = null;
            _model.SelectAccountCommand.Execute(option);
        }
    }

    private void OnToAccountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not CollectionView cv) return;
        if (e.CurrentSelection.FirstOrDefault() is AccountOption option)
        {
            cv.SelectedItem = null;
            _model.SelectToAccountCommand.Execute(option);
        }
    }

    private void OnParentSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not CollectionView cv) return;
        if (e.CurrentSelection.FirstOrDefault() is CategoryOption option)
        {
            cv.SelectedItem = null;
            _model.SelectParentCommand.Execute(option);
        }
    }

    private void OnChildSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not CollectionView cv) return;
        if (e.CurrentSelection.FirstOrDefault() is CategoryOption option)
        {
            cv.SelectedItem = null;
            _model.SelectChildCommand.Execute(option);
        }
    }
}
