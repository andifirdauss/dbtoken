# Baseline tokenisasi

```powershell
dotnet run -c Release --project tests/TokenDB.Benchmarks -- --filter '*WarmTokenization*' --job short
```

Satu operasi memproses 5.000 sel string unik sepanjang delapan karakter, setara 1.000 × 5 sel. Satu scope, satu grup, satu klien, 100% cache hit; kedua metode memakai buffer hasil yang sama. Pass-through menyalin nilai, tokenisasi melewati seluruh validasi store. Pengukuran tidak mencakup database, transport, atau serialisasi.

Pengukuran: BenchmarkDotNet 0.15.8, ShortRun (1 launch, 3 warmup, 3 iterasi), .NET 10.0.16 x64, SDK 10.0.400, GC Concurrent Workstation, Windows 11 10.0.26300.10251, Intel Core i5-9400F 2,90 GHz, 6 core.

| Metode | Rata-rata per 5.000 sel | Median | Alokasi |
|---|---:|---:|---:|
| Pass-through | 14,39 μs | 14,38 μs | 0 B |
| Tokenisasi | 1.004,82 μs | 1.003,66 μs | 840.000 B |

Rata-rata tambahan sekitar 0,99 ms. Tiga iterasi tidak cukup untuk menyatakan target p95/p99 terpenuhi. Alokasi tinggi pada jalur hangat perlu diprofilkan. Skenario cache dingin/campuran, panjang nilai berbeda, konkurensi, heap tertahan, dan beban end-to-end belum diukur.
