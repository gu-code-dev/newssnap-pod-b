using NewsSnap.Domain.Entities;

namespace NewsSnap.UnitTests.Domain;

public class CommentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_TrimsText_AndIsVisible()
    {
        var storyId = Guid.NewGuid();
        var readerId = Guid.NewGuid();

        var comment = Comment.Create(storyId, readerId, "  good summary  ", Now);

        Assert.Equal("good summary", comment.Text);
        Assert.Equal(storyId, comment.StoryId);
        Assert.Equal(readerId, comment.ReaderId);
        Assert.Equal(Now, comment.CreatedAt);
        Assert.False(comment.IsRemoved);
        Assert.Null(comment.RemovedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyText_Throws(string text)
    {
        Assert.Throws<ArgumentException>(
            () => Comment.Create(Guid.NewGuid(), Guid.NewGuid(), text, Now));
    }

    [Fact]
    public void Create_WithTextLongerThanMax_Throws()
    {
        var text = new string('a', Comment.MaxLength + 1);

        Assert.Throws<ArgumentException>(
            () => Comment.Create(Guid.NewGuid(), Guid.NewGuid(), text, Now));
    }

    [Fact]
    public void Create_WithTextExactlyMax_Works()
    {
        var text = new string('a', Comment.MaxLength);

        var comment = Comment.Create(Guid.NewGuid(), Guid.NewGuid(), text, Now);

        Assert.Equal(Comment.MaxLength, comment.Text.Length);
    }

    [Fact]
    public void Create_WithEmptyStoryId_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => Comment.Create(Guid.Empty, Guid.NewGuid(), "good summary", Now));
    }

    [Fact]
    public void Create_WithEmptyReaderId_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => Comment.Create(Guid.NewGuid(), Guid.Empty, "good summary", Now));
    }

    [Fact]
    public void Remove_MarksCommentAsRemoved()
    {
        var comment = Comment.Create(Guid.NewGuid(), Guid.NewGuid(), "spam", Now);

        comment.Remove(Now.AddMinutes(5));

        Assert.True(comment.IsRemoved);
        Assert.Equal(Now.AddMinutes(5), comment.RemovedAt);
    }

    [Fact]
    public void Remove_Twice_KeepsFirstRemovalTime()
    {
        var comment = Comment.Create(Guid.NewGuid(), Guid.NewGuid(), "spam", Now);

        comment.Remove(Now.AddMinutes(5));
        comment.Remove(Now.AddMinutes(30));

        Assert.True(comment.IsRemoved);
        Assert.Equal(Now.AddMinutes(5), comment.RemovedAt);
    }
}