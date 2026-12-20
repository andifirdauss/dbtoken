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

SQL Server 2022 Developer 16.0.4335.5 sudah diuji di Docker. Jalankan `powershell -NoProfile -File tests/sqlserver_docker.ps1` setelah build Debug untuk memeriksa discovery, query lintas tabel, batas respons, dan audit menggunakan fixture sintetis. Paritas MariaDB dan Oracle diverifikasi terpisah pada Fase 6.
