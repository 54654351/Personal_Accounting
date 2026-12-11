using System.ComponentModel;
using Personal_Accounting.Models;
using Personal_Accounting.PageModels;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

public partial class HomePage : ContentPage
{
    private readonly HomePageModel _model;
    private View? _moreMenuOverlay;
    private View? _voiceOverlay;

    public HomePage(HomePageModel model)
    {
        StartupTrace.Mark("HomePage: ctor enter");
        InitializeComponent();
        BindingContext = _model = model;
        _model.PropertyChanged += OnModelPropertyChanged;
        StartupTrace.Mark("HomePage: ctor done");
        Loaded += (_, _) =>
        {
            StartupTrace.Mark("HomePage: Loaded(first frame)");
            StartupTrace.Flush();
        };
    }

    /// <summary>默认隐藏的浮层首次需要显示时才从 DataTemplate 实例化，冷启动不构建整棵控件树。</summary>
    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomePageModel.IsMoreMenuOpen) && _model.IsMoreMenuOpen)
            EnsureOverlay("MoreMenuTemplate", ref _moreMenuOverlay);
        else if (e.PropertyName == nameof(HomePageModel.IsVoiceListening) && _model.IsVoiceListening)
            EnsureOverlay("VoiceOverlayTemplate", ref _voiceOverlay);
    }

    private void EnsureOverlay(string key, ref View? slot)
    {
        if (slot != null) return;
        if (Resources.TryGetValue(key, out var resource) && resource is DataTemplate template)
        {
            var view = (View)template.CreateContent();
            view.BindingContext = _model;
            RootGrid.Children.Add(view);
            slot = view;
        }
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
                await UiFeedback.AlertAsync(this, "加载失败", ex.Message);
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
