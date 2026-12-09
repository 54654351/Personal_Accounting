using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.PageModels;

public partial class HomePageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly LedgerRepository _ledgers;
    private readonly TransactionRepository _transactions;
    private readonly BudgetRepository _budgets;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly QuickRecordParser _parser;
    private readonly VoiceInput _voice;
    private readonly AppSettings _settings;

    private DateTime _suppressTapUntil = DateTime.MinValue;

    /// <summary>上次列表内容的指纹，用于避免无变化时重建列表（保住滚动位置）</summary>
    private string _lastSignature = "";

    /// <summary>账本切换菜单的指纹：账本列表未变化时跳过 Clear/Add，避免切 Tab 回来重建</summary>
    private string _lastLedgerSignature = "";

    /// <summary>预算启动提示每次应用启动只弹一次</summary>
    private static bool _budgetTipShown;

    public HomePageModel(LedgerContext ledger, LedgerRepository ledgers, TransactionRepository transactions, BudgetRepository budgets,
        CategoryRepository categories, AccountRepository accounts, QuickRecordParser parser, VoiceInput voice,
        AppSettings settings)
    {
        _ledger = ledger;
        _ledgers = ledgers;
        _transactions = transactions;
        _budgets = budgets;
        _categories = categories;
        _accounts = accounts;
        _parser = parser;
        _voice = voice;
        _settings = settings;
    }

    [ObservableProperty] private string ledgerName = "日常账本";
    [ObservableProperty] private string monthTitle = "";
    [ObservableProperty] private string expenseText = "0.00";
    [ObservableProperty] private string incomeText = "0.00";
    [ObservableProperty] private string balanceText = "0.00";
    [ObservableProperty] private string budgetRemainText = "未设置";
    [ObservableProperty] private double budgetProgress;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(ShowBudgetCard))] private bool hasBudget;
    [ObservableProperty] private bool hasRecords;
    [ObservableProperty] private bool isRefreshing;
    [ObservableProperty] private bool isLedgerMenuOpen;
    [ObservableProperty] private bool isMoreMenuOpen;
    [ObservableProperty] private bool isCompactView;
    [ObservableProperty] private bool isVoiceListening;

    public bool ShowBudgetCard => HasBudget && _settings.HomeBudgetShow;
    public bool ShowQuickAddButton => _settings.QuickRecordButton;

    public ObservableCollection<DayGroup> Groups { get; } = new();
    public ObservableCollection<LedgerItem> LedgerItems { get; } = new();

    public async Task LoadAsync()
    {
        StartupTrace.Mark("LoadAsync: enter");
        IsRefreshing = true;
        try
        {
            // EnsureValidAsync 内部会 await 数据库初始化（已在后台线程并行执行），
            // 主线程在此挂起而不是被 SQLite 同步 I/O 卡住。
            var ledgerId = await _ledger.EnsureValidAsync();
            StartupTrace.Mark("LoadAsync: db ready");

            // 账本列表一次取回，同时供「当前账本名」与「账本切换菜单」使用（原来 3 次查询合并成 1 次）。
            var ledgers = await _ledgers.GetAllAsync();
            var ledger = ledgers.FirstOrDefault(x => x.Id == ledgerId);
            LedgerName = string.IsNullOrWhiteSpace(ledger?.Name) ? "日常账本" : ledger!.Name;
            StartupTrace.Mark("LoadAsync: ledgers");

            var today = DateTime.Today;
            var start = PeriodRules.MonthStart(today, _settings.BillMonthStart);
            var end = start.AddMonths(1);

            // 明细一次取回，收支合计在本地累加，省掉一次 GetTotalsAsync 数据库往返。
            var list = await _transactions.GetRangeAsync(ledgerId, start, end);
            long income = 0, expense = 0;
            foreach (var t in list)
            {
                if (t.Type == TxType.Income) income += t.Amount;
                else if (t.Type == TxType.Expense) expense += t.Amount;
            }
            StartupTrace.Mark("LoadAsync: range+totals");

            var budget = await _budgets.GetAsync(ledgerId, today.Year, today.Month);
            var categories = await _categories.GetAllAsync();
            var accounts = await _accounts.GetAllAsync(ledgerId);
            StartupTrace.Mark("LoadAsync: budget+meta");

            MonthTitle = $"{start.Year}年{start.Month}月";
            ExpenseText = Money.Format(expense);
            IncomeText = Money.Format(income);
            BalanceText = Money.Format(income - expense);

            if (budget > 0)
            {
                HasBudget = true;
                var remain = budget - expense;
                BudgetRemainText = (remain < 0 ? "超支 " : "") + Money.Format(Math.Abs(remain));
                BudgetProgress = Math.Clamp((double)expense / budget, 0, 1);
            }
            else
            {
                HasBudget = false;
                BudgetRemainText = "未设置";
                BudgetProgress = 0;
            }

            // 「更多设置 → 预算启动提示」：开启后每次启动用一条轻提示告知本月预算状态
            if (_settings.BudgetTipEnabled && !_budgetTipShown)
            {
                _budgetTipShown = true;
                var remain = budget - expense;
                var tip = budget > 0
                    ? $"本月预算 {Money.Format(budget)} 元，{(remain < 0 ? "已超支 " : "剩余 ")}{Money.Format(Math.Abs(remain))} 元"
                    : "本月尚未设置预算，可在首页预算卡设置";
                _ = MainThread.InvokeOnMainThreadAsync(async () =>
                    await CommunityToolkit.Maui.Alerts.Toast.Make(tip).Show());
            }

            // 内容未变化时跳过列表重建，避免从其他 Tab 返回时滚动位置被重置到顶部
            var signature = BuildSignature(list, categories, accounts);
            if (signature != _lastSignature)
            {
                _lastSignature = signature;
                Groups.Clear();
                foreach (var group in list.GroupBy(t => t.OccurredAt.Date).OrderByDescending(g => g.Key))
                {
                    var items = group.Select(t =>
                    {
                        var item = RecordMapper.ToItem(t, categories, accounts);
                        // 简洁模式不显示副行；备注优先 / 字号已由 RecordMapper 统一处理
                        if (IsCompactView) item.ShowNote = false;
                        return item;
                    }).ToList();
                    var dayIncome = group.Where(t => t.Type == TxType.Income).Sum(t => t.Amount);
                    var dayExpense = group.Where(t => t.Type == TxType.Expense).Sum(t => t.Amount);
                    Groups.Add(new DayGroup(group.Key, items, dayIncome, dayExpense));
                }

                HasRecords = Groups.Count > 0;
            }
            StartupTrace.Mark("LoadAsync: groups");

            // 这两个是读 AppSettings 的计算属性，设置页改动后返回首页要主动通知界面
            OnPropertyChanged(nameof(ShowBudgetCard));
            OnPropertyChanged(nameof(ShowQuickAddButton));

            var ledgerSignature = string.Join('|', ledgers.Select(l => $"{l.Id},{l.Name}")) + $"/{ledgerId}";
            if (ledgerSignature != _lastLedgerSignature)
            {
                _lastLedgerSignature = ledgerSignature;
                LedgerItems.Clear();
                foreach (var item in ledgers)
                    LedgerItems.Add(new LedgerItem { Id = item.Id, Name = item.Name, IsCurrent = item.Id == ledgerId });
            }

            // 启动后台工作已移到 App.CreateWindow 延迟触发，不再占用首屏加载路径。
            StartupTrace.Mark("LoadAsync: done");
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    /// <summary>生成列表内容指纹：账目/分类/账户/紧凑模式任一变化都会改变指纹</summary>
    private string BuildSignature(IEnumerable<Transaction> list,
        IEnumerable<Category> categories, IEnumerable<Account> accounts)
    {
        var sb = new System.Text.StringBuilder(256);
        // 界面类设置（字号 / 备注优先 / 金额颜色 / 分类排列等）变化后，列表必须重建
        sb.Append(AppSettings.UiVersion).Append('/');
        sb.Append(IsCompactView ? '1' : '0');
        foreach (var c in categories)
            sb.Append('|').Append(c.Id).Append(',').Append(c.Name).Append(',').Append(c.Icon).Append(',').Append(c.Color);
        foreach (var a in accounts)
            sb.Append('|').Append(a.Id).Append(',').Append(a.Name);
        foreach (var t in list)
            sb.Append('|').Append(t.Id).Append(',').Append(t.Amount).Append(',').Append((int)t.Type)
              .Append(',').Append(t.OccurredAt.Ticks).Append(',').Append(t.CategoryId)
              .Append(',').Append(t.AccountId).Append(',').Append(t.Note)
              .Append(',').Append(t.UpdatedAt.Ticks);
        return sb.ToString();
    }

    [RelayCommand]
    private static Task AddRecordAsync() => Shell.Current.GoToAsync("record");    /// <summary>单击悬浮按钮：打开智能输入</summary>
    [RelayCommand]
    private async Task QuickAddAsync()
    {
        if (DateTime.UtcNow < _suppressTapUntil) return;
        await Shell.Current.GoToAsync("quickadd");
    }

    /// <summary>长按悬浮按钮：语音识别后直接记一笔</summary>
    [RelayCommand]
    private async Task VoiceQuickAddAsync()
    {
        // 「更多设置 → 快捷操作」关闭后，长按悬浮按钮不再触发语音记账
        if (!_settings.QuickActions) return;

        _suppressTapUntil = DateTime.UtcNow.AddSeconds(1.5);

        if (!_voice.IsSupported)
        {
            await Shell.Current.DisplayAlert("语音记账",
                "当前平台暂不支持语音输入，请使用键盘快捷记账。", "好");
            return;
        }

        IsVoiceListening = true;
        string? text;
        try
        {
            text = await _voice.ListenAsync();
        }
        finally
        {
            IsVoiceListening = false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
                await CommunityToolkit.Maui.Alerts.Toast.Make("没有识别到内容，请长按悬浮按钮后说话").Show());
            return;
        }

        try
        {
            var record = await _parser.ParseAsync(text);
            if (!record.HasAmount)
            {
                await Shell.Current.DisplayAlert("语音记账", $"听到「{text}」，但没有识别出金额。", "好");
                return;
            }

            var ledgerId = await _ledger.EnsureValidAsync();
            var accounts = await _accounts.GetAllAsync(ledgerId);
            var accountId = record.AccountId > 0 ? record.AccountId : accounts.FirstOrDefault()?.Id ?? 0;

            var type = record.Type;
            var toAccountId = record.ToAccountId;
            if (type == TxType.Transfer)
            {
                if (toAccountId == 0 || toAccountId == accountId)
                    toAccountId = accounts.FirstOrDefault(a => a.Id != accountId)?.Id ?? 0;
                if (toAccountId == 0) type = TxType.Expense;
            }

            var tx = new Transaction
            {
                LedgerId = ledgerId,
                Type = type,
                Amount = record.Amount,
                CategoryId = type == TxType.Transfer ? 0 : record.CategoryId,
                AccountId = accountId,
                ToAccountId = type == TxType.Transfer ? toAccountId : 0,
                OccurredAt = record.Date,
                Note = record.Note,
            };
            await _transactions.AddAsync(tx);
            await LoadAsync();

            var typeText = type switch
            {
                TxType.Income => "收入",
                TxType.Transfer => "转账",
                _ => "支出",
            };
            var detail = type == TxType.Transfer
                ? $"{record.AccountName} → {accounts.FirstOrDefault(a => a.Id == toAccountId)?.Name}"
                : record.CategoryName;
            await Shell.Current.DisplayAlert("已记一笔", $"{typeText} {Money.Format(record.Amount)} 元\n{detail}", "好");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("记账失败", ex.Message, "好");
        }
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        await CloseMenus();
        await Shell.Current.GoToAsync("search");
    }

    [RelayCommand]
    private void ToggleLedgerMenu()
    {
        IsMoreMenuOpen = false;
        IsLedgerMenuOpen = !IsLedgerMenuOpen;
    }

    [RelayCommand]
    private void ToggleMoreMenu()
    {
        IsLedgerMenuOpen = false;
        IsMoreMenuOpen = !IsMoreMenuOpen;
    }

    [RelayCommand]
    private async Task CloseMenus()
    {
        // 延迟关闭，等当前触摸序列结束，避免点击穿透到下层按钮
        await Task.Delay(240);
        IsLedgerMenuOpen = false;
        IsMoreMenuOpen = false;
    }

    [RelayCommand]
    private async Task AddLedgerAsync()
    {
        await CloseMenus();
        var name = await Shell.Current.DisplayPromptAsync("新增账本", "请输入账本名称", "确定", "取消", "例如：家庭账本", maxLength: 12);
        if (string.IsNullOrWhiteSpace(name)) return;

        var id = await _ledgers.AddAsync(name.Trim());
        await _ledger.SwitchAsync(id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SwitchLedgerAsync(LedgerItem? item)
    {
        if (item == null) return;
        await CloseMenus();
        if (item.IsCurrent) return;

        await _ledger.SwitchAsync(item.Id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task OpenLedgerManageAsync()
    {
        await CloseMenus();
        await Shell.Current.GoToAsync("manage?mode=ledger");
    }

    [RelayCommand]
    private async Task SetCompactViewAsync()
    {
        await CloseMenus();
        if (IsCompactView) return;
        IsCompactView = true;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SetDetailViewAsync()
    {
        await CloseMenus();
        if (!IsCompactView) return;
        IsCompactView = false;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task TemplateRecordAsync()
    {
        await CloseMenus();
        await Shell.Current.DisplayAlert("模板记账", "该功能尚未开放，敬请期待。", "好");
    }

    [RelayCommand]
    private async Task ScreenshotImportAsync(string? source)
    {
        await CloseMenus();
        await Shell.Current.DisplayAlert("截图导入", $"{source}账单截图导入功能尚未开放，敬请期待。", "好");
    }

    [RelayCommand]
    private static Task EditRecordAsync(TransactionItem? item)
    {
        if (item == null) return Task.CompletedTask;
        return Shell.Current.GoToAsync($"detail?id={item.Id}");
    }

    [RelayCommand]
    private static Task OpenBudgetAsync() => Shell.Current.GoToAsync("budget");
}

/// <summary>账本切换菜单条目</summary>
public class LedgerItem
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsCurrent { get; set; }
}
