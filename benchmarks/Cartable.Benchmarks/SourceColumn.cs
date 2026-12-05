using System.Globalization;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace Cartable.Benchmarks;

/// <summary>
/// A column of the summary that divides a result by what the benchmark read: the bytes of its <see cref="Source"/>, or
/// of its copies of the examples and their files (<see cref="FmtBenchmarks.Copies"/>). The sizes come from
/// <see cref="Inputs"/>, which builds the same texts in the process that writes the summary. A megabyte is 1,048,576
/// bytes, as in the Allocated column.
/// </summary>
internal sealed class SourceColumn(
    string name,
    string legend,
    Func<BenchmarkReport, (long Bytes, int? Files), CultureInfo, string?> value
) : IColumn
{
    const double Megabyte = 1024 * 1024;

    public static readonly IColumn TimePerMegabyte = new SourceColumn(
        "Time/MB",
        "Mean time per megabyte of source (1 MB = 1,048,576 bytes)",
        (report, size, culture) => Milliseconds(report.ResultStatistics!.Mean / (size.Bytes / Megabyte), culture)
    );

    public static readonly IColumn AllocatedPerByte = new SourceColumn(
        "Allocated/B",
        "Bytes allocated per byte of source",
        (report, size, culture) =>
            report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase) is { } allocated
                ? (allocated / (double)size.Bytes).ToString("0.0", culture)
                : null
    );

    public static readonly IColumn TimePerFile = new SourceColumn(
        "Time/file",
        "Mean time per file of the folder",
        (report, size, culture) => size.Files is { } files ? Milliseconds(report.ResultStatistics!.Mean / files, culture) : null
    );

    public string Id => nameof(SourceColumn) + ColumnName;

    public string ColumnName => name;

    public bool AlwaysShow => false;

    // After Allocated, the last of the metrics.
    public ColumnCategory Category => ColumnCategory.Metric;

    public int PriorityInCategory => 100;

    public bool IsNumeric => true;

    public UnitType UnitType => UnitType.Dimensionless;

    public string Legend => legend;

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase) => GetValue(summary, benchmarkCase, summary.Style);

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase, SummaryStyle style) =>
        summary[benchmarkCase] is { ResultStatistics: not null } report
        && SizeOf(benchmarkCase) is { } size
        && value(report, size, style.CultureInfo) is { } text
            ? text
            : "-";

    public bool IsDefault(Summary summary, BenchmarkCase benchmarkCase) => GetValue(summary, benchmarkCase) == "-";

    public bool IsAvailable(Summary summary) => true;

    public override string ToString() => ColumnName;

    // What a benchmark reads, from its parameters; null when it reads no source, as a message or a process does.
    static (long Bytes, int? Files)? SizeOf(BenchmarkCase benchmarkCase) =>
        benchmarkCase.Parameters[nameof(Source)] is Source source ? (Inputs.Bytes(source), null)
        : benchmarkCase.Parameters[nameof(FmtBenchmarks.Copies)] is int copies
            ? (copies * Inputs.ExampleBytes, copies * Inputs.Examples.Count)
        : null;

    static string Milliseconds(double nanoseconds, CultureInfo culture) =>
        (nanoseconds / 1e6).ToString(nanoseconds < 1e7 ? "0.000" : "0.0", culture) + " ms";
}
