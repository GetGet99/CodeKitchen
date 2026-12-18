namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Benches" Description="Bench health, capacity, rows across every state and health, and the order link." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="BenchHealthLabel — every health" />
                <BenchHealthLabel Health=`BenchHealth.Ok` />
                <BenchHealthLabel Health=`BenchHealth.Dirty` />
                <BenchHealthLabel Health=`BenchHealth.Missing` />
                <BenchHealthLabel Health=`BenchHealth.Broken` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="CapacitySummary — below warning, at warning, at maximum" />
                foreach (var capacity in `Capacities`; `capacity.OwnedBenches`) {
                    <CapacitySummary Capacity=`capacity` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="BenchRow — every state crossed with every health" />
                foreach (var bench in `BenchRows`; `bench.Number`) {
                    <BenchRow Bench=`bench`
                              OpenOrderRequested+=`OnOpenOrderAsync`
                              RecheckRequested+=`OnRecheckAsync`
                              WorkspaceRequested+=`OnWorkspaceAsync`
                              RemoveRequested+=`OnRemoveAsync`
                              ReleaseOwnershipRequested+=`OnReleaseAsync` />
                }
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class BenchesSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;

    private readonly IReadOnlyList<BenchInfo> BenchRows = GallerySampleData.Benches();
    private readonly IReadOnlyList<KitchenCapacity> Capacities = GallerySampleData.Capacities();

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private Task OnOpenOrderAsync(long number)
    {
        log.Add($"Benches.OpenOrderRequested #{number:D3}");
        return Task.CompletedTask;
    }

    private Task OnRecheckAsync(long number)
    {
        log.Add($"Benches.RecheckRequested {number:D2}");
        return Task.CompletedTask;
    }

    private Task OnWorkspaceAsync(BenchRef bench, WorkspaceTarget target)
    {
        log.Add($"Benches.WorkspaceRequested bench {bench.Number:D2} {target}");
        return Task.CompletedTask;
    }

    private Task OnRemoveAsync(BenchInfo bench)
    {
        log.Add($"Benches.RemoveRequested {bench.Number:D2}");
        return Task.CompletedTask;
    }

    private Task OnReleaseAsync(long number)
    {
        log.Add($"Benches.ReleaseOwnershipRequested {number:D2}");
        return Task.CompletedTask;
    }
}
