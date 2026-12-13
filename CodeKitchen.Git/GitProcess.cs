using System.Diagnostics;
using System.Text;
using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Git;

public sealed class GitProcess(IProcessRunner processRunner)
{
    public string? DefaultWorkingDirectory { get; set; }

    public Task<Application.Abstractions.Git.GitResult> RunAsync(
        IReadOnlyList<string> args,
        string? workingDirectory = null,
        Action<string>? onStandardOutput = null,
        Action<string>? onStandardError = null,
        CancellationToken ct = default)
    {
        var commandLine = BuildCommandLine(args);
        var request = new ProcessRequest(
            "git",
            args,
            workingDirectory ?? DefaultWorkingDirectory,
            null,
            onStandardOutput,
            onStandardError);

        return RunCoreAsync(request, commandLine, ct);
    }

    public Task<Application.Abstractions.Git.GitResult> RunInDirectoryAsync(
        string directory,
        IReadOnlyList<string> args,
        Action<string>? onStandardOutput = null,
        Action<string>? onStandardError = null,
        CancellationToken ct = default)
    {
        var commandLine = BuildCommandLine(args);
        var request = new ProcessRequest(
            "git",
            new[] { "-C", directory }.Concat(args).ToList(),
            null,
            null,
            onStandardOutput,
            onStandardError);

        return RunCoreAsync(request, commandLine, ct);
    }

    private async Task<Application.Abstractions.Git.GitResult> RunCoreAsync(
        ProcessRequest request,
        string commandLine,
        CancellationToken ct)
    {
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        ProcessResult result;
        try
        {
            result = await processRunner.RunAsync(request, ct);
        }
        catch (Exception ex)
        {
            return new Application.Abstractions.Git.GitResult(
                -1,
                string.Empty,
                $"Could not start git: {ex.Message}",
                commandLine);
        }

        if (request.OnStandardOutput is null && !string.IsNullOrEmpty(result.StandardOutput))
        {
            stdout.Append(result.StandardOutput);
        }

        if (request.OnStandardError is null && !string.IsNullOrEmpty(result.StandardError))
        {
            stderr.Append(result.StandardError);
        }

        return new Application.Abstractions.Git.GitResult(
            result.ExitCode,
            stdout.ToString(),
            stderr.ToString(),
            commandLine);
    }

    private static string BuildCommandLine(IReadOnlyList<string> args)
    {
        var builder = new StringBuilder("git");
        foreach (var arg in args)
        {
            builder.Append(' ');
            builder.Append(arg.Contains(' ', StringComparison.Ordinal) ? $"\"{arg}\"" : arg);
        }

        return builder.ToString();
    }
}
