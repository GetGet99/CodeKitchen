using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Platform;

public sealed class WorkspaceLauncher(IProcessRunner processRunner) : IWorkspaceLauncher
{
    public Task<Result> OpenAsync(string path, WorkspaceTarget target, CancellationToken ct)
    {
        var isWindows = OperatingSystem.IsWindows();
        try
        {
            return target switch
            {
                WorkspaceTarget.Terminal => OpenTerminalAsync(path, isWindows, ct),
                WorkspaceTarget.Editor => OpenEditorAsync(path, isWindows, ct),
                _ => OpenFileManagerAsync(path, isWindows, ct)
            };
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Fail(
                KitchenErrorCode.Unexpected,
                $"Could not launch {target}.",
                ex.Message));
        }
    }

    private Task<Result> OpenTerminalAsync(string path, bool isWindows, CancellationToken ct) =>
        RunAsync(
            isWindows ? "cmd.exe" : "x-terminal-emulator",
            isWindows ? new List<string> { "/k", "cd", "/d", path } : new List<string> { "--working-directory", path },
            "No terminal emulator was found.",
            "Install a terminal or configure one in Settings.",
            ct);

    private Task<Result> OpenEditorAsync(string path, bool isWindows, CancellationToken ct) =>
        RunAsync(
            isWindows ? "code" : "code",
            new List<string> { path },
            "No editor was found.",
            "Install VS Code or configure an editor command in Settings.",
            ct);

    private Task<Result> OpenFileManagerAsync(string path, bool isWindows, CancellationToken ct) =>
        RunAsync(
            isWindows ? "explorer.exe" : "xdg-open",
            isWindows ? new List<string> { path } : new List<string> { path },
            "No file manager was found.",
            null,
            ct);

    private async Task<Result> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string missingMessage,
        string? hint,
        CancellationToken ct)
    {
        var result = await processRunner.RunAsync(new ProcessRequest(fileName, arguments, null, null, null, null), ct);
        return result.ExitCode == 0
            ? Result.Ok()
            : Result.Fail(KitchenErrorCode.Unexpected, missingMessage, result.StandardError, hint);
    }
}
