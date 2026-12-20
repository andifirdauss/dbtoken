using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using TokenDB.Domain;

namespace TokenDB.Host;

internal static partial class HttpTransport
{
    /// <summary>Memasang listener HTTPS, validasi bearer, dan identitas per permintaan. Contoh: JWT tanpa tenant tidak memperoleh akses MCP.</summary>
    internal static void Configure(WebApplicationBuilder builder)
    {
        var endpoint = Environment.GetEnvironmentVariable("TOKENDB_HTTP_URL") ?? "https://localhost:8443";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            url.AbsolutePath != "/" || url.Query.Length != 0 || url.Fragment.Length != 0 || url.UserInfo.Length != 0)
            throw new InvalidOperationException("INVALID_HTTP_URL");
        var authority = Environment.GetEnvironmentVariable("TOKENDB_JWT_AUTHORITY");
        var audience = Environment.GetEnvironmentVariable("TOKENDB_JWT_AUDIENCE");
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var issuer) || issuer.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(audience)) throw new InvalidOperationException("INVALID_JWT_CONFIG");
        builder.WebHost.UseUrls(endpoint);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.Authority = authority;
            options.Audience = audience;
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
        });
        builder.Services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim("sub").RequireClaim("tenant_id").Build();
            options.AddPolicy("policy-admin", policy => policy.Combine(options.DefaultPolicy).RequireClaim("tokendb_admin", "true"));
        });
        builder.Services.AddScoped(GetAccess);
    }

    /// <summary>Menolak permintaan tanpa TLS sebelum autentikasi. Contoh: listener HTTP tambahan tidak bisa menyajikan /mcp.</summary>
    internal static Task RequireHttpsAsync(HttpContext context, RequestDelegate next)
    {
        if (context.Request.IsHttps) return next(context);
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return Task.CompletedTask;
    }

    /// <summary>Mengambil identitas tervalidasi dan mengiriskan klaim sumber dengan katalog. Contoh: tokendb_source=hr memberi akses hr saja.</summary>
    private static AnalysisAccess GetAccess(IServiceProvider services)
    {
        var principal = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
        var catalog = services.GetRequiredService<ApprovedCatalog>();
        if (principal?.Identity?.IsAuthenticated != true ||
            principal.FindFirst("sub")?.Value is not { Length: > 0 and <= 256 } subject ||
            principal.FindFirst("tenant_id")?.Value is not { Length: > 0 and <= 256 } tenant)
            return new AnalysisAccess("", "", [], catalog.PolicyVersion);

        var allowed = principal.FindAll("tokendb_source").Select(c => c.Value).ToHashSet(StringComparer.Ordinal);
        return new AnalysisAccess(subject, tenant, catalog.Sources.Select(s => s.Id).Where(allowed.Contains).ToArray(), catalog.PolicyVersion);
    }
}
