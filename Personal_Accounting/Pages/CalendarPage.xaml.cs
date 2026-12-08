using Personal_Accounting.Models;
using Personal_Accounting.PageModels;

namespace Personal_Accounting.Pages;

public partial class CalendarPage : ContentPage
{
    private readonly CalendarPageModel _model;

    public CalendarPage(CalendarPageModel model)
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

    private async void OnDayTapped(object sender, TappedEventArgs e)
    {
        if (sender is not TapGestureRecognizer { BindingContext: CalendarDay day }) return;
        await _model.SelectDayAsync(day);
    }

    private async void OnAddTapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("record");
    }
}
