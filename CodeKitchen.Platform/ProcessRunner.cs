using System.Diagnostics;
using System.Text;
using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            WorkingDirectory = request.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var arg in request.Arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (var pair in request.EnvironmentVariables)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            return new ProcessResult(-1, string.Empty, "The process could not be started.");
        }

        var stdoutTask = ReadStreamAsync(process.StandardOutput, request.OnStandardOutput, ct);
        var stderrTask = ReadStreamAsync(process.StandardError, request.OnStandardError, ct);

        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // The process may have exited already.
            }

            await Task.WhenAll(stdoutTask, stderrTask);
            throw;
        }

        await Task.WhenAll(stdoutTask, stderrTask);
        return new ProcessResult(process.ExitCode, stdoutTask.Result, stderrTask.Result);
    }

    private static async Task<string> ReadStreamAsync(
        StreamReader reader,
        Action<string>? onLine,
        CancellationToken ct)
    {
        if (onLine is null)
        {
            return await reader.ReadToEndAsync(ct);
        }

        var builder = new StringBuilder();
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            onLine(line);
            builder.AppendLine(line);
        }

        return builder.ToString();
    }
}
