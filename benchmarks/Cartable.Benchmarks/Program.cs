using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Running;
using Cartable.Benchmarks;

// The benchmarks of Cartable, run by `just bench-cartable` with the options of BenchmarkDotNet (benchmarks/README.md).
// Every run writes its results to artifacts/, which git ignores, or where --artifacts says.
var config = DefaultConfig
    .Instance.AddDiagnoser(MemoryDiagnoser.Default)
    .AddColumn(SourceColumn.TimePerMegabyte, SourceColumn.AllocatedPerByte, SourceColumn.TimePerFile)
    .WithArtifactsPath(Path.Combine(Inputs.RepositoryRoot, "artifacts", "bench-cartable"));
BenchmarkSwitcher.FromAssembly(typeof(Inputs).Assembly).Run(args, config);
