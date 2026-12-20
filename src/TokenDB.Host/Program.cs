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
using Microsoft.AspNetCore.Builder;

// Memuat katalog, mendaftarkan layanan, lalu menjalankan MCP melalui stdin/stdout.
// Contoh: jika path katalog belum diatur, list_sources mengembalikan daftar kosong.
try
{
    if (args is ["--help"] or ["-h"])
    {
        Console.WriteLine("tokendb [--no-browser] | tokendb mcp\nDefault: setup dashboard. mcp: stdio gateway.");
        return 0;
    }
    if (args is not ([] or ["mcp"] or ["--no-browser"]))
    {
        await Console.Error.WriteLineAsync("Unknown command. Run tokendb --help.");
        return 2;
    }
    var configuredTransport = Environment.GetEnvironmentVariable("TOKENDB_TRANSPORT");
    var configuredCatalog = Environment.GetEnvironmentVariable("TOKENDB_CATALOG_PATH");
    if (args is ["--no-browser"] || (args.Length == 0 && configuredTransport is null && configuredCatalog is null))
        return await SetupDashboard.RunAsync(args.Length == 0);

    var catalog = JsonCatalog.Load(configuredCatalog ?? (args is ["mcp"] ? SetupDashboard.ExistingCatalogPath() : null));
    var transport = args is ["mcp"] ? "stdio" : configuredTransport ?? "stdio";
    if (transport is not ("stdio" or "http")) throw new InvalidOperationException("INVALID_TRANSPORT");
    var web = transport == "http" ? WebApplication.CreateBuilder() : null;
    IHostApplicationBuilder builder = web is null ? Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder() : web;
    builder.Logging.ClearProviders();
    builder.Services.AddSingleton(catalog);
    builder.Services.AddSingleton<IConnectionSecrets, EnvironmentConnectionSecrets>();
    builder.Services.AddSingleton<IDatabaseAdapter, SqlServerAdapter>();
    builder.Services.AddSingleton<IDatabaseAdapter, MariaDbAdapter>();
    builder.Services.AddSingleton<IDatabaseAdapter, OracleAdapter>();
    builder.Services.AddSingleton<IAdapterRegistry, AdapterRegistry>();
    builder.Services.AddScoped<IDiscoveryService, DiscoveryService>();
    builder.Services.AddScoped<IQueryService, QueryService>();
    builder.Services.AddSingleton<ISqlProjectionParser, SqlProjectionParser>();
    builder.Services.AddSingleton<IQueryAuditSink, StderrQueryAuditSink>();
    builder.Services.AddSingleton<IQueryAdmission, QueryAdmission>();
    if (web is null)
        builder.Services.AddSingleton(new AnalysisAccess("local-stdio", "local", catalog.Sources.Select(s => s.Id).ToArray(), catalog.PolicyVersion));
    else
        HttpTransport.Configure(web);
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton(new TokenStoreLimits());
    TokenStoreRegistration.Configure(builder.Services, web is not null);
    var mcp = builder.Services.AddMcpServer(options =>
        {
            options.ServerInfo = new() { Name = "TokenDB", Version = "0.1.0" };
        })
        .WithTools<DiscoveryTools>();

    if (web is not null)
    {
        mcp.WithHttpTransport(options => options.Stateless = true);
        await using var app = web.Build();
        _ = app.Services.GetRequiredService<IAdapterRegistry>();
        app.Use(HttpTransport.RequireHttpsAsync);
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapMcp("/mcp").RequireAuthorization();
        PolicyAdmin.Map(app);
        await app.RunAsync();
        return 0;
    }

    mcp.WithStdioServerTransport();

    using var host = ((HostApplicationBuilder)builder).Build();
    _ = host.Services.GetRequiredService<IAdapterRegistry>();
    await host.RunAsync();
    return 0;
}
catch (Exception)
{
    await Console.Error.WriteLineAsync("TOKENDB_HOST_FAILED");
    return 1;
}
