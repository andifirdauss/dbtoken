using System.Text.RegularExpressions;

namespace TokenDB.Domain;

public enum DatabaseProvider { SqlServer, MariaDb, Oracle }
public enum ColumnAction { Deny, Allow, Tokenize, Redact }

public sealed record CatalogSource(string Id, DatabaseProvider Provider, string SecretReference, IReadOnlyList<CatalogTable> Tables);
public sealed record CatalogTable(string Id, string Schema, string Name, IReadOnlyList<CatalogColumn> Columns);
public sealed record CatalogColumn(string Name, ColumnAction Action, string? Group = null, bool FilterEnabled = true);

public sealed class ApprovedCatalog
{
    private static readonly Regex Identifier = new(@"\A[A-Za-z_][A-Za-z0-9_]{0,127}\z", RegexOptions.NonBacktracking);
    private static readonly Regex SecretReference = new(@"\ATOKENDB_DB_[A-Z0-9_]{1,64}\z", RegexOptions.NonBacktracking);
    private static readonly Regex Group = new(@"\A[A-Z][A-Z0-9_]{0,31}\z", RegexOptions.NonBacktracking);

    public IReadOnlyList<CatalogSource> Sources { get; }
    public int PolicyVersion { get; }

    /// <summary>Memvalidasi lalu menyalin daftar izin agar tidak bisa diubah lewat data masukan. Contoh: kolom nik dan NIK ditolak sebagai duplikat.</summary>
    public ApprovedCatalog(IReadOnlyList<CatalogSource> sources, int policyVersion = 1)
    {
        if (policyVersion < 1 || sources is null || sources.Count > 32 || sources.Any(s => s is null || !IsMatch(Identifier, s.Id) ||
            !Enum.IsDefined(s.Provider) || !IsMatch(SecretReference, s.SecretReference) || s.Tables is null ||
            s.Tables.Count > 256 || !Unique(s.Tables, t => t?.Id) || s.Tables.Any(t => t is null ||
                !IsMatch(Identifier, t.Id) || !IsMatch(Identifier, t.Schema) || !IsMatch(Identifier, t.Name) ||
                t.Columns is null || t.Columns.Count > 128 || !Unique(t.Columns, c => c?.Name) ||
                !t.Columns.Any(c => c is { Action: not ColumnAction.Deny }) ||
                t.Columns.Any(c => c is null || !IsMatch(Identifier, c.Name) || !Enum.IsDefined(c.Action) ||
                    (c.Action == ColumnAction.Tokenize ? !IsMatch(Group, c.Group) : c.Group is not null)))) ||
            !Unique(sources, s => s?.Id))
        {
            throw new InvalidDataException("INVALID_CATALOG");
        }

        PolicyVersion = policyVersion;
        Sources = Freeze(sources.Select(s => s with
        {
            Tables = Freeze(s.Tables.Select(t => t with { Columns = Freeze(t.Columns) }))
        }));
    }

    /// <summary>Memeriksa nilai dengan pola yang diminta. Contoh: ID hr lolos, ID berisi spasi ditolak.</summary>
    private static bool IsMatch(Regex regex, string? value) => value is not null && regex.IsMatch(value);
    /// <summary>Membandingkan kunci tanpa membedakan huruf besar dan kecil. Contoh: hr dan HR dihitung sebagai satu kunci.</summary>
    private static bool Unique<T>(IReadOnlyList<T> items, Func<T, string?> key) =>
        items.Select(key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == items.Count;
    /// <summary>Menyalin elemen ke koleksi hanya-baca. Contoh: mengosongkan daftar sumber awal tidak menghapus isi katalog.</summary>
    private static IReadOnlyList<T> Freeze<T>(IEnumerable<T> items) => Array.AsReadOnly(items.ToArray());
}
