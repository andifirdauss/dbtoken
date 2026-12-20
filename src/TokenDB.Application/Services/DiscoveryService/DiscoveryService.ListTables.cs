namespace TokenDB.Application;

public sealed partial class DiscoveryService
{
    /// <summary>Memvalidasi sumber lalu menyalin ID tabelnya. Contoh: hr menghasilkan employee, bukan nama fisik approved_employee.</summary>
    public IReadOnlyList<string> ListTables(string source) => GetSource(source).Tables.Select(t => t.Id).ToArray();
}
