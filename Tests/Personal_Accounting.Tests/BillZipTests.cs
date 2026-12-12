using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Xunit;

namespace Personal_Accounting.Tests;

public class BillZipTests
{
    [Fact]
    public void Zip_round_trip_reads_contained_xlsx()
    {
        var rows = new List<BillExportRow>
        {
            new()
            {
                Date = "2026-12-11 12:00",
                Type = "支出",
                Amount = -12.34m,
                Category = "食品餐饮",
                SubCategory = "午餐",
                Account = "现金",
                Ledger = "日常账本",
                Note = "zip测试",
            },
        };

        var zip = BillFileService.CreateZip(rows);
        Assert.True(zip.Length > 0);
        var table = BillFileService.ReadZipTable(zip);
        Assert.NotNull(table);
        var bills = BillFileService.ToBills(table!);
        Assert.Single(bills);
        // 导入规则：支出类型由 Type 表达，金额统一存正数。
        Assert.Equal(1234, bills[0].AmountCents);
    }

    [Fact]
    public void Non_zip_bytes_return_null()
    {
        Assert.Null(BillFileService.ReadZipTable("not a zip"u8.ToArray()));
    }
}
