using System.Globalization;
using System.IO.Compression;
using System.Text;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using Personal_Accounting.Models;

namespace Personal_Accounting.Services;

/// <summary>导出到表格的一行（列顺序与产品导出的账单模板一致）</summary>
public class BillExportRow
{
    public string Date { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Amount { get; set; }
    public string Category { get; set; } = "";
    public string SubCategory { get; set; } = "";
    public string Account { get; set; } = "";
    public string Ledger { get; set; } = "";
    public string Note { get; set; } = "";
    public string Tags { get; set; } = "";
    /// <summary>多币种：原币金额描述，如「USD 12.34」；人民币账单为空。</summary>
    public string Currency { get; set; } = "";
}

/// <summary>从文件解析出来的一条待导入账单</summary>
public class ImportedBill
{
    public DateTime OccurredAt { get; set; }
    public TxType Type { get; set; }
    public long AmountCents { get; set; }
    public string CategoryName { get; set; } = "";
    public string SubCategoryName { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string Note { get; set; } = "";
    public string TagText { get; set; } = "";
}

/// <summary>账单 CSV / Excel 读写</summary>
public static class BillFileService
{
    /// <summary>与导出模板完全一致的列头</summary>
    public static readonly string[] Headers =
    {
        "日期", "收支类型", "金额", "类别", "二级分类", "账户", "账本", "退款", "优惠", "备注", "标签",
        "报销账户", "报销金额", "报销明细", "多币种", "地址", "创建用户", "其他",
        "附件1", "附件2", "附件3", "附件4", "附件5",
    };

    static BillFileService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    // ---------------- 导出 ----------------

    public static byte[] CreateXlsx(IReadOnlyList<BillExportRow> rows)
    {
        IWorkbook book = new XSSFWorkbook();
        var sheet = book.CreateSheet("账单");

        var headerStyle = book.CreateCellStyle();
        var bold = book.CreateFont();
        bold.IsBold = true;
        headerStyle.SetFont(bold);

        var headerRow = sheet.CreateRow(0);
        for (var c = 0; c < Headers.Length; c++)
        {
            var cell = headerRow.CreateCell(c);
            cell.SetCellValue(Headers[c]);
            cell.CellStyle = headerStyle;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var row = sheet.CreateRow(i + 1);
            row.CreateCell(0).SetCellValue(r.Date);
            row.CreateCell(1).SetCellValue(r.Type);
            row.CreateCell(2).SetCellValue((double)r.Amount);
            row.CreateCell(3).SetCellValue(r.Category);
            row.CreateCell(4).SetCellValue(r.SubCategory);
            row.CreateCell(5).SetCellValue(r.Account);
            row.CreateCell(6).SetCellValue(r.Ledger);
            row.CreateCell(9).SetCellValue(r.Note);
            row.CreateCell(10).SetCellValue(r.Tags);
            row.CreateCell(14).SetCellValue(r.Currency);
        }

        sheet.SetColumnWidth(0, 18 * 256);
        sheet.SetColumnWidth(3, 12 * 256);
        sheet.SetColumnWidth(4, 12 * 256);
        sheet.SetColumnWidth(9, 24 * 256);

        using var ms = new MemoryStream();
        book.Write(ms, leaveOpen: true);
        book.Close();
        return ms.ToArray();
    }

    public static byte[] CreateCsv(IReadOnlyList<BillExportRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers.Select(Escape)));

        foreach (var r in rows)
        {
            var cells = new string[Headers.Length];
            cells[0] = r.Date;
            cells[1] = r.Type;
            cells[2] = r.Amount.ToString("0.00", CultureInfo.InvariantCulture);
            cells[3] = r.Category;
            cells[4] = r.SubCategory;
            cells[5] = r.Account;
            cells[6] = r.Ledger;
            cells[9] = r.Note;
            cells[10] = r.Tags;
            cells[14] = r.Currency;
            for (var i = 0; i < cells.Length; i++) cells[i] ??= "";
            sb.AppendLine(string.Join(",", cells.Select(Escape)));
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(sb.ToString());
    }

    /// <summary>
    /// 把账单表格打成 ZIP：压缩包内放一个同名 Excel 文件，便于归档和直接转发。
    /// </summary>
    public static byte[] CreateZip(IReadOnlyList<BillExportRow> rows, string entryName = "账单.xlsx")
    {
        var xlsx = CreateXlsx(rows);
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            entryStream.Write(xlsx, 0, xlsx.Length);
        }
        return ms.ToArray();
    }

    /// <summary>
    /// 读取 ZIP 中第一个可识别的账单文件（.xlsx/.xls/.csv）。
    /// 返回 null 表示不是 ZIP 或包内没有可导入的表格。
    /// </summary>
    public static List<string[]>? ReadZipTable(byte[] bytes)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            var candidates = zip.Entries
                .Where(e => !string.IsNullOrEmpty(e.Name))
                .OrderByDescending(e => e.FullName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(e => e.FullName.EndsWith(".xls", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(e => e.FullName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                .ThenBy(e => e.FullName, StringComparer.OrdinalIgnoreCase);

            foreach (var entry in candidates)
            {
                var ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                if (ext is not (".xlsx" or ".xls" or ".csv" or ".txt")) continue;

                using var stream = entry.Open();
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ReadTable(new MemoryStream(ms.ToArray()), entry.Name);
            }
        }
        catch (InvalidDataException)
        {
            // 不是 ZIP，交给普通表格解析。
        }
        return null;
    }

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    // ---------------- 导入 ----------------

    /// <summary>读取 CSV / Excel 文件为表格数据（跳过全空行）</summary>
    public static List<string[]> ReadTable(Stream stream, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();

        return ext switch
        {
            ".csv" or ".txt" => ParseCsv(DecodeText(bytes)),
            ".xls" => ReadWorkbook(new HSSFWorkbook(new MemoryStream(bytes))),
            ".xlsx" => ReadWorkbook(new XSSFWorkbook(new MemoryStream(bytes))),
            _ => TryReadWorkbook(bytes) ?? ParseCsv(DecodeText(bytes)),
        };
    }

    private static List<string[]>? TryReadWorkbook(byte[] bytes)
    {
        try
        {
            return ReadWorkbook(new XSSFWorkbook(new MemoryStream(bytes)));
        }
        catch
        {
            try
            {
                return ReadWorkbook(new HSSFWorkbook(new MemoryStream(bytes)));
            }
            catch
            {
                return null;
            }
        }
    }

    private static List<string[]> ReadWorkbook(IWorkbook book)
    {
        var result = new List<string[]>();
        var sheet = book.GetSheetAt(0);
        if (sheet == null) return result;

        var formatter = new DataFormatter();
        for (var r = sheet.FirstRowNum; r <= sheet.LastRowNum; r++)
        {
            var row = sheet.GetRow(r);
            if (row == null) continue;

            var cells = new string[row.LastCellNum];
            var hasValue = false;
            for (var c = 0; c < row.LastCellNum; c++)
            {
                var value = formatter.FormatCellValue(row.GetCell(c)).Trim();
                cells[c] = value;
                if (value.Length > 0) hasValue = true;
            }

            if (hasValue) result.Add(cells);
        }

        book.Close();
        return result;
    }

    private static string DecodeText(byte[] bytes)
    {
        if (bytes.Length == 0) return "";

        // UTF-8 BOM
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch
        {
            // Excel 导出的中文 CSV 通常是 GBK
            return Encoding.GetEncoding("GBK").GetString(bytes);
        }
    }

    private static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>();
        var current = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }

            switch (ch)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    current.Add(field.ToString().Trim());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    current.Add(field.ToString().Trim());
                    field.Clear();
                    if (current.Any(x => x.Length > 0)) rows.Add(current.ToArray());
                    current.Clear();
                    break;
                default:
                    field.Append(ch);
                    break;
            }
        }

        current.Add(field.ToString().Trim());
        if (current.Any(x => x.Length > 0)) rows.Add(current.ToArray());
        return rows;
    }

    /// <summary>把表格数据转换为待导入账单（自动识别表头）</summary>
    public static List<ImportedBill> ToBills(List<string[]> table)
    {
        if (table.Count == 0) return new List<ImportedBill>();

        var headerIndex = table.FindIndex(r =>
            r.Any(x => x.Contains("日期")) && r.Any(x => x.Contains("金额")));
        if (headerIndex < 0) headerIndex = 0;

        var header = table[headerIndex];

        int Col(params string[] names)
        {
            for (var c = 0; c < header.Length; c++)
            {
                var text = header[c].Trim();
                if (names.Any(n => text.Contains(n))) return c;
            }
            return -1;
        }

        var dateCol = Col("日期", "时间");
        var typeCol = Col("收支类型", "类型");
        var amountCol = Col("金额");
        var catCol = Col("类别", "分类", "一级分类");
        var subCol = Col("二级分类", "子分类");
        var accountCol = Col("账户", "支付方式");
        var noteCol = Col("备注");
        var tagCol = Col("标签");

        var bills = new List<ImportedBill>();
        for (var r = headerIndex + 1; r < table.Count; r++)
        {
            var row = table[r];
            string Get(int col) => col >= 0 && col < row.Length ? (row[col] ?? "").Trim() : "";

            var amountText = Get(amountCol);
            if (string.IsNullOrWhiteSpace(amountText)) continue;

            var amount = ParseAmount(amountText, out var isNegative);
            if (amount <= 0) continue;

            var type = ParseType(Get(typeCol), isNegative);
            var date = ParseDate(Get(dateCol));

            bills.Add(new ImportedBill
            {
                OccurredAt = date,
                Type = type,
                AmountCents = amount,
                CategoryName = Get(catCol),
                SubCategoryName = Get(subCol),
                AccountName = Get(accountCol),
                Note = Get(noteCol),
                TagText = Get(tagCol),
            });
        }

        return bills;
    }

    private static long ParseAmount(string text, out bool isNegative)
    {
        isNegative = false;
        var cleaned = text.Replace(",", "").Replace("¥", "").Replace("￥", "").Replace(" ", "").Trim();
        if (cleaned.StartsWith('+')) cleaned = cleaned[1..];
        if (cleaned.StartsWith('-'))
        {
            isNegative = true;
            cleaned = cleaned[1..];
        }

        if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            return 0;

        return (long)Math.Round(Math.Abs(value) * 100m, MidpointRounding.AwayFromZero);
    }

    private static TxType ParseType(string text, bool isNegative)
    {
        if (text.Contains("收入")) return TxType.Income;
        if (text.Contains("转账")) return TxType.Transfer;
        return TxType.Expense;
    }

    private static DateTime ParseDate(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return DateTime.Now;

        var formats = new[]
        {
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd",
            "yyyy/M/d HH:mm:ss", "yyyy/M/d HH:mm", "yyyy/M/d",
            "yyyy.MM.dd", "yyyy年M月d日",
        };

        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var exact))
            return exact;

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var any)
            ? any
            : DateTime.Now;
    }
}
