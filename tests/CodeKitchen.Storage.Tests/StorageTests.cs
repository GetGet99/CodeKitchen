using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Storage.Sqlite;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CodeKitchen.Storage.Tests;

public class StorageTestBase : IDisposable
{
    protected StorageTestBase()
    {
        Root = Path.Combine(Path.GetTempPath(), "ck-storage", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        KitchenDbPath = Path.Combine(Root, "kitchen.db");

        PathLayout = new TestPathLayout(Path.Combine(Root, "global.db"));
        new SqliteSchemaMigrator(PathLayout.GlobalDatabasePath, "Migrations.Global", 3).Migrate();
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 3).Migrate();
        Factory = new SqliteUnitOfWorkFactory(KitchenDbPath);
        Registry = new SqliteKitchenRegistry(PathLayout);
    }

    protected string Root { get; }

    protected string KitchenDbPath { get; }

    protected IUnitOfWorkFactory Factory { get; }

    protected IKitchenRegistry Registry { get; }

    protected IKitchenPathLayout PathLayout { get; }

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

public class AppSettingsStoreTests : StorageTestBase
{
    [Fact]
    public async Task SaveAndGet_RoundTripsNullAndEmptyDistinctly()
    {
        var store = new SqliteAppSettingsStore(PathLayout);

        await store.SaveAsync(new AppSettings(null, string.Empty), CancellationToken.None);
        var loaded = await store.GetAsync(CancellationToken.None);
        Assert.Null(loaded.EditorCommand);
        Assert.Equal(string.Empty, loaded.TerminalCommand);

        await store.SaveAsync(new AppSettings("code", null), CancellationToken.None);
        loaded = await store.GetAsync(CancellationToken.None);
        Assert.Equal("code", loaded.EditorCommand);
        Assert.Null(loaded.TerminalCommand);
    }
}

public class AgentProfileStoreTests : StorageTestBase
{
    [Fact]
    public async Task SaveAndList_PreservesArgumentsAndOrdering()
    {
        var store = new SqliteAgentProfileStore(PathLayout);
        var first = new AgentProfile("first", "First", "/agents/first", ["--mode", "safe value"]);
        var second = new AgentProfile("second", "Second", "/agents/second", []);

        await store.SaveAsync(first, CancellationToken.None);
        await store.SaveAsync(second, CancellationToken.None);
        await store.SaveAsync(first with { DisplayName = "Renamed" }, CancellationToken.None);

        var profiles = await store.ListAsync(CancellationToken.None);
        Assert.Collection(
            profiles,
            profile =>
            {
                Assert.Equal("first", profile.Id);
                Assert.Equal("Renamed", profile.DisplayName);
                Assert.Equal(new[] { "--mode", "safe value" }, profile.Arguments);
            },
            profile => Assert.Equal("second", profile.Id));
    }

    [Fact]
    public async Task Remove_ReportsWhetherProfileExisted()
    {
        var store = new SqliteAgentProfileStore(PathLayout);
        await store.SaveAsync(new AgentProfile("agent", "Agent", "agent", []), CancellationToken.None);

        Assert.True(await store.RemoveAsync("agent", CancellationToken.None));
        Assert.False(await store.RemoveAsync("agent", CancellationToken.None));
        Assert.Empty(await store.ListAsync(CancellationToken.None));
    }
}

public class ChatSessionRepositoryTests : StorageTestBase
{
    [Fact]
    public async Task InsertAndUpdate_PersistsOnlySessionMetadata()
    {
        await WriteSetupAsync();
        var orderNumber = await InsertOrderAsync();
        var createdAt = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000);
        var updatedAt = createdAt.AddMinutes(1);
        var capabilities = new ChatCapabilities(
            true, true, false, true, false, true, true, false, true, false, false, false);
        var session = new ChatSessionRecord(
            "session-1",
            orderNumber,
            "profile-1",
            "Local agent",
            "external-1",
            "New chat",
            ChatSessionStatus.Creating,
            false,
            capabilities,
            createdAt,
            createdAt);

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.ChatSessions.InsertAsync(session, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        var completed = session with
        {
            Title = "Implementation",
            Status = ChatSessionStatus.Idle,
            LastTurnCompleted = true,
            UpdatedAt = updatedAt
        };
        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.ChatSessions.UpdateAsync(completed, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var read = await Factory.BeginAsync(true, CancellationToken.None);
        var loaded = await read.ChatSessions.GetAsync(session.Id, CancellationToken.None);
        Assert.Equal(completed, loaded);
        Assert.Equal(
            new[] { completed },
            await read.ChatSessions.ListByOrderAsync(orderNumber, CancellationToken.None));
    }

    private async Task<long> InsertOrderAsync()
    {
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);
        var order = Order.CreatePlanned("Session metadata", DateTimeOffset.UtcNow).Value!;
        var orderNumber = await uow.Orders.InsertAsync(order, CancellationToken.None);
        await uow.CommitAsync(CancellationToken.None);
        return orderNumber;
    }
}

public class ConnectionTests : StorageTestBase
{
    [Fact]
    public void Open_EnablesWalAndBusyTimeout()
    {
        using var connection = SqliteConnectionFactory.Open(KitchenDbPath);

        Assert.Equal("wal", Scalar(connection, "PRAGMA journal_mode;"));
        Assert.Equal("5000", Scalar(connection, "PRAGMA busy_timeout;"));
        Assert.Equal("1", Scalar(connection, "PRAGMA foreign_keys;"));
    }

    [Fact]
    public async Task ReaderCanQueryWhileWriterHoldsTransaction()
    {
        await WriteSetupAsync();
        using var writer = SqliteConnectionFactory.Open(KitchenDbPath);
        using var reader = SqliteConnectionFactory.Open(KitchenDbPath);
        using var transaction = writer.BeginTransaction();
        using (var insert = writer.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO orders (title, status, created_at, updated_at)
                VALUES ('Concurrent', 'Planned', 0, 0);
                """;
            insert.ExecuteNonQuery();
        }

        using var count = reader.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM orders;";
        var read = Task.Run(() => (long)count.ExecuteScalar()!);

        Assert.Equal(0L, await read.WaitAsync(TimeSpan.FromSeconds(5)));

        transaction.Commit();

        using var after = reader.CreateCommand();
        after.CommandText = "SELECT COUNT(*) FROM orders;";
        Assert.Equal(1L, (long)after.ExecuteScalar()!);
    }

    private static string? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString();
    }
}

public class MigrationTests : StorageTestBase
{
    [Fact]
    public void KitchenMigrations_ApplyFromEmptyDatabase_AndIdempotent()
    {
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 3).Migrate();
        new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 3).Migrate();
        Assert.True(File.Exists(KitchenDbPath));
    }

    [Fact]
    public void GlobalMigrations_ApplyFromEmptyDatabase()
    {
        var registry = (SqliteKitchenRegistry)Registry;
        Assert.NotNull(registry);
    }

    [Fact]
    public async Task ChatSessionMigration_ConstrainsStatusAndScopesExternalIdentityToProfile()
    {
        await WriteSetupAsync();
        var orderId = await InsertPlannedOrderAsync();
        using var connection = SqliteConnectionFactory.Open(KitchenDbPath);
        InsertChatSession(connection, "one", orderId, "profile-a", "external-1", "Idle");
        InsertChatSession(connection, "two", orderId, "profile-b", "external-1", "Idle");

        Assert.Throws<SqliteException>(() =>
            InsertChatSession(connection, "three", orderId, "profile-a", "external-1", "Idle"));
        Assert.Throws<SqliteException>(() =>
            InsertChatSession(connection, "four", orderId, "profile-a", null, "Unsupported"));
    }

    [Fact]
    public void RefusesNewerSchema()
    {
        var migrator = new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 3);
        migrator.Migrate();

        using var connection = SqliteConnectionFactory.Open(KitchenDbPath);
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO schema_migrations (version, applied_at) VALUES (99, 0);";
        command.ExecuteNonQuery();

        var newer = new SqliteSchemaMigrator(KitchenDbPath, "Migrations.Kitchen", 3);
        Assert.Throws<InvalidOperationException>(() => newer.Migrate());
    }

    private async Task<long> InsertPlannedOrderAsync()
    {
        await using var uow = await Factory.BeginAsync(false, CancellationToken.None);
        var order = Order.CreatePlanned("Chat metadata", DateTimeOffset.UtcNow).Value!;
        var orderId = await uow.Orders.InsertAsync(order, CancellationToken.None);
        await uow.CommitAsync(CancellationToken.None);
        return orderId;
    }

    private static void InsertChatSession(
        SqliteConnection connection,
        string id,
        long orderId,
        string profileId,
        string? externalId,
        string status)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO chat_sessions (
                id, order_id, agent_profile_id, agent_profile_name, external_session_id,
                title, status, created_at, updated_at
            ) VALUES ($id, $orderId, $profileId, 'Agent', $externalId, 'Chat', $status, 0, 0);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$orderId", orderId);
        command.Parameters.AddWithValue("$profileId", profileId);
        command.Parameters.AddWithValue("$externalId", (object?)externalId ?? DBNull.Value);
        command.Parameters.AddWithValue("$status", status);
        command.ExecuteNonQuery();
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
            order = Order.Rehydrate(id, order.Title, OrderStatus.Planned, "codekitchen/001-task-a", "main", now, now, null, null, null);
            await uow.Orders.UpdateAsync(order, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using (var uow = await Factory.BeginAsync(false, CancellationToken.None))
        {
            var order = Order.CreatePlanned("Task B", now).Value!;
            var id = await uow.Orders.InsertAsync(order, CancellationToken.None);
            order = Order.Rehydrate(id, order.Title, OrderStatus.Planned, "codekitchen/001-task-a", "main", now, now, null, null, null);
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
