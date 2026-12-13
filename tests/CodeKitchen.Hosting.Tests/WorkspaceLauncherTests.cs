using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Hosting;
using CodeKitchen.Platform;
using Xunit;

namespace CodeKitchen.Hosting.Tests;

public sealed class WorkspaceLauncherTests
{
    [Fact]
    public async Task OpenTerminal_UsesConfiguredCommandAndBenchDirectory()
    {
        var starter = new FakeProcessStarter();
        var settings = new FakeAppSettingsApi(new AppSettings(null, "my-terminal"));
        var launcher = new WorkspaceLauncher(starter, settings);

        var result = await launcher.OpenAsync("/benches/bench-001", WorkspaceTarget.Terminal, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new ProcessStartRequest("my-terminal", [], "/benches/bench-001"),
            starter.Request);
    }

    [Fact]
    public async Task OpenTerminal_WhenStartFails_ReturnsSettingsHint()
    {
        var starter = new FakeProcessStarter
        {
            StartException = new InvalidOperationException("Terminal process could not start.")
        };
        var settings = new FakeAppSettingsApi(new AppSettings(null, "missing-terminal"));
        var launcher = new WorkspaceLauncher(starter, settings);

        var result = await launcher.OpenAsync("/benches/bench-001", WorkspaceTarget.Terminal, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Could not launch the configured terminal.", result.Error!.Message);
        Assert.Equal("Check the terminal command in Settings.", result.Error.Hint);
    }

    private sealed class FakeProcessStarter : IProcessStarter
    {
        public ProcessStartRequest? Request { get; private set; }

        public Exception? StartException { get; init; }

        public void Start(ProcessStartRequest request)
        {
            Request = request;
            if (StartException is not null)
            {
                throw StartException;
            }
        }
    }

    private sealed class FakeAppSettingsApi(AppSettings settings) : IAppSettingsApi
    {
        public Task<Result<AppSettings>> GetAsync(CancellationToken ct) =>
            Task.FromResult(Result<AppSettings>.Ok(settings));

        public Task<Result> SaveAsync(AppSettings updatedSettings, CancellationToken ct) =>
            Task.FromResult(Result.Ok());
    }
}
