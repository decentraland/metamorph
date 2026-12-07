using MetaMorphAPI.Services;
using MetaMorphAPI.Utils;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Sentry: read from configuration & env vars SENTRY_DSN
if (builder.Environment.IsProduction())
{
    builder.WebHost.UseSentry();
}

builder.SetupHttpClient();

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("https://decentraland.org", "https://*.decentraland.org")
              .SetIsOriginAllowedToAllowWildcardSubdomains()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Configure logging
builder.SetupSerilog();

// Add controllers and a health check
builder.SetupHealthChecks();
builder.Services.AddControllers();

// Configure a local worker if required
var localWorker = builder.GetRequiredConfig<bool>("MetaMorph:LocalWorker");
Log.Information("Using local worker: {LocalWorker}", localWorker);
if (localWorker)
{
    builder.SetupConverter();
}

// Configure storage/cache based on configuration
var localCache = builder.GetRequiredConfig<bool>("MetaMorph:LocalCache");
Log.Information("Using local cache: {LocalCache}", localCache);
if (localCache)
{
    Log.Warning("Local cache mode does not handle concurrent requests for the same URL well.");
    builder.SetupLocalCache();
}
else
{
    builder.SetupRemoteCache(localWorker ||
                             builder.Environment.IsDevelopment(), true); // With local worker we need to setup S3
}

// Setup ConversionStatusService (needed for wait parameter support)
// Must be after cache setup as it depends on ICacheService
builder.SetupConversionStatusService();

// Which sources may use the larger sky format
builder.Services.AddSingleton(new SkyboxSourcePolicy(builder.GetRequiredConfig<string[]>("MetaMorph:SkyboxSourceUrlPrefixes")));

var app = builder.Build();

// Configure static files for serving content
if (localCache)
{
    app.SetupStaticFiles();
}

// Configure LocalStack for development environment
if (!localCache && app.Environment.IsDevelopment())
{
    await app.SetupLocalInfrastructureAsync(builder);
}

// Metrics
app.SetupMetrics();

// CORS
app.UseCors();

// Map API controllers
app.MapControllers();

// For the load balancer
app.SetupHealthCheck();

app.Run();