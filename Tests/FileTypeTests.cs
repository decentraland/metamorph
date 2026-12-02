using ImageMagick;
using MetaMorphAPI.Enums;
using MetaMorphAPI.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

public class FileTypeTests
{
    private ConverterService _converterService;
    private string _outputDirectory;

    [SetUp]
    public void Setup()
    {
        _outputDirectory = Path.Combine(Directory.GetCurrentDirectory(), "output");
        Directory.CreateDirectory(_outputDirectory);
        _converterService = new ConverterService(_outputDirectory, new FileAnalyzerService(),
            NullLogger<ConverterService>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_outputDirectory, true);
    }

    [Test]
    public async Task TestGif()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.gif"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestJpeg()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.jpeg"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestJpg()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.jpg"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestPng()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.png"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestSvg()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.svg"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestWebP()
    {
        var outputPath =
            await _converterService.Convert(GetImagePath("test.webp"), "testhash", ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestWebPAnimated()
    {
        var outputPath = await _converterService.Convert(GetImagePath("test_animated.webp"), "testhash",
            ImageFormat.UASTC, VideoFormat.MP4);
        Assert.That(File.Exists(outputPath.path), Is.True);
    }

    [Test]
    public async Task TestPngFormatReturnsAResizedPng()
    {
        var inputPath = WriteSolidImage("large_square.png", 2048, 2048);

        var output = await _converterService.Convert(inputPath, "testhash", ImageFormat.PNG, VideoFormat.MP4);

        Assert.That(Path.GetExtension(output.path), Is.EqualTo(".png"));
        Assert.That(output.format, Is.EqualTo(nameof(ImageFormat.PNG)));

        using var image = new MagickImage(output.path);
        Assert.That(image.Format, Is.EqualTo(MagickFormat.Png));
        Assert.That((image.Width, image.Height), Is.EqualTo((1024u, 1024u)));
    }

    [Test]
    public async Task TestUastcSkyboxKeepsUpTo4096By2048()
    {
        var inputPath = WriteSolidImage("large_sky.png", 6000, 3000);

        var output = await _converterService.Convert(inputPath, "testhash", ImageFormat.UASTC_SKYBOX, VideoFormat.MP4);

        Assert.That(ReadKtx2Size(output.path), Is.EqualTo((4096u, 2048u)));
    }

    [Test]
    public async Task TestUastcStillLimitsTo1024()
    {
        var inputPath = WriteSolidImage("large_sky_default.png", 6000, 3000);

        var output = await _converterService.Convert(inputPath, "testhash", ImageFormat.UASTC, VideoFormat.MP4);

        Assert.That(ReadKtx2Size(output.path), Is.EqualTo((1024u, 512u)));
    }

    private string WriteSolidImage(string fileName, uint width, uint height)
    {
        var path = Path.Combine(_outputDirectory, fileName);
        using var image = new MagickImage(new MagickColor("#8080ff"), width, height);
        image.Write(path, MagickFormat.Png);
        return path;
    }

    // KTX2 header: 12 byte identifier, vkFormat, typeSize, then pixelWidth and pixelHeight (little endian)
    private static (uint width, uint height) ReadKtx2Size(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        reader.BaseStream.Seek(20, SeekOrigin.Begin);
        return (reader.ReadUInt32(), reader.ReadUInt32());
    }

    private static string GetImagePath(string fileName) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Assets", "types", fileName);
}