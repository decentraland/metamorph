using MetaMorphAPI.Enums;
using MetaMorphAPI.Services.Cache;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

public class LocalCacheServiceTests
{
    private const string HASH = "test-hash";

    private string _storagePath = null!;
    private LocalCacheService _service = null!;

    [SetUp]
    public void Setup()
    {
        _storagePath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_storagePath);
        _service = new LocalCacheService(_storagePath, NullLogger<LocalCacheService>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_storagePath, true);
    }

    [Test]
    public async Task TryFetchURL_WithTheRequestedImageFormatStored_ReturnsIt()
    {
        await StoreAs(ImageFormat.PNG.ToString());

        var result = await _service.TryFetchURL(HASH, null, ImageFormat.PNG, VideoFormat.MP4, false);

        Assert.That(result?.URL, Is.EqualTo($"/converted/{HASH}.PNG"));
    }

    [Test]
    public async Task TryFetchURL_WithOnlyAnotherImageFormatStored_ReturnsNull()
    {
        await StoreAs(ImageFormat.UASTC.ToString());

        var result = await _service.TryFetchURL(HASH, null, ImageFormat.PNG, VideoFormat.MP4, false);

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task TryFetchURL_WithTheRequestedVideoFormatStored_ReturnsIt()
    {
        await StoreAs(VideoFormat.MP4.ToString());

        var result = await _service.TryFetchURL(HASH, null, ImageFormat.PNG, VideoFormat.MP4, false);

        Assert.That(result?.URL, Is.EqualTo($"/converted/{HASH}.MP4"));
    }

    private async Task StoreAs(string format)
    {
        var sourcePath = Path.Combine(_storagePath, "source");
        await File.WriteAllTextAsync(sourcePath, "content");
        await _service.Store(HASH, format, MediaType.Image, null, null, sourcePath);
    }
}
