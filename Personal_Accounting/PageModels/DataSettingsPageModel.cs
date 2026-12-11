using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>数据设置里可选项的一行</summary>
public partial class StatOptionItem : ObservableObject
{
    public string Key { get; init; } = "";

    [ObservableProperty] private bool isSelected;
}

/// <summary>
/// 「数据设置」页：编辑首页汇总卡四个位置显示的数据项。
/// 预览卡与首页共用 <see cref="HomeStatsService"/>，点保存才落 Preferences。
/// </summary>
public partial class DataSettingsPageModel : ObservableObject
{
    private readonly HomeStatsService _stats;
    private readonly LedgerContext _ledger;

    private HomeStatsSnapshot? _snapshot;
    private string[] _draft = Array.Empty<string>();
    private int _editingSlot = -1;

    public DataSettingsPageModel(HomeStatsService stats, LedgerContext ledger)
    {
        _stats = stats;
        _ledger = ledger;
    }

    [ObservableProperty] private string slotText1 = "";
    [ObservableProperty] private string slotText2 = "";
    [ObservableProperty] private string slotText3 = "";
    [ObservableProperty] private string slotText4 = "";
    [ObservableProperty] private string statValue1 = "0.00";
    [ObservableProperty] private string statValue2 = "0.00";
    [ObservableProperty] private string statValue3 = "0.00";
    [ObservableProperty] private string statValue4 = "0.00";
    [ObservableProperty] private double statValue4FontSize = 34;
    [ObservableProperty] private bool isPickerOpen;

    public ObservableCollection<StatOptionItem> Options { get; } = new();

    public async Task LoadAsync()
    {
        _draft = _stats.GetSelectedKeys();

        if (Options.Count == 0)
            foreach (var key in HomeStatsService.AllKeys)
                Options.Add(new StatOptionItem { Key = key });

        var ledgerId = await _ledger.EnsureValidAsync();
        _snapshot = await _stats.LoadMonthAsync(ledgerId);
        await RefreshPreviewAsync(ledgerId);
        UpdateOptionSelection();
    }

    private async Task RefreshPreviewAsync(long ledgerId)
    {
        if (_snapshot == null) return;

        var texts = await _stats.ResolveTextsAsync(ledgerId, _snapshot, _draft);
        SlotText1 = _draft[0];
        SlotText2 = _draft[1];
        SlotText3 = _draft[2];
        SlotText4 = _draft[3];
        StatValue1 = texts[0];
        StatValue2 = texts[1];
        StatValue3 = texts[2];
        StatValue4 = texts[3];
        StatValue4FontSize = HomeStatsService.BigValueFontSize(texts[3]);
    }

    /// <summary>点某一行：记录目标槽位并弹出数据项列表</summary>
    [RelayCommand]
    private void OpenPicker(string? slot)
    {
        if (!int.TryParse(slot, out var index) || index < 0 || index >= HomeStatsService.SlotCount) return;
        _editingSlot = index;
        UpdateOptionSelection();
        IsPickerOpen = true;
    }

    [RelayCommand]
    private void ClosePicker()
    {
        IsPickerOpen = false;
        _editingSlot = -1;
        UpdateOptionSelection();
    }

    /// <summary>选中数据项：立即更新预览，点保存才真正写入</summary>
    public async Task SelectAsync(StatOptionItem? option)
    {
        if (option == null) return;

        if (_editingSlot >= 0 && _editingSlot < _draft.Length)
        {
            _draft[_editingSlot] = option.Key;
            var ledgerId = await _ledger.EnsureValidAsync();
            await RefreshPreviewAsync(ledgerId);
        }

        IsPickerOpen = false;
        _editingSlot = -1;
        UpdateOptionSelection();
    }

    private void UpdateOptionSelection()
    {
        var current = _editingSlot >= 0 && _editingSlot < _draft.Length ? _draft[_editingSlot] : null;
        foreach (var option in Options)
            option.IsSelected = current != null && option.Key == current;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        _stats.SaveSelectedKeys(_draft);
        await UiFeedback.ToastAsync("已保存");
        await Shell.Current.GoToAsync("..");
    }
}
