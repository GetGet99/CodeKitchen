using System.Text;

namespace CodeKitchen.Application.Domain.Orders;

public static class OrderBranchName
{
    private const int MaxLength = 180;

    public static string Generate(long orderNumber, string title, Func<string, bool> branchExists)
    {
        var baseName = $"codekitchen/{orderNumber:D3}{Slug(title)}";
        if (!branchExists(baseName))
        {
            return baseName;
        }

        for (var suffix = 2; ; suffix++)
        {
            var candidate = $"{baseName}-{suffix}";
            if (!branchExists(candidate))
            {
                return candidate;
            }
        }
    }

    private static string Slug(string title)
    {
        var builder = new StringBuilder();
        var pendingDash = false;

        foreach (var token in title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (ContainsNonAscii(token))
            {
                continue;
            }

            var cleaned = new StringBuilder(token.Length);
            foreach (var character in token)
            {
                if (character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9')
                {
                    cleaned.Append(character);
                }
            }

            if (cleaned.Length == 0)
            {
                continue;
            }

            if (pendingDash && builder.Length > 0)
            {
                builder.Append('-');
            }

            builder.Append(cleaned.ToString().ToLowerInvariant());
            pendingDash = true;
        }

        var slug = builder.ToString().Trim('-');
        var maxSlugLength = MaxLength - "codekitchen/000-".Length;
        if (slug.Length > maxSlugLength)
        {
            slug = slug[..maxSlugLength].TrimEnd('-');
        }

        return slug.Length == 0 ? string.Empty : $"-{slug}";
    }

    private static bool ContainsNonAscii(string value)
    {
        foreach (var character in value)
        {
            if (character > 0x7F)
            {
                return true;
            }
        }

        return false;
    }
}
