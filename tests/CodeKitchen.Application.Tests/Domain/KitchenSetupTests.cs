using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Contracts.Kitchens;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class KitchenSetupTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-13T09:00:00Z");

    [Fact]
    public void New_UsesV0Defaults()
    {
        var setup = KitchenSetup.New(1, Now);
        Assert.Equal(15, setup.BenchWarningLimit);
        Assert.Equal(20, setup.BenchMaxLimit);
        Assert.Equal(string.Empty, setup.DefaultBaseRef);
        Assert.Null(setup.BenchRoot);
    }

    [Fact]
    public void Apply_UpdatesFields()
    {
        var setup = KitchenSetup.New(1, Now);
        var request = new SaveKitchenSetupRequest("main", "echo hi", 10, 12, "/tmp/benches");
        setup.Apply(request, Now.AddMinutes(1));

        Assert.Equal("main", setup.DefaultBaseRef);
        Assert.Equal("echo hi", setup.SetupScript);
        Assert.Equal(10, setup.BenchWarningLimit);
        Assert.Equal(12, setup.BenchMaxLimit);
        Assert.Equal("/tmp/benches", setup.BenchRoot);
        Assert.Equal(Now.AddMinutes(1), setup.UpdatedAt);
    }

    [Fact]
    public void Apply_NormalizesWhitespaceRef()
    {
        var setup = KitchenSetup.New(1, Now);
        setup.Apply(new SaveKitchenSetupRequest("  main  ", "", 15, 20, null), Now);
        Assert.Equal("main", setup.DefaultBaseRef);
    }
}
