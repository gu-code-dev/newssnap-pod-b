using NewsSnap.PipelineWorker.Services;

using Xunit;

namespace NewsSnap.UnitTests;

public class RssFeedServiceTests
{
    [Fact]
    public void RemoveScriptAndStyleTags_Removes_Script_And_Style_Tags()
    {
        const string input = "<p>News</p><script>alert(1)</script><style>.x{color:red}</style><p>Body</p>";

        var result = RssFeedService.RemoveScriptAndStyleTags(input);

        Assert.DoesNotContain("<script", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert(1)", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<style", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(".x{color:red}", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("News", result);
        Assert.Contains("Body", result);
    }
}

