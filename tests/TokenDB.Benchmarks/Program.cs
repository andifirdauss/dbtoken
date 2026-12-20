using BenchmarkDotNet.Running;
using TokenDB.Benchmarks;

// Menjalankan benchmark sesuai opsi CLI. Contoh: --filter *WarmTokenization* memilih baseline hangat.
BenchmarkSwitcher.FromAssembly(typeof(WarmTokenization).Assembly).Run(args);
