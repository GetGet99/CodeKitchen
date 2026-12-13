namespace CodeKitchen.FE.Features.Benches.Components;

[QuickMarkup("""
    required KitchenCapacity Capacity;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                    VerticalAlignment=Center>
            <TextBlock Text=`$"{Capacity.AvailableBenches} available · {Capacity.OwnedBenches} owned"` />
            <TextBlock Text=`$"Warning at {Capacity.WarningLimit}"` />
            <StatusLabel Label=`CapacityText(Capacity)` Tone=`CapacityTone(Capacity)`
                         Icon=`CapacityIcon(Capacity)` />
        </StackPanel>
    </root>
    """)]
public sealed partial class CapacitySummary : IQuickMarkupComponent<UIElement>
{
    private static string CapacityText(KitchenCapacity capacity) =>
        $"{capacity.OwnedBenches} / {capacity.MaxLimit} benches";

    private static StatusTone CapacityTone(KitchenCapacity capacity) =>
        capacity.OwnedBenches >= capacity.MaxLimit
            ? StatusTone.Critical
            : capacity.OwnedBenches >= capacity.WarningLimit
                ? StatusTone.Caution
                : StatusTone.Neutral;

    private static Symbol CapacityIcon(KitchenCapacity capacity) =>
        capacity.OwnedBenches >= capacity.WarningLimit ? Symbol.Important : Symbol.Accept;
}
