using System.Diagnostics;
using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class ProcessStarter : IProcessStarter
{
    public void Start(ProcessStartRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            WorkingDirectory = request.WorkingDirectory ?? Environment.CurrentDirectory,
            UseShellExecute = false
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {request.FileName}.");
    }
}
