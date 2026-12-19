namespace CodeKitchen.FE.Gallery;

public enum GallerySectionId
{
    Overview,
    Foundations,
    Shared,
    Controls,
    Orders,
    Benches,
    Chat,
    Terminals,
    Forms,
    Feedback
}

public sealed record GalleryLaunchOptions(
    bool IsGallery,
    GallerySectionId Section,
    string? UnknownSection)
{
    public static GalleryLaunchOptions Disabled { get; } = new(false, GallerySectionId.Overview, null);

    private static readonly string[] DisableValues = ["0", "false", "no", "off"];
    private static readonly string[] EnableValues = ["1", "true", "yes", "on"];

    public static GalleryLaunchOptions Parse(IReadOnlyList<string> args, string? environmentValue)
    {
        var cliPresent = false;
        var cliDisables = false;
        string? cliToken = null;
        var cliHasToken = false;

        if (args is not null)
        {
            for (var index = 0; index < args.Count; index++)
            {
                var arg = args[index];
                if (arg is null)
                {
                    continue;
                }

                if (string.Equals(arg, "--gallery", StringComparison.OrdinalIgnoreCase))
                {
                    cliPresent = true;
                    cliDisables = false;
                    cliToken = null;
                    cliHasToken = false;
                    if (index + 1 < args.Count
                        && args[index + 1] is { } next
                        && !next.StartsWith('-'))
                    {
                        cliToken = next;
                        cliHasToken = true;
                        index++;
                    }
                }
                else if (arg.StartsWith("--gallery=", StringComparison.OrdinalIgnoreCase))
                {
                    cliPresent = true;
                    cliToken = arg["--gallery=".Length..];
                    cliHasToken = cliToken.Length > 0;
                    cliDisables = false;
                }
            }
        }

        var envToken = environmentValue?.Trim();
        var envDisables = envToken is null || envToken.Length == 0 || IsDisableValue(envToken);
        var envHasToken = !envDisables && envToken is { Length: > 0 };
        var envIsSectionOrUnknown = envHasToken && !IsEnableValue(envToken!);
        var envSection = envIsSectionOrUnknown ? ParseSectionValue(envToken!) : null;
        var envUnknown = envIsSectionOrUnknown && envSection is null ? envToken : null;

        string? cliSectionToken = null;
        if (cliHasToken && cliToken is not null)
        {
            var trimmed = cliToken.Trim();
            if (trimmed.Length == 0)
            {
                cliHasToken = false;
            }
            else if (IsDisableValue(trimmed))
            {
                cliDisables = true;
            }
            else if (!IsEnableValue(trimmed))
            {
                cliSectionToken = trimmed;
            }
        }

        if (cliDisables)
        {
            return Disabled;
        }

        var isGallery = cliPresent || envHasToken;
        if (!isGallery)
        {
            return Disabled;
        }

        if (cliSectionToken is not null)
        {
            return ParseSectionValue(cliSectionToken) is { } section
                ? new GalleryLaunchOptions(true, section, null)
                : new GalleryLaunchOptions(true, GallerySectionId.Overview, cliSectionToken);
        }

        if (envSection is { } envSectionValue)
        {
            return new GalleryLaunchOptions(true, envSectionValue, null);
        }

        if (envUnknown is not null)
        {
            return new GalleryLaunchOptions(true, GallerySectionId.Overview, envUnknown);
        }

        return new GalleryLaunchOptions(true, GallerySectionId.Overview, null);
    }

    private static GallerySectionId? ParseSectionValue(string token) => token.Trim().ToLowerInvariant() switch
    {
        "overview" => GallerySectionId.Overview,
        "foundations" => GallerySectionId.Foundations,
        "shared" => GallerySectionId.Shared,
        "controls" => GallerySectionId.Controls,
        "orders" => GallerySectionId.Orders,
        "benches" => GallerySectionId.Benches,
        "chat" => GallerySectionId.Chat,
        "terminals" => GallerySectionId.Terminals,
        "forms" => GallerySectionId.Forms,
        "feedback" => GallerySectionId.Feedback,
        _ => null
    };

    private static bool IsDisableValue(string token) =>
        DisableValues.Contains(token.Trim(), StringComparer.OrdinalIgnoreCase);

    private static bool IsEnableValue(string token) =>
        EnableValues.Contains(token.Trim(), StringComparer.OrdinalIgnoreCase);
}
