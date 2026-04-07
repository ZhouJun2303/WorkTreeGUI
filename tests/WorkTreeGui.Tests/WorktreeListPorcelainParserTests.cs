using WorkTreeGui.Git.Parsing;

namespace WorkTreeGui.Tests;

public sealed class WorktreeListPorcelainParserTests
{
    [Fact]
    public void Parse_ParsesMultipleBlocks_WithFlags()
    {
        var text = string.Join("\n", new[]
        {
            "worktree D:/repo",
            "HEAD 1111111111111111111111111111111111111111",
            "branch refs/heads/main",
            "",
            "worktree D:/repo-wt1",
            "HEAD 2222222222222222222222222222222222222222",
            "branch refs/heads/feature/a",
            "locked",
            "",
            "worktree D:/repo-wt2",
            "HEAD 3333333333333333333333333333333333333333",
            "detached",
            "prunable foo",
            "",
        });

        var r = WorktreeListPorcelainParser.Parse(text);
        Assert.Equal(3, r.Count);

        Assert.Equal("D:/repo", r[0].Path);
        Assert.Equal("refs/heads/main", r[0].BranchRef);
        Assert.False(r[0].IsDetached);
        Assert.False(r[0].IsLocked);
        Assert.False(r[0].IsPrunable);

        Assert.True(r[1].IsLocked);

        Assert.True(r[2].IsDetached);
        Assert.True(r[2].IsPrunable);
        Assert.Null(r[2].BranchRef);
    }

    [Fact]
    public void Parse_IgnoresEmptyInput()
    {
        var r = WorktreeListPorcelainParser.Parse("");
        Assert.Empty(r);
    }

    [Fact]
    public void Parse_FlushesWhenNewWorktreeStartsWithoutBlankLine()
    {
        var text = string.Join("\n", new[]
        {
            "worktree D:/a",
            "HEAD aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "branch refs/heads/main",
            "worktree D:/b",
            "HEAD bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
            "detached",
        });

        var r = WorktreeListPorcelainParser.Parse(text);
        Assert.Equal(2, r.Count);
        Assert.Equal("D:/a", r[0].Path);
        Assert.Equal("D:/b", r[1].Path);
        Assert.True(r[1].IsDetached);
    }
}

