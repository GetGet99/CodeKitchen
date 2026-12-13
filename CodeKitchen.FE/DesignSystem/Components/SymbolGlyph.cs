namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    required Symbol Symbol;
    required double FontSize;
    <FontIcon Glyph=`((char)Symbol).ToString()` FontSize=`FontSize` />
    """)]
public sealed partial class SymbolGlyph : IQuickMarkupComponent<FontIcon>;
