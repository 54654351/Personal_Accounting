using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class SearchPage : ContentPage
{
    private readonly SearchPageModel _model;

    public SearchPage(SearchPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    private async void OnKeywordTextChanged(object sender, TextChangedEventArgs e)
        => await _model.OnKeywordChangedAsync();

    private async void OnSearchCompleted(object sender, EventArgs e)
        => await _model.SearchNowAsync();

    private async void OnHistoryClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: string word }) return;
        await _model.UseHistoryAsync(word);
    }

    private void OnFilterChipClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: FilterOption option }) return;
        _model.ToggleFilterOption(option);
    }

    private async void OnResultSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not TransactionItem item) return;
        ResultsView.SelectedItem = null;
        await _model.OpenRecordAsync(item);
    }
}
