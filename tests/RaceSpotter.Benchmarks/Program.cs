using BenchmarkDotNet.Running;

// Ex.: dotnet run -c Release --project tests/RaceSpotter.Benchmarks -- --filter *
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
