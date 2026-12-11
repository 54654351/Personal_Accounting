using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>智能输入：一句话自动识别金额、收支、分类、账户并保存</summary>
public partial class QuickAddPageModel : ObservableObject
{
    private readonly QuickRecordParser _parser;
    private readonly TransactionRepository _transactions;
    private readonly AccountRepository _accounts;
    private readonly LedgerContext _ledger;

    private List<Account> _accountCache = new();
    private long _selectedAccountId;
    private bool _initialized;
    private bool _dateTouched;
    private bool _accountTouched;

    public QuickAddPageModel(QuickRecordParser parser, TransactionRepository transactions,
        AccountRepository accounts, LedgerContext ledger)
    {
        _parser = parser;
        _transactions = transactions;
        _accounts = accounts;
        _ledger = ledger;
    }

    [ObservableProperty] private string inputText = "";
    [ObservableProperty] private string accountText = "账户";
    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    [ObservableProperty] private bool isSaving;

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;

        var ledgerId = await _ledger.EnsureValidAsync();
        // 快速记账账户选择只展示未隐藏的账户
        _accountCache = await _accounts.GetVisibleAsync(ledgerId);

        if (_accountCache.Count == 0 && (await _accounts.GetAllAsync(ledgerId)).Count == 0)
        {
            var cash = new Account { LedgerId = ledgerId, Name = "现金", Kind = AccountKind.Cash, Icon = "💵" };
            cash.Id = await _accounts.AddAsync(cash);
            _accountCache.Add(cash);
        }

        if (_accountCache.Count == 0)
        {
            // 所有账户都被隐藏时没有可选账户
            AccountText = "无可用账户";
            return;
        }

        _selectedAccountId = _accountCache[0].Id;
        AccountText = _accountCache[0].Name;
    }

    partial void OnSelectedDateChanged(DateTime value)
    {
        if (_initialized) _dateTouched = true;
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (IsSaving) return;

        var text = (InputText ?? "").Trim();
        if (text.Length == 0)
        {
            await Shell.Current.DisplayAlert("提示", "先写点什么吧，例如「午餐12」。", "好");
            return;
        }

        IsSaving = true;
        try
        {
            var record = await _parser.ParseAsync(text);
            if (!record.HasAmount)
            {
                await Shell.Current.DisplayAlert("没识别到金额", "请在内容里写上金额，例如「午餐12」。", "好");
                return;
            }

            var date = _dateTouched ? SelectedDate.Date : record.Date;
            var accountId = _accountTouched
                ? _selectedAccountId
                : record.AccountId > 0 ? record.AccountId : _selectedAccountId;

            var type = record.Type;
            long toAccountId = 0;
            if (type == TxType.Transfer)
            {
                toAccountId = record.ToAccountId;
                if (toAccountId == 0 || toAccountId == accountId)
                    toAccountId = _accountCache.FirstOrDefault(a => a.Id != accountId)?.Id ?? 0;

                if (toAccountId == 0)
                {
                    await Shell.Current.DisplayAlert("无法转账", "至少需要两个账户才能转账。", "好");
                    return;
                }
            }

            var ledgerId = await _ledger.EnsureValidAsync();
            var tx = new Transaction
            {
                LedgerId = ledgerId,
                Type = type,
                Amount = record.Amount,
                CategoryId = type == TxType.Transfer ? 0 : record.CategoryId,
                AccountId = accountId,
                ToAccountId = toAccountId,
                OccurredAt = date,
                Note = record.Note,
            };
            await _transactions.AddAsync(tx);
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
    private async Task PickAccountAsync()
    {
        if (_accountCache.Count == 0) return;

        var names = _accountCache.Select(a => a.Name).ToArray();
        var choice = await Shell.Current.DisplayActionSheet("选择账户", "取消", null, names);
        var index = Array.IndexOf(names, choice);
        if (index < 0) return;

        _selectedAccountId = _accountCache[index].Id;
        AccountText = _accountCache[index].Name;
        _accountTouched = true;
    }
}
