# Deployment TokenDB lokal

## Build dan publikasi

```powershell
dotnet test --solution TokenDB.slnx
dotnet publish src/TokenDB.Host -c Release -o ./artifacts/host
```

Pasang runtime ASP.NET Core .NET 10 pada mesin tujuan. Di klien MCP, atur `dotnet` dengan argumen path absolut `artifacts/host/TokenDB.Host.dll`. Gunakan satu proses stdio per klien dengan katalog sesuai izinnya. Stdio adalah batas akses lokal; jangan mengeksposnya sebagai layanan HTTP tanpa autentikasi.

## Konfigurasi

- Setel `TOKENDB_CATALOG_PATH` ke katalog JSON buatan operator. Hanya masukkan sumber dan view yang boleh terlihat oleh klien tersebut. Metadata yang tidak tercantum ditolak. Contoh dalam `config/catalog.example.json` memuat fixture, jadi jangan gunakan langsung di produksi.
- Berikan connection string melalui environment proses. Gunakan akun khusus dengan `SELECT` hanya pada view yang disetujui. Siapkan TLS dengan sertifikat tepercaya; `TrustServerCertificate=True` hanya dipakai pada fixture Docker lokal.
- Simpan stdout untuk protokol MCP. Kumpulkan audit JSON dari stderr di penyimpanan terbatas akses; terapkan retensi sesuai kebutuhan organisasi. Jangan aktifkan logging parameter atau hasil SQL.
- Versikan katalog. Untuk perubahan kebijakan, hentikan proses lama sebelum mengaktifkan konfigurasi baru. Restart membuang scope dan token, sehingga klien harus membuat scope baru.

## Validasi awal

Setelah build Debug, jalankan smoke test Docker masing-masing provider. Ketiganya menguji discovery, query lintas tabel, batas sel/respons, penutupan scope, dan audit dengan akun berizin `SELECT` hanya pada view fixture.

| Engine teruji | Perintah | Kolom filter/token |
|---|---|---|
| SQL Server 2022 Developer 16.0.4335.5 | `powershell -NoProfile -File tests/sqlserver_docker.ps1` | `varchar`, `nvarchar` |
| MariaDB 11.4.14 | `powershell -NoProfile -File tests/mariadb_docker.ps1` | `varchar` |
| Oracle Free 23.26.4.0.0 | `powershell -NoProfile -File tests/oracle_docker.ps1` | `VARCHAR2` |

Di Oracle, gunakan kapitalisasi fisik yang persis, misalnya `EMPLOYEE` untuk identifier yang dibuat tanpa kutip. Oracle menyimpan string kosong `VARCHAR2` sebagai NULL. Tipe lain dapat tersedia untuk proyeksi `ALLOW`, tetapi tipe yang tidak didukung, atau angka yang tidak dapat direpresentasikan oleh driver, gagal tertutup.
