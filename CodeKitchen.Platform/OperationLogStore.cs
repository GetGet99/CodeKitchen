using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class OperationLogStore : IOperationLogStore
{
    public async Task AppendAsync(string logPath, string line, CancellationToken ct)
    {
        var directory = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.AppendAllTextAsync(logPath, line + Environment.NewLine, ct);
    }

    public async Task<string?> ReadTailAsync(string logPath, int maxBytes, CancellationToken ct)
    {
        if (!File.Exists(logPath))
        {
            return null;
        }

        var info = new FileInfo(logPath);
        var offset = Math.Max(0, info.Length - maxBytes);
        await using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (offset > 0)
        {
            stream.Seek(offset, SeekOrigin.Begin);
        }

        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        var content = await reader.ReadToEndAsync(ct);
        if (offset > 0)
        {
            var firstNewline = content.IndexOf('\n');
            if (firstNewline >= 0)
            {
                content = content[(firstNewline + 1)..];
            }
        }

        return content;
    }
}
