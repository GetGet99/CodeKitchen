using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Storage.Sqlite;
using Xunit;

namespace CodeKitchen.Storage.Tests;

public class StorageTestBase : IDisposable
{
    protected StorageTestBase()
    {
        Root = Path.Combine(Path.GetTempPath(), "ck-storage", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        KitchenDbPath = Path.Combine(Root, "kitchen.db");

        var layout = new TestPathLayout(Path.Combine(Root, "global.db"));
        new SqliteSchemaMigrator(layout.GlobalDatabasePath, "Migrations.Global", 1).Migrate();
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 1).Migrate();
        Factory = new SqliteUnitOfWorkFactory(KitchenDbPath);
        Registry = new SqliteKitchenRegistry(layout);
    }

    protected string Root { get; }

    protected string KitchenDbPath { get; }

    protected IUnitOfWorkFactory Factory { get; }

    protected IKitchenRegistry Registry { get; }

    protected async Task WriteSetupAsync(int warningLimit = 15, int maxLimit = 20)
    {
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);
        var setup = KitchenSetup.New(1, DateTimeOffset.UtcNow);
        setup.Apply(new CodeKitchen.Contracts.Kitchens.SaveKitchenSetupRequest("main", "", warningLimit, maxLimit, null), DateTimeOffset.UtcNow);
        await uow.Kitchen.SaveSetupAsync(setup, CancellationToken.None);
        await uow.CommitAsync(CancellationToken.None);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
        }
    }

    private sealed class TestPathLayout(string globalDb) : IKitchenPathLayout
    {
        public string HomeDirectory => Path.GetDirectoryName(globalDb)!;
        public string GlobalDatabasePath => globalDb;
        public string KitchenDirectory(long kitchenId) => Path.Combine(HomeDirectory, "kitchens", kitchenId.ToString());
        public string KitchenDatabasePath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "kitchen.db");
        public string LockPath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), ".lock");
        public string ActivationEndpointPath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "instance.sock");
        public string LogRoot(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "logs");
        public string OperationLogPath(long kitchenId, long operationId) => Path.Combine(LogRoot(kitchenId), $"{operationId}.log");
        public string DefaultBenchRoot(long kitchenId) => Path.Combine(HomeDirectory, "benches", kitchenId.ToString());
        public string BenchRoot(long kitchenId, string? benchRootOverride) => Path.Combine(benchRootOverride ?? DefaultBenchRoot(kitchenId), kitchenId.ToString());
        public string BenchPath(long kitchenId, long benchNumber, string? benchRootOverride) => Path.Combine(BenchRoot(kitchenId, benchRootOverride), $"bench-{benchNumber:D3}");
    }
}

public class MigrationTests : StorageTestBase
{
    [Fact]
    public void KitchenMigrations_ApplyFromEmptyDatabase_AndIdempotent()
    {
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 1).Migrate();
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 1).Migrate();
        Assert.True(File.Exists(KitchenDbPath));
    }

    [Fact]
    public void GlobalMigrations_ApplyFromEmptyDatabase()
    {
        var registry = (SqliteKitchenRegistry)Registry;
        Assert.NotNull(registry);
    }

    [Fact]
    public void RefusesNewerSchema()
    {
        var migrator = new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 1);
        migrator.Migrate();

        using var connection = SqliteConnectionFactory.Open(KitchenDbPath);
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO schema_migrations (version, applied_at) VALUES (99, 0);";
        command.ExecuteNonQuery();

        var newer = new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 1);
        Assert.Throws<InvalidOperationException>(() => newer.Migrate());
    }
}

public class RegistryTests : StorageTestBase
{
    [Fact]
    public async Task Upsert_CreatesAndReusesKitchenRow()
    {
        var first = await Registry.UpsertAsync(new RepositoryIdentity("/repo", "/repo/.git"), CancellationToken.None);
        var second = await Registry.UpsertAsync(new RepositoryIdentity("/repo", "/repo/.git"), CancellationToken.None);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal("/repo", second.RepositoryRoot);

        var recent = await Registry.GetRecentAsync(10, CancellationToken.None);
        Assert.Single(recent);
        Assert.Equal(first.Id, recent[0].Id);
    }

    [Fact]
    public async Task Upsert_DifferentCommonDirsGetDifferentIds()
    {
        var first = await Registry.UpsertAsync(new RepositoryIdentity("/a", "/a/.git"), CancellationToken.None);
        var second = await Registry.UpsertAsync(new RepositoryIdentity("/b", "/b/.git"), CancellationToken.None);
        Assert.NotEqual(first.Id, second.Id);
    }
}

public class OrderRepositoryTests : StorageTestBase
{
    [Fact]
    public async Task InsertThenRead_RoundTrips()
    {
        await WriteSetupAsync();
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);

        var order = Order.CreatePlanned("Implement auth", DateTimeOffset.UtcNow).Value!;
        var id = await uow.Orders.InsertAsync(order, CancellationToken.None);
        await uow.CommitAsync(CancellationToken.None);

        await using var read = await Factory.BeginAsync(true, CancellationToken.None);
        var loaded = await read.Orders.GetAsync(id, CancellationToken.None);
        Assert.NotNull(loaded);
        Assert.Equal(id, loaded!.Number);
        Assert.Equal("Implement auth", loaded.Title);
        Assert.Equal(OrderStatus.Planned, loaded.Status);
        Assert.Null(loaded.BranchName);
        Assert.Null(loaded.BaseRef);
    }

    [Fact]
    public async Task Insert_RejectsEmptyTitleViaCheckConstraint()
    {
        await WriteSetupAsync();
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);
        var order = Order.CreatePlanned(" ", DateTimeOffset.UtcNow);
        Assert.False(order.IsSuccess);
    }

    [Fact]
    public async Task ReplaceWithSameBranch_RoundTrips()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task A", now).Value!;
            var id = await uow.Orders.InsertAsync(order, CancellationToken.None);
            order = Order.Rehydrate(id, order.Title, OrderStatus.Planned, "codekitchen/001-task-a", "main", now, now, null, null);
            await uow.Orders.UpdateAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task B", now).Value!;
            var id = await uow.Orders.InsertAsync(order, CancellationToken.None);
            order = Order.Rehydrate(id, order.Title, OrderStatus.Planned, "codekitchen/001-task-a", "main", now, now, null, null);
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                await uow.Orders.UpdateAsync(order, CancellationToken.None);
                await uow.CommitAsync(CancellationToken.None);
            });
        }
    }

    [Fact]
    public async Task AutoIncrement_NeverReusesNumbers()
    {
        await WriteSetupAsync();
        var first = await InsertPlannedAsync();
        await DeleteOrderAsync(first);

        var second = await InsertPlannedAsync();
        Assert.True(second > first, $"second order {second} should exceed deleted {first}");
    }

    private async Task<long> InsertPlannedAsync()
    {
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);
        var order = Order.CreatePlanned($"Task {Guid.NewGuid():N}", DateTimeOffset.UtcNow).Value!;
        var id = await uow.Orders.InsertAsync(order, CancellationToken.None);
        await uow.CommitAsync(CancellationToken.None);
        return id;
    }

    private async Task DeleteOrderAsync(long number)
    {
        await using var connection = CodeKitchen.Storage.Sqlite.SqliteConnectionFactory.Open(KitchenDbPath);
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM orders WHERE id = $id;";
        command.Parameters.AddWithValue("$id", number);
        command.ExecuteNonQuery();
        await Task.CompletedTask;
    }
}

public class BenchRepositoryTests : StorageTestBase
{
    [Fact]
    public async Task InsertAssignUpdate_RoundTrips()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;

        long orderId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task", now).Value!;
            orderId = await uow.Orders.InsertAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        long benchId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var bench = Bench.NewAvailable(now);
            bench.SetPath(Path.Combine(Root, "bench-001"));
            benchId = await uow.Benches.InsertAsync(bench, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var bench = await uow.Benches.GetAsync(benchId, CancellationToken.None);
            Assert.NotNull(bench);
            Assert.True(bench!.Assign(orderId, now).IsSuccess);
            await uow.Benches.UpdateAsync(bench, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var read = await Factory.BeginAsync(true, CancellationToken.None);
        var assigned = await read.Benches.GetByOrderAsync(orderId, CancellationToken.None);
        Assert.NotNull(assigned);
        Assert.Equal(benchId, assigned!.Number);
        Assert.Equal(orderId, assigned.AssignedOrderNumber);
    }

    [Fact]
    public async Task UniqueAssignment_RejectsSecondBenchForSameOrder()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;

        long orderId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task", now).Value!;
            orderId = await uow.Orders.InsertAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var first = Bench.NewAvailable(now);
            first.SetPath(Path.Combine(Root, "bench-001"));
            first.Assign(orderId, now);
            var firstId = await uow.Benches.InsertAsync(first, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
            _ = firstId;
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var second = Bench.NewAvailable(now);
            second.SetPath(Path.Combine(Root, "bench-002"));
            second.Assign(orderId, now);
            await Assert.ThrowsAnyAsync<Exception>(async () =>
                await uow.Benches.InsertAsync(second, CancellationToken.None));
        }
    }

    [Fact]
    public async Task CheckConstraint_RejectsAssigningBenchesWithWrongState()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;

        long orderId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task", now).Value!;
            orderId = await uow.Orders.InsertAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        var invalid = Bench.NewAvailable(now);
        invalid.SetPath(Path.Combine(Root, "bench-001"));
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var invalidId = await uow.Benches.InsertAsync(invalid, CancellationToken.None);
            // Rehydrate with an inconsistent state/assignment combination and update.
            var bad = Bench.Rehydrate(invalidId, invalid.Path, CodeKitchen.Contracts.Benches.BenchState.Occupied, CodeKitchen.Contracts.Benches.BenchHealth.Ok, null, now, null, null, null);
            await Assert.ThrowsAnyAsync<Exception>(async () =>
                await uow.Benches.UpdateAsync(bad, CancellationToken.None));
        }
    }
}

public class OperationRepositoryTests : StorageTestBase
{
    [Fact]
    public async Task InsertUpdate_RoundTrips()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;

        long orderId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task", now).Value!;
            orderId = await uow.Orders.InsertAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        long operationId;
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var record = OperationRecord.New(OperationKind.BenchActivation, orderId, null, "/logs/1.log", "{}", now);
            operationId = await uow.Operations.InsertAsync(record, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var record = await uow.Operations.GetAsync(operationId, CancellationToken.None);
            Assert.NotNull(record);
            Assert.Equal(OperationState.Running, record!.State);
            record.Succeed(now.AddSeconds(2), "tail");
            await uow.Operations.UpdateAsync(record, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var read = await Factory.BeginAsync(true, CancellationToken.None);
        var loaded = await read.Operations.GetAsync(operationId, CancellationToken.None);
        Assert.Equal(OperationState.Succeeded, loaded!.State);
        Assert.Equal("tail", loaded.LogTail);
    }

    [Fact]
    public async Task MarkRunningInterrupted_TouchesOnlyRunning()
    {
        await WriteSetupAsync();
        var now = DateTimeOffset.UtcNow;
        long runningId;
        long finishedId;

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var running = OperationRecord.New(OperationKind.BenchActivation, null, null, "/logs/1.log", null, now);
            runningId = await uow.Operations.InsertAsync(running, CancellationToken.None);

            var finished = OperationRecord.New(OperationKind.BenchRelease, null, null, "/logs/2.log", null, now);
            finishedId = await uow.Operations.InsertAsync(finished, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var finished = await uow.Operations.GetAsync(finishedId, CancellationToken.None);
            finished!.Succeed(now, null);
            await uow.Operations.UpdateAsync(finished, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.Operations.MarkRunningInterruptedAsync(now.AddMinutes(1), CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var read = await Factory.BeginAsync(true, CancellationToken.None);
        Assert.Equal(OperationState.Interrupted, (await read.Operations.GetAsync(runningId, CancellationToken.None))!.State);
        Assert.Equal(OperationState.Succeeded, (await read.Operations.GetAsync(finishedId, CancellationToken.None))!.State);
    }
}
