using MetaMorphAPI.Enums;
using MetaMorphAPI.Services;

namespace Tests;

public class SkyboxSourcePolicyTests
{
    private readonly SkyboxSourcePolicy _policy = new(["https://worlds.example.org/contents/"]);

    [TestCase("https://worlds.example.org/contents/bafysky")]
    [TestCase("https://WORLDS.example.org/contents/bafysky")]
    [TestCase("https://worlds.example.org:443/contents/bafysky")]
    public void Resolve_SkyboxForAnAllowedSource_KeepsSkybox(string url)
    {
        Assert.That(_policy.Resolve(url, ImageFormat.UASTC_SKYBOX), Is.EqualTo(ImageFormat.UASTC_SKYBOX));
    }

    [TestCase("https://example.com/sky.jpg")]
    [TestCase("http://worlds.example.org/contents/bafysky")]
    [TestCase("https://worlds.example.org/other/bafysky")]
    [TestCase("https://worlds.example.org/contents/../other/bafysky")]
    [TestCase("https://worlds.example.org/contents/%2e%2e/other/bafysky")]
    [TestCase("https://worlds.example.org/contents/%2E%2E%2Fother/bafysky")]
    [TestCase("https://worlds.example.org/contents/..%2Fother/bafysky")]
    [TestCase("https://worlds.example.org/contents\\..\\other/bafysky")]
    [TestCase("https://worlds.example.org.evil.example/contents/bafysky")]
    [TestCase("https://evil.example/https://worlds.example.org/contents/bafysky")]
    [TestCase("https://worlds.example.org@evil.example/contents/bafysky")]
    [TestCase("https://user@worlds.example.org/contents/bafysky")]
    [TestCase("https://worlds.example.org:8443/contents/bafysky")]
    [TestCase("https://worlds.example.org/contents/bafysky?v=1")]
    [TestCase("https://worlds.example.org/contents/bafysky#a")]
    [TestCase("https://worlds.example.org/contents/bafysky/more")]
    [TestCase("https://worlds.example.org/contents/")]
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
