namespace CodeKitchen.FE.Features.Benches.Components;

[QuickMarkup("""
    required BenchHealth Health;
    <root>
        <StatusLabel Label=`HealthText(Health)` Tone=`HealthTone(Health)`
                     Icon=`HealthIcon(Health)` />
    </root>
    """)]
public sealed partial class BenchHealthLabel : IQuickMarkupComponent<UIElement>
{
    private static string HealthText(BenchHealth health) => health switch
    {
        BenchHealth.Ok => "Healthy",
        BenchHealth.Dirty => "Needs attention",
        BenchHealth.Missing => "Missing",
        BenchHealth.Broken => "Broken",
        _ => "Unknown"
    };

    private static StatusTone HealthTone(BenchHealth health) => health switch
    {
        BenchHealth.Ok => StatusTone.Success,
        BenchHealth.Dirty => StatusTone.Caution,
        BenchHealth.Missing or BenchHealth.Broken => StatusTone.Critical,
        _ => StatusTone.Neutral
    };

    private static Symbol HealthIcon(BenchHealth health) => health switch
    {
        BenchHealth.Ok => Symbol.CheckMark,
        BenchHealth.Dirty => Symbol.Important,
        BenchHealth.Missing => Symbol.Cancel,
        BenchHealth.Broken => Symbol.Repair,
        _ => Symbol.Help
    };
}
