namespace CodeKitchen.FE.State;

internal static class KitchenErrorFormatter
{
    public static string Format(KitchenError error)
    {
        var lines = new List<string>(3) { error.Message };
        if (!string.IsNullOrWhiteSpace(error.Detail))
        {
            lines.Add(error.Detail);
        }

        if (!string.IsNullOrWhiteSpace(error.Hint))
        {
            lines.Add(error.Hint);
        }

        return string.Join(Environment.NewLine, lines);
    }
}
