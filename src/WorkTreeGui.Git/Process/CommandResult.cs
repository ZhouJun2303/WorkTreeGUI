namespace WorkTreeGui.Git.Process;

public sealed record CommandResult(
    int ExitCode,
    string StdOut,
    string StdErr
);

