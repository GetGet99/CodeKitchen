namespace CodeKitchen.Application.Abstractions.Terminal;

public interface IPastedImageFileStore
{
    Task<string> WritePngAsync(ReadOnlyMemory<byte> pngBytes, CancellationToken ct);
}
