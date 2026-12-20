# Panduan agent TokenDB

- Baca `PLAN.md` dan `JOURNEY.md`. Implementasikan satu fase pada satu waktu.
- Tambahkan komentar sederhana pada setiap fungsi buatan sendiri, termasuk konstruktor, helper, dan metode tes. Jelaskan tujuan, cara kerja, dan satu contoh konkret dengan data sintetis. Pakai XML `<summary>` di C#.
- Perbarui `JOURNEY.md` dengan progres, temuan, peningkatan, perubahan, keputusan beserta alasan, pendekatan yang dihindari, hasil verifikasi nyata, dan hambatan.
- Commit pekerjaan tiap fase setelah verifikasi fase lulus. Judul commit wajib memakai salah satu prefix berikut:
  - `[PATCH] <perubahan fitur>` untuk perubahan fitur yang sudah ada.
  - `[FEAT] <penambahan fitur>` untuk fitur baru.
  - `[FIX] <perbaikan fitur>` untuk memperbaiki bug.
  - `[MERGE] From A To B` untuk merge; ganti `A` dan `B` dengan branch sumber dan tujuan, lalu tulis poin-poin perubahan di body commit.
- Jika sesi mendekati batas sebelum fase lulus, buat commit `[CHECKPOINT] Fase <nomor_fase>`. Tulis yang sudah dikerjakan, yang belum, hasil tes terakhir, dan langkah berikutnya di body commit. Checkpoint tidak menutup fase.
