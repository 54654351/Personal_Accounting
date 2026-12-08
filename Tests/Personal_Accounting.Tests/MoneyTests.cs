using Personal_Accounting.Models;
using Xunit;

namespace Personal_Accounting.Tests;

public class MoneyTests
{
    [Fact]
    public void Format_UsesThousandsSeparatorAndTwoDecimals() =>
        Assert.Equal("1,234.56", Money.Format(123456));

    [Fact]
    public void TryParseToCents_AcceptsCommaAndRejectsZero()
    {
        Assert.True(Money.TryParseToCents("1,234.56", out var cents));
        Assert.Equal(123456, cents);
        Assert.False(Money.TryParseToCents("0", out _));
        Assert.False(Money.TryParseToCents("", out _));
    }

    [Fact]
    public void FormatCompact_UsesWanForLargeAmounts() =>
        Assert.Equal("2.71万", Money.FormatCompact(2710000));
}
