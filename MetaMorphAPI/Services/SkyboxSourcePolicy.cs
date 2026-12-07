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
    /// <see cref="ImageFormat.UASTC_SKYBOX"/> is requested for a source outside the allowed prefixes.
    /// </summary>
    public ImageFormat Resolve(string url, ImageFormat requested) =>
        requested == ImageFormat.UASTC_SKYBOX && !IsAllowedSource(url) ? ImageFormat.UASTC : requested;

    private bool IsAllowedSource(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0)
            return false;

        // Compared in the form the URI parser normalized: lower-case host, dot segments resolved.
        var source = $"https://{uri.Host}{uri.AbsolutePath}";

        foreach (var prefix in _allowedUrlPrefixes)
            if (source.StartsWith(prefix, StringComparison.Ordinal))
                return true;

        return false;
    }
}
