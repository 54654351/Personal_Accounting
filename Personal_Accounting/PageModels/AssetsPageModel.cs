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

    public ObservableCollection<AccountListItem> Accounts { get; } = new();

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var list = await _accounts.GetAllAsync(ledgerId);

        Accounts.Clear();
        foreach (var account in list)
        {
            Accounts.Add(new AccountListItem
            {
                Account = account,
                Icon = string.IsNullOrEmpty(account.Icon) ? AccountKindInfo.Icon(account.Kind) : account.Icon,
                Name = account.Name,
                KindText = string.IsNullOrEmpty(account.SubType)
                    ? AccountKindInfo.Name(account.Kind)
                    : $"{AccountKindInfo.Name(account.Kind)} · {account.SubType}",
                BalanceText = HideAmount ? "****" : Money.Format(account.Balance),
                IsNegative = account.Balance < 0,
            });
        }

        HasAccounts = Accounts.Count > 0;
        ShowHint = !_settings.AssetHintDismissed;
        ShowAccounts = _settings.WalletShow != "none";

        var negatives = list.Where(a => a.Balance < 0).ToList();
        ShowLowBalanceRemind = _settings.AccountLowRemind && negatives.Count > 0;
        LowBalanceText = negatives.Count > 0
            ? $"有 {negatives.Count} 个账户余额为负，合计 {Money.Format(Math.Abs(negatives.Sum(a => a.Balance)))} 元，记得核对一下"
            : "";

        _total = list.Where(a => AccountKindInfo.CountsAsAsset(a.Kind) && a.IncludeInNetAssets).Sum(a => a.Balance);
        _debtPayable = list.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应付").Sum(a => a.Balance);
        _debtReceivable = list.Where(a => a.Kind == AccountKind.Debt && a.SubType == "应收").Sum(a => a.Balance);
        _debt = _debtPayable + _debtReceivable;
        _net = _total - _debtPayable;

        _reimburseAvailable = list.Where(a => a.Kind == AccountKind.Reimbursement).Sum(a => a.Balance);
        _reimburseSettled = list.Where(a => a.Kind == AccountKind.Reimbursement).Sum(a => a.SettledAmount);
        _investTotal = list.Where(a => a.Kind == AccountKind.Investment).Sum(a => a.Balance);
        _investProfit = list.Where(a => a.Kind == AccountKind.Investment).Sum(a => a.Balance - a.Principal);

        ApplyVisibility();
    }

    partial void OnHideAmountChanged(bool value)
    {
        _settings.HideAmount = value;
        ApplyVisibility();
        RefreshListTexts();
    }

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
    }

    private void RefreshListTexts()
    {
        foreach (var item in Accounts)
            item.BalanceText = HideAmount ? "****" : Money.Format(item.Account.Balance);
        Accounts.Refresh();
    }

    private string Mask(long cents) => HideAmount ? "****" : Money.Format(cents);

    [RelayCommand]
    private void ToggleHide() => HideAmount = !HideAmount;

    [RelayCommand]
    private void DismissHint()
    {
        ShowHint = false;
        _settings.AssetHintDismissed = true;
    }

    [RelayCommand]
    private static Task AddAccountAsync() => Shell.Current.GoToAsync("account");

    public async Task EditAccountAsync(AccountListItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"account?id={item.Account.Id}");
    }
}
