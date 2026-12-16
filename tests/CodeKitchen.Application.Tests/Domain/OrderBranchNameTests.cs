using CodeKitchen.Application.Domain.Orders;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class OrderBranchNameTests
{
    private static string Generate(long number, string title) =>
        OrderBranchName.Generate(number, title, _ => false);

    [Fact]
    public void Generate_KebabCasesAsciiTitle() =>
        Assert.Equal("codekitchen/012-implement-user-authentication", Generate(12, "Implement User Authentication"));

    [Fact]
    public void Generate_DropsPunctuationAndCollapsesDashes() =>
        Assert.Equal("codekitchen/013-dont-do-this", Generate(13, "Don't do this!?"));

    [Fact]
    public void Generate_DropsLookalikeUnicodeCharacters() =>
        Assert.Equal("codekitchen/014", Generate(14, "հеⅼⅼо ԝо𝗋ⅼ"));

    [Fact]
    public void Generate_KeepsAsciiRemainderOfMixedToken() =>
        Assert.Equal("codekitchen/017-fix-caf-bug", Generate(17, "Fix café bug"));

    [Fact]
    public void Generate_DropsNonLatinScripts() =>
        Assert.Equal("codekitchen/015", Generate(15, "สวัสดี"));

    [Fact]
    public void Generate_TrimsLeadingAndTrailingWhitespace() =>
        Assert.Equal("codekitchen/016-task", Generate(16, "  Task  "));

    [Fact]
    public void Generate_ZeroPadsNumber() =>
        Assert.Equal("codekitchen/007-task", Generate(7, "Task"));

    [Fact]
    public void Generate_AppendsSuffixOnCollision()
    {
        var taken = new HashSet<string> { "codekitchen/001-task", "codekitchen/001-task-2" };
        var name = OrderBranchName.Generate(1, "Task", taken.Contains);
        Assert.Equal("codekitchen/001-task-3", name);
    }

    [Fact]
    public void Generate_TruncatesLongSlugs()
    {
        var title = new string('a', 500);
        var name = Generate(1, title);
        Assert.True(name.Length <= 200, $"ref length {name.Length} exceeds git limit");
        Assert.StartsWith("codekitchen/001-", name);
    }

    [Fact]
    public void Generate_OnlyNumberWhenSlugEmpty() =>
        Assert.Equal("codekitchen/020", Generate(20, "!!!"));
}
