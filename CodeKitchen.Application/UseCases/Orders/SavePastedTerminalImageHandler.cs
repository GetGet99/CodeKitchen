using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class SavePastedTerminalImageHandler(IPastedImageFileStore imageStore)
{
    public async Task<Result<string>> ExecuteAsync(ReadOnlyMemory<byte> pngBytes, CancellationToken ct)
    {
        if (pngBytes.IsEmpty)
        {
            return Result<string>.Fail(
                KitchenErrorCode.TerminalImagePasteFailed,
                "The pasted image is empty.");
        }

        try
        {
            var path = await imageStore.WritePngAsync(pngBytes, ct);
            return Result<string>.Ok(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<string>.Fail(
                KitchenErrorCode.TerminalImagePasteFailed,
                "The pasted image could not be saved.",
                ex.Message,
                "Check that the temporary directory is writable, then paste again.");
        }
    }
}
