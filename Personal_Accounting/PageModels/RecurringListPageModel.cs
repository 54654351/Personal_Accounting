using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class RecurringBillItem : ObservableObject
{
    public long Id { get; set; }
    public string Icon { get; set; } = "🔁";
    public string Title { get; set; } = "";
    public string KindTag { get; set; } = "";
    public string RepeatText { get; set; } = "";
    [ObservableProperty] private string nextText = "";
    public string NextTextEnabled { get; set; } = "";
    public string NextTextDisabled { get; set; } = "";
    public string AmountText { get; set; } = "";
    public Color AmountColor { get; set; } = Color.FromArgb("#2B2F2D");
    [ObservableProperty] private bool enabled = true;

    /// <summary>由页面模型注入，供列表项直接绑定操作命令。</summary>
    public ICommand? DeleteCommand { get; set; }
    public ICommand? EditCommand { get; set; }
}

public partial class RecurringListPageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly RecurringBillRepository _repo;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly RecurringBillService _service;

    public RecurringListPageModel(LedgerContext ledger, RecurringBillRepository repo,
        CategoryRepository categories, AccountRepository accounts, RecurringBillService service)
    {
        _ledger = ledger;
        _repo = repo;
        _categories = categories;
        _accounts = accounts;
        _service = service;
    }

    public ObservableCollection<RecurringBillItem> Items { get; } = new();

    [ObservableProperty] private bool isEmpty = true;
    [ObservableProperty] private string ledgerName = "日常账本";

    public async Task LoadAsync()
    {
        // 先补生成已到期的周期账单
        try { await _service.GenerateDueAsync(); }
        catch (Exception ex) { AppDiagnostics.Log("周期账单列表刷新时补生成失败。", ex); }

        var ledgerId = await _ledger.EnsureValidAsync();
        var ledger = await _ledger.GetCurrentAsync();
        LedgerName = ledger?.Name ?? "日常账本";

        var bills = await _repo.GetAllAsync(ledgerId);
        var allCats = await _categories.GetAllAsync();
        var catMap = allCats.ToDictionary(c => c.Id);
        var accounts = await _accounts.GetAllAsync(ledgerId);
        var accMap = accounts.ToDictionary(a => a.Id);

        Items.Clear();
        foreach (var b in bills)
        {
            var title = b.Type == TxType.Transfer
                ? "转账"
                : (catMap.TryGetValue(b.CategoryId, out var c) ? $"{c.Icon} {c.Name}" : "未分类");
            var accName = accMap.TryGetValue(b.AccountId, out var ac) ? ac.Name : "无账户";

            var nextEnabled = $"下次：{RecurringBillService.NextRunText(b, respectEnabled: false)} · {accName}";
            var item = new RecurringBillItem
            {
                Id = b.Id,
                Icon = b.Type == TxType.Income ? "📈" : b.Type == TxType.Transfer ? "🔄" : "📉",
                Title = title,
                KindTag = RecurringBillService.KindText(b.Kind),
                RepeatText = RecurringBillService.RepeatSummary(b) + " · " + RecurringBillService.EndSummary(b),
                NextTextEnabled = nextEnabled,
                NextTextDisabled = $"下次：已停用 · {accName}",
                NextText = b.Enabled ? nextEnabled : $"下次：已停用 · {accName}",
                AmountText = Money.FormatSigned(b.Amount, b.Type == TxType.Expense),
                AmountColor = b.Type == TxType.Expense
                    ? Color.FromArgb("#E55C5C")
                    : Color.FromArgb("#4E9B87"),
                Enabled = b.Enabled,
                DeleteCommand = DeleteCommand,
                EditCommand = EditCommand,
            };
            item.PropertyChanged += OnItemPropertyChanged;
            Items.Add(item);
        }
        IsEmpty = Items.Count == 0;
    }

    /// <summary>用户切换启用开关时持久化（不重建列表，避免渲染期递归）</summary>
    private void OnItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RecurringBillItem.Enabled)) return;
        if (sender is not RecurringBillItem item) return;
        item.NextText = item.Enabled ? item.NextTextEnabled : item.NextTextDisabled;
        _ = PersistEnabledAsync(item);
    }

    private async Task PersistEnabledAsync(RecurringBillItem item)
    {
        try { await _repo.SetEnabledAsync(item.Id, item.Enabled); }
        catch { }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("新增", "取消", null, "周期记账", "周期转账", "基金定投");
        var kind = choice switch
        {
            "周期记账" => 0,
            "周期转账" => 1,
            "基金定投" => 2,
            _ => -1,
        };
        if (kind < 0) return;
        await Shell.Current.GoToAsync($"recurringedit?kind={kind}");
    }

    [RelayCommand]
    private async Task EditAsync(long id) => await Shell.Current.GoToAsync($"recurringedit?id={id}");

    [RelayCommand]
    private async Task DeleteAsync(RecurringBillItem? item)
    {
        if (item == null) return;
        var ok = await Shell.Current.DisplayAlert("删除周期", $"确定删除「{item.Title}」的周期规则？已生成的账单不会被删除。", "删除", "取消");
        if (!ok) return;
        await _repo.DeleteAsync(item.Id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task MoreAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("更多操作", "取消", null, "全部启用", "全部停用");
        var ledgerId = await _ledger.EnsureValidAsync();
        var bills = await _repo.GetAllAsync(ledgerId);
        if (choice == "全部启用")
            foreach (var b in bills) await _repo.SetEnabledAsync(b.Id, true);
        else if (choice == "全部停用")
            foreach (var b in bills) await _repo.SetEnabledAsync(b.Id, false);
        else return;
        await LoadAsync();
    }
}
