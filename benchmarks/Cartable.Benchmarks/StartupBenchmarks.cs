using System.Diagnostics;
using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;

namespace Cartable.Benchmarks;

/// <summary>
/// The published Native AOT binary, run as a process: its start, its run and its exit, which a user feels on every
/// call. It is the binary that <c>just publish</c> leaves in artifacts/: publish it again after a change. The bytes
/// allocated are those of this process, which starts the binary, not the binary's.
/// </summary>
public class StartupBenchmarks
{
    readonly string binary = Path.Combine(
        Inputs.RepositoryRoot,
        "artifacts",
        RuntimeInformation.RuntimeIdentifier,
        OperatingSystem.IsWindows() ? "cartable.exe" : "cartable"
    );

    [GlobalSetup]
    public void SetUp()
    {
        if (!File.Exists(binary))
            throw new FileNotFoundException(
                $"No published binary: run `just publish {RuntimeInformation.RuntimeIdentifier}` first.",
                binary
            );
    }

    [Benchmark]
    public int Version()
    {
        var start = new ProcessStartInfo(binary, "--version") { RedirectStandardOutput = true };
        using var process = Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode;
    }
}
