using BenchmarkDotNet.Attributes;
using TokenDB.Domain;
using TokenDB.Tokenization;

namespace TokenDB.Benchmarks;

[MemoryDiagnoser]
public class WarmTokenization
{
    private string[] _values = null!;
    private string?[] _output = null!;
    private InMemoryTokenStore _store = null!;
    private ScopeRequest _scope = null!;

    /// <summary>Membuat 5.000 string sintetis dan memanaskan peta. Contoh: 00000000 sudah memiliki token sebelum pengukuran.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var catalog = new ApprovedCatalog([new("hr", DatabaseProvider.SqlServer, "TOKENDB_DB_HR",
            [new("employee", "dbo", "employee", [new("nik", ColumnAction.Tokenize, "NIK")])])]);
        var access = new AnalysisAccess("demo", "lab", ["hr"], catalog.PolicyVersion);
        _store = new InMemoryTokenStore(catalog, TimeProvider.System, new());
        _scope = new ScopeRequest(_store.Create(access), access);
        _values = Enumerable.Range(0, 5000).Select(i => i.ToString("D8", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        _output = new string?[_values.Length];
        foreach (var value in _values) _store.Tokenize(_scope, "hr", "employee", "nik", value);
    }

    /// <summary>Menyalin setiap nilai ke buffer hasil untuk baseline. Contoh: 00000000 tetap 00000000.</summary>
    [Benchmark(Baseline = true)]
    public string?[] PassThrough()
    {
        for (var i = 0; i < _values.Length; i++) _output[i] = _values[i];
        return _output;
    }

    /// <summary>Mengganti setiap nilai dengan token dari scope hangat. Contoh: 00000000 menghasilkan NIK_1.</summary>
    [Benchmark]
    public string?[] Tokenize()
    {
        for (var i = 0; i < _values.Length; i++) _output[i] = _store.Tokenize(_scope, "hr", "employee", "nik", _values[i]);
        return _output;
    }
}
