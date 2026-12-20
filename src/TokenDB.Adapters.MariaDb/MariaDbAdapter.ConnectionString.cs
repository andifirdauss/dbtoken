using MySqlConnector;

namespace TokenDB.Adapters.MariaDb;

public sealed partial class MariaDbAdapter
{
    /// <summary>Memasang opsi koneksi bersama. Contoh: sumber HR diberi batas koneksi 10 detik dan menolak multi-statement berbasis variabel pengguna.</summary>
    private string ConnectionString(string reference) => new MySqlConnectionStringBuilder(secrets.GetConnectionString(reference))
    {
        ConnectionTimeout = 10,
        AllowUserVariables = false,
        AllowLoadLocalInfile = false,
        PersistSecurityInfo = false
    }.ConnectionString;
}
