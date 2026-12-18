namespace CodeKitchen.FE.DesignSystem;

public static class KitchenMetrics
{
    public const double InlineGap = 4;
    public const double IconTextGap = 8;
    public const double CompactGap = 8;
    public const double CompactIconSize = 16;
    public const double ControlGap = 12;
    public const double CardInset = 16;
    public const double OrderCardGap = 16;
    public const double SectionGap = 24;
    public const double PageInset = 24;
    public const double LargeSectionGap = 32;
    public const double PageTitleSize = 28;
    public const double SectionTitleSize = 18;
    public const double ContentMaxWidth = 720;
    public const double ChatContentMaxWidth = 720;
    public const double FormFieldWidth = 220;
    public const double OrderCardMinWidth = 280;
    public const double OrderCardMaxWidth = 440;
    public static CornerRadius InformationCornerRadius => new(8);
    public static Thickness IconActionPadding => new(5, 5, 5, 5);
    public const double ProgressIndicatorSize = 20;
    public const double LoadingIndicatorSize = 24;

    public static Thickness PageInsets => new(PageInset, PageInset, PageInset, PageInset);
    public static Thickness CardInsets => new(CardInset, CardInset, CardInset, CardInset);
}
