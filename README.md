# TokenDB

Gateway MCP untuk SQL Server, MariaDB, dan Oracle. `list_sources`, `list_tables`, dan `describe_table` menyediakan discovery; `create_scope` dan `query_data` menyediakan query terstruktur dengan token lokal.

## Jalankan lokal

1. Pasang SDK .NET 10.0.400 atau yang lebih baru dalam seri .NET 10. Jalankan `dotnet build TokenDB.slnx`.
2. Salin `config/catalog.example.json` ke `config/catalog.local.json`. Sesuaikan ID, tabel/view, kolom yang diizinkan, dan nama variabel rahasia. Isi `TOKENDB_CATALOG_PATH` dengan path absolut file lokal. Tanpa variabel ini, daftar sumber kosong.
3. Atur connection string sebagai environment klien MCP yang meluncurkan host, misalnya `TOKENDB_DB_HR`. Gunakan akun database yang hanya memiliki `SELECT` pada view/tabel yang disetujui. `ApplicationIntent=ReadOnly` adalah petunjuk routing, bukan pengganti grant database.
4. Konfigurasikan klien MCP dengan command `dotnet` dan satu argumen: path absolut ke `src/TokenDB.Host/bin/Debug/net10.0/TokenDB.Host.dll`. Berikan akses proses ini hanya ke klien lokal yang dipercaya untuk melihat katalog tersebut.

`list_sources` dan `list_tables` menampilkan izin dari katalog, bukan status koneksi. `describe_table` mencocokkan kolom dengan metadata database. Nama bersifat case-sensitive di gateway. Target di luar daftar izin menghasilkan `NOT_FOUND`; koneksi gagal, tipe `ALLOW` tidak didukung, atau kolom yang disetujui hilang menghasilkan `METADATA_UNAVAILABLE`.

Panggil `create_scope`, lalu kirim `scopeId` bersama `query` ke `query_data`. Contoh isi `query`: `{"source":"hr","table":"employee","columns":["nik","department"],"limit":100}`. Untuk menindaklanjuti token di tabel `attendance`, tambahkan filter `{"column":"employee_nik","operator":"eq","value":"NIK_1","valueKind":"token"}`. Gunakan token yang benar-benar diterima dari scope yang sama. Tidak ada pengurutan atau pagination. Filter hanya mendukung kesetaraan string persis; kolom `TOKENIZE` tidak menerima nilai asli.

`execute_sql` mendukung proyeksi sederhana di ketiga provider, misalnya `SELECT nik, department FROM employee`. Pakai ID tabel katalog dan nama kolom persis, tanpa kutip, alias, join, atau ekspresi. Titik koma opsional di SQL Server dan MariaDB; hilangkan untuk Oracle. Untuk filter token, gunakan `query_data`.

## Verifikasi

```powershell
dotnet build TokenDB.slnx
dotnet test --solution TokenDB.slnx --no-build
python tests/smoke_mcp.py
```

Untuk menguji SQL Server sungguhan, siapkan database sekali pakai dengan `tests/fixtures/sqlserver-discovery.sql`, beri akun tes `SELECT` hanya pada `dbo.approved_employee`, `dbo.approved_attendance`, dan `dbo.approved_payload_limits`, lalu atur `TOKENDB_DB_HR` ke koneksi akun tersebut. Jalankan `python tests/smoke_mcp.py --live`.

Di Windows dengan Docker Desktop Linux aktif, `powershell -NoProfile -File tests/sqlserver_docker.ps1` menyiapkan fixture dan akun baca sementara, menjalankan smoke live, lalu menghapus kontainer.

Rancangan: [PLAN.md](PLAN.md). Catatan pengembangan: [JOURNEY.md](JOURNEY.md).

[Panduan deployment](docs/deployment.md) · [Baseline benchmark](docs/benchmarks.md)
