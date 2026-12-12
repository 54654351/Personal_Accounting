using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class RecordPageModel : ObservableObject, IQueryAttributable
{
    private readonly LedgerContext _ledger;
    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly VoiceInput _voice;
    private readonly AppSettings _settings;

    private List<Category> _allCategories = new();
    private long _editingId;
    /// <summary>编辑已有账单时保留原时分：记账页只有 DatePicker，保存时不能被清零。</summary>
    private TimeSpan _editedTime;
    private long _selectedParentId;
    private long _selectedCategoryId;
    private long _selectedAccountId;
    private long _selectedToAccountId;
    private bool _initialized;

    public RecordPageModel(LedgerContext ledger, TransactionRepository transactions, CategoryRepository categories,
        AccountRepository accounts, VoiceInput voice, AppSettings settings)
    {
        _ledger = ledger;
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _voice = voice;
        _settings = settings;
    }

    [ObservableProperty] private string amountText = "0";
    [ObservableProperty] private string note = "";
    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    [ObservableProperty] private string dateText = "今天";
    [ObservableProperty] private bool isEditing;
    [ObservableProperty] private string title = "记一笔";
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private string accountTitle = "账户";

    /// <summary>「更多设置 → 分类精简」：关闭二级分类网格，只用一级分类记账</summary>
    [ObservableProperty] private bool showChildren = true;

    /// <summary>记账币种：输入金额按该币种，保存时按离线汇率折算成人民币分。</summary>
    [ObservableProperty] private string currencyCode = "CNY";
    [ObservableProperty] private string currencySymbol = "¥";
    [ObservableProperty] private string currencyUnit = "元";
    /// <summary>启用了多于一种币种时，记账页显示币种切换按钮。</summary>
    [ObservableProperty] private bool showCurrencyPicker;
    /// <summary>外币折算预览（「显示折算金额」开启时显示）。</summary>
    [ObservableProperty] private string convertedText = "";

    public bool HasConverted => !string.IsNullOrEmpty(ConvertedText);

    partial void OnConvertedTextChanged(string value) => OnPropertyChanged(nameof(HasConverted));
    partial void OnAmountTextChanged(string value) => UpdateConversion();

    /// <summary>「更多设置 → 数字键盘序列」：1-9 由计算器式（7 在上）与顺序式（1 在上）互换</summary>
    [ObservableProperty] private string keyTop1 = "7";
    [ObservableProperty] private string keyTop2 = "8";
    [ObservableProperty] private string keyTop3 = "9";
    [ObservableProperty] private string keyBottom1 = "1";
    [ObservableProperty] private string keyBottom2 = "2";
    [ObservableProperty] private string keyBottom3 = "3";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExpenseSelected), nameof(IsIncomeSelected), nameof(IsTransferSelected),
        nameof(IsTransfer), nameof(ShowCategories), nameof(AmountColor))]
    private TxType selectedType = TxType.Expense;

    public bool IsExpenseSelected => SelectedType == TxType.Expense;
    public bool IsIncomeSelected => SelectedType == TxType.Income;
    public bool IsTransferSelected => SelectedType == TxType.Transfer;
    public bool IsTransfer => SelectedType == TxType.Transfer;
    public bool ShowCategories => SelectedType != TxType.Transfer;
    public Color AmountColor => SelectedType == TxType.Expense
        ? Color.FromArgb(AmountColors.Expense(_settings.AmountColorMode))
        : SelectedType == TxType.Income
            ? Color.FromArgb(AmountColors.Income(_settings.AmountColorMode))
            : Color.FromArgb("#5C6763");

    public ObservableCollection<CategoryOption> Parents { get; } = new();
    public ObservableCollection<CategoryOption> Children { get; } = new();
    public ObservableCollection<AccountOption> Accounts { get; } = new();
    public ObservableCollection<AccountOption> ToAccounts { get; } = new();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && long.TryParse(value?.ToString(), out var id) && id > 0)
        {
            _editingId = id;
        }
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;

        await _ledger.EnsureValidAsync();
        _allCategories = await _categories.GetAllAsync();

        // 记账页每次都是新实例，进入时直接读取「分类精简 / 数字键盘序列」
        ShowChildren = !_settings.CategoryCompact;
        ApplyKeypad(_settings.NumberKeyboardSeq);

        // 多币种：只有启用两种以上币种时才显示切换入口，默认人民币
        ShowCurrencyPicker = CurrencyService.Enabled.Count > 1;
        ApplyCurrency(CurrencyService.Cny);

        await LoadAccountsAsync();

        if (_editingId > 0)
        {
            var tx = await _transactions.GetByIdAsync(_editingId);
            if (tx != null)
            {
                IsEditing = true;
                Title = "编辑账单";
                SelectedType = tx.Type;

                var isForeign = !string.IsNullOrEmpty(tx.Currency) && tx.OriginalAmount > 0;
                ApplyCurrency(isForeign ? CurrencyService.Get(tx.Currency) : CurrencyService.Cny);
                var originalCents = isForeign ? tx.OriginalAmount : tx.Amount;
                AmountText = (originalCents / 100m).ToString("0.##", CultureInfo.InvariantCulture);

                Note = tx.Note;
                SelectedDate = tx.OccurredAt.Date;
                _editedTime = tx.OccurredAt.TimeOfDay;
                _selectedCategoryId = tx.CategoryId;
                var category = _allCategories.FirstOrDefault(c => c.Id == tx.CategoryId);
                _selectedParentId = category == null ? 0 : category.ParentId == 0 ? category.Id : category.ParentId;
                _selectedAccountId = tx.AccountId;
                _selectedToAccountId = tx.ToAccountId;
            }
        }

        RebuildAccounts();
        RebuildCategories();
        UpdateDateText();
    }

    /// <summary>false = 计算器式 7/8/9 在上；true = 顺序式 1/2/3 在上</summary>
    private void ApplyKeypad(bool flipped)
    {
        KeyTop1 = flipped ? "1" : "7";
        KeyTop2 = flipped ? "2" : "8";
        KeyTop3 = flipped ? "3" : "9";
        KeyBottom1 = flipped ? "7" : "1";
        KeyBottom2 = flipped ? "8" : "2";
        KeyBottom3 = flipped ? "9" : "3";
    }

    partial void OnSelectedTypeChanged(TxType value)
    {
        _selectedCategoryId = 0;
        _selectedParentId = 0;
        RebuildCategories();
        RebuildAccounts();
    }

    partial void OnSelectedDateChanged(DateTime value) => UpdateDateText();

    private void UpdateDateText()
    {
        var today = DateTime.Today;
        DateText = SelectedDate.Date == today ? $"今天 {SelectedDate:M月d日}"
            : SelectedDate.Date == today.AddDays(-1) ? $"昨天 {SelectedDate:M月d日}"
            : SelectedDate.ToString("M月d日");
    }

    private void ApplyCurrency(CurrencyRate currency)
    {
        CurrencyCode = currency.Code;
        CurrencySymbol = string.IsNullOrEmpty(currency.Symbol) ? "¥" : currency.Symbol;
        CurrencyUnit = currency.IsBase ? "元" : currency.Code;
        UpdateConversion();
    }

    /// <summary>按当前币种与离线汇率显示折算预览；人民币时无需折算，不显示。</summary>
    private void UpdateConversion()
    {
        var currency = CurrencyService.Get(CurrencyCode);
        if (currency.IsBase || currency.RateToCny <= 0 || !Money.TryParseToCents(AmountText, out var cents))
        {
            ConvertedText = "";
            return;
        }

        ConvertedText = $"≈ ¥{Money.Format(CurrencyService.ToCnyCents(cents, currency))}";
    }

    [RelayCommand]
    private async Task PickCurrencyAsync()
    {
        var list = CurrencyService.Enabled.ToList();
        if (list.Count <= 1) return;

        var options = list.Select(c => $"{c.Display}（1 = {c.RateText} 元）").ToArray();
        var choice = await Shell.Current.DisplayActionSheet("记账币种", "取消", null, options);
        if (string.IsNullOrEmpty(choice)) return;

        var index = Array.IndexOf(options, choice);
        if (index >= 0) ApplyCurrency(list[index]);
    }

    private void RebuildCategories()
    {
        Parents.Clear();
        Children.Clear();

        if (SelectedType == TxType.Transfer)
        {
            AccountTitle = "转出账户";
            return;
        }

        var parents = _allCategories.Where(c => c.Type == SelectedType && c.ParentId == 0).ToList();
        if (_selectedParentId == 0 && parents.Count > 0)
            _selectedParentId = parents[0].Id;

        foreach (var parent in parents)
        {
            Parents.Add(new CategoryOption
            {
                Id = parent.Id,
                Name = parent.Name,
                Icon = parent.Icon,
                Color = parent.Color,
                IsSelected = parent.Id == _selectedParentId,
            });
        }

        // 分类精简：不展示二级网格，选中的一级分类直接作为账单分类
        if (!ShowChildren)
        {
            if (_selectedCategoryId == 0) _selectedCategoryId = _selectedParentId;
            AccountTitle = "账户";
            return;
        }

        var children = _allCategories
            .Where(c => c.Type == SelectedType && c.ParentId == _selectedParentId)
            .ToList();

        if (children.Count == 0)
        {
            var parent = _allCategories.FirstOrDefault(c => c.Id == _selectedParentId);
            if (parent != null) _selectedCategoryId = parent.Id;
            return;
        }

        if (_selectedCategoryId == 0 || children.All(c => c.Id != _selectedCategoryId))
            _selectedCategoryId = children[0].Id;

        foreach (var child in children)
        {
            Children.Add(new CategoryOption
            {
                Id = child.Id,
                Name = child.Name,
                Icon = child.Icon,
                Color = child.Color,
                ParentId = child.ParentId,
                IsSelected = child.Id == _selectedCategoryId,
            });
        }

        AccountTitle = "账户";
    }

    private void RebuildAccounts()
    {
        Accounts.Clear();
        ToAccounts.Clear();

        if (SelectedType == TxType.Transfer) AccountTitle = "转出账户";
        else AccountTitle = "账户";

        var list = _allAccountCache;
        foreach (var account in list)
        {
            Accounts.Add(new AccountOption
            {
                Id = account.Id,
                Name = account.Name,
                Icon = string.IsNullOrEmpty(account.Icon) ? "🪙" : account.Icon,
                IsSelected = account.Id == _selectedAccountId,
            });

            if (SelectedType == TxType.Transfer && account.Id != _selectedAccountId)
            {
                if (_selectedToAccountId == 0) _selectedToAccountId = account.Id;
                ToAccounts.Add(new AccountOption
                {
                    Id = account.Id,
                    Name = account.Name,
                    Icon = string.IsNullOrEmpty(account.Icon) ? "🪙" : account.Icon,
                    IsSelected = account.Id == _selectedToAccountId,
                });
            }
        }
    }

    private List<Account> _allAccountCache = new();

    [RelayCommand]
    private void SelectType(string? type)
    {
        SelectedType = type switch
        {
            "income" => TxType.Income,
            "transfer" => TxType.Transfer,
            _ => TxType.Expense,
        };
    }

    [RelayCommand]
    private void SelectParent(CategoryOption? option)
    {
        if (option == null) return;
        _selectedParentId = option.Id;
        _selectedCategoryId = 0;
        RebuildCategories();
    }

    [RelayCommand]
    private void SelectChild(CategoryOption? option)
    {
        if (option == null) return;
        _selectedCategoryId = option.Id;
        foreach (var child in Children) child.IsSelected = child.Id == option.Id;
    }

    [RelayCommand]
    private void SelectAccount(AccountOption? option)
    {
        if (option == null) return;
        _selectedAccountId = option.Id;
        foreach (var account in Accounts) account.IsSelected = account.Id == option.Id;
        if (SelectedType == TxType.Transfer)
        {
            if (_selectedToAccountId == option.Id) _selectedToAccountId = 0;
            RebuildAccounts();
        }
    }

    [RelayCommand]
    private void SelectToAccount(AccountOption? option)
    {
        if (option == null) return;
        _selectedToAccountId = option.Id;
        RebuildAccounts();
    }

    [RelayCommand]
    private void Append(string? key)
    {
        var current = AmountText;
        switch (key)
        {
            case "del":
                AmountText = current.Length <= 1 ? "0" : current[..^1];
                if (AmountText is "" or "-") AmountText = "0";
                return;
            case "clear":
                AmountText = "0";
                return;
            case ".":
                if (current.Contains('.')) return;
                AmountText = current + ".";
                return;
            case "00":
                if (current == "0" || current.Contains('.')) return;
                if (current.Length >= 9) return;
                AmountText = current + "00";
                return;
            default:
                if (string.IsNullOrEmpty(key) || !key.All(char.IsDigit)) return;
                if (current == "0")
                {
                    AmountText = key;
                    return;
                }
                if (current.Contains('.'))
                {
                    var decimals = current.Split('.')[1];
                    if (decimals.Length >= 2) return;
                }
                if (current.Length >= 9) return;
                AmountText = current + key;
                return;
        }
    }

    [RelayCommand]
    private async Task ListenAsync()
    {
        if (!_voice.IsSupported)
        {
            await Shell.Current.DisplayAlert("语音记账",
                "当前平台暂不支持语音输入，请使用键盘输入金额。", "好");
            return;
        }

        var result = await _voice.ListenAsync();
        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.Text))
        {
            await Shell.Current.DisplayAlert("语音记账", "没有识别到内容，可能当前手机不支持系统语音识别，请直接使用键盘输入。", "好");
            return;
        }

        var text = result.Text!;
        Note = text;
        var amount = VoiceInput.ExtractAmount(text);
        if (amount > 0)
        {
            AmountText = (amount / 100m).ToString("0.##", CultureInfo.InvariantCulture);
            await Shell.Current.DisplayAlert("识别成功", $"「{text}」\n金额已填入 {AmountText} 元，请确认后保存。", "好");
        }
        else
        {
            await Shell.Current.DisplayAlert("识别成功", $"「{text}」\n没有识别出金额，请手动输入。", "好");
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving) return;

        if (!Money.TryParseToCents(AmountText, out var inputAmount))
        {
            await Shell.Current.DisplayAlert("提示", "请输入正确的金额", "好");
            return;
        }

        // 外币记账：输入金额按原币种，入库金额统一为人民币分，原币金额另存用于展示。
        var currency = CurrencyService.Get(CurrencyCode);
        var amount = inputAmount;
        if (!currency.IsBase)
        {
            amount = CurrencyService.ToCnyCents(inputAmount, currency);
            if (amount <= 0)
            {
                await Shell.Current.DisplayAlert("汇率无效",
                    $"{currency.Code} 的汇率未设置，请先到「更多设置 → 多币种 → 汇率设置」中维护。", "好");
                return;
            }
        }

        if (SelectedType != TxType.Transfer && _selectedCategoryId == 0)
        {
            await Shell.Current.DisplayAlert("提示", "请选择一个分类", "好");
            return;
        }

        if (SelectedType == TxType.Transfer &&
            (_selectedAccountId == 0 || _selectedToAccountId == 0 || _selectedAccountId == _selectedToAccountId))
        {
            await Shell.Current.DisplayAlert("提示", "请选择不同的转出和转入账户", "好");
            return;
        }

        IsSaving = true;
        try
        {
            var ledgerId = await _ledger.EnsureValidAsync();
            var tx = _editingId > 0 ? await _transactions.GetByIdAsync(_editingId) : null;
            tx ??= new Transaction { LedgerId = ledgerId };

            tx.LedgerId = ledgerId;
            tx.Type = SelectedType;
            tx.Amount = amount;
            tx.Currency = currency.IsBase ? "" : currency.Code;
            tx.OriginalAmount = currency.IsBase ? 0 : inputAmount;
            tx.CategoryId = SelectedType == TxType.Transfer ? 0 : _selectedCategoryId;
            tx.AccountId = _selectedAccountId;
            tx.ToAccountId = SelectedType == TxType.Transfer ? _selectedToAccountId : 0;
            tx.OccurredAt = _editingId > 0 ? SelectedDate.Date + _editedTime : SelectedDate.Date;
            tx.Note = Note?.Trim() ?? "";

            if (tx.Id > 0) await _transactions.UpdateAsync(tx);
            else await _transactions.AddAsync(tx);

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("保存失败", ex.Message, "好");
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_editingId <= 0) return;
        var confirm = await Shell.Current.DisplayAlert("删除账单", "确定删除这一条记账吗？", "删除", "取消");
        if (!confirm) return;

        try
        {
            await _transactions.DeleteAsync(_editingId);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("删除失败", ex.Message, "好");
        }
    }

    public async Task LoadAccountsAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        // 记账账户选择只展示未隐藏的账户
        _allAccountCache = await _accounts.GetVisibleAsync(ledgerId);

        if (_allAccountCache.Count == 0 && (await _accounts.GetAllAsync(ledgerId)).Count == 0)
        {
            var cash = new Account
            {
                LedgerId = ledgerId,
                Name = "现金",
                Kind = AccountKind.Cash,
                Icon = "💵",
            };
            cash.Id = await _accounts.AddAsync(cash);
            _allAccountCache.Add(cash);
        }

        if (_allAccountCache.Count == 0)
        {
            // 所有账户都被隐藏：不自动创建新账户，留空即可
            RebuildAccounts();
            return;
        }

        if (_selectedAccountId == 0 || _allAccountCache.All(a => a.Id != _selectedAccountId))
            _selectedAccountId = _allAccountCache[0].Id;

        RebuildAccounts();
    }
}

internal static class ObservableCollectionExtensions
{
    public static void Refresh<T>(this ObservableCollection<T> collection)
    {
        var items = collection.ToList();
        collection.Clear();
        foreach (var item in items) collection.Add(item);
    }
}
