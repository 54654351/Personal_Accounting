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
            "application/zip", "application/x-zip-compressed", "application/octet-stream", "*/*",
        },
        [DevicePlatform.WinUI] = new[] { ".csv", ".txt", ".xls", ".xlsx", ".zip", ".enc" },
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
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var bytes = ms.ToArray();

            // 加密导出文件：先用已保存的密码尝试解密，失败时再让用户手动输入。
            if (FileEncryptionService.IsEncrypted(bytes))
            {
                var password = await FileEncryptionService.GetPasswordAsync();
                var plain = FileEncryptionService.TryDecrypt(bytes, password);
                if (plain == null)
                {
                    var input = await Shell.Current.DisplayPromptAsync("文件已加密",
                        "该文件使用密码加密，请输入文件加密密码。", "解密", "取消", "请输入密码", 32);
                    if (string.IsNullOrEmpty(input))
                    {
                        StatusText = "已取消导入：未输入解密密码。";
                        return;
                    }

                    plain = FileEncryptionService.TryDecrypt(bytes, input);
                    if (plain == null)
                    {
                        StatusText = "密码错误，无法解密该文件。";
                        return;
                    }
                }

                bytes = plain;
            }

            // ZIP 里通常是导出的 Excel/CSV；优先解包读取，普通文件继续走表格解析。
            var table = BillFileService.ReadZipTable(bytes)
                        ?? BillFileService.ReadTable(new MemoryStream(bytes), FileEncryptionService.WithoutSuffix(file.FileName));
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

        var minDate = bills.Min(b => b.OccurredAt).Date;
        var maxDate = bills.Max(b => b.OccurredAt).Date.AddDays(1);
        var existing = await _transactions.GetRangeAsync(ledgerId, minDate, maxDate);
        var keys = existing.Select(t => BuildKey(t.OccurredAt, t.Amount, t.AccountId, t.Note)).ToHashSet();

        var defaultAccount = accounts[0];
        var pending = new List<Transaction>();
        var skipped = 0;
        var duplicates = 0;
        var unmatchedCategory = 0;

        foreach (var bill in bills)
        {
            // 转账需要目标账户，文件中通常没有该信息，跳过。
            if (bill.Type == TxType.Transfer) { skipped++; continue; }

            var categoryId = MatchCategory(categories, bill);
            if (categoryId == 0) { skipped++; continue; }
            if (!IsCategoryExactMatch(categories, bill)) unmatchedCategory++;

            var account = accounts.FirstOrDefault(a => a.Name == bill.AccountName) ?? defaultAccount;
            var key = BuildKey(bill.OccurredAt, bill.AmountCents, account.Id, bill.Note);
            if (!keys.Add(key)) { duplicates++; continue; }

            var tx = new Transaction
            {
                LedgerId = ledgerId,
                Type = bill.Type,
                Amount = bill.AmountCents,
                CategoryId = categoryId,
                AccountId = account.Id,
                OccurredAt = bill.OccurredAt,
                Note = bill.Note,
                TagIds = await ResolveTagsAsync(bill.TagText, tags),
            };
            pending.Add(tx);
        }

        if (pending.Count == 0)
        {
            StatusText = $"没有可导入的账单（重复 {duplicates} 条，跳过 {skipped} 条）。";
            return;
        }

        var preview = string.Join("\n", pending.Take(5).Select(t =>
            $"{t.OccurredAt:yyyy-MM-dd}  {Money.FormatSigned(t.Amount, t.Type == TxType.Expense)}  {t.Note}"));
        var confirm = await Shell.Current.DisplayAlert("确认导入",
            $"共解析 {bills.Count} 条，可导入 {pending.Count} 条（重复 {duplicates} 条，跳过 {skipped} 条）。\n\n" +
            $"预览（前 5 条）：\n{preview}\n\n确认写入？", "确认导入", "取消");
        if (!confirm)
        {
            StatusText = "已取消导入，未写入任何数据。";
            return;
        }

        // 整批同一事务；写入失败时不会留下半份导入结果。
        await _transactions.AddRangeAsync(pending);
        StatusText = $"导入完成：成功 {pending.Count} 条" +
                     (duplicates > 0 ? $"，跳过重复 {duplicates} 条" : "") +
                     (skipped > 0 ? $"，跳过 {skipped} 条" : "") +
                     (unmatchedCategory > 0 ? $"\n其中 {unmatchedCategory} 条分类未匹配，已归入相近分类。" : "") +
                     $"\n来源文件：{fileName}";
    }

    private static string BuildKey(DateTime date, long amount, long accountId, string note) =>
        $"{date:yyyy-MM-dd}|{amount}|{accountId}|{note ?? ""}";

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
