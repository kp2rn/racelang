using BenchmarkDotNet.Attributes;
using Cartable.Cli;
using Cartable.Cli.Output;

namespace Cartable.Benchmarks;

/// <summary>
/// <c>cartable fmt</c> run in the process, as <c>CartableApp</c> runs it, on a temporary folder that holds each example
/// <see cref="Copies"/> times: the command line, the search for files, reading, formatting, writing, and the report,
/// in plain text as in a pipe.
/// </summary>
// Writing thousands of files is noisy: without a cap, a run of cartable fmt goes on to 100 iterations of seconds each.
[MaxIterationCount(20)]
public class FmtBenchmarks
{
    readonly Terminal terminal = Terminal.ForWriters(TextWriter.Null, TextWriter.Null);
    string folder = "";
    List<string> widened = [];

    [Params(1, 10, 100)]
    public int Copies { get; set; }

    [GlobalSetup]
    public void SetUp()
    {
        folder = Directory.CreateTempSubdirectory("cartable-bench-").FullName;
        widened = [.. Inputs.Examples.Select(Inputs.Widen)];
        Write(Inputs.Examples);
        if (FmtCheck() != 0)
            throw new InvalidOperationException("cartable fmt --check fails on the examples: they are not canonical.");
    }

    // `cartable fmt` rewrites every file: each iteration starts from files that need it.
    [IterationSetup(Target = nameof(Fmt))]
    public void Unformat() => Write(widened);

    [GlobalCleanup]
    public void CleanUp() => Directory.Delete(folder, recursive: true);

    // As CI runs it: every file read and checked, none written.
    [Benchmark]
    public int FmtCheck() => CartableApp.Run(["--lang", "en", "fmt", "--check", folder], terminal);

    // Every file read, formatted, checked and written again.
    [Benchmark]
    public int Fmt() => CartableApp.Run(["--lang", "en", "fmt", folder], terminal);

    void Write(IReadOnlyList<string> texts)
    {
        for (var copy = 0; copy < Copies; copy++)
        {
            var directory = Directory.CreateDirectory(Path.Combine(folder, $"copy-{copy}"));
            for (var i = 0; i < texts.Count; i++)
                File.WriteAllText(Path.Combine(directory.FullName, $"example-{i}.race"), texts[i]);
        }
    }
}
