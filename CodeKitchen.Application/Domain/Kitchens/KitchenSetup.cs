using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Application.Domain.Kitchens;

public sealed class KitchenSetup
{
    public KitchenSetup(
        long kitchenId,
        string defaultBaseRef,
        string setupScript,
        string? benchRoot,
        int benchWarningLimit,
        int benchMaxLimit,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        KitchenId = kitchenId;
        DefaultBaseRef = defaultBaseRef;
        SetupScript = setupScript;
        BenchRoot = benchRoot;
        BenchWarningLimit = benchWarningLimit;
        BenchMaxLimit = benchMaxLimit;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public long KitchenId { get; }

    public string DefaultBaseRef { get; private set; }

    public string SetupScript { get; private set; }

    public string? BenchRoot { get; private set; }

    public int BenchWarningLimit { get; private set; }

    public int BenchMaxLimit { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static KitchenSetup New(long kitchenId, DateTimeOffset now) =>
        new(kitchenId, string.Empty, string.Empty, null, 15, 20, now, now);

    public void Apply(SaveKitchenSetupRequest request, DateTimeOffset now)
    {
        DefaultBaseRef = request.DefaultBaseRef.Trim();
        SetupScript = request.SetupScript;
        BenchRoot = string.IsNullOrWhiteSpace(request.BenchRoot) ? null : request.BenchRoot.Trim();
        BenchWarningLimit = request.BenchWarningLimit;
        BenchMaxLimit = request.BenchMaxLimit;
        UpdatedAt = now;
    }
}
