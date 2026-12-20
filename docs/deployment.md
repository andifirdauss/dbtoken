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

## HTTP multi-instance

- `TOKENDB_TRANSPORT=http` mengaktifkan MCP stateless pada `/mcp`. Setel `TOKENDB_HTTP_URL` ke URL HTTPS dan konfigurasikan sertifikat server tepercaya. Setel `TOKENDB_JWT_AUTHORITY` ke issuer HTTPS dan `TOKENDB_JWT_AUDIENCE` ke audience gateway. JWT membutuhkan `sub` dan `tenant_id`; `tokendb_source` menentukan sumber yang boleh diakses.
- `TOKENDB_REDIS` berisi konfigurasi koneksi Redis dengan `ssl=true` dan autentikasi ACL; simpan sebagai rahasia. Gunakan `TOKENDB_REDIS_NAMESPACE` yang sama pada semua instance layanan dan berbeda untuk setiap deployment independen. Katalog beserta izin dan batas store harus konsisten di seluruh instance.
- Batasi akses jaringan dan ACL ke deployment ini. Gunakan kebijakan Redis `noeviction`, cukupkan `maxmemory` di atas anggaran dengan margin untuk overhead, dan nonaktifkan persistence jika tidak dibutuhkan. Tidak ada fallback lokal saat Redis gagal. Pembagian anggaran per slot sengaja konservatif; opsi default memberi 1 MiB per scope.
- Naikkan `policyVersion` setiap mengubah izin. Versi baru dikenali bersama setelah operasi scope pertama pada instance baru; hentikan instance lama saat rollout agar perubahan berlaku sebelum traffic dipulihkan. Pertahankan Redis tepercaya sebagai sumber status terakhir; jangan memulihkan snapshot lama tanpa membuang namespace token sebelumnya.

Uji integrasi lokal dengan Docker Linux dan Python 3.12. Sertifikat dan JWT sintetis dibuat sementara; trust store OS tidak diubah.

```powershell
python -m pip install cryptography==51.0.1
dotnet publish src/TokenDB.Host -c Release -o src/TokenDB.Host/bin/publish-https
python tests/https_docker.py
```

## Administrasi kebijakan

Buka `/admin` pada host HTTPS. Panel statis tidak memuat kebijakan; API di belakangnya memerlukan JWT operator dengan `tokendb_admin` bernilai string `true`, selain `sub` dan `tenant_id`. Klaim tersebut memberi akses melihat metadata kebijakan seluruh katalog deployment. Batasi penerbitannya pada operator tepercaya. Panel tidak menyimpan bearer di penyimpanan browser.

Operator dapat melihat ringkasan tanpa referensi rahasia dan memvalidasi draf JSON hingga 64 KiB. `policyVersion` draf harus lebih tinggi dari versi aktif. Validasi tidak mengubah kebijakan; terapkan katalog melalui prosedur deployment dan restart instance dengan versi seragam. Untuk mengizinkan proyeksi tetapi melarang penggunaan kolom sebagai predikat, setel `"filterEnabled": false`. Kolom `DENY` dan `REDACT` tetap tidak bisa dipakai sebagai filter, terlepas dari flag ini.
