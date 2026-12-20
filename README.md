# TokenDB

TokenDB adalah gateway **Model Context Protocol (MCP)** yang memberi klien AI akses baca ke tabel dan view yang disetujui di **SQL Server, MariaDB, dan Oracle**. Nilai sensitif dapat diganti dengan token seperti `NIK_1`. Jika dua kolom dalam sumber yang sama memakai grup `NIK`, nilai asli yang sama mendapat token yang sama dalam satu scope. Klien dapat memakai token itu untuk kueri lanjutan tanpa menerima nilai aslinya.

Tokenisasi adalah pseudonimisasi: token masih menunjukkan bahwa dua nilai sama. Batasi akses sesuai kebutuhan, gunakan akun database baca-saja, dan setel `ALLOW` hanya untuk data yang boleh diterima klien.

## Instalasi cepat dengan dashboard

Untuk saat ini, buat paket dari source; paket belum diterbitkan ke NuGet.org. Perlu Git dan [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), minimal `10.0.400`.

```shell
git clone https://github.com/andifirdauss/dbtoken.git
cd dbtoken
dotnet pack src/TokenDB.Host -c Release -o artifacts/packages
dotnet tool install --global TokenDB --version 0.1.0 --source ./artifacts/packages
```

Jika command belum ditemukan, buka terminal baru atau tambahkan `$HOME/.dotnet/tools` ke `PATH` (`%USERPROFILE%\.dotnet\tools` di Windows).

1. Setel connection string di environment yang menjalankan TokenDB, misalnya `TOKENDB_DB_HR`. Gunakan akun yang hanya memiliki `SELECT` pada view yang disetujui.
2. Ketik `tokendb` untuk membuka dashboard lokal. Pilih provider, klik **Muat daftar tabel**, lalu pilih tabel/view dari database. Kolom terisi otomatis; sesuaikan aturannya, lalu klik **Masukkan ke profil**. Ulangi untuk tabel lain, kemudian klik **Simpan profil**. ID tabel MCP dibuat otomatis dari nama fisik; alias yang sudah tersimpan tetap dipertahankan.
3. Salin konfigurasi MCP dari dashboard. Klien menjalankan `tokendb mcp`, tanpa dashboard. Pastikan klien juga menerima variabel koneksi, lalu mulai ulang proses MCP setelah mengubah profil.

Profil disimpan di direktori data pengguna (`TokenDB/catalog.json`). Setel `TOKENDB_PROFILE_DIR` di kedua proses jika ingin memakai direktori lain. Connection string tidak disimpan. `tokendb --no-browser` mencetak URL dashboard tanpa membuka browser; URL tersebut hanya untuk sesi setup lokal.

### Opsional: scan koneksi dan usulan masking AI

1. Isi **Database**, **ID sumber**, dan **Variabel koneksi** di dashboard. Di bagian scan, kosongkan **Skema untuk scan** agar gateway memindai semua skema pengguna yang terlihat pada koneksi tersebut, atau isi nama skema fisik untuk membatasi hasil. Gunakan akun baca terbatas.
2. Pilih **Tanpa AI** untuk draf `REDACT`, atau pilih layanan AI, isi ID model, dan setujui pengiriman metadata. Setel kredensial di environment yang meluncurkan `tokendb`:

   | Layanan | Konfigurasi |
   |---|---|
   | OpenAI / Codex API | `OPENAI_API_KEY`; pilih ID model yang tersedia untuk akun melalui Responses API. Login aplikasi Codex tidak digunakan. |
   | Claude API | `ANTHROPIC_API_KEY`; pilih ID model Anthropic. |
   | Google Gemini API | `GEMINI_API_KEY`; gunakan ID model tanpa awalan `models/`. |
   | 9router lokal | `TOKENDB_9ROUTER_URL` (default `http://127.0.0.1:20128/v1/chat/completions`), `TOKENDB_9ROUTER_API_KEY` jika diperlukan, dan ID model dari 9router. Jika 9router meneruskan permintaan ke layanan eksternal, metadata dapat ikut diteruskan. |

   **URL API AI** bisa diedit untuk 9router lokal. Isi URL lengkap dengan `127.0.0.1`, port, dan akhiran `/chat/completions`, atau kosongkan untuk memakai default/environment. Endpoint resmi layanan cloud ditampilkan otomatis.

3. Klik **Pindai dan buat draf**. Tinjau aturan di katalog, klik **Simpan profil**, lalu mulai ulang proses MCP. Scan mempertahankan tabel yang sudah dikonfigurasi. Data di database tidak diubah.

AI menerima nama skema, tabel, kolom, tipe, dan penanda dukungan tokenisasi, tanpa isi baris atau connection string. Model hanya boleh menyarankan `DENY`, `REDACT`, atau `TOKENIZE`; kolom baru tidak dapat dipakai sebagai filter sampai diizinkan operator. Grup token dibuat terpisah per kolom; hubungkan grup secara manual hanya jika kolom memang setara. Batas scan 2.000 kolom per koneksi per permintaan; jika terlampaui, batasi skema atau gunakan akun dengan cakupan akses lebih kecil. Nama di luar format katalog tidak diimpor.

Klik **Mulai pantau** untuk memeriksa perubahan metadata: default 5 menit, dapat diatur 1–60 menit. Selama dashboard terbuka, pemeriksaan melaporkan tabel/view dan kolom yang bertambah atau hilang, serta perubahan tipe dasar kolom. Acuan disimpan dalam sesi tab; refresh memulai ulang sesi dan browser bisa menunda pemeriksaan tab latar. Pemantauan tidak memanggil AI atau menerapkan aturan.

## Instalasi manual (MCP stdio)

**Prasyarat:** Git, [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) versi `10.0.400` atau feature band .NET 10 yang lebih baru, klien MCP dengan dukungan stdio, dan akses ke salah satu database. Mesin yang hanya menjalankan hasil publikasi memerlukan **ASP.NET Core Runtime 10**. Docker dan Python hanya diperlukan untuk pengujian tertentu.

### 1. Unduh dan build

```shell
git clone https://github.com/andifirdauss/dbtoken.git
cd dbtoken
dotnet publish src/TokenDB.Host -c Release -o artifacts/host
```

Host yang akan dijalankan klien: `artifacts/host/TokenDB.Host.dll`.

### 2. Siapkan katalog dan akun database

Buat akun khusus dengan `SELECT` hanya pada view atau tabel yang akan diakses. Salin katalog contoh sebagai titik awal:

```powershell
# Windows PowerShell
Copy-Item config/catalog.example.json config/catalog.local.json
```

```sh
# Linux / macOS
cp config/catalog.example.json config/catalog.local.json
```

Pilih `provider`: `SqlServer`, `MariaDb`, atau `Oracle`. Sesuaikan `schema`, `name`, dan nama kolom dengan skema fisik; gunakan kapitalisasi persis. `id` sumber dan tabel adalah nama yang dipakai klien. Hapus entri fixture seperti `payload_limits` dari konfigurasi sendiri. Contoh katalog lengkap untuk tiap provider: [SQL Server](config/catalog.example.json), [MariaDB](tests/fixtures/mariadb-catalog.json), [Oracle](tests/fixtures/oracle-catalog.json).

| Aksi kolom | Perilaku |
|---|---|
| `ALLOW` | Mengembalikan nilai asli yang telah disetujui. |
| `TOKENIZE` | Mengembalikan token. Wajib memiliki `group`, misalnya `NIK`. |
| `REDACT` | Mengembalikan `null`. |
| `DENY` atau tidak tercantum | Akses ditolak. |

Gunakan `"filterEnabled": false` untuk melarang filter pada suatu kolom tanpa mengubah izin proyeksi. Setel `secretReference` ke nama variabel environment berawalan `TOKENDB_DB_`, misalnya `TOKENDB_DB_HR`. Simpan connection string di environment proses, bukan di katalog atau Git.

### 3. Hubungkan klien MCP

Di konfigurasi klien yang memakai format `mcpServers`, tambahkan entri berikut. Ganti path dengan path absolut. Sintaks konfigurasi dapat berbeda antar klien.

```json
{
  "mcpServers": {
    "tokendb": {
      "command": "dotnet",
      "args": ["C:/proyek/dbtoken/artifacts/host/TokenDB.Host.dll"],
      "env": {
        "TOKENDB_TRANSPORT": "stdio",
        "TOKENDB_CATALOG_PATH": "C:/proyek/dbtoken/config/catalog.local.json"
      }
    }
  }
}
```

Pastikan proses yang diluncurkan klien menerima `TOKENDB_DB_HR` atau variabel lain sesuai `secretReference`. Jika klien tidak mewarisi environment, gunakan pengaturan rahasia klien atau mekanisme peluncuran yang memasok variabel tersebut. Setelah memuat ulang klien, jalankan `list_sources`, `list_tables`, lalu `describe_table` untuk memastikan metadata dapat dibaca dari database. `list_sources` yang kosong tanpa `TOKENDB_CATALOG_PATH` adalah perilaku bawaan.

## Contoh penggunaan

1. Panggil `create_scope`; simpan `scopeId` dari hasilnya.
2. Panggil `query_data` dengan `scopeId` dan `query` berisi `{"source":"hr","table":"employee","columns":["nik","department"]}`. Jika `nik` bertipe `TOKENIZE`, hasilnya berisi token seperti `NIK_1`.
3. Pakai token yang benar-benar diterima tadi untuk membaca tabel terkait. Contoh argumen `query_data`:

   ```json
   {
     "scopeId": "<scopeId dari create_scope>",
     "query": {
       "source": "hr",
       "table": "attendance",
       "columns": ["employee_nik", "status"],
       "filters": [{"column": "employee_nik", "operator": "eq", "value": "NIK_1", "valueKind": "token"}],
       "limit": 100
     }
   }
   ```

4. Panggil `close_scope` dengan `scopeId` yang sama untuk menghapus pemetaan saat selesai.

Filter hanya mendukung kesetaraan teks persis pada tipe yang disetujui. Kolom `TOKENIZE` tidak menerima filter nilai asli. `execute_sql` mendukung proyeksi sederhana seperti `SELECT nik, department FROM employee`, memakai ID tabel katalog. Alias, join, ekspresi, dan klausa filter SQL ditolak. Untuk filter token, gunakan `query_data`.

## Deployment HTTPS

Untuk akses jarak jauh, gunakan endpoint MCP `/mcp` melalui HTTPS, JWT dari issuer tepercaya, serta Redis TLS untuk berbagi scope antar instance. Panel `/admin` menampilkan kebijakan aktif dan memvalidasi draf. Lihat [panduan deployment](docs/deployment.md) untuk variabel environment, klaim JWT, sertifikat, dan alur perubahan kebijakan.

## Verifikasi pengembangan

```shell
dotnet build TokenDB.slnx
dotnet test --solution TokenDB.slnx --no-build
python tests/smoke_mcp.py
```

Tes Redis memerlukan fixture Docker dan dilewati pada suite biasa. Di Windows dengan Docker Desktop dalam mode Linux, jalankan skrip berikut setelah build Debug. Skrip menggunakan kontainer sementara dan data sintetis:

```powershell
powershell -NoProfile -File tests/sqlserver_docker.ps1
powershell -NoProfile -File tests/mariadb_docker.ps1
powershell -NoProfile -File tests/oracle_docker.ps1
powershell -NoProfile -File tests/redis_docker.ps1
```

[Rancangan](PLAN.md) · [Catatan pengembangan](JOURNEY.md) · [Benchmark](docs/benchmarks.md) · [Lisensi](LICENSE)
