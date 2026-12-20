using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using TokenDB.Domain;
using TokenDB.Infrastructure;

namespace TokenDB.Host;

internal static partial class PolicyAdmin
{
    private const int MaxCatalogBytes = 64 * 1024;

    /// <summary>Memasang panel statis dan melindungi API dengan klaim admin. Contoh: klien MCP biasa mendapat 403 pada /admin/policy.</summary>
    internal static void Map(WebApplication app)
    {
        app.MapGet("/admin", Page);
        app.MapGet("/admin/panel.js", Script);
        app.MapGet("/admin/policy", Current).RequireAuthorization("policy-admin");
        app.MapPost("/admin/policy/validate", ValidateAsync).RequireAuthorization("policy-admin");
    }

    /// <summary>Menyajikan formulir statis tanpa data kebijakan. Contoh: operator memasukkan bearer sebelum melihat aturan aktif.</summary>
    private static IResult Page(HttpContext context)
    {
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'";
        context.Response.Headers.CacheControl = "no-store";
        return Results.Content("""
        <!doctype html><html lang="id"><meta charset="utf-8"><title>Administrasi TokenDB</title>
        <h1>Administrasi kebijakan TokenDB</h1>
        <p><label>Bearer admin <input id="bearer" type="password" autocomplete="off"></label></p>
        <p><button id="current">Lihat kebijakan aktif</button></p>
        <p><label>Rancangan JSON<br><textarea id="draft" rows="12" cols="80" spellcheck="false"></textarea></label></p>
        <p><button id="validate">Validasi rancangan</button></p>
        <p>Validasi tidak mengaktifkan rancangan. Terapkan perubahan lewat konfigurasi deployment.</p>
        <pre id="output" aria-live="polite"></pre><script src="/admin/panel.js" defer></script></html>
        """, "text/html; charset=utf-8");
    }

    /// <summary>Mengirim bearer hanya ke API satu origin dan menampilkan respons sebagai teks. Contoh: rancangan valid menghasilkan valid: true.</summary>
    private static IResult Script() => Results.Content("""
        const bearer = document.getElementById('bearer');
        const draft = document.getElementById('draft');
        const output = document.getElementById('output');
        // Reads or validates policy without browser storage. Example: a rejected request displays HTTP 403.
        async function send(validate) {
          try {
            const headers = {Authorization: 'Bearer ' + bearer.value.trim()};
            if (validate) headers['Content-Type'] = 'application/json';
            const response = await fetch(validate ? '/admin/policy/validate' : '/admin/policy', {
              method: validate ? 'POST' : 'GET', headers, cache: 'no-store', redirect: 'error',
              ...(validate ? {body: draft.value} : {})
            });
            output.textContent = 'HTTP ' + response.status + '\n' + await response.text();
          } catch { output.textContent = 'Permintaan gagal.'; }
        }
        document.getElementById('current').onclick = () => send(false);
        document.getElementById('validate').onclick = () => send(true);
        """, "text/javascript; charset=utf-8");

    /// <summary>Menyajikan metadata kebijakan tanpa referensi rahasia. Contoh: hr/employee menampilkan aturan nik, bukan connection string.</summary>
    private static IResult Current(ApprovedCatalog catalog, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Json(new
        {
            catalog.PolicyVersion,
            Sources = catalog.Sources.Select(s => new
            {
                s.Id, Provider = s.Provider.ToString(), Tables = s.Tables.Select(t => new
                {
                    t.Id, Columns = t.Columns.Select(c => new { c.Name, Action = c.Action.ToString(), c.Group, c.FilterEnabled })
                })
            })
        });
    }

    /// <summary>Memvalidasi rancangan terbatas tanpa menulis disk. Contoh: versi 2 dapat divalidasi saat versi 1 aktif.</summary>
    private static async Task<IResult> ValidateAsync(HttpRequest request, ApprovedCatalog catalog, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType()) return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        try
        {
            var buffer = new byte[MaxCatalogBytes + 1];
            var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, cancellationToken);
            if (length > MaxCatalogBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var draft = JsonCatalog.Parse(buffer.AsSpan(0, length));
            return draft.PolicyVersion > catalog.PolicyVersion
                ? Results.Json(new { valid = true, draft.PolicyVersion })
                : Results.BadRequest(new { code = "POLICY_VERSION_NOT_ADVANCED" });
        }
        catch (BadHttpRequestException error) { return Results.StatusCode(error.StatusCode); }
        catch (Exception error) when (error is InvalidDataException or JsonException)
        {
            return Results.BadRequest(new { code = "INVALID_CATALOG" });
        }
    }
}
