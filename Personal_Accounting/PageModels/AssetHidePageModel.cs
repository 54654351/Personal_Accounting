using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>资产隐藏页：点击账户切换隐藏状态</summary>
public partial class AssetHidePageModel : ObservableObject
{
    private readonly LedgerContext _ledger;
    private readonly AccountRepository _accounts;

    public AssetHidePageModel(LedgerContext ledger, AccountRepository accounts)
    {
        _ledger = ledger;
        _accounts = accounts;
    }

    [ObservableProperty] private bool hasAccounts;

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
                GroupId = account.GroupId,
                IsHidden = account.IsHidden,
                StatusText = account.IsHidden ? "已隐藏" : "显示中",
                Icon = string.IsNullOrEmpty(account.Icon) ? AccountKindInfo.Icon(account.Kind) : account.Icon,
                Name = string.IsNullOrEmpty(account.ShortName) ? account.Name : account.ShortName,
                KindText = AccountKindInfo.Name(account.Kind),
                BalanceText = Money.Format(account.Balance),
            });
        }
        HasAccounts = Accounts.Count > 0;
    }

    public async Task ToggleAsync(AccountListItem? item)
    {
        if (item == null) return;
        await _accounts.SetHiddenAsync(item.Account.Id, !item.Account.IsHidden);
        await LoadAsync();
    }

    [RelayCommand]
    private static Task BackAsync() => Shell.Current.GoToAsync("..");
}
