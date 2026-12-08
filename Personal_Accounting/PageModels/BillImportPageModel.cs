using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Personal_Accounting.Data;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

public partial class BillImportPageModel : ObservableObject
{
    private static readonly FilePickerFileType FileTypes = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = new[]
        {
            "text/csv", "text/comma-separated-values",
            "application/vnd.ms-excel",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "application/octet-stream", "*/*",
        },
        [DevicePlatform.WinUI] = new[] { ".csv", ".txt", ".xls", ".xlsx" },
        [DevicePlatform.iOS] = new[] { "public.data", "public.comma-separated-values-text" },
    });

    private readonly TransactionRepository _transactions;
    private readonly CategoryRepository _categories;
    private readonly AccountRepository _accounts;
    private readonly TagRepository _tags;
    private readonly LedgerContext _ledger;

    public BillImportPageModel(
        TransactionRepository transactions,
        CategoryRepository categories,
        AccountRepository accounts,
        TagRepository tags,
        LedgerContext ledger)
    {
        _transactions = transactions;
        _categories = categories;
        _accounts = accounts;
        _tags = tags;
        _ledger = ledger;
    }

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string statusText = "";
    [ObservableProperty] private bool hasStatus;

    [RelayCommand]
    private async Task PickFileAsync()
    {
        if (IsBusy) return;

        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "选择账单文件",
                FileTypes = FileTypes,
            });
            if (file == null) return;

            IsBusy = true;
            HasStatus = true;
            StatusText = "正在导入…";

            await using var stream = await file.OpenReadAsync();
            var table = BillFileService.ReadTable(stream, file.FileName);
            var bills = BillFileService.ToBills(table);

            if (bills.Count == 0)
            {
                StatusText = "没有从文件中读取到账单，请确认文件格式（日期、金额等列）。";
                return;
            }

            await ImportAsync(bills, file.FileName);
        }
        catch (Exception ex)
        {
            HasStatus = true;
            StatusText = $"导入失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DownloadTemplateAsync() => await BillTransferActions.DownloadTemplateAsync();

    private async Task ImportAsync(List<ImportedBill> bills, string fileName)
    {
        var ledgerId = await _ledger.EnsureValidAsync();
        var categories = await _categories.GetAllAsync();
        var accounts = await _accounts.GetAllAsync(ledgerId);
        var tags = await _tags.GetAllAsync();

        if (accounts.Count == 0)
        {
            StatusText = "当前账本还没有账户，请先在「资产」里添加一个账户再导入。";
            return;
        }

        var defaultAccount = accounts[0];
        var imported = 0;
        var skipped = 0;
        var unmatchedCategory = 0;

        foreach (var bill in bills)
        {
            // 转账需要目标账户，文件中没有该信息，跳过
            if (bill.Type == TxType.Transfer) { skipped++; continue; }

            var categoryId = MatchCategory(categories, bill);
            if (categoryId == 0) { skipped++; continue; }
            if (!IsCategoryExactMatch(categories, bill)) unmatchedCategory++;

            var account = accounts.FirstOrDefault(a => a.Name == bill.AccountName) ?? defaultAccount;

            var tx = new Transaction
            {
                LedgerId = ledgerId,
                Type = bill.Type,
                Amount = bill.AmountCents,
                CategoryId = categoryId,
                AccountId = account.Id,
                OccurredAt = bill.OccurredAt,
                Note = bill.Note,
            };

            tx.TagIds = await ResolveTagsAsync(bill.TagText, tags);
            await _transactions.AddAsync(tx);
            imported++;
        }

        StatusText = $"导入完成：成功 {imported} 条" +
                     (skipped > 0 ? $"，跳过 {skipped} 条" : "") +
                     (unmatchedCategory > 0 ? $"\n其中 {unmatchedCategory} 条分类未匹配，已归入相近分类。" : "") +
                     $"\n来源文件：{fileName}";
    }

    /// <summary>按「父分类 + 子分类」匹配分类，返回 0 表示无可用分类</summary>
    private static long MatchCategory(List<Category> all, ImportedBill bill)
    {
        var type = bill.Type;

        if (!string.IsNullOrWhiteSpace(bill.SubCategoryName))
        {
            var sameName = all.Where(c => c.ParentId != 0 && c.Type == type && c.Name == bill.SubCategoryName).ToList();
            if (!string.IsNullOrWhiteSpace(bill.CategoryName))
            {
                var parent = all.FirstOrDefault(c =>
                    c.ParentId == 0 && c.Type == type && c.Name == bill.CategoryName);
                if (parent != null)
                {
                    var child = sameName.FirstOrDefault(c => c.ParentId == parent.Id);
                    if (child != null) return child.Id;
                }
            }

            if (sameName.Count > 0) return sameName[0].Id;
        }

        if (!string.IsNullOrWhiteSpace(bill.CategoryName))
        {
            var parent = all.FirstOrDefault(c =>
                c.ParentId == 0 && c.Type == type && c.Name == bill.CategoryName);
            if (parent != null)
            {
                var child = all.FirstOrDefault(c => c.ParentId == parent.Id);
                return child?.Id ?? parent.Id;
            }
        }

        var fallback = all.FirstOrDefault(c => c.Type == type && c.ParentId != 0)
                       ?? all.FirstOrDefault(c => c.Type == type);
        return fallback?.Id ?? 0;
    }

    private static bool IsCategoryExactMatch(List<Category> all, ImportedBill bill)
    {
        var name = string.IsNullOrWhiteSpace(bill.SubCategoryName) ? bill.CategoryName : bill.SubCategoryName;
        if (string.IsNullOrWhiteSpace(name)) return false;

        if (!string.IsNullOrWhiteSpace(bill.SubCategoryName))
            return all.Any(c => c.ParentId != 0 && c.Type == bill.Type && c.Name == bill.SubCategoryName);

        return all.Any(c => c.ParentId == 0 && c.Type == bill.Type && c.Name == bill.CategoryName);
    }

    private async Task<List<long>> ResolveTagsAsync(string text, List<Tag> tags)
    {
        var result = new List<long>();
        if (string.IsNullOrWhiteSpace(text)) return result;

        var names = text.Split(new[] { ' ', ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in names)
        {
            var name = raw.Trim();
            if (name.Length == 0) continue;

            var tag = tags.FirstOrDefault(t => t.Name == name);
            if (tag == null)
            {
                var id = await _tags.AddAsync(name);
                tag = new Tag { Id = id, Name = name };
                tags.Add(tag);
            }

            result.Add(tag.Id);
        }

        return result;
    }
}
