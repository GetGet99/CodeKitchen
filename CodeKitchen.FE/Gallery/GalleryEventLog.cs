namespace CodeKitchen.FE.Gallery;

[QuickRefs("""
    `IReadOnlyList<string>` Entries = `Array.Empty<string>()`;
    """)]
public partial class GalleryEventLog
{
    private const int MaxEntries = 100;

    public void Add(string entry)
    {
        var next = new List<string>(MaxEntries) { entry };
        next.AddRange(Entries.Take(MaxEntries - 1));
        Entries = next;
    }

    public void Clear() => Entries = Array.Empty<string>();
}
