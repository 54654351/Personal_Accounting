using Personal_Accounting.Models;
using Xunit;

namespace Personal_Accounting.Tests;

public class SmartKeywordTests
{
    [Fact]
    public void SplitKeywords_SplitsOnSpacesAndFullWidthPunctuation()
    {
        var rule = new SmartKeyword { Keywords = "肯打鸡　肯德基，KFC、炸鸡; 汉堡" };

        var words = rule.SplitKeywords();

        Assert.Equal(new[] { "肯打鸡", "肯德基", "KFC", "炸鸡", "汉堡" }, words);
    }

    [Fact]
    public void SplitKeywords_IgnoresExtraWhitespace()
    {
        var rule = new SmartKeyword { Keywords = "  外卖   美团  " };

        Assert.Equal(new[] { "外卖", "美团" }, rule.SplitKeywords());
    }

    [Fact]
    public void SplitKeywords_EmptyGivesNothing()
    {
        Assert.Empty(new SmartKeyword { Keywords = "" }.SplitKeywords());
        Assert.Empty(new SmartKeyword { Keywords = "   " }.SplitKeywords());
    }

    [Fact]
    public void Flatten_PutsLongerKeywordsFirst()
    {
        var rules = new[]
        {
            new SmartKeyword { Keywords = "午餐", CategoryId = 1 },
            new SmartKeyword { Keywords = "午餐肉", CategoryId = 2 },
            new SmartKeyword { Keywords = "饭", CategoryId = 3 },
        };

        var flattened = SmartKeyword.Flatten(rules).ToList();

        Assert.Equal("午餐肉", flattened[0].Keyword);
        Assert.Equal(2, flattened[0].CategoryId);
        Assert.Equal("午餐", flattened[1].Keyword);
        Assert.Equal("饭", flattened[^1].Keyword);
    }

    [Fact]
    public void Flatten_KeepsEveryCategoryMapping()
    {
        var rules = new[]
        {
            new SmartKeyword { Keywords = "a b", CategoryId = 7 },
        };

        var flattened = SmartKeyword.Flatten(rules).ToList();

        Assert.Equal(2, flattened.Count);
        Assert.All(flattened, x => Assert.Equal(7, x.CategoryId));
    }
}
