using TokenDB.Domain;
using TokenDB.Host;
using Xunit;

namespace TokenDB.UnitTests;

public sealed class SqlProjectionTests
{
    /// <summary>Memeriksa lineage langsung dari tabel ke kolom. Contoh: employee.nik berasal dari ID katalog employee.</summary>
    [Fact]
    public void AcceptsSimpleProjection()
    {
        var query = new SqlProjectionParser().Parse("hr", "select nik, department FROM employee;", 7);
        Assert.Equal("employee", query.Table);
        Assert.Equal(["nik", "department"], query.Columns);
        Assert.Equal(7, query.Limit);
        Assert.Null(query.Filters);
    }

    /// <summary>Memeriksa bentuk di luar subset. Contoh: SELECT * ditolak agar proyeksi tidak melebar.</summary>
    [Theory]
    [InlineData("SELECT * FROM employee")]
    [InlineData("SELECT nik FROM dbo.employee")]
    [InlineData("SELECT nik AS identifier FROM employee")]
    [InlineData("SELECT DISTINCT nik FROM employee")]
    [InlineData("SELECT nik FROM employee ORDER BY nik")]
    [InlineData("SELECT nik FROM employee WHERE department = 'Engineering'")]
    [InlineData("SELECT nik FROM employee; SELECT department FROM employee")]
    public void RejectsUnsupportedForms(string sql) =>
        Assert.Equal("SQL_UNSUPPORTED", Assert.Throws<ScopeException>(() => new SqlProjectionParser().Parse("hr", sql, 100)).Message);
}
