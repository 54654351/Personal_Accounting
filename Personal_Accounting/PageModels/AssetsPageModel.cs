using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class AssetsPageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly AccountRepository _accounts;
    private readonly AppSettings _settings;

    private List<Account> _all = new();
    private List<AccountGroup> _groups = new();

    private long _net;
    private long _total;
    private long _debt;
    private long _reimburseAvailable;
    private long _reimburseSettled;
    private long _debtPayable;
    private long _debtReceivable;
    private long _investTotal;
    private long _investProfit;

    public AssetsPageModel(LedgerContext ledger, AccountRepository accounts, AppSettings settings)
    {
        _ledger = ledger;
        _accounts = accounts;
        _settings = settings;
        HideAmount = settings.HideAmount;
    }

    [ObservableProperty] private string netAssetText = "0.00";
    [ObservableProperty] private string totalAssetText = "0.00";
    [ObservableProperty] private string debtText = "0.00";
    [ObservableProperty] private string reimburseAvailableText = "0.00";
    [ObservableProperty] private string reimburseSettledText = "0.00";
    [ObservableProperty] private string debtPayableText = "0.00";
    [ObservableProperty] private string debtReceivableText = "0.00";
    [ObservableProperty] private string investTotalText = "0.00";
    [ObservableProperty] private string investProfitText = "0.00";
    [ObservableProperty] private bool hideAmount;
    [ObservableProperty] private bool hasAccounts;
    [ObservableProperty] private bool showHint;
    /// <summary>「更多设置 → 显示钱包设置」：不显示时隐藏资产页的账户列表区块</summary>
    [ObservableProperty] private bool showAccounts = true;
    /// <summary>「更多设置 → 账户金额不记提醒」：存在负余额账户时给出提示</summary>
    [ObservableProperty] private bool showLowBalanceRemind;
    [ObservableProperty] private string lowBalanceText = "";
    [ObservableProperty] private bool isSearching;
    [ObservableProperty] private string searchText = "";
    [ObservableProperty] private bool isSortMode;
    [ObservableProperty] private bool showTotalBreakdown;
    [ObservableProperty] private bool showDebtBreakdown;

    public ObservableCollection<AccountGroupView> Groups { get; } = new();
    public ObservableCollection<BreakdownItem> TotalBreakdown { get; } = new();
    public ObservableCollection<BreakdownItem> DebtBreakdown { get; } = new();

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        _all = await _accounts.GetAllAsync(ledgerId);
        _groups = await _accounts.GetGroupsAsync(ledgerId);

        RebuildViews();
        ComputeTotals();
        ApplyVisibility();

        ShowHint = !_settings.AssetHintDismissed;
        ShowAccounts = _settings.WalletShow != "none";

        var negatives = _all
            .Where(a => !a.IsHidden && a.Balance < 0 && !AccountKindInfo.IsCredit(a.Kind))
            .ToList();
        ShowLowBalanceRemind = _settings.AccountLowRemind && negatives.Count > 0;
        LowBalanceText = negatives.Count > 0
            ? $"有 {negatives.Count} 个账户余额为负，合计 {Money.Format(Math.Abs(negatives.Sum(a => a.Balance)))} 元，记得核对一下"
            : "";
    }

    private void ComputeTotals()
    {
        var counted = _all.Where(a => !a.IsHidden && a.IncludeInNetAssets).ToList();

        var cashLike = counted
            .Where(a => a.Kind is AccountKind.Cash or AccountKind.BankCard or AccountKind.Alipay
                        or AccountKind.WeChat or AccountKind.Prepaid or AccountKind.Other)
            .Sum(a => a.Balance);
        var invest = counted.Where(a => a.Kind == AccountKind.Investment).Sum(a => a.Balance);
        var recvDebt = counted.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应收").Sum(a => a.Balance);
        var reimburse = counted.Where(a => a.Kind == AccountKind.Reimbursement).Sum(a => a.Balance);

        var cardDebt = counted.Where(a => AccountKindInfo.IsCredit(a.Kind)).Sum(a => a.Balance);
        var payableDebt = counted.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance);

        _total = cashLike + invest + recvDebt + reimburse;
        _debt = cardDebt + payableDebt;
        _net = _total - _debt;

        _debtPayable = payableDebt;
        _debtReceivable = recvDebt;
        _reimburseAvailable = reimburse;
        _reimburseSettled = counted.Where(a => a.Kind == AccountKind.Reimbursement).Sum(a => a.SettledAmount);
        _investTotal = invest;
        _investProfit = counted.Where(a => a.Kind == AccountKind.Investment).Sum(a => a.Balance - a.Principal);

        TotalBreakdown.Clear();
        TotalBreakdown.Add(new BreakdownItem { Name = "资金账户", AmountText = Mask(cashLike) });
        TotalBreakdown.Add(new BreakdownItem { Name = "理财", AmountText = Mask(invest) });
        TotalBreakdown.Add(new BreakdownItem { Name = "应收债务", AmountText = Mask(recvDebt) });
        TotalBreakdown.Add(new BreakdownItem { Name = "未报销", AmountText = Mask(reimburse) });

        DebtBreakdown.Clear();
        DebtBreakdown.Add(new BreakdownItem { Name = "信用卡欠款", AmountText = Mask(cardDebt) });
        DebtBreakdown.Add(new BreakdownItem { Name = "应付债务", AmountText = Mask(payableDebt) });
    }

    private void RebuildViews()
    {
        var keyword = (SearchText ?? "").Trim();
        var visible = _all.Where(a => !a.IsHidden);
        if (keyword.Length > 0)
            visible = visible.Where(a => Matches(a, keyword));

        Groups.Clear();
        foreach (var group in _groups.OrderBy(g => g.SortOrder).ThenBy(g => g.Id))
        {
            var accounts = visible.Where(a => a.GroupId == group.Id)
                .OrderBy(a => a.SortOrder).ThenBy(a => a.Id).ToList();
            if (accounts.Count == 0 && !IsSortMode) continue;
            Groups.Add(BuildGroup(group.Id, group.Name, accounts));
        }

        var known = _groups.Select(g => g.Id).ToHashSet();
        var ungrouped = visible.Where(a => a.GroupId == 0 || !known.Contains(a.GroupId))
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Id).ToList();
        if (ungrouped.Count > 0)
            Groups.Add(BuildGroup(0, "未分组", ungrouped));

        HasAccounts = Groups.Any(g => g.Accounts.Count > 0);
    }

    private AccountGroupView BuildGroup(long groupId, string name, List<Account> accounts)
    {
        var view = new AccountGroupView { GroupId = groupId, Name = name, IsSortMode = IsSortMode };
        long sum = 0;
        foreach (var account in accounts)
        {
            view.Accounts.Add(BuildItem(account));
            sum += account.Balance;
        }
        view.TotalText = Mask(sum);
        return view;
    }

    private AccountListItem BuildItem(Account account)
    {
        var liability = AccountKindInfo.IsCredit(account.Kind)
                        || (account.Kind == AccountKind.Debt && account.SubType == "应付");
        var display = liability ? -account.Balance : account.Balance;

        var kindText = string.IsNullOrEmpty(account.SubType)
            ? AccountKindInfo.Name(account.Kind)
            : $"{AccountKindInfo.Name(account.Kind)} · {account.SubType}";
        if (!string.IsNullOrWhiteSpace(account.CardNo))
            kindText += $" · 尾号{account.CardNo}";

        return new AccountListItem
        {
            Account = account,
            GroupId = account.GroupId,
            Icon = string.IsNullOrEmpty(account.Icon) ? AccountKindInfo.Icon(account.Kind) : account.Icon,
            Name = string.IsNullOrEmpty(account.ShortName) ? account.Name : account.ShortName,
            KindText = kindText,
            BalanceText = HideAmount ? "****" : Money.Format(display),
            IsNegative = display < 0,
            IsSortMode = IsSortMode,
        };
    }

    private static bool Matches(Account account, string keyword) =>
        account.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || account.ShortName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || account.CardNo.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || account.Note.Contains(keyword, StringComparison.OrdinalIgnoreCase);

    partial void OnHideAmountChanged(bool value)
    {
        _settings.HideAmount = value;
        ApplyVisibility();
        RebuildViews();
    }

    partial void OnSearchTextChanged(string value)
    {
        if (IsSearching) RebuildViews();
    }

    partial void OnIsSortModeChanged(bool value) => RebuildViews();

    private void ApplyVisibility()
    {
        NetAssetText = Mask(_net);
        TotalAssetText = Mask(_total);
        DebtText = Mask(_debt);
        ReimburseAvailableText = Mask(_reimburseAvailable);
        ReimburseSettledText = Mask(_reimburseSettled);
        DebtPayableText = Mask(_debtPayable);
        DebtReceivableText = Mask(_debtReceivable);
        InvestTotalText = Mask(_investTotal);
        InvestProfitText = Mask(_investProfit);

        var total = TotalBreakdown.ToList();
        TotalBreakdown.Clear();
        foreach (var item in total)
        {
            item.AmountText = Mask(ParseCents(item));
            TotalBreakdown.Add(item);
        }
    }

    // 金额文本在隐藏时被替换为 ****，为避免反解析，构成项直接按名称重新赋值即可。
    private long ParseCents(BreakdownItem item) => item.Name switch
    {
        "资金账户" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets &&
            a.Kind is AccountKind.Cash or AccountKind.BankCard or AccountKind.Alipay
                 or AccountKind.WeChat or AccountKind.Prepaid or AccountKind.Other).Sum(a => a.Balance),
        "理财" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets && a.Kind == AccountKind.Investment).Sum(a => a.Balance),
        "应收债务" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets && a.Kind == AccountKind.Debt && a.SubType == "应收").Sum(a => a.Balance),
        "未报销" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets && a.Kind == AccountKind.Reimbursement).Sum(a => a.Balance),
        "信用卡欠款" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets && AccountKindInfo.IsCredit(a.Kind)).Sum(a => a.Balance),
        "应付债务" => _all.Where(a => !a.IsHidden && a.IncludeInNetAssets && a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance),
        _ => 0,
    };

    private string Mask(long cents) => HideAmount ? "****" : Money.Format(cents);

    [RelayCommand]
    private void ToggleHide() => HideAmount = !HideAmount;

    [RelayCommand]
    private void ToggleTotalBreakdown() => ShowTotalBreakdown = !ShowTotalBreakdown;

    [RelayCommand]
    private void ToggleDebtBreakdown() => ShowDebtBreakdown = !ShowDebtBreakdown;

    [RelayCommand]
    private void DismissHint()
    {
        ShowHint = false;
        _settings.AssetHintDismissed = true;
    }

    [RelayCommand]
    private static Task AddAccountAsync() => Shell.Current.GoToAsync("account");

    [RelayCommand]
    private void StartSearch() => IsSearching = true;

    [RelayCommand]
    private void StopSearch()
    {
        IsSearching = false;
        SearchText = "";
        RebuildViews();
    }

    [RelayCommand]
    private async Task ShowMenuAsync()
    {
        var sortOption = IsSortMode ? "完成排序" : "账户排序";
        var choice = await Shell.Current.DisplayActionSheet("资产设置", "取消", null,
            "搜索账户", "资产隐藏", sortOption, "新建分组");
        switch (choice)
        {
            case "搜索账户":
                IsSearching = true;
                break;
            case "资产隐藏":
                await Shell.Current.GoToAsync("assethide");
                break;
            case "账户排序":
                IsSortMode = true;
                break;
            case "完成排序":
                IsSortMode = false;
                break;
            case "新建分组":
                await CreateGroupAsync();
                break;
        }
    }

    private async Task CreateGroupAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync("新建分组", "输入分组名称", "确定", "取消",
            maxLength: 12);
        if (string.IsNullOrWhiteSpace(name)) return;

        var ledgerId = await _ledger.EnsureValidAsync();
        await _accounts.AddGroupAsync(ledgerId, name.Trim());
        _groups = await _accounts.GetGroupsAsync(ledgerId);
        RebuildViews();
    }

    [RelayCommand]
    private static Task GoToKindAsync(string kind) =>
        Shell.Current.GoToAsync($"assetlist?kind={(int)Enum.Parse<AccountKind>(kind)}");

    [RelayCommand]
    private static Task GoToHideAsync() => Shell.Current.GoToAsync("assethide");

    public async Task MoveGroupUpAsync(AccountGroupView? group)
    {
        if (group == null) return;
        var index = Groups.IndexOf(group);
        if (index <= 0) return;
        Groups.Move(index, index - 1);
        await SaveGroupOrderAsync();
    }

    public async Task MoveGroupDownAsync(AccountGroupView? group)
    {
        if (group == null) return;
        var index = Groups.IndexOf(group);
        if (index < 0 || index >= Groups.Count - 1) return;
        Groups.Move(index, index + 1);
        await SaveGroupOrderAsync();
    }

    private Task SaveGroupOrderAsync() =>
        _accounts.SaveGroupOrderAsync(Groups
            .Where(g => g.GroupId > 0)
            .Select(g => new AccountGroup { Id = g.GroupId, Name = g.Name })
            .ToList());

    public async Task MoveAccountUpAsync(AccountListItem? item) => await MoveAccountAsync(item, -1);

    public async Task MoveAccountDownAsync(AccountListItem? item) => await MoveAccountAsync(item, 1);

    private async Task MoveAccountAsync(AccountListItem? item, int direction)
    {
        if (item == null) return;
        var group = Groups.FirstOrDefault(g => g.Accounts.Contains(item));
        if (group == null) return;
        var index = group.Accounts.IndexOf(item);
        var target = index + direction;
        if (target < 0 || target >= group.Accounts.Count) return;

        group.Accounts.Move(index, target);
        var ordered = Groups.SelectMany(g => g.Accounts.Select(i => i.Account)).ToList();
        await _accounts.SaveOrderAsync(ordered);
    }

    public async Task EditAccountAsync(AccountListItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"assetdetail?id={item.Account.Id}");
    }
}
