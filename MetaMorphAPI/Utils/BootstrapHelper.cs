using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Amazon.SQS;
using MetaMorphAPI.Services;
using MetaMorphAPI.Services.Cache;
using MetaMorphAPI.Services.Queue;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.StaticFiles;
using Prometheus;
using Serilog;
using StackExchange.Redis;

namespace MetaMorphAPI.Utils;

/// <summary>
/// Contains extension methods for configuring application services, logging, caching,
/// file handling, and setting up local or remote infrastructure within a .NET application.
/// </summary>
public static class BootstrapHelper
{
    private const string TEMP_DIRECTORY_NAME = "metamorph";
    private const string CONVERTED_DIRECTORY_NAME = "converted";
    private const string KTX2_MIME_TYPE = "image/ktx2";
    private const string MP4_MIME_TYPE = "video/mp4";

    /// <summary>
    /// Registers the default HttpClient with a short connection timeout so downloads from
    /// unreachable hosts fail fast at the connect phase, without shortening the overall
    /// transfer budget that large (but reachable) files may need.
    /// </summary>
    public static void SetupHttpClient(this IHostApplicationBuilder builder)
    {
        var connectTimeout = TimeSpan.FromSeconds(builder.GetRequiredConfig<int>("MetaMorph:ConnectTimeoutSeconds"));

        builder.Services.AddHttpClient();
        builder.Services.ConfigureHttpClientDefaults(b =>
            b.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectTimeout = connectTimeout
            }));
    }

    public static void SetupSerilog(this IHostApplicationBuilder builder)
    {
        // Bootstrap the static Serilog logger for use in Program.cs
        Log.Logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .CreateBootstrapLogger();
        // Used only after bootstrap
        builder.Services.AddSerilog((_, lc) => lc.ReadFrom.Configuration(builder.Configuration));
    }

    public static void SetupHealthChecks(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks();
    }

    public static void SetupConversionStatusService(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ConversionStatusService>(sp =>
            new ConversionStatusService(
                sp.GetRequiredService<ICacheService>(),
                TimeSpan.FromSeconds(builder.GetRequiredConfig<int>("MetaMorph:WaitTimeoutSeconds")),
                TimeSpan.FromMilliseconds(builder.GetRequiredConfig<int>("MetaMorph:WaitPoolIntervalMilliseconds")),
                sp.GetRequiredService<ILogger<ConversionStatusService>>()
            ));
    }

    public static void SetupConverter(this IHostApplicationBuilder builder)
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), TEMP_DIRECTORY_NAME);
        if (Directory.Exists(tempDirectory))
        {
            Directory.Delete(tempDirectory, true);
        }

        Directory.CreateDirectory(tempDirectory);

        builder.Services.AddSingleton<FileAnalyzerService>();

        builder.Services.AddSingleton<ConverterService>(sp =>
            new ConverterService(
                tempDirectory,
                sp.GetRequiredService<FileAnalyzerService>(),
                sp.GetRequiredService<ILogger<ConverterService>>()));

        builder.Services.AddSingleton<DownloadService>(sp =>
            new DownloadService(
                tempDirectory,
                sp.GetRequiredService<HttpClient>(),
                builder.GetRequiredConfig<int>("MetaMorph:MaxDownloadFileSizeMB") * 1024L * 1024L
            ));

        builder.Services.AddHostedService<ConversionBackgroundService>(sp =>
            new ConversionBackgroundService(
                sp.GetRequiredService<IConversionQueue>(),
                sp.GetRequiredService<ConverterService>(),
                sp.GetRequiredService<DownloadService>(),
                sp.GetRequiredService<ICacheService>(),
                sp.GetRequiredService<IHostHealthService>(),
                builder.GetRequiredConfig<int>("MetaMorph:ConcurrentConversions"),
                sp.GetRequiredService<ILogger<ConversionBackgroundService>>()
            ));
    }

    /// <summary>
    /// Registers the per-host circuit breaker. Redis-backed when available (shared across worker
    /// tasks), otherwise in-memory for single-process local mode.
    /// </summary>
    private static void RegisterHostHealth(IHostApplicationBuilder builder, bool redisBacked)
    {
        var threshold = builder.GetRequiredConfig<int>("MetaMorph:HostHealth:FailureThreshold");
        var window = TimeSpan.FromSeconds(builder.GetRequiredConfig<int>("MetaMorph:HostHealth:FailureWindowSeconds"));
        var cooldown = TimeSpan.FromSeconds(builder.GetRequiredConfig<int>("MetaMorph:HostHealth:CooldownSeconds"));

        if (redisBacked)
        {
            builder.Services.AddSingleton<IHostHealthService>(sp =>
                new RedisHostHealthService(
                    sp.GetRequiredService<IDatabase>(),
                    threshold, window, cooldown,
                    sp.GetRequiredService<ILogger<RedisHostHealthService>>()));
        }
        else
        {
            builder.Services.AddSingleton<IHostHealthService>(_ =>
                new InMemoryHostHealthService(threshold, window, cooldown));
        }
    }

    internal static void SetupLocalCache(this WebApplicationBuilder builder)
    {
        var webRoot = builder.Environment.WebRootPath
                      ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot");

        Directory.CreateDirectory(webRoot);

        var localConvertedDirectory = Path.Combine(webRoot, CONVERTED_DIRECTORY_NAME);

        Directory.CreateDirectory(localConvertedDirectory);

        builder.Services.AddSingleton<ICacheService, LocalCacheService>(sp =>
            new LocalCacheService(
                localConvertedDirectory,
                sp.GetRequiredService<ILogger<LocalCacheService>>()));

        builder.Services.AddSingleton<IConversionQueue, LocalConversionQueue>();

        RegisterHostHealth(builder, redisBacked: false);
    }

    public static void SetupRemoteCache(this IHostApplicationBuilder builder, bool setupS3, bool setupCdn)
    {
        builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());

        // Params
        var sqsQueueName = builder.GetRequiredConfig<string>("AWS:SQSQueueName");
        var redisConnectionString = builder.GetRequiredConfig<string>("Redis:ConnectionString");

        // Redis
        builder.Services.AddSingleton<IDatabase>(_ => ConnectionMultiplexer.Connect(redisConnectionString).GetDatabase());

        // Per-host circuit breaker (shared across worker tasks via Redis)
        RegisterHostHealth(builder, redisBacked: true);

        // SQS
        builder.Services.AddAWSService<IAmazonSQS>();
        builder.Services.AddSingleton<IConversionQueue>(sp =>
            new RemoteConversionQueue(
                sp.GetRequiredService<IAmazonSQS>(),
                sqsQueueName,
                sp.GetRequiredService<IDatabase>(),
                sp.GetRequiredService<ILogger<RemoteConversionQueue>>()));

        // S3
        if (setupS3)
        {
            builder.Services.AddAWSService<IAmazonS3>(builder.Configuration.GetAWSOptions());
        }

        // Cache refresh
        builder.Services.AddSingleton<CacheRefreshQueue>();
        builder.Services.AddHostedService<CacheRefreshBackgroundService>();

        // Register the RemoteCacheService
        builder.Services.AddSingleton<ICacheService>(sp =>
        {
            var s3TransferUtility = setupS3 ? new TransferUtility(sp.GetRequiredService<IAmazonS3>()) : null;
            var s3BucketName = setupS3 ? builder.GetRequiredConfig<string>("AWS:S3BucketName") : null;
            var cdnEndpoint = setupCdn ? builder.GetRequiredConfig<string>("MetaMorph:CDNEndpoint") : null;

            return new RemoteCacheService(
                s3TransferUtility,
                s3BucketName,
                cdnEndpoint,
                sp.GetRequiredService<IDatabase>(),
                sp.GetRequiredService<HttpClient>(),
                sp.GetRequiredService<CacheRefreshQueue>(),
                sp.GetRequiredService<ILogger<RemoteCacheService>>(),
                builder.GetRequiredConfig<int>("MetaMorph:MinMaxAgeMinutes")
            );
        });
    }

    public static void SetupStaticFiles(this WebApplication app)
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = new FileExtensionContentTypeProvider
            {
                Mappings =
                {
                    [".ktx2"] = KTX2_MIME_TYPE,
                    [".UASTC"] = KTX2_MIME_TYPE,
                    [".ASTC"] = KTX2_MIME_TYPE,
                    [".ASTC_HIGH"] = KTX2_MIME_TYPE,
                    [".UASTC_SKYBOX"] = KTX2_MIME_TYPE,
                    [".mp4"] = MP4_MIME_TYPE,
                    [".OGV"] = MP4_MIME_TYPE,
                    [".MP4"] = MP4_MIME_TYPE,
                }
            }
        });
    }

    public static async Task SetupLocalInfrastructureAsync(this WebApplication app, IHostApplicationBuilder builder)
    {
        using var scope = app.Services.CreateScope();

        if (builder.GetRequiredConfig<bool>("MetaMorph:StartLocalInfra"))
        {
            await LocalInfra.EnsureDockerRunningAsync();
            await LocalInfra.EnsureLocalStackRunningAsync();
            await LocalInfra.EnsureRedisRunningAsync();
        }

        await LocalInfra.SetupLocalStack(
            scope,
            builder.GetRequiredConfig<string>("AWS:S3BucketName"),
            builder.GetRequiredConfig<string>("AWS:SQSQueueName")
        );
    }

    public static void SetupMetrics(this WebApplication app)
    {
        var metricsToken = Environment.GetEnvironmentVariable("WKC_METRICS_BEARER_TOKEN");

        if (metricsToken != null)
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/metrics"))
                {
                    if (!context.Request.Headers.TryGetValue("Authorization", out var authHeader) ||
                        !authHeader.ToString().Equals($"Bearer {metricsToken}"))
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return;
                    }
                }

                await next(context);
            });
        }

        app.MapMetrics();
        app.UseHttpMetrics();
    }

    public static void SetupHealthCheck(this WebApplication app)
    {
        // Health endpoint for docker readiness check
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            // Don’t run any checks—just return Healthy
            Predicate = _ => false,

            ResponseWriter = async (context, _) =>
            {
                context.Response.ContentType = "text/plain";
                await context.Response.WriteAsync("OK");
            }
        });
    }

    public static T GetRequiredConfig<T>(this IHostApplicationBuilder builder, string key)
    {
        var section = builder.Configuration.GetSection(key);
        if (!section.Exists())
            throw new InvalidOperationException($"Missing required configuration: {key}");

        return section.Get<T>()!;
    }
}