using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

public partial class BackupFilesPage : ContentPage
{
    private readonly BackupFilesPageModel _model;

    public BackupFilesPage(BackupFilesPageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _model.Load();
    }

    private async void OnItemTapped(object sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: BackupFileInfo file })
        {
            var choice = await DisplayActionSheet(file.Name, "取消", null, "恢复", "分享");
            if (choice == "恢复") await _model.RestoreCommand.ExecuteAsync(file);
            else if (choice == "分享") await _model.ShareCommand.ExecuteAsync(file);
        }
    }

    private async void OnCloseTapped(object sender, TappedEventArgs e) => await Shell.Current.GoToAsync("..");
}
