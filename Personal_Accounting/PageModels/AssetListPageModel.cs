using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>按账户类型查看的列表页（报销 / 债务 / 理财 等）</summary>
public partial class AssetListPageModel : ObservableObject, IQueryAttributable
{
    private readonly LedgerContext _ledger;
    private readonly AccountRepository _accounts;

    private AccountKind _kind = AccountKind.Reimbursement;

    public AssetListPageModel(LedgerContext ledger, AccountRepository accounts)
    {
        _ledger = ledger;
        _accounts = accounts;
    }

    [ObservableProperty] private string title = "账户";
    [ObservableProperty] private string summaryText = "";
    [ObservableProperty] private bool hasAccounts;

    public ObservableCollection<AccountListItem> Accounts { get; } = new();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("kind", out var value) && int.TryParse(value?.ToString(), out var kind))
            _kind = (AccountKind)kind;
        Title = AccountKindInfo.Name(_kind) + "账户";
    }

    public async Task LoadAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var list = (await _accounts.GetVisibleAsync(ledgerId))
            .Where(a => a.Kind == _kind)
            .OrderBy(a => a.SortOrder).ThenBy(a => a.Id)
            .ToList();

        Accounts.Clear();
        long total = 0;
        foreach (var account in list)
        {
            var liability = AccountKindInfo.IsCredit(account.Kind)
                            || (account.Kind == AccountKind.Debt && account.SubType == "应付");
            var display = liability ? -account.Balance : account.Balance;
            total += display;

            var kindText = string.IsNullOrEmpty(account.SubType)
                ? AccountKindInfo.Name(account.Kind)
                : account.SubType;
            if (!string.IsNullOrWhiteSpace(account.CardNo))
                kindText += $" · 尾号{account.CardNo}";

            Accounts.Add(new AccountListItem
            {
                Account = account,
                GroupId = account.GroupId,
                Icon = string.IsNullOrEmpty(account.Icon) ? AccountKindInfo.Icon(account.Kind) : account.Icon,
                Name = string.IsNullOrEmpty(account.ShortName) ? account.Name : account.ShortName,
                KindText = kindText,
                BalanceText = Money.Format(display),
                IsNegative = display < 0,
            });
        }

        HasAccounts = Accounts.Count > 0;
        SummaryText = $"{Accounts.Count} 个账户，合计 {Money.Format(total)}";
    }

    [RelayCommand]
    private static Task BackAsync() => Shell.Current.GoToAsync("..");

    [RelayCommand]
    private async Task AddAsync() => await Shell.Current.GoToAsync($"account?kind={(int)_kind}");

    public async Task OpenAccountAsync(AccountListItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"assetdetail?id={item.Account.Id}");
    }
}
