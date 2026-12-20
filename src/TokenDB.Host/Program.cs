using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TokenDB.Adapters.Abstractions;
using TokenDB.Adapters.SqlServer;
using TokenDB.Adapters.MariaDb;
using TokenDB.Adapters.Oracle;
using TokenDB.Application;
using TokenDB.Host;
using TokenDB.Infrastructure;
using TokenDB.Tokenization;
using TokenDB.Domain;

// Memuat katalog, mendaftarkan layanan, lalu menjalankan MCP melalui stdin/stdout.
// Contoh: jika path katalog belum diatur, list_sources mengembalikan daftar kosong.
try
{
    var catalog = JsonCatalog.Load(Environment.GetEnvironmentVariable("TOKENDB_CATALOG_PATH"));
    var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
    builder.Logging.ClearProviders();
    builder.Services.AddSingleton(catalog);
    builder.Services.AddSingleton<IConnectionSecrets, EnvironmentConnectionSecrets>();
    builder.Services.AddSingleton<IDatabaseAdapter, SqlServerAdapter>();
    builder.Services.AddSingleton<IDatabaseAdapter, MariaDbAdapter>();
    builder.Services.AddSingleton<IDatabaseAdapter, OracleAdapter>();
    builder.Services.AddSingleton<IAdapterRegistry, AdapterRegistry>();
    builder.Services.AddScoped<IDiscoveryService, DiscoveryService>();
    builder.Services.AddScoped<IQueryService, QueryService>();
    builder.Services.AddSingleton<IQueryAuditSink, StderrQueryAuditSink>();
    builder.Services.AddSingleton<IQueryAdmission, QueryAdmission>();
    builder.Services.AddSingleton(new AnalysisAccess("local-stdio", "local", catalog.Sources.Select(s => s.Id).ToArray(), catalog.PolicyVersion));
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton(new TokenStoreLimits());
    builder.Services.AddSingleton<InMemoryTokenStore>();
    // Kedua kontrak memakai store yang sama. Contoh: tokenisasi melihat scope yang baru dibuat oleh layanan scope.
    builder.Services.AddSingleton<IAnalysisScopeService>(services => services.GetRequiredService<InMemoryTokenStore>());
    builder.Services.AddSingleton<ITokenizationService>(services => services.GetRequiredService<InMemoryTokenStore>());
    builder.Services.AddMcpServer(options =>
        {
            options.ServerInfo = new() { Name = "TokenDB", Version = "0.1.0" };
        })
        .WithStdioServerTransport()
        .WithTools<DiscoveryTools>();

    using var host = builder.Build();
    _ = host.Services.GetRequiredService<IAdapterRegistry>();
    await host.RunAsync();
    return 0;
}
catch (Exception)
{
    await Console.Error.WriteLineAsync("TOKENDB_HOST_FAILED");
    return 1;
}
