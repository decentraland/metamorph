using MetaMorphAPI.Enums;

namespace MetaMorphAPI.Services;

/// <summary>
/// Decides which sources may use <see cref="ImageFormat.UASTC_SKYBOX"/>. That format costs several times
/// the work and storage of the standard one, so it is kept for the sources it was made for.
/// </summary>
public class SkyboxSourcePolicy(IEnumerable<string> allowedUrlPrefixes)
{
    private readonly string[] _allowedUrlPrefixes = allowedUrlPrefixes.ToArray();

    /// <summary>
    /// Returns the format to convert to: the requested one, or <see cref="ImageFormat.UASTC"/> when
    /// <see cref="ImageFormat.UASTC_SKYBOX"/> is requested for a source that is not a content id directly under
    /// one of the allowed prefixes.
    /// </summary>
    public ImageFormat Resolve(string url, ImageFormat requested) =>
        requested == ImageFormat.UASTC_SKYBOX && !IsAllowedSource(url) ? ImageFormat.UASTC : requested;

    private bool IsAllowedSource(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0)
            return false;

        // Compared in the form the URI parser normalized: lower-case host, dot segments resolved.
        var source = $"https://{uri.Host}{uri.AbsolutePath}";

        foreach (var prefix in _allowedUrlPrefixes)
            if (source.StartsWith(prefix, StringComparison.Ordinal) && IsContentId(source.AsSpan(prefix.Length)))
                return true;

        return false;
    }

    /// <summary>
    /// What follows the prefix has to be a single content id: letters and digits only. That leaves no room for
    /// further path segments, encoded separators, or variations of one file's address.
    /// </summary>
    private static bool IsContentId(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
            return false;

        foreach (var c in value)
            if (!char.IsAsciiLetterOrDigit(c))
                return false;

        return true;
    }
}
