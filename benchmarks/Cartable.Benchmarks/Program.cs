using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Running;
using Cartable.Benchmarks;

// The benchmarks of Cartable, run by `just bench-cartable` with the options of BenchmarkDotNet (benchmarks/README.md).
// Every run writes its results to artifacts/, which git ignores, or where --artifacts says; eng/compare-benchmarks.py
// compares the JSON of two runs.
var config = DefaultConfig
    .Instance.AddDiagnoser(MemoryDiagnoser.Default)
    .AddColumn(SourceColumn.TimePerMegabyte, SourceColumn.AllocatedPerByte, SourceColumn.TimePerFile)
    .AddExporter(JsonExporter.Full)
    .WithArtifactsPath(Path.Combine(Inputs.RepositoryRoot, "artifacts", "bench-cartable"));
BenchmarkSwitcher.FromAssembly(typeof(Inputs).Assembly).Run(args, config);
