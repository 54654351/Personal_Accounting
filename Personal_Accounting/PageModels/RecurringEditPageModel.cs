using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class RecurringEditPageModel : ObservableObject, IQueryAttributable
{
    private readonly LedgerContext _ledger;
    private readonly RecurringBillRepository _repo;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly LedgerRepository _ledgers;
    private readonly TagRepository _tags;
    private readonly RecurringBillService _service;

    private RecurringBill _bill = new();
    private bool _isNew;

    private List<Category> _catList = new();
    private List<Account> _accList = new();
    private List<Tag> _tagList = new();

    public RecurringEditPageModel(LedgerContext ledger, RecurringBillRepository repo,
        CategoryRepository categories, AccountRepository accounts, LedgerRepository ledgers,
        TagRepository tags, RecurringBillService service)
    {
        _ledger = ledger;
        _repo = repo;
        _categories = categories;
        _accounts = accounts;
        _ledgers = ledgers;
        _tags = tags;
        _service = service;
    }

    // ---- 绑定属性 ----
    [ObservableProperty] private string repeatModeText = "每天";
    [ObservableProperty] private string endModeText = "永不结束";
    [ObservableProperty] private DateTime startDate = DateTime.Today;
    [ObservableProperty] private DateTime endDateValue = DateTime.Today.AddMonths(1);
    [ObservableProperty] private string billTimeText = "按添加时间";
    [ObservableProperty] private TimeSpan fixedTime = new(9, 0, 0);
    [ObservableProperty] private bool showFixedTime;
    [ObservableProperty] private bool showEndDate;

    [ObservableProperty] private string categoryName = "其他";
    [ObservableProperty] private string accountName = "无账户";
    [ObservableProperty] private string toAccountName = "无账户";
    [ObservableProperty] private string amountText = "0.00";
    [ObservableProperty] private string ledgerName = "日常账本";
    [ObservableProperty] private string tagsText = "";
    [ObservableProperty] private string note = "";

    [ObservableProperty] private bool isTransfer;
    [ObservableProperty] private bool isReimbursable;
    [ObservableProperty] private bool excludeFromIncome;
    [ObservableProperty] private bool excludeFromBudget;

    public string ReimburseText => IsReimbursable ? "报销" : "不报销";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var idObj) && long.TryParse(idObj?.ToString(), out var id) && id > 0)
        {
            _bill = new RecurringBill { Id = id };
            _isNew = false;
        }
        else
        {
            var kind = query.TryGetValue("kind", out var k) && int.TryParse(k?.ToString(), out var kk) ? kk : 0;
            _bill = new RecurringBill
            {
                Kind = kind,
                Type = kind == 1 ? TxType.Transfer : TxType.Expense,
                StartDate = DateTime.Today,
                RepeatMode = RepeatMode.Daily,
                Enabled = true,
            };
            _isNew = true;
        }
    }

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();

        if (!_isNew)
        {
            var loaded = await _repo.GetByIdAsync(_bill.Id);
            if (loaded != null) _bill = loaded;
        }

        // 加载选项数据
        _catList = await _categories.GetAllAsync();
        _accList = await _accounts.GetAllAsync(_bill.LedgerId > 0 ? _bill.LedgerId : ledgerId);
        _tagList = await _tags.GetAllAsync();
        var allLedgers = await _ledgers.GetAllAsync();

        // 新规则：默认账本 / 默认分类 / 默认账户
        if (_isNew)
        {
            _bill.LedgerId = ledgerId;
            var typeCats = _catList.Where(c => c.Type == _bill.Type).ToList();
            _bill.CategoryId = typeCats.FirstOrDefault(c => c.ParentId > 0)?.Id
                               ?? typeCats.FirstOrDefault()?.Id ?? 0;
            _bill.AccountId = _accList.FirstOrDefault()?.Id ?? 0;
            if (_bill.Type == TxType.Transfer)
                _bill.ToAccountId = _accList.Skip(1).FirstOrDefault()?.Id ?? _bill.AccountId;
        }

        IsTransfer = _bill.Type == TxType.Transfer;

        // 同步到绑定属性
        StartDate = _bill.StartDate;
        EndDateValue = _bill.EndDate ?? DateTime.Today.AddMonths(1);
        FixedTime = new TimeSpan(_bill.FixedHour, _bill.FixedMinute, 0);
        AmountText = (_bill.Amount / 100m).ToString("0.##");
        Note = _bill.Note ?? "";
        IsReimbursable = _bill.IsReimbursable;
        ExcludeFromIncome = _bill.ExcludeFromIncome;
        ExcludeFromBudget = _bill.ExcludeFromBudget;
        UpdateRepeatText();
        UpdateEndText();
        UpdateBillTimeText();
        UpdateCategoryName();
        UpdateAccountNames();
        LedgerName = allLedgers.FirstOrDefault(l => l.Id == _bill.LedgerId)?.Name ?? "日常账本";
        UpdateTagsText();
    }

    // ---- 文本刷新 ----
    private void UpdateRepeatText() => RepeatModeText = RecurringBillService.RepeatSummary(_bill);
    private void UpdateEndText()
    {
        EndModeText = RecurringBillService.EndSummary(_bill);
        ShowEndDate = _bill.EndMode == RecurringEndMode.ByDate;
    }
    private void UpdateBillTimeText()
    {
        BillTimeText = _bill.BillTimeMode == BillTimeMode.Fixed ? "固定时间" : "按添加时间";
        ShowFixedTime = _bill.BillTimeMode == BillTimeMode.Fixed;
    }
    private void UpdateCategoryName()
    {
        var c = _catList.FirstOrDefault(x => x.Id == _bill.CategoryId);
        CategoryName = c == null ? "未分类" : (c.ParentId > 0 && _catList.FirstOrDefault(p => p.Id == c.ParentId) is { } p ? $"{p.Name}-{c.Name}" : c.Name);
    }
    private void UpdateAccountNames()
    {
        AccountName = _accList.FirstOrDefault(a => a.Id == _bill.AccountId)?.Name ?? "无账户";
        ToAccountName = _accList.FirstOrDefault(a => a.Id == _bill.ToAccountId)?.Name ?? "无账户";
    }
    private void UpdateTagsText()
    {
        var ids = ParseTagIds(_bill.TagIds);
        TagsText = ids.Count == 0 ? "" : string.Join("、", _tagList.Where(t => ids.Contains(t.Id)).Select(t => t.Name));
    }

    partial void OnStartDateChanged(DateTime value)
    {
        _bill.StartDate = value.Date;
        UpdateRepeatText();
    }
    partial void OnEndDateValueChanged(DateTime value)
    {
        if (_bill.EndMode == RecurringEndMode.ByDate) _bill.EndDate = value.Date;
    }
    partial void OnFixedTimeChanged(TimeSpan value)
    {
        _bill.FixedHour = value.Hours;
        _bill.FixedMinute = value.Minutes;
    }
    partial void OnIsReimbursableChanged(bool value)
    {
        _bill.IsReimbursable = value;
        OnPropertyChanged(nameof(ReimburseText));
    }
    partial void OnExcludeFromIncomeChanged(bool value) => _bill.ExcludeFromIncome = value;
    partial void OnExcludeFromBudgetChanged(bool value) => _bill.ExcludeFromBudget = value;
    partial void OnNoteChanged(string value) => _bill.Note = value ?? "";
    partial void OnAmountTextChanged(string value) { }

    // ---- 选择器 ----
    [RelayCommand]
    private async Task PickRepeatModeAsync()
    {
        var options = new[]
        {
            "自定义", "每天",
            $"每周（{RecurringBillService.WeekdayText(StartDate.DayOfWeek)}）",
            $"每月（{StartDate.Day}日）",
            $"每年（{StartDate.Month}月{StartDate.Day:D2}日）",
            "工作日（周一至周五）", "法定工作日（按周一至周五）", "法定节假日（按周六周日）",
        };
        var current = RepeatModeText;
        var display = options.Select(o => o == current ? o + "  ✓" : o).ToArray();
        var choice = await Shell.Current.DisplayActionSheet("重复", "取消", null, display);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        choice = choice.Replace("  ✓", "");

        RepeatMode picked;
        if (choice.StartsWith("自定义")) picked = RepeatMode.Custom;
        else if (choice.StartsWith("每天")) picked = RepeatMode.Daily;
        else if (choice.StartsWith("每周")) picked = RepeatMode.Weekly;
        else if (choice.StartsWith("每月")) picked = RepeatMode.Monthly;
        else if (choice.StartsWith("每年")) picked = RepeatMode.Yearly;
        else if (choice.StartsWith("法定节假日")) picked = RepeatMode.LegalHoliday;
        else if (choice.StartsWith("法定工作日")) picked = RepeatMode.LegalWorkday;
        else if (choice.StartsWith("工作日")) picked = RepeatMode.Weekdays;
        else picked = RepeatMode.LegalHoliday;

        if (picked == RepeatMode.Custom)
        {
            var nStr = await Shell.Current.DisplayPromptAsync("自定义重复", "每 N 个周期", "确定", "取消", _bill.Interval.ToString(), 3, Keyboard.Numeric, _bill.Interval.ToString());
            if (!int.TryParse(nStr, out var n) || n < 1) n = 1;
            var unitChoice = await Shell.Current.DisplayActionSheet("单位", "取消", null, "天", "周", "月", "每年");
            _bill.Interval = n;
            _bill.IntervalUnit = unitChoice switch
            {
                "周" => RepeatUnit.Week,
                "月" => RepeatUnit.Month,
                "每年" => RepeatUnit.Year,
                _ => RepeatUnit.Day,
            };
        }
        _bill.RepeatMode = picked;
        UpdateRepeatText();
    }

    [RelayCommand]
    private async Task PickEndModeAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("结束重复", "取消", null, "永不结束", "结束日期", "重复次数");
        switch (choice)
        {
            case "永不结束":
                _bill.EndMode = RecurringEndMode.Never;
                _bill.EndDate = null;
                _bill.EndCount = null;
                break;
            case "结束日期":
                _bill.EndMode = RecurringEndMode.ByDate;
                EndDateValue = _bill.EndDate ?? DateTime.Today.AddMonths(1);
                _bill.EndDate = EndDateValue;
                break;
            case "重复次数":
                var nStr = await Shell.Current.DisplayPromptAsync("重复次数", "共重复多少次", "确定", "取消", "10", 4, Keyboard.Numeric, (_bill.EndCount ?? 10).ToString());
                if (!int.TryParse(nStr, out var n) || n < 1) n = 1;
                _bill.EndMode = RecurringEndMode.ByCount;
                _bill.EndCount = n;
                _bill.EndDate = null;
                break;
            default:
                return;
        }
        UpdateEndText();
    }

    [RelayCommand]
    private async Task PickBillTimeAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("账单时间", "取消", null, "按添加时间", "固定时间");
        _bill.BillTimeMode = choice == "固定时间" ? BillTimeMode.Fixed : BillTimeMode.OnAdd;
        UpdateBillTimeText();
    }

    [RelayCommand]
    private async Task PickCategoryAsync()
    {
        if (_bill.Type == TxType.Transfer)
        {
            await Shell.Current.DisplayAlert("提示", "转账无需选择分类", "好");
            return;
        }
        var list = _catList.Where(c => c.Type == _bill.Type).ToList();
        var names = list.Select(c =>
        {
            var parent = c.ParentId > 0 ? list.FirstOrDefault(p => p.Id == c.ParentId) : null;
            return parent != null ? $"{parent.Name}-{c.Name}" : c.Name;
        }).ToArray();
        var choice = await Shell.Current.DisplayActionSheet("分类", "取消", null, names);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        var idx = Array.IndexOf(names, choice);
        if (idx >= 0) _bill.CategoryId = list[idx].Id;
        UpdateCategoryName();
    }

    [RelayCommand]
    private async Task PickAccountAsync()
    {
        var names = _accList.Select(a => a.Name).ToArray();
        if (names.Length == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请先在资产页添加账户", "好");
            return;
        }
        var choice = await Shell.Current.DisplayActionSheet("账户", "取消", null, names);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        var idx = Array.IndexOf(names, choice);
        if (idx >= 0) _bill.AccountId = _accList[idx].Id;
        UpdateAccountNames();
    }

    [RelayCommand]
    private async Task PickToAccountAsync()
    {
        var names = _accList.Select(a => a.Name).ToArray();
        var choice = await Shell.Current.DisplayActionSheet("转入账户", "取消", null, names);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        var idx = Array.IndexOf(names, choice);
        if (idx >= 0) _bill.ToAccountId = _accList[idx].Id;
        UpdateAccountNames();
    }

    [RelayCommand]
    private async Task PickLedgerAsync()
    {
        var all = await _ledgers.GetAllAsync();
        var names = all.Select(l => l.Name).ToArray();
        var choice = await Shell.Current.DisplayActionSheet("账本", "取消", null, names);
        if (string.IsNullOrEmpty(choice) || choice == "取消") return;
        var picked = all.FirstOrDefault(l => l.Name == choice);
        if (picked == null) return;
        _bill.LedgerId = picked.Id;
        LedgerName = picked.Name;
        _accList = await _accounts.GetAllAsync(picked.Id);
        _bill.AccountId = _accList.FirstOrDefault()?.Id ?? 0;
        _bill.ToAccountId = 0;
        UpdateAccountNames();
    }

    [RelayCommand]
    private async Task PickTagsAsync()
    {
        if (_tagList.Count == 0)
        {
            await Shell.Current.DisplayAlert("提示", "暂无标签，请先在「标签管理」中添加", "好");
            return;
        }
        var selected = ParseTagIds(_bill.TagIds).ToHashSet();
        while (true)
        {
            var names = _tagList.Select(t => selected.Contains(t.Id) ? t.Name + "  ✓" : t.Name).Append("完成").ToArray();
            var choice = await Shell.Current.DisplayActionSheet("选择标签", "取消", null, names);
            if (string.IsNullOrEmpty(choice) || choice == "取消" || choice == "完成") break;
            var raw = choice.Replace("  ✓", "");
            var tag = _tagList.FirstOrDefault(t => t.Name == raw);
            if (tag == null) continue;
            if (selected.Contains(tag.Id)) selected.Remove(tag.Id); else selected.Add(tag.Id);
        }
        _bill.TagIds = string.Join(",", selected);
        UpdateTagsText();
    }

    [RelayCommand]
    private async Task PickReimburseAsync()
    {
        var choice = await Shell.Current.DisplayActionSheet("报销", "取消", null, "不报销", "报销");
        IsReimbursable = choice == "报销";
    }

    [RelayCommand]
    private async Task AttachmentAsync()
    {
        await UiFeedback.ToastAsync("附件功能尚未开放");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var cents = Money.ParseOrDefault(AmountText);
        if (cents <= 0)
        {
            await Shell.Current.DisplayAlert("提示", "请输入金额", "好");
            return;
        }
        if (_bill.Type != TxType.Transfer && _bill.CategoryId == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请选择分类", "好");
            return;
        }
        if (_bill.AccountId == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请选择账户", "好");
            return;
        }
        if (_bill.Type == TxType.Transfer && _bill.ToAccountId == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请选择转入账户", "好");
            return;
        }

        _bill.Amount = cents;
        _bill.Note = Note ?? "";
        _bill.StartDate = StartDate.Date;
        _bill.EndDate = _bill.EndMode == RecurringEndMode.ByDate ? EndDateValue.Date : null;
        _bill.FixedHour = FixedTime.Hours;
        _bill.FixedMinute = FixedTime.Minutes;

        if (_isNew)
            await _repo.AddAsync(_bill);
        else
            await _repo.UpdateAsync(_bill);

        // 保存后立即补生成到今天（含生效日早于今天的情况）
        try { await _service.GenerateForRuleAsync(_bill, DateTime.Now); } catch { }

        await Shell.Current.GoToAsync("..");
    }

    private static List<long> ParseTagIds(string s)
    {
        var list = new List<long>();
        if (string.IsNullOrWhiteSpace(s)) return list;
        foreach (var part in s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (long.TryParse(part, out var id)) list.Add(id);
        return list;
    }
}
