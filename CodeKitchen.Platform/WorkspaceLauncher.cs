using System.ComponentModel;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Platform;

public sealed class WorkspaceLauncher(IProcessStarter processStarter, IAppSettingsApi appSettings) : IWorkspaceLauncher
{
    private static readonly (string Command, string? WorkingDirectoryOption)[] LinuxTerminals =
    [
        ("gnome-terminal", "--working-directory"),
        ("konsole", "--workdir"),
        ("xfce4-terminal", "--working-directory"),
        ("mate-terminal", "--working-directory"),
        ("xterm", "-e"),
        ("x-terminal-emulator", null)
    ];

    public async Task<Result> OpenAsync(string path, WorkspaceTarget target, CancellationToken ct)
    {
        if (target == WorkspaceTarget.Terminal)
        {
            return await OpenTerminalAsync(path, ct);
        }

        if (target == WorkspaceTarget.Editor)
        {
            return await OpenEditorAsync(path, ct);
        }

        return Start(GetFileManagerRequest(path), "No file manager was found.", null);
    }

    private async Task<Result> OpenEditorAsync(string path, CancellationToken ct)
    {
        var settingsResult = await appSettings.GetAsync(ct);
        if (!settingsResult.IsSuccess)
        {
            return Result.Fail(settingsResult.Error!);
        }

        var configuredCommand = settingsResult.Value!.EditorCommand?.Trim();
        if (!string.IsNullOrWhiteSpace(configuredCommand))
        {
            return Start(
                new ProcessStartRequest(configuredCommand, [path], path),
                "Could not launch the configured editor.",
                "Check the editor command in Settings.");
        }

        return Start(
            new ProcessStartRequest("code", [path], path),
            "No editor was found.",
            "Install VS Code or set an editor command in Settings.");
    }

    private async Task<Result> OpenTerminalAsync(string path, CancellationToken ct)
    {
        var settingsResult = await appSettings.GetAsync(ct);
        if (!settingsResult.IsSuccess)
        {
            return Result.Fail(settingsResult.Error!);
        }

        var configuredCommand = settingsResult.Value!.TerminalCommand?.Trim();
        if (!string.IsNullOrWhiteSpace(configuredCommand))
        {
            return Start(
                new ProcessStartRequest(configuredCommand, [], path),
                "Could not launch the configured terminal.",
                "Check the terminal command in Settings.");
        }

        var request = GetDefaultTerminalRequest(path);
        return request is null
            ? Result.Fail(
                KitchenErrorCode.Unexpected,
                "No supported terminal emulator was found.",
                hint: "Install a terminal or configure one in Settings.")
            : Start(
                request,
                "Could not launch the terminal.",
                "Check the terminal installation or configure a terminal command in Settings.");
    }

    private static ProcessStartRequest? GetDefaultTerminalRequest(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            if (IsCommandAvailable("wt.exe"))
            {
                return new ProcessStartRequest("wt.exe", ["-d", path], path);
            }

            var shell = IsCommandAvailable("pwsh.exe") ? "pwsh.exe"
                : IsCommandAvailable("powershell.exe") ? "powershell.exe"
                : "cmd.exe";
            return new ProcessStartRequest(shell, [], path);
        }

        if (OperatingSystem.IsMacOS())
        {
            return new ProcessStartRequest("open", ["-a", "Terminal", path], path);
        }

        foreach (var (command, workingDirectoryOption) in LinuxTerminals)
        {
            if (!IsCommandAvailable(command))
            {
                continue;
            }

            string[] commandArguments = workingDirectoryOption switch
            {
                "--working-directory" or "--workdir" => [workingDirectoryOption, path],
                "-e" => ["-e", "bash"],
                _ => []
            };
            return new ProcessStartRequest(command, commandArguments, path);
        }

        return null;
    }

    private static ProcessStartRequest GetFileManagerRequest(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return new ProcessStartRequest("explorer.exe", [path], path);
        }

        return new ProcessStartRequest(
            OperatingSystem.IsMacOS() ? "open" : "xdg-open",
            [path],
            path);
    }

    private Result Start(ProcessStartRequest request, string message, string? hint)
    {
        try
        {
            processStarter.Start(request);
            return Result.Ok();
        }
        catch (Exception ex) when (
            ex is Win32Exception
                or InvalidOperationException
                or FileNotFoundException
                or DirectoryNotFoundException
                or UnauthorizedAccessException
                or ArgumentException)
        {
            return Result.Fail(KitchenErrorCode.Unexpected, message, ex.Message, hint);
        }
    }

    private static bool IsCommandAvailable(string command)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        var extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        foreach (var directory in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            var candidate = Path.Combine(directory, command);
            if (File.Exists(candidate))
            {
                return true;
            }

            foreach (var extension in extensions)
            {
                if (File.Exists(candidate + extension))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
