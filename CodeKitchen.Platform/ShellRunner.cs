using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class ShellRunner(IProcessRunner processRunner) : IShellRunner
{
    public Task<ProcessResult> RunAsync(
        string script,
        string workingDirectory,
        IReadOnlyDictionary<string, string> environmentVariables,
        Action<string>? onStandardOutput,
        Action<string>? onStandardError,
        CancellationToken ct)
    {
        var isWindows = OperatingSystem.IsWindows();
        var request = new ProcessRequest(
            isWindows ? "cmd.exe" : "/bin/sh",
            isWindows
                ? ["/d", "/s", "/c", script]
                : ["-c", script],
            workingDirectory,
            environmentVariables,
            onStandardOutput,
            onStandardError);

        return processRunner.RunAsync(request, ct);
    }
}
