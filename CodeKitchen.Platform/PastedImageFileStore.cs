using CodeKitchen.Application.Abstractions.Terminal;

namespace CodeKitchen.Platform;

public sealed class PastedImageFileStore : IPastedImageFileStore
{
    public async Task<string> WritePngAsync(ReadOnlyMemory<byte> pngBytes, CancellationToken ct)
    {
        var path = Path.Combine(Path.GetTempPath(), $"codekitchen-paste-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(path, pngBytes, ct);
        return path;
    }
}
