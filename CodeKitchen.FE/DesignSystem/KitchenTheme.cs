namespace CodeKitchen.FE.DesignSystem;

public sealed class KitchenTheme
{
    public static KitchenTheme Global { get; } = new(ThemeBrushes.Global);

    private readonly ThemeBrushes _brushes;

    private KitchenTheme(ThemeBrushes brushes)
    {
        _brushes = brushes;
    }

    public Reference<Brush?> PrimaryText => _brushes.PrimaryTextProp;
    public Reference<Brush?> SecondaryText => _brushes.SecondaryTextProp;
    public Reference<Brush?> Accent => _brushes.AccentProp;
    public Reference<Brush?> Divider => _brushes.DividerStrokeProp;
    public Reference<Brush?> InformationSurface => _brushes.CardBackgroundProp;
    public Reference<Brush?> Success => _brushes.SystemSuccessProp;
    public Reference<Brush?> Caution => _brushes.SystemCautionProp;
    public Reference<Brush?> Attention => _brushes.SystemAttentionProp;
    public Reference<Brush?> Critical => _brushes.SystemCriticalProp;
    public Reference<Brush?> SuccessSurface => _brushes.SystemSuccessBackgroundProp;
    public Reference<Brush?> AttentionSurface => _brushes.SystemAttentionBackgroundProp;
    public Reference<Brush?> CriticalSurface => _brushes.SystemCriticalBackgroundProp;
    public Reference<Brush?> InformationStroke => _brushes.CardStrokeProp;

}
