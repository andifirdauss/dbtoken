# Perjalanan pengembangan TokenDB

Catat progres per fase: perubahan, temuan, keputusan beserta alasannya, pendekatan yang dihindari, hasil verifikasi, dan pekerjaan yang masih terbuka.

## Fase 1 — Fondasi MCP dan penemuan skema SQL Server

### Temuan awal

- Repositori awal berisi `PLAN.md`, `README.md`, dan lisensi. Belum ada implementasi.
- SDK .NET 10.0.400 tersedia. Target proyek tetap `net10.0`.
- Docker Engine tidak aktif pada pemeriksaan awal. Docker Desktop kemudian diaktifkan untuk menjalankan pengujian SQL Server langsung.
- NuGet menyediakan versi stabil MCP SDK 2.5.0, SqlClient 8.0.0, MySqlConnector 3.0.0, dan Oracle.ManagedDataAccess.Core 23.26.401. Kompatibilitas paket yang belum dipasang belum diverifikasi.

### Keputusan dan pendekatan yang dihindari

- Mulai dengan MCP stdio. Satu proses melayani satu klien lokal yang diberi akses ke daftar sumber dalam konfigurasinya. Autentikasi transport jarak jauh dan scope analisis menyusul pada fase terkait.
- Discovery hanya menampilkan nama yang disetujui dalam konfigurasi. Skema dan tipe kolom diverifikasi lewat katalog SQL Server dengan parameter bertipe. Belum ada tool pembacaan baris atau SQL bebas.
- Konfigurasi kosong berarti tidak ada akses. Connection string berasal dari environment proses; tidak disimpan di konfigurasi JSON.
- `list_sources` dan `list_tables` membaca katalog izin statis agar tidak melakukan pemindaian database. `describe_table` mencocokkan nama dengan kapitalisasi persis dan menolak hasil parsial saat kolom yang disetujui hilang. Kolom `DENY` dan kolom di luar katalog tidak ditampilkan.
- SDK Source Link untuk GitHub menolak commit ID SHA-256 yang dipakai repo. Source Link dinonaktifkan di build; format Git tidak diubah.
- Restore pertama melaporkan `NU1903` pada dependensi transitif `Microsoft.Bcl.Cryptography` 10.0.15. Versi 10.0.16 dipasang eksplisit. Audit ulang tidak melaporkan paket rentan.
- xUnit v3 4.0.4 memakai Microsoft.Testing.Platform. `global.json` memilih runner tersebut setelah pengujian lewat VSTest gagal pada .NET 10.

### Perubahan

- Menambahkan solution .NET 10, host MCP SDK 2.5.0, adapter Microsoft.Data.SqlClient 8.0.0, katalog JSON, dan registrasi layanan melalui DI.
- Menambahkan `list_sources`, `list_tables`, dan `describe_table`, termasuk tipe tampilan string untuk kolom `TOKENIZE` serta kode error yang tidak meneruskan pesan driver.
- Menambahkan contoh katalog, instruksi lokal, tes unit, smoke test stdio, dan fixture SQL Server sintetis.
- Menetapkan di `AGENTS.md`: setiap fungsi, termasuk helper, konstruktor, dan tes, memiliki komentar sederhana tentang tujuan, cara kerja, dan contoh. C# menggunakan XML `<summary>`.

### Verifikasi

- `dotnet build TokenDB.slnx`: berhasil, 0 warning, 0 error. Restore mengonfirmasi kompatibilitas paket MCP dan SqlClient dengan target `net10.0`.
- `dotnet test --solution TokenDB.slnx --no-build`: 9 lulus, 0 gagal, 0 dilewati.
- `python tests/smoke_mcp.py`: lulus. MCP stdio berhasil inisialisasi, menjalankan discovery, menolak tabel di luar daftar izin, dan menyembunyikan nilai uji dari pesan kegagalan koneksi. Tidak ada keluaran stderr.
- `dotnet list TokenDB.slnx package --vulnerable --include-transitive`: tidak ada temuan dari sumber NuGet yang diperiksa.
- `python tests/smoke_mcp.py --live`: lulus pada SQL Server 2022 Developer 16.0.4335.5 di Docker (digest `sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff`). `describe_table` menampilkan `nik` sebagai string grup `NIK` serta `department`; `salary` dan `internal_note` tidak muncul.
- Akun uji memiliki `SELECT` pada `dbo.approved_employee`, tanpa `SELECT` pada tabel dasar atau `INSERT` pada view. Kontainer hanya terikat ke loopback, memakai kredensial sementara, dan sudah dihapus setelah tes.

### Status dan tindak lanjut

- Fase 1 selesai. Lanjut Fase 2: model kebijakan, scope analisis, dan penyimpanan token dua arah di memori.
- Aturan commit per fase dicatat di `AGENTS.md`: `[PATCH]`, `[FEAT]`, `[FIX]`, atau `[MERGE]`. Commit merge mencantumkan branch sumber, branch tujuan, dan poin perubahan.
- Kecocokan driver MariaDB dan Oracle belum diuji; nomor versi awal perlu ditinjau kembali pada fase implementasinya.

## Fase 2 — Kebijakan, scope, dan token dua arah

- Katalog izin punya `policyVersion` terpisah dari versi format berkas. Store menerima bukti akses dari host, membuat ID scope di server, dan mencocokkan principal, tenant, sumber, serta versi pada setiap operasi. Perubahan katalog saat ini lewat restart; seluruh scope lama hilang.
- Peta dua arah dalam memori memakai satu lock, supaya perubahan peta, penghitung, dan kuota atomik. Anggaran global memakai estimasi biaya konservatif, bukan pengukuran heap. TTL monotonik; scope kedaluwarsa tidak bisa diakses dan dibersihkan saat pembuatan scope berikutnya atau saat scope tersebut diakses.
- Nilai string dipertahankan persis, termasuk nol di depan, huruf besar/kecil, spasi, string kosong, dan NULL. Grup dibatasi per sumber; label seperti `NIK_1` hanya bermakna dalam scope dan grup tujuan.
- Penyimpanan ini belum punya operasi MCP. Binding nilai bertipe, pemeriksaan kesetaraan kolasi database, dan validasi sebelum publikasi hasil masuk fase query dan hardening. Lock global dipilih agar kuota konsisten; ukur kontensi sebelum mengubah desain.
- Verifikasi: `dotnet build TokenDB.slnx` lulus tanpa warning; `dotnet test --solution TokenDB.slnx --no-build` lulus 14 tes; `python tests/smoke_mcp.py` lulus. Tes baru mencakup konsistensi lintas tabel, isolasi, akses paralel, penolakan kuota tanpa merusak peta, dan TTL.

## Fase 3 — Query terstruktur SQL Server

- Menambahkan `create_scope` dan `query_data`, validasi proyeksi/filter, parameter SQL bertipe, pemrosesan sebelum serialisasi, serta pemeriksaan scope sebelum hasil dikembalikan. Hasil query menggunakan konten terstruktur MCP agar data tidak diduplikasi.
- MVP filter fase ini memakai `eq` pada `varchar` dan `nvarchar`. SQL Server memakai perbandingan biner dan pemeriksaan panjang byte supaya aturan spasi, kapitalisasi, dan nol di depan cocok dengan pemetaan string persis. Filter literal hanya untuk `ALLOW`; kolom `REDACT` tidak dibaca nilainya. Query tanpa pagination tidak menjanjikan urutan baris.
- Build lulus tanpa warning, 14 tes unit lulus, dan smoke sintetis lulus. `python tests/smoke_mcp.py --live` lulus di SQL Server 2022 Docker dengan akun terbatas pada dua view: token konsisten lintas tabel dan filter lanjutan memilih satu baris, sedangkan filter NIK literal ditolak. Kontainer dihapus.
- Batas respons diterapkan pada payload hasil terstruktur. Pembatasan alokasi per sel, audit, dan pengujian pembatalan/kuota lebih lanjut masuk Fase 4.

## Fase 4 — Hardening dan audit

- Menambahkan audit `query_data` ke stderr. Peristiwa hanya memuat ID permintaan buatan server, hasil, versi kebijakan, jumlah baris, dan durasi. Stdout tetap khusus MCP. Smoke live diperbarui untuk memeriksa bentuk audit dan absennya nilai canary.
- SQL Server kini membaca sel teks/biner secara terbatas sebelum membuat hasil: maksimum 16.384 karakter atau 65.536 byte per sel. Tipe skalar dibatasi ke daftar yang dikenal.
- `query_data` dibatasi 4 eksekusi paralel dan 60 penerimaan per jendela bergulir 1 menit per proses stdio, tanpa antrean. `close_scope` menghapus mapping; pemeriksaan scope terakhir menahan hasil jika scope dicabut saat membaca. Katalog lokal tetap immutable hingga restart; pembaruan kebijakan lintas proses masuk roadmap transport remote.
- Verifikasi: build tanpa warning, 17 tes unit lulus termasuk pembatalan dan penutupan scope saat pembacaan, smoke sintetis lulus. `powershell -NoProfile -File tests/sqlserver_docker.ps1` lulus dengan fixture sintetis: batas per sel, batas payload 2 MiB, scope tertutup, serta audit tanpa canary. Kontainer dihapus.

## Fase 5 — Baseline benchmark dan deployment

- Menambahkan BenchmarkDotNet 0.15.8 dan pembanding pass-through untuk 5.000 string sintetis pendek dengan scope hangat. Di Intel i5-9400F (6 core), Windows 11, .NET 10.0.16, runtime Release, ShortRun: 14,39 μs pass-through dan 1.004,82 μs tokenisasi, dengan alokasi masing-masing 0 B dan 840.000 B per operasi.
- Baseline belum menentukan p95/p99 atau kapasitas produksi. Tiga iterasi, satu klien, tanpa DB dan transport. Pengukuran lebih luas dan profiling alokasi dicatat di `docs/benchmarks.md`.
- Menambahkan panduan publikasi, isolasi proses stdio, grant DB, TLS dan audit pada `docs/deployment.md`. Validasi provider awal menggunakan SQL Server 2022 yang sudah lulus fixture Docker; paritas dua provider lain tetap di Fase 6.
- Verifikasi: dua benchmark selesai, build tanpa warning, 17 tes lulus, dan publikasi host Release berhasil.

## Fase 6 — Paritas provider

- Menambahkan adapter MariaDB melalui MySqlConnector 3.0.0. Metadata dari `information_schema`, identifier dengan backtick, parameter bertipe dan `LIMIT`. Filter `varchar` membandingkan bentuk biner UTF-8 supaya tidak mengikuti kolasi yang mengabaikan kapitalisasi dan spasi.
- Menjalankan smoke MCP yang sama pada MariaDB 11.4.14 di Docker (`sha256:a106fece95d9c406df814614fb6c7922df0687a04b38810c794223e12758eca0`), dengan akun `SELECT` terbatas pada view sintetis. Discovery, round-trip token, batas payload/sel, penutupan scope, dan audit lulus. Kontainer dihapus. Percobaan awal gagal karena quoting PowerShell saat menyiapkan grant; skrip sekarang mengirim SQL setup melalui stdin.
- Oracle menggunakan ODP.NET 23.26.401, `ALL_TAB_COLUMNS`, `BindByName`, identifier persis, dan `ROWNUM` bertipe. Bind metadata awal memakai kata yang ditolak Oracle (`ORA-01745`); diganti menjadi `p_owner` dan `p_table`. String kosong yang diperlakukan sebagai NULL oleh Oracle tidak dicocokkan oleh filter `eq`.
- MariaDB dan Oracle memproyeksikan penanda ukuran dan NULL untuk nilai berlebih sebelum driver menerima isi sel. SQL Server tetap memakai pembacaan berurutan berbatas.
- Verifikasi akhir: build tanpa warning, 17 unit test dan smoke sintetis lulus. Suite MCP yang sama lulus di SQL Server 2022 16.0.4335.5, MariaDB 11.4.14, dan Oracle Free 23.26.4.0.0 menggunakan akun SELECT terbatas. Kontainer uji dihapus. MVP lokal terverifikasi pada tiga provider; tidak ada publikasi eksternal.

## Fase 7 — HTTP dan Redis

- Menambahkan mode HTTP stateless MCP (`TOKENDB_TRANSPORT=http`, `/mcp`) dengan TLS dan JWT bearer dari issuer HTTPS. Discovery dan scope dibatasi ke irisan klaim `tokendb_source` dan katalog, dengan `sub` serta `tenant_id` dari identitas request. Mode default tetap stdio.
- POST HTTPS tanpa bearer menghasilkan 401. GET pada endpoint stateless menghasilkan 405 karena transport ini menerima POST. Smoke stdio sempat timeout ketika mewarisi mode HTTP; skrip kini menetapkan mode stdio secara eksplisit.
- Redis 7.4 memakai satu hash per scope, indeks TTL, dan Lua atomik untuk kedua arah pemetaan, kuota, serta epoch kebijakan. HTTP kini wajib memakai Redis TLS, tanpa fallback lokal. Namespace memakai satu slot cluster; anggaran dibagi per slot scope. Operasi store masih sinkron dan per nilai; batching belum diimplementasikan.
- Verifikasi: build bersih; `powershell -NoProfile -File tests/redis_docker.ps1` lulus 19 tes. Skenario Redis meliputi dua koneksi independen, alokasi paralel, kuota bersama, round-trip, penutupan lintas koneksi, perubahan versi, penolakan tenant lain, TTL, serta penolakan saat koneksi dilepas. Smoke stdio sintetis juga lulus. Redis uji hanya loopback dan kontainer dihapus.
- `python tests/https_docker.py` lulus pada dua proses HTTPS terpisah dengan issuer JWT sintetis dan Redis TLS. JWT valid membuka discovery sesuai klaim; tanpa token atau audience salah ditolak. Tenant lain tidak bisa menutup scope; pemilik bisa menutupnya di proses kedua dan proses pertama melihat scope kedaluwarsa. Setelah Redis dihentikan, pembuatan scope gagal tertutup. Sertifikat sementara tidak dipasang di trust store OS.
- Batching Redis tetap pekerjaan performa: implementasi saat ini melakukan satu operasi sinkron per nilai. Round-trip token lintas koneksi dibuktikan oleh suite Redis, sedangkan lintas proses HTTPS dibuktikan pada lifecycle scope.

## Fase 8 — AST, lineage, dan administrasi

- `execute_sql` sekarang menerima subset proyeksi SQL Server dengan ScriptDom 180.154.0. AST memetakan nama kolom dan ID tabel langsung ke query terstruktur; teks SQL klien tidak dikirim ke database. Validasi urutan token mencegah klausa tak didukung terabaikan saat membangun ulang query.
- MariaDB dan Oracle memakai grammar proyeksi tertutup yang memetakan hasil langsung ke `QueryInput`; tidak memakai parser SQL umum. Ketiga provider menerima `SELECT kolom[, kolom] FROM tabel` tanpa alias, ekspresi, join, predikat, atau pengurutan. Oracle tidak menerima terminator titik koma. Filter token tetap melalui `query_data`.
- Panel HTTPS `/admin` membaca dan memvalidasi rancangan melalui API dengan klaim admin. Hanya metadata nonrahasia yang ditampilkan. Aktivasi kebijakan tetap lewat deployment agar pergantian versi dan invalidasi scope dapat dikoordinasikan. `filterEnabled: false` menonaktifkan predikat tanpa mengubah izin proyeksi.
- Verifikasi: build tanpa warning; 30 tes lulus dengan Redis Docker; smoke MCP sintetis dan smoke live ketiga provider lulus. Proyeksi SQL mengembalikan token yang sama dengan query terstruktur. Uji HTTPS dua host lulus, termasuk respons admin `401`/`403`, validasi versi, dan bukti bahwa validasi tidak mengubah kebijakan aktif.
- Roadmap selesai dalam subset yang didokumentasikan. Lineage ekspresi kompleks, aktivasi kebijakan langsung dari UI, dan batching Redis tidak diaktifkan.

## Dokumentasi instalasi

- README sekarang menjelaskan instalasi dari source, publikasi Release, katalog tiga provider, konfigurasi klien MCP, dan contoh filter token lintas tabel. Output `artifacts/` diabaikan Git. Contoh konfigurasi klien tidak memuat connection string.
- Verifikasi: publikasi ke `artifacts/host` dan inisialisasi MCP dari DLL hasil publikasi berhasil. Build tanpa warning; 28 tes lulus, 2 tes Redis dilewati tanpa fixture Docker; smoke stdio sintetis lulus.

## CLI dan wizard lokal

- Paket .NET tool `TokenDB` versi `0.1.0` menyediakan `tokendb` untuk wizard loopback dan `tokendb mcp` untuk stdio tanpa browser. Mode host berbasis environment tetap tersedia.
- Wizard menyusun aturan tabel/kolom, menguji akses metadata memakai akun yang disediakan operator, menyimpan profil lokal secara atomik, dan memberi konfigurasi klien siap salin. Connection string tetap di environment; API wizard memerlukan kunci sesi dan hanya melayani loopback.
- Verifikasi: build bersih; paket lokal berhasil dipasang di `artifacts/tools`; smoke tool terpasang lulus untuk penolakan tanpa kunci, versi profil, serta pemakaian profil di MCP. Tes koneksi metadata lulus pada SQL Server Docker dengan akun baca terbatas. Suite standar: 28 lulus, 2 Redis dilewati; smoke stdio juga lulus. Paket belum diterbitkan ke NuGet.org.

## Scan metadata dan usulan masking AI

- Wizard dapat memindai katalog satu koneksi pada SQL Server, MariaDB, atau Oracle, opsional dibatasi skema. Query katalog tetap dan terparameterisasi; baris bisnis tidak dibaca. Scan dibatasi 2.000 kolom, satu scan aktif, dan satu batas waktu. Objek atau nama yang tidak dapat dimasukkan katalog tidak memperoleh izin.
- AI opsional: OpenAI Responses (termasuk model Codex yang tersedia di API), Anthropic Messages, Gemini generateContent, dan 9router Chat Completions loopback. Metadata dikirim hanya dengan persetujuan eksplisit. Kredensial tetap di environment dan model hanya mengembalikan daftar aksi tervalidasi; `ALLOW` ditolak. Mode lokal tanpa AI memakai `REDACT`.
- Draf tidak mengganti tabel yang sudah dikonfigurasi atau langsung mengaktifkan aturan. Kolom baru awalnya tidak dapat difilter dan grup token tidak dikorelasikan otomatis.
- Verifikasi: build bersih, paket dipasang ulang dari artefak lokal, dan ketiga fixture Docker lulus smoke MCP serta wizard terpasang. Endpoint tiruan kompatibel 9router memverifikasi payload metadata, pemetaan `TOKENIZE`, penolakan `ALLOW`, consent, dan tidak ada penyimpanan otomatis. API cloud dan instance 9router sungguhan tidak dipanggil dalam pengujian.

## Tampilan dashboard Bootstrap

- Dashboard setup memakai Bootstrap 5.3.8: grid responsif, kartu langkah, navigasi, dan komponen formulir. CSS diambil saat restore NuGet dan ditanam dalam tool bersama lisensi MIT, sehingga UI tidak meminta aset ke CDN.
- Build Debug pertama tertahan karena DLL masih dipakai preview sebelumnya. Build Release bersih, paket dipasang di direktori terpisah, dan smoke setup/MCP lulus termasuk pengecekan aset CSS. Preview dari paket baru melayani HTML dan Bootstrap dengan HTTP 200.

## Pemilih tabel, URL AI, dan pemantauan metadata

- Formulir mengambil tabel/view serta kolom dari inventaris database. ID baru diturunkan dari nama fisik; alias yang sudah disimpan dipertahankan. Endpoint resmi AI ditampilkan otomatis; URL 9router dapat diisi per scan dan dibatasi ke loopback.
- Pemantauan dashboard opt-in dengan interval default 5 menit (1–60). Acuan disimpan di tab. Perubahan nama/keberadaan tabel dan kolom serta tipe dasar kolom dilaporkan tanpa memanggil AI atau menulis profil.
- Verifikasi: sintaks JS, build Release, pack/install dan smoke setup SQL Server Docker lulus. Smoke mencakup respons inventaris, URL 9router loopback yang dapat diedit, dan penolakan URL eksternal. Preview menyajikan tiga kontrol baru dengan HTTP 200; interval browser tidak diuji end-to-end.
