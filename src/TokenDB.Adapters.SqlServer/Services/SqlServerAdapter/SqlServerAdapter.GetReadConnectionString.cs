using Microsoft.Data.SqlClient;

namespace TokenDB.Adapters.SqlServer;

public sealed partial class SqlServerAdapter
{
    /// <summary>Mengambil koneksi rahasia dan memasang opsi baca bersama. Contoh: koneksi HR memakai routing ReadOnly dan batas koneksi 10 detik.</summary>
    private string GetReadConnectionString(string reference) => new SqlConnectionStringBuilder(secrets.GetConnectionString(reference))
    {
        ApplicationIntent = ApplicationIntent.ReadOnly,
        ConnectTimeout = 10,
        PersistSecurityInfo = false
    }.ConnectionString;
}
