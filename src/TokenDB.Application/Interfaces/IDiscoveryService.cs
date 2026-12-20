namespace TokenDB.Application;

public interface IDiscoveryService
{
    /// <summary>Mengambil ID sumber dari katalog izin. Contoh: daftar berisi hr jika HR dikonfigurasi.</summary>
    IReadOnlyList<string> ListSources();
    /// <summary>Mencari sumber lalu menampilkan ID tabel yang disetujui. Contoh: hr menampilkan employee.</summary>
    IReadOnlyList<string> ListTables(string source);
    /// <summary>Mencocokkan kolom yang diizinkan dengan metadata database. Contoh: hr/employee menampilkan nik sebagai token string.</summary>
    Task<TableDescription> DescribeTableAsync(string source, string table, CancellationToken cancellationToken);
}
