using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using TokenDB.Adapters.Abstractions;
using TokenDB.Adapters.MariaDb;
using TokenDB.Adapters.Oracle;
using TokenDB.Adapters.SqlServer;
using TokenDB.Infrastructure;

namespace TokenDB.Host;

internal static partial class SetupDashboard
{
    /// <summary>Memulai wizard pada port loopback acak dan membuka browser. Contoh: --no-browser hanya mencetak URL setup.</summary>
    internal static async Task<int> RunAsync(bool openBrowser)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<IConnectionSecrets, EnvironmentConnectionSecrets>();
        builder.Services.AddSingleton<IDatabaseAdapter, SqlServerAdapter>();
        builder.Services.AddSingleton<IDatabaseAdapter, MariaDbAdapter>();
        builder.Services.AddSingleton<IDatabaseAdapter, OracleAdapter>();
        builder.Services.AddSingleton<ISchemaInventory, DatabaseSchemaInventory>();
        builder.Services.AddHttpClient<IAiMaskingAdvisor, AiMaskingAdvisor>().ConfigurePrimaryHttpMessageHandler(() =>
            new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0);
            options.Limits.MaxRequestBodySize = MaxBodyBytes;
        });
        await using var app = builder.Build();
        app.Use(async (context, next) =>
        {
            if (!IPAddress.Loopback.Equals(context.Connection.LocalIpAddress) ||
                !IPAddress.Loopback.Equals(context.Connection.RemoteIpAddress) ||
                context.Request.Host.Host != "127.0.0.1" || context.Request.Host.Port != context.Connection.LocalPort)
            {
                context.Response.StatusCode = 400;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; connect-src 'self'; style-src 'self'; img-src data:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            if (context.Request.Path.StartsWithSegments("/api") && !string.Equals(context.Request.Headers["X-TokenDB-Setup"], key, StringComparison.Ordinal))
            {
                context.Response.StatusCode = 403;
                return;
            }
            await next(context);
        });
        app.MapGet("/", () => Asset("index.html", "text/html; charset=utf-8"));
        app.MapGet("/setup.js", () => Asset("setup.js", "text/javascript; charset=utf-8"));
        app.MapGet("/setup.css", () => Asset("setup.css", "text/css; charset=utf-8"));
        app.MapGet("/bootstrap.min.css", () => Asset("bootstrap.min.css", "text/css; charset=utf-8"));
        app.MapGet("/bootstrap-license.txt", () => Asset("bootstrap-license.txt", "text/plain; charset=utf-8"));
        app.MapGet("/api/catalog", ReadCatalog);
        app.MapPost("/api/catalog", SaveCatalogAsync);
        app.MapPost("/api/test", TestConnectionAsync);
        app.MapPost("/api/scan", ScanAsync);
        await app.StartAsync();
        var url = app.Urls.Single(address => address.StartsWith("http://127.0.0.1:", StringComparison.Ordinal)) + "/#" + key;
        Console.WriteLine($"TokenDB setup: {url}");
        if (openBrowser)
        {
            try { using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { Console.WriteLine("Open the setup URL in a browser."); }
        }
        await Microsoft.Extensions.Hosting.HostingAbstractionsHostExtensions.WaitForShutdownAsync(app);
        return 0;
    }
}
