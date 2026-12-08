using Personal_Accounting.Models;
using Personal_Accounting.Services;
using Personal_Accounting.Utilities;
using Xunit;

namespace Personal_Accounting.Tests;

public class PureLogicTests
{
    [Theory]
    [InlineData("午餐二十五元", 2500)]
    [InlineData("一万二千三百元", 1230000)]
    [InlineData("十块五", 1050)]
    [InlineData("一块五", 150)]
    public void ChineseNumber_ParsesColloquialAmounts(string text, long expected)
    {
        Assert.True(ChineseNumber.TryFind(text, out var cents));
        Assert.Equal(expected, cents);
    }

    [Fact]
    public void RecurringDateRules_MonthlyClampsToLastDayOfMonth()
    {
        var bill = new RecurringBill
        {
            RepeatMode = RepeatMode.Monthly,
            StartDate = new DateTime(2025, 1, 31),
        };
        var next = RecurringDateRules.StepOnce(bill, new DateTime(2025, 1, 31));
        Assert.Equal(new DateTime(2025, 2, 28), next);
        Assert.Equal(new DateTime(2025, 3, 31), RecurringDateRules.StepOnce(bill, next));
    }

    [Fact]
    public void RecurringDateRules_WeekdayAndHolidayModes()
    {
        var weekday = new RecurringBill { RepeatMode = RepeatMode.Weekdays };
        var holiday = new RecurringBill { RepeatMode = RepeatMode.LegalHoliday };
        var monday = new DateTime(2026, 12, 7);
        var saturday = new DateTime(2026, 12, 12);

        Assert.True(RecurringDateRules.DateQualifies(weekday, monday));
        Assert.False(RecurringDateRules.DateQualifies(weekday, saturday));
        Assert.True(RecurringDateRules.DateQualifies(holiday, saturday));
    }

    [Fact]
    public void RecurringDateRules_CustomTwoWeeks()
    {
        var bill = new RecurringBill
        {
            RepeatMode = RepeatMode.Custom,
            Interval = 2,
            IntervalUnit = RepeatUnit.Week,
            StartDate = new DateTime(2026, 1, 5),
        };
        Assert.Equal(new DateTime(2026, 1, 19),
            RecurringDateRules.StepOnce(bill, new DateTime(2026, 1, 5)));
    }

    [Fact]
    public void BillFileService_ReadsCsvWithQuotedComma()
    {
        const string csv = "日期,收支类型,金额,类别,二级分类,账户,备注,标签\n" +
                           "2026-01-02,支出,\"12.50\",食品餐饮,午餐,微信,\"午饭, 聚餐\",朋友\n";
        var preamble = new System.Text.UTF8Encoding(true).GetPreamble();
        var bytes = new byte[preamble.Length + System.Text.Encoding.UTF8.GetByteCount(csv)];
        preamble.CopyTo(bytes, 0);
        System.Text.Encoding.UTF8.GetBytes(csv, 0, csv.Length, bytes, preamble.Length);

        using var stream = new MemoryStream(bytes);
        var table = BillFileService.ReadTable(stream, "bill.csv");
        var bills = BillFileService.ToBills(table);

        var bill = Assert.Single(bills);
        Assert.Equal(1250, bill.AmountCents);
        Assert.Equal(TxType.Expense, bill.Type);
        Assert.Equal("午饭, 聚餐", bill.Note);
        Assert.Equal("朋友", bill.TagText);
        Assert.Equal(new DateTime(2026, 1, 2), bill.OccurredAt);
    }
}
