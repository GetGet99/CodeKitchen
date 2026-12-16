namespace CodeKitchen.FE.State;

public sealed record BenchRemovalPrompt(
    long BenchNumber,
    string Path,
    string Title,
    string Message,
    string Command,
    string Risk,
    string PrimaryText,
    bool Force)
{
    public static BenchRemovalPrompt For(BenchInfo bench)
    {
        var force = bench.Health != BenchHealth.Ok;
        var command = force
            ? $"git worktree remove --force \"{bench.Path}\""
            : $"git worktree remove \"{bench.Path}\"";

        return new BenchRemovalPrompt(
            bench.Number,
            bench.Path,
            force ? $"Force delete bench {bench.Number:D2}" : $"Delete bench {bench.Number:D2}",
            force
                ? $"Bench {bench.Number:D2} is {bench.Health}. Removing it discards the worktree and its uncommitted changes."
                : $"Remove bench {bench.Number:D2} and its worktree?",
            command,
            force
                ? "Serving, abandoning, or releasing ownership keeps the worktree. Force removal cannot be undone."
                : "Git refuses to remove a worktree with uncommitted changes. Serve, abandon, or release ownership instead.",
            force ? "Force delete" : "Delete",
            force);
    }
}
