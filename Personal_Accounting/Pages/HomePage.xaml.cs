using Personal_Accounting.Models;
using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

public partial class HomePage : ContentPage
{
    private readonly HomePageModel _model;

    public HomePage(HomePageModel model)
    {
        StartupTrace.Mark("HomePage: ctor enter");
        InitializeComponent();
        BindingContext = _model = model;
        StartupTrace.Mark("HomePage: ctor done");
        Loaded += (_, _) => StartupTrace.Mark("HomePage: Loaded(first frame)");
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartupTrace.Mark("HomePage: OnAppearing");

        // 首帧先绘制：把数据加载排到下一个 UI 循环，避免 SQLite 同步 I/O 卡住启动画面。
        _ = Dispatcher.DispatchAsync(async () =>
        {
            try
            {
                await _model.LoadAsync();
                StartupTrace.Mark("HomePage: LoadAsync done");
            }
            catch (Exception ex)
            {
                await DisplayAlert("加载失败", ex.Message, "好");
            }
        });
    }

    private async void OnTransactionSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not TransactionItem item) return;
        RecordsView.SelectedItem = null;
        await Shell.Current.GoToAsync($"detail?id={item.Id}");
    }

    private void OnLedgerTitleClicked(object sender, EventArgs e)
        => _model.ToggleLedgerMenuCommand.Execute(null);

    private void OnLedgerClicked(object sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: LedgerItem item }) return;
        _model.SwitchLedgerCommand.Execute(item);
    }
}
