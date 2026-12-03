namespace MetaMorphAPI.Enums;

/// <summary>
/// Compression formats available when converting to a KTX2.
/// </summary>
// ReSharper disable InconsistentNaming
public enum ImageFormat
{
    UASTC,
    ASTC,
    ASTC_HIGH,

    /// <summary>
    /// UASTC for equirectangular sky images: the source is kept up to 4096x2048 instead of 1024x1024.
    /// </summary>
    UASTC_SKYBOX,

    /// <summary>
    /// A PNG resized to the standard limit, with no block compression and no mip chain. Meant for data
    /// textures such as low-contrast normal maps, where 4x4 block compression leaves visible steps.
    /// The result is 8 bits per channel, and metadata is stripped from it: color profiles and the EXIF
    /// orientation go too, so a wide-gamut or rotated photo can look different from its source.
    /// </summary>
    PNG
}