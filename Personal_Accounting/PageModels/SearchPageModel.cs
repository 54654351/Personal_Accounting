using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.PageModels;

public partial class SearchPageModel : ObservableObject
{
    private const string HistoryKey = "search_history_v1";

    private readonly LedgerContext _ledger;
    private readonly LedgerRepository _ledgers;
    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly TagRepository _tags;

    private CancellationTokenSource? _debounce;

    // 筛选条件（应用后才生效）
    private long? _filterLedgerId;
    private readonly HashSet<long> _filterAccountIds = new();
    private readonly HashSet<long> _filterCategoryIds = new();
    private readonly HashSet<long> _filterTagIds = new();
    private DateTime? _dateFrom;
    private DateTime? _dateTo;
    private long? _minCents;
    private long? _maxCents;
    private string _noteFilter = "";

    private bool _dateInitialized;

    public SearchPageModel(LedgerContext ledger, LedgerRepository ledgers, TransactionRepository transactions,
        CategoryRepository categories, AccountRepository accounts, TagRepository tags)
    {
        _ledger = ledger;
        _ledgers = ledgers;
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _tags = tags;

        foreach (var word in Preferences.Get(HistoryKey, "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            History.Add(word);
        HasHistory = History.Count > 0;
    }

    [ObservableProperty] private string keyword = "";
    [ObservableProperty][NotifyPropertyChangedFor(nameof(ShowHistory))] private bool hasHistory;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(ShowHistory))] private bool hasSearched;
    [ObservableProperty] private string emptyText = "输入备注关键字，模糊搜索账单";
    [ObservableProperty] private string countText = "";
    [ObservableProperty] private string summaryIncomeText = "收 0.00";
    [ObservableProperty] private string summaryExpenseText = "支 0.00";
    [ObservableProperty] private string summaryBalanceText = "余 0.00";
    [ObservableProperty] private string filterText = "筛选";
    [ObservableProperty] private bool isEmpty;

    // 筛选面板编辑中的值
    [ObservableProperty] private bool isFilterOpen;
    [ObservableProperty] private DateTime filterStart = DateTime.Today;
    [ObservableProperty] private DateTime filterEnd = DateTime.Today;
    [ObservableProperty] private string filterNote = "";
    [ObservableProperty] private string filterMinAmount = "";
    [ObservableProperty] private string filterMaxAmount = "";

    public ObservableCollection<DayGroup> Groups { get; } = new();
    public ObservableCollection<string> History { get; } = new();

    public ObservableCollection<FilterOption> LedgerOptions { get; } = new();
    public ObservableCollection<FilterOption> AccountOptions { get; } = new();
    public ObservableCollection<FilterOption> CategoryOptions { get; } = new();
    public ObservableCollection<FilterOption> TagOptions { get; } = new();

    public bool ShowHistory => HasHistory && !HasSearched;

    public async Task OnKeywordChangedAsync()
    {
        _debounce?.Cancel();
        _debounce = new CancellationTokenSource();
        var token = _debounce.Token;

        try
        {
            await Task.Delay(320, token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested) return;
        await RunSearchAsync(addToHistory: false);
    }

    public async Task SearchNowAsync()
    {
        _debounce?.Cancel();
        await RunSearchAsync(addToHistory: true);
    }

    private bool HasActiveFilter =>
        _filterAccountIds.Count > 0 || _filterCategoryIds.Count > 0 || _filterTagIds.Count > 0
        || _minCents.HasValue || _maxCents.HasValue
        || _dateFrom.HasValue
        || !string.IsNullOrWhiteSpace(_noteFilter);

    private async Task RunSearchAsync(bool addToHistory)
    {
        var word = Keyword.Trim();
        Groups.Clear();

        if (word.Length == 0 && !HasActiveFilter)
        {
            HasSearched = false;
            IsEmpty = false;
            EmptyText = "输入备注关键字，模糊搜索账单";
            CountText = "";
            SummaryIncomeText = "收 0.00";
            SummaryExpenseText = "支 0.00";
            SummaryBalanceText = "余 0.00";
            return;
        }

        HasSearched = true;
        var currentLedger = await _ledger.EnsureValidAsync();
        var queryLedger = _filterLedgerId ?? currentLedger;

        List<Transaction> list = word.Length > 0
            ? await _transactions.SearchByNoteAsync(queryLedger, word)
            : await _transactions.GetAllAsync(queryLedger);

        list = ApplyFilters(list);

        var categories = await _categories.GetAllAsync();
        var accounts = await _accounts.GetAllAsync(queryLedger);

        foreach (var day in list.GroupBy(t => t.OccurredAt.Date).OrderByDescending(g => g.Key))
        {
            var items = day.OrderByDescending(t => t.OccurredAt)
                .Select(t =>
                {
                    var item = RecordMapper.ToItem(t, categories, accounts);
                    item.ShowNote = !string.IsNullOrWhiteSpace(item.Note);
                    return item;
                })
                .ToList();

            var income = day.Where(t => t.Type == TxType.Income).Sum(t => t.Amount);
            var expense = day.Where(t => t.Type == TxType.Expense).Sum(t => t.Amount);
            Groups.Add(new DayGroup(day.Key, items, income, expense));
        }

        var totalIncome = list.Where(t => t.Type == TxType.Income).Sum(t => t.Amount);
        var totalExpense = list.Where(t => t.Type == TxType.Expense).Sum(t => t.Amount);
        CountText = $"{list.Count}条记录";
        SummaryIncomeText = "收 " + Money.Format(totalIncome);
        SummaryExpenseText = "支 " + Money.Format(totalExpense);
        SummaryBalanceText = "余 " + Money.Format(totalIncome - totalExpense);
        IsEmpty = list.Count == 0;

        EmptyText = word.Length > 0
            ? $"没有找到备注包含「{word}」的账单"
            : "当前筛选条件下没有账单";

        if (addToHistory && word.Length > 0) AddHistory(word);
    }

    private List<Transaction> ApplyFilters(List<Transaction> source)
    {
        var list = source;

        if (_dateFrom.HasValue) list = list.Where(t => t.OccurredAt.Date >= _dateFrom.Value.Date).ToList();
        if (_dateTo.HasValue) list = list.Where(t => t.OccurredAt.Date <= _dateTo.Value.Date).ToList();
        if (_minCents.HasValue) list = list.Where(t => t.Amount >= _minCents.Value).ToList();
        if (_maxCents.HasValue) list = list.Where(t => t.Amount <= _maxCents.Value).ToList();

        if (!string.IsNullOrWhiteSpace(_noteFilter))
            foreach (var kw in _noteFilter.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                list = list.Where(t => t.Note.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();

        if (_filterAccountIds.Count > 0)
            list = list.Where(t => _filterAccountIds.Contains(t.AccountId)).ToList();
        if (_filterCategoryIds.Count > 0)
            list = list.Where(t => _filterCategoryIds.Contains(t.CategoryId)).ToList();
        if (_filterTagIds.Count > 0)
            list = list.Where(t => t.TagIds.Any(_filterTagIds.Contains)).ToList();

        return list;
    }

    // ===== 筛选面板 =====

    [RelayCommand]
    private async Task OpenFilterAsync()
    {
        await LoadFilterOptionsAsync();
        IsFilterOpen = true;
    }

    [RelayCommand]
    private void CloseFilter() => IsFilterOpen = false;

    [RelayCommand]
    private async Task ResetFilterAsync()
    {
        _filterLedgerId = await _ledger.EnsureValidAsync();
        _filterAccountIds.Clear();
        _filterCategoryIds.Clear();
        _filterTagIds.Clear();
        _minCents = null;
        _maxCents = null;
        _noteFilter = "";
        _dateFrom = null;
        _dateTo = null;

        FilterNote = "";
        FilterMinAmount = "";
        FilterMaxAmount = "";
        FilterStart = (await GetFirstDateAsync()) ?? DateTime.Today.AddMonths(-1);
        FilterEnd = DateTime.Today;

        await LoadFilterOptionsAsync();
        UpdateFilterText();
    }

    [RelayCommand]
    private async Task ApplyFilterAsync()
    {
        var ledger = LedgerOptions.FirstOrDefault(o => o.IsSelected);
        _filterLedgerId = ledger?.Id;

        _filterAccountIds.Clear();
        foreach (var o in AccountOptions.Where(o => o.IsSelected)) _filterAccountIds.Add(o.Id);

        _filterCategoryIds.Clear();
        foreach (var o in CategoryOptions.Where(o => o.IsSelected)) _filterCategoryIds.Add(o.Id);

        _filterTagIds.Clear();
        foreach (var o in TagOptions.Where(o => o.IsSelected)) _filterTagIds.Add(o.Id);

        _dateFrom = FilterStart.Date;
        _dateTo = FilterEnd.Date;
        if (_dateTo < _dateFrom) (_dateFrom, _dateTo) = (_dateTo, _dateFrom);

        _minCents = Money.TryParseToCents(FilterMinAmount, out var min) && min > 0 ? min : null;
        _maxCents = Money.TryParseToCents(FilterMaxAmount, out var max) && max > 0 ? max : null;
        _noteFilter = FilterNote.Trim();

        IsFilterOpen = false;
        UpdateFilterText();
        await RunSearchAsync(addToHistory: false);
    }

    public void ToggleFilterOption(FilterOption option)
    {
        if (LedgerOptions.Contains(option))
        {
            // 账本单选，至少保留一个
            foreach (var o in LedgerOptions) o.IsSelected = ReferenceEquals(o, option);
            return;
        }

        option.IsSelected = !option.IsSelected;
    }

    private async Task LoadFilterOptionsAsync()
    {
        var current = _filterLedgerId ?? await _ledger.EnsureValidAsync();

        LedgerOptions.Clear();
        foreach (var ledger in await _ledgers.GetAllAsync())
            LedgerOptions.Add(new FilterOption
            {
                Id = ledger.Id,
                Name = ledger.Name,
                IsSelected = ledger.Id == current,
            });

        AccountOptions.Clear();
        foreach (var account in await _accounts.GetAllAsync(current))
            AccountOptions.Add(new FilterOption
            {
                Id = account.Id,
                Name = account.Name,
                IsSelected = _filterAccountIds.Contains(account.Id),
            });

        CategoryOptions.Clear();
        foreach (var category in (await _categories.GetAllAsync()).Where(c => c.ParentId == 0))
            CategoryOptions.Add(new FilterOption
            {
                Id = category.Id,
                Name = category.Name,
                IsSelected = _filterCategoryIds.Contains(category.Id),
            });

        TagOptions.Clear();
        foreach (var tag in await _tags.GetAllAsync())
            TagOptions.Add(new FilterOption
            {
                Id = tag.Id,
                Name = tag.Name,
                IsSelected = _filterTagIds.Contains(tag.Id),
            });

        if (!_dateInitialized)
        {
            FilterStart = await GetFirstDateAsync() ?? DateTime.Today.AddMonths(-1);
            FilterEnd = DateTime.Today;
            _dateInitialized = true;
        }
        else if (_dateFrom.HasValue)
        {
            FilterStart = _dateFrom.Value;
            FilterEnd = _dateTo ?? DateTime.Today;
        }

        if (_minCents.HasValue) FilterMinAmount = Money.Format(_minCents.Value);
        if (_maxCents.HasValue) FilterMaxAmount = Money.Format(_maxCents.Value);
        FilterNote = _noteFilter;
    }

    private async Task<DateTime?> GetFirstDateAsync()
    {
        var ledgerId = _filterLedgerId ?? await _ledger.EnsureValidAsync();
        return await _transactions.GetFirstDateAsync(ledgerId);
    }

    private void UpdateFilterText()
    {
        var count = 0;
        if (_filterAccountIds.Count > 0) count++;
        if (_filterCategoryIds.Count > 0) count++;
        if (_filterTagIds.Count > 0) count++;
        if (_minCents.HasValue || _maxCents.HasValue) count++;
        if (!string.IsNullOrWhiteSpace(_noteFilter)) count++;
        if (_dateFrom.HasValue) count++;

        FilterText = count > 0 ? $"筛选·{count}" : "筛选";
    }

    private void AddHistory(string word)
    {
        var existing = History.FirstOrDefault(x => string.Equals(x, word, StringComparison.Ordinal));
        if (existing != null) History.Remove(existing);

        History.Insert(0, word);
        while (History.Count > 10) History.RemoveAt(History.Count - 1);

        HasHistory = History.Count > 0;
        Preferences.Set(HistoryKey, string.Join("\n", History));
    }

    public async Task UseHistoryAsync(string? word)
    {
        if (string.IsNullOrWhiteSpace(word)) return;
        Keyword = word;
        await RunSearchAsync(addToHistory: true);
    }

    [RelayCommand]
    private void ClearHistory()
    {
        History.Clear();
        HasHistory = false;
        Preferences.Remove(HistoryKey);
    }

    [RelayCommand]
    private static Task CloseAsync() => Shell.Current.GoToAsync("..");

    [RelayCommand]
    public async Task OpenRecordAsync(TransactionItem? item)
    {
        if (item == null) return;
        await Shell.Current.GoToAsync($"detail?id={item.Id}");
    }
}

/// <summary>筛选面板中的可选项</summary>
public partial class FilterOption : ObservableObject
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    [ObservableProperty] private bool isSelected;
}
