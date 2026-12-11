using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public class AccountKindOption
{
    public AccountKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public bool IsSelected { get; set; }
    public Color BackgroundColor => IsSelected ? Color.FromArgb("#67B39F") : Color.FromArgb("#F2F5F3");
    public Color TextColor => IsSelected ? Colors.White : Color.FromArgb("#3C4340");
}

public class GroupOption
{
    public long Id { get; set; }
    public string Name { get; set; } = "";

    public override string ToString() => Name;
}

public partial class AccountEditPageModel : ObservableObject, IQueryAttributable
{
    private readonly LedgerContext _ledger;
    private readonly AccountRepository _accounts;

    private long _id;
    private long _presetKind = -1;

    public AccountEditPageModel(LedgerContext ledger, AccountRepository accounts)
    {
        _ledger = ledger;
        _accounts = accounts;
        SelectedKind = AccountKind.Cash;
    }

    [ObservableProperty] private string title = "新增账户";
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string shortName = "";
    [ObservableProperty] private string cardNo = "";
    [ObservableProperty] private string balanceText = "0";
    [ObservableProperty] private string note = "";
    [ObservableProperty] private string principalText = "0";
    [ObservableProperty] private string settledText = "0";
    [ObservableProperty] private string creditLimitText = "0";
    [ObservableProperty] private string selectedIcon = "";
    [ObservableProperty] private bool showIconPicker;
    [ObservableProperty] private bool isEditing;
    [ObservableProperty] private bool isPayable = true;
    [ObservableProperty] private bool includeInNetAssets = true;
    [ObservableProperty] private GroupOption? selectedGroup;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDebt), nameof(IsInvestment), nameof(IsReimbursement), nameof(IsCreditCard), nameof(BalanceTitle), nameof(IconPreview))]
    private AccountKind selectedKind;

    public string IconPreview =>
        string.IsNullOrEmpty(SelectedIcon) ? AccountKindInfo.Icon(SelectedKind) : SelectedIcon;

    partial void OnSelectedIconChanged(string value) => OnPropertyChanged(nameof(IconPreview));

    public bool IsDebt => SelectedKind == AccountKind.Debt;
    public bool IsInvestment => SelectedKind == AccountKind.Investment;
    public bool IsReimbursement => SelectedKind == AccountKind.Reimbursement;
    public bool IsCreditCard => SelectedKind == AccountKind.CreditCard;
    public string BalanceTitle => IsCreditCard ? "欠款金额" : IsReimbursement ? "待报金额" : IsDebt ? "金额"
        : IsInvestment ? "当前市值" : "当前余额";

    public ObservableCollection<AccountKindOption> Kinds { get; } = new();
    public ObservableCollection<GroupOption> Groups { get; } = new();

    public IReadOnlyList<string> IconList { get; } = new[]
    {
        "💵", "💰", "💳", "🏦", "🏧", "🪙", "💸", "🧾", "📈", "📉",
        "📊", "🎫", "🎁", "👛", "👜", "⌚", "🏠", "🚗", "✈️", "🛒",
        "🍚", "☕", "💊", "📱", "💻", "🎮", "🐱", "🎓", "🏥", "⛽",
        "🅿️", "🧺", "🎬", "🏖️", "🚲", "🛵", "🏪", "🛡️", "📚", "🪪",
    };

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && long.TryParse(value?.ToString(), out var id) && id > 0)
            _id = id;
        if (query.TryGetValue("kind", out var kindValue) && int.TryParse(kindValue?.ToString(), out var kind))
            _presetKind = kind;
    }

    public async Task InitializeAsync()
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        long groupId = 0;

        if (_id > 0)
        {
            var account = await _accounts.GetAsync(_id);
            if (account != null)
            {
                IsEditing = true;
                Title = "编辑账户";
                Name = account.Name;
                ShortName = account.ShortName;
                CardNo = account.CardNo;
                SelectedKind = account.Kind;
                BalanceText = (account.Balance / 100m).ToString("0.##");
                PrincipalText = (account.Principal / 100m).ToString("0.##");
                SettledText = (account.SettledAmount / 100m).ToString("0.##");
                CreditLimitText = (account.CreditLimit / 100m).ToString("0.##");
                Note = account.Note;
                IsPayable = account.SubType != "应收";
                IncludeInNetAssets = account.IncludeInNetAssets;
                SelectedIcon = account.Icon;
                groupId = account.GroupId;
            }
        }
        else if (_presetKind >= 0)
        {
            SelectedKind = (AccountKind)_presetKind;
        }

        RebuildKinds();
        await LoadGroupsAsync(ledgerId, groupId);
    }

    private async Task LoadGroupsAsync(long ledgerId, long selectedGroupId)
    {
        Groups.Clear();
        Groups.Add(new GroupOption { Id = 0, Name = "未分组" });
        foreach (var group in await _accounts.GetGroupsAsync(ledgerId))
            Groups.Add(new GroupOption { Id = group.Id, Name = group.Name });

        SelectedGroup = Groups.FirstOrDefault(g => g.Id == selectedGroupId) ?? Groups[0];
    }

    partial void OnSelectedKindChanged(AccountKind value) => RebuildKinds();

    private void RebuildKinds()
    {
        Kinds.Clear();
        foreach (var kind in AccountKindInfo.All)
        {
            Kinds.Add(new AccountKindOption
            {
                Kind = kind,
                Name = AccountKindInfo.Name(kind),
                Icon = AccountKindInfo.Icon(kind),
                IsSelected = kind == SelectedKind,
            });
        }
    }

    public void SelectKind(AccountKind kind) => SelectedKind = kind;

    public void SelectPayable(bool payable) => IsPayable = payable;

    public void SelectIcon(string? icon)
    {
        if (string.IsNullOrEmpty(icon)) return;
        SelectedIcon = icon;
        ShowIconPicker = false;
    }

    [RelayCommand]
    private void ToggleIconPicker() => ShowIconPicker = !ShowIconPicker;

    [RelayCommand]
    private async Task CreateGroupAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync("新建分组", "输入分组名称", "确定", "取消", maxLength: 12);
        if (string.IsNullOrWhiteSpace(name)) return;

        var ledgerId = await _ledger.EnsureValidAsync();
        var id = await _accounts.AddGroupAsync(ledgerId, name.Trim());
        Groups.Add(new GroupOption { Id = id, Name = name.Trim() });
        SelectedGroup = Groups[^1];
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            await Shell.Current.DisplayAlert("提示", "请填写账户名称", "好");
            return;
        }

        try
        {
            var ledgerId = await _ledger.EnsureValidAsync();
            var account = _id > 0 ? await _accounts.GetAsync(_id) : null;
            account ??= new Account { LedgerId = ledgerId, SortOrder = 0 };

            account.Name = Name.Trim();
            account.ShortName = ShortName?.Trim() ?? "";
            account.CardNo = CardNo?.Trim() ?? "";
            account.Kind = SelectedKind;
            account.Balance = Money.ParseOrDefault(BalanceText);
            account.Principal = IsInvestment ? Money.ParseOrDefault(PrincipalText) : account.Balance;
            account.SettledAmount = IsReimbursement ? Money.ParseOrDefault(SettledText) : 0;
            account.CreditLimit = IsCreditCard ? Money.ParseOrDefault(CreditLimitText) : 0;
            account.SubType = IsDebt ? (IsPayable ? "应付" : "应收") : "";
            account.Icon = string.IsNullOrEmpty(SelectedIcon) ? AccountKindInfo.Icon(SelectedKind) : SelectedIcon;
            account.GroupId = SelectedGroup?.Id ?? 0;
            account.Note = Note?.Trim() ?? "";
            account.IncludeInNetAssets = IncludeInNetAssets;

            if (account.Id > 0) await _accounts.UpdateAsync(account);
            else await _accounts.AddAsync(account);

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("保存失败", ex.Message, "好");
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_id <= 0) return;
        var confirm = await Shell.Current.DisplayAlert("删除账户", "删除账户会同时删除该账户下的账单，确定删除吗？", "删除", "取消");
        if (!confirm) return;

        await _accounts.DeleteAsync(_id);
        await Shell.Current.GoToAsync("..");
    }
}
