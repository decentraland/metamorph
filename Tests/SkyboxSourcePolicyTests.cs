using MetaMorphAPI.Enums;
using MetaMorphAPI.Services;

namespace Tests;

public class SkyboxSourcePolicyTests
{
    private readonly SkyboxSourcePolicy _policy = new(["https://worlds.example.org/contents/"]);

    [TestCase("https://worlds.example.org/contents/bafy-sky")]
    [TestCase("https://WORLDS.example.org/contents/bafy-sky")]
    [TestCase("https://worlds.example.org:443/contents/bafy-sky")]
    [TestCase("https://worlds.example.org/contents/bafy-sky?v=1")]
    public void Resolve_SkyboxForAnAllowedSource_KeepsSkybox(string url)
    {
        Assert.That(_policy.Resolve(url, ImageFormat.UASTC_SKYBOX), Is.EqualTo(ImageFormat.UASTC_SKYBOX));
    }

    [TestCase("https://example.com/sky.jpg")]
    [TestCase("http://worlds.example.org/contents/bafy-sky")]
    [TestCase("https://worlds.example.org/other/bafy-sky")]
    [TestCase("https://worlds.example.org/contents/../other/bafy-sky")]
    [TestCase("https://worlds.example.org.evil.example/contents/bafy-sky")]
    [TestCase("https://evil.example/https://worlds.example.org/contents/bafy-sky")]
    [TestCase("https://worlds.example.org@evil.example/contents/bafy-sky")]
    [TestCase("https://user@worlds.example.org/contents/bafy-sky")]
    [TestCase("https://worlds.example.org:8443/contents/bafy-sky")]
    [TestCase("not a url")]
    public void Resolve_SkyboxForAnotherSource_FallsBackToUastc(string url)
    {
        Assert.That(_policy.Resolve(url, ImageFormat.UASTC_SKYBOX), Is.EqualTo(ImageFormat.UASTC));
    }

    [TestCase(ImageFormat.UASTC)]
    [TestCase(ImageFormat.ASTC)]
    [TestCase(ImageFormat.ASTC_HIGH)]
    [TestCase(ImageFormat.PNG)]
    public void Resolve_OtherFormats_AreKeptForAnySource(ImageFormat format)
    {
        Assert.That(_policy.Resolve("https://example.com/image.png", format), Is.EqualTo(format));
    }
}
