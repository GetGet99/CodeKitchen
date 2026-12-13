using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class KitchenPathLayout : IKitchenPathLayout
{
    public KitchenPathLayout()
    {
        HomeDirectory = Environment.GetEnvironmentVariable("CODEKITCHEN_HOME") is { Length: > 0 } home
            ? Path.GetFullPath(home)
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".codekitchen");
    }

    public string HomeDirectory { get; }

    public string GlobalDatabasePath => Path.Combine(HomeDirectory, "kitchens.db");

    public string KitchenDirectory(long kitchenId) => Path.Combine(HomeDirectory, "kitchens", kitchenId.ToString());

    public string KitchenDatabasePath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "kitchen.db");

    public string LockPath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), ".lock");

    public string ActivationEndpointPath(long kitchenId)
    {
        var name = $"codekitchen-{kitchenId}.sock";
        return OperatingSystem.IsWindows()
            ? Path.Combine(KitchenDirectory(kitchenId), "instance")
            : Path.Combine(KitchenDirectory(kitchenId), name);
    }

    public string LogRoot(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "logs");

    public string OperationLogPath(long kitchenId, long operationId) =>
        Path.Combine(LogRoot(kitchenId), "operations", $"{operationId}.log");

    public string DefaultBenchRoot(long kitchenId) => Path.Combine(HomeDirectory, "benches", kitchenId.ToString());

    public string BenchRoot(long kitchenId, string? benchRootOverride) =>
        string.IsNullOrWhiteSpace(benchRootOverride)
            ? DefaultBenchRoot(kitchenId)
            : Path.Combine(benchRootOverride, kitchenId.ToString());

    public string BenchPath(long kitchenId, long benchNumber, string? benchRootOverride) =>
        Path.Combine(BenchRoot(kitchenId, benchRootOverride), $"bench-{benchNumber:D3}");
}
