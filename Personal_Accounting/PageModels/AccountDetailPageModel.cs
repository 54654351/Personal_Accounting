using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class AccountDetailPageModel : ObservableObject, IQueryAttributable
{
    private readonly LedgerContext _ledger;
    private readonly AccountRepository _accounts;
    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;

    private long _id;
    private Account? _account;

    public AccountDetailPageModel(LedgerContext ledger, AccountRepository accounts,
        TransactionRepository transactions, CategoryRepository categories)
    {
        _ledger = ledger;
        _accounts = accounts;
        _transactions = transactions;
        _categories = categories;
    }

    [ObservableProperty] private string title = "账户详情";
    [ObservableProperty] private string icon = "🪙";
    [ObservableProperty] private string balanceText = "0.00";
    [ObservableProperty] private string balanceTitle = "当前余额";
    [ObservableProperty] private string kindText = "";
    [ObservableProperty] private string groupText = "";
    [ObservableProperty] private string cardNoText = "";
    [ObservableProperty] private string noteText = "";
    [ObservableProperty] private string includeText = "";
    [ObservableProperty] private string creditTotalText = "";
    [ObservableProperty] private string creditAvailableText = "";
    [ObservableProperty] private bool showCreditInfo;
    [ObservableProperty] private bool isHidden;
    [ObservableProperty] private string hideActionText = "隐藏账户";
    [ObservableProperty] private bool hasTransactions;

    public ObservableCollection<AccountTxItem> Transactions { get; } = new();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && long.TryParse(value?.ToString(), out var id))
            _id = id;
    }

    public async Task LoadAsync()
    {
        _account = await _accounts.GetAsync(_id);
        if (_account == null) return;

        var a = _account;
        Title = a.Name;
        Icon = string.IsNullOrEmpty(a.Icon) ? AccountKindInfo.Icon(a.Kind) : a.Icon;
        KindText = AccountKindInfo.Name(a.Kind);
        BalanceTitle = AccountKindInfo.IsCredit(a.Kind) ? "欠款金额"
            : a.Kind == AccountKind.Reimbursement ? "待报金额"
            : a.Kind == AccountKind.Investment ? "当前市值"
            : a.Kind == AccountKind.Debt ? "金额" : "当前余额";
        BalanceText = Money.Format(a.Balance);
        CardNoText = string.IsNullOrWhiteSpace(a.CardNo) ? "未填写" : $"尾号 {a.CardNo}";
        NoteText = string.IsNullOrWhiteSpace(a.Note) ? "无" : a.Note;
        IncludeText = a.IncludeInNetAssets ? "计入总资产" : "不计入总资产";
        IsHidden = a.IsHidden;
        HideActionText = a.IsHidden ? "取消隐藏" : "隐藏账户";

        var groups = await _accounts.GetGroupsAsync(a.LedgerId);
        GroupText = groups.FirstOrDefault(g => g.Id == a.GroupId)?.Name ?? "未分组";

        ShowCreditInfo = AccountKindInfo.IsCredit(a.Kind);
        if (ShowCreditInfo)
        {
            CreditTotalText = Money.Format(a.CreditLimit);
            CreditAvailableText = Money.Format(a.CreditLimit - a.Balance);
        }

        await LoadTransactionsAsync(a);
    }

    private async Task LoadTransactionsAsync(Account account)
    {
        Transactions.Clear();
        var categories = (await _categories.GetByLedgerAsync(account.LedgerId))
            .ToDictionary(c => c.Id, c => c.Name);
        var items = await _transactions.GetByAccountAsync(account.Id, 20);

        foreach (var tx in items)
        {
            var isTarget = tx.ToAccountId == account.Id && tx.AccountId != account.Id;
            var outgoing = tx.Type == TxType.Expense || (tx.Type == TxType.Transfer && !isTarget);
            var sign = outgoing ? "-" : "+";
            var title = categories.TryGetValue(tx.CategoryId, out var name) ? name
                : tx.Type == TxType.Transfer ? "转账" : "记账";

            Transactions.Add(new AccountTxItem
            {
                Title = string.IsNullOrWhiteSpace(tx.Note) ? title : $"{title} · {tx.Note}",
                DateText = tx.OccurredAt.ToString("MM-dd HH:mm"),
                AmountText = sign + Money.Format(tx.Amount),
                IsIncome = !outgoing,
            });
        }

        HasTransactions = Transactions.Count > 0;
    }

    [RelayCommand]
    private static Task BackAsync() => Shell.Current.GoToAsync("..");

    [RelayCommand]
    private async Task EditAsync()
    {
        if (_id > 0) await Shell.Current.GoToAsync($"account?id={_id}");
    }

    [RelayCommand]
    private async Task ToggleHideAsync()
    {
        if (_account == null) return;
        var hidden = !_account.IsHidden;
        await _accounts.SetHiddenAsync(_account.Id, hidden);
        _account.IsHidden = hidden;
        IsHidden = hidden;
        HideActionText = hidden ? "取消隐藏" : "隐藏账户";
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_id <= 0) return;
        var confirm = await Shell.Current.DisplayAlert("删除账户",
            "删除账户会同时删除该账户下的账单，确定删除吗？", "删除", "取消");
        if (!confirm) return;

        await _accounts.DeleteAsync(_id);
        await Shell.Current.GoToAsync("..");
    }
}
