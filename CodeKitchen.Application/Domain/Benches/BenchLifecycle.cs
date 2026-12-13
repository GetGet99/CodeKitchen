namespace CodeKitchen.Application.Domain.Benches;

public static class BenchLifecycle
{
    public static bool IsSelectable(Contracts.Benches.BenchState state, Contracts.Benches.BenchHealth health) =>
        state == Contracts.Benches.BenchState.Available && health == Contracts.Benches.BenchHealth.Ok;

    public static bool IsReserved(Contracts.Benches.BenchState state) =>
        state is Contracts.Benches.BenchState.Preparing or Contracts.Benches.BenchState.Ready;

    public static bool IsOccupied(Contracts.Benches.BenchState state) =>
        state == Contracts.Benches.BenchState.Occupied;
}
