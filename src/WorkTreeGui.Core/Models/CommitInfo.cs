namespace WorkTreeGui.Core.Models;

public sealed record CommitInfo(
    string Sha,
    string Author,
    string Subject
);

