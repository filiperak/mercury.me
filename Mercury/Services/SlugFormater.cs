using System.Text.RegularExpressions;

namespace Mercury.Services;

public static class SlugFormater
{
    private static readonly Regex SlugPattern = new(@"^[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string FormatSlug(string input)
    {
        if (!TryFormatSlug(input, out var slug))
        {
            throw new ArgumentException("Invalid Polymarket slug or URL.", nameof(input));
        }

        return slug;
    }

    public static bool TryFormatSlug(string? input, out string slug)
    {
        slug = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        input = input.Trim();

        if (LooksLikeUrl(input))
        {
            if (!input.Contains("://"))
            {
                input = $"https://{input}";
            }

            if (!Uri.TryCreate(input, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            {
                return false;
            }

            if (uri.Host != "polymarket.com" && uri.Host != "www.polymarket.com")
            {
                return false;
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length != 2)
            {
                return false;
            }

            if (segments[0] != "event" && segments[0] != "market" && segments[0] != "sports")
            {
                return false;
            }

            input = segments[1];
        }

        if (!SlugPattern.IsMatch(input))
        {
            return false;
        }

        slug = input.ToLowerInvariant();
        return true;
    }

    private static bool LooksLikeUrl(string input)
    {
        if (input.Contains("://"))
        {
            return true;
        }

        if (input.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (input.StartsWith("polymarket.com/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
