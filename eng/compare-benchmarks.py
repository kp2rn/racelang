# /// script
# requires-python = ">=3.15"
# ///
"""Compare two runs of the benchmarks of Cartable: the time and the allocation of each benchmark in both.

Each run is a folder where BenchmarkDotNet wrote its results: `just bench-cartable` writes to artifacts/bench-cartable,
and `--artifacts <folder>` elsewhere (benchmarks/README.md). The script reads the `*-report-full.json` files of both
and pairs the benchmarks that ran with the same job and parameters. A time is faster or slower when the confidence
intervals of the two means do not overlap and the means differ by more than the noise between two runs; else it is
the same.

    uv run eng/compare-benchmarks.py artifacts/bench-base artifacts/bench-cartable   compare a run with a baseline
    uv run eng/compare-benchmarks.py --test                                         the self-test
"""

import json
import sys
from pathlib import Path
from typing import Any, NamedTuple

NOISE = 0.05
"""How much two runs of the same code differ on a desktop machine: a smaller change is never called a change."""


class Result(NamedTuple):
    """One benchmark of a run: its name, its mean time, the confidence interval of the mean, its allocation."""

    name: str
    mean: float
    lower: float | None
    upper: float | None
    allocated: int | None


def read_run(folder: Path) -> dict[str, Result]:
    """Read the results of a run, keyed by benchmark, job and parameters; a newer file wins over an older one."""
    results: dict[str, Result] = {}
    for report in sorted(folder.rglob("*-report-full.json"), key=lambda path: path.stat().st_mtime):
        with report.open(encoding="utf-8") as file:
            results |= parse_report(json.load(file))
    return results


def parse_report(report: dict[str, Any]) -> dict[str, Result]:
    """Read the benchmarks of one JSON report of BenchmarkDotNet; a benchmark that failed has no statistics."""
    results = {}
    for benchmark in report["Benchmarks"]:
        statistics = benchmark.get("Statistics")
        if not statistics:
            continue
        interval = statistics.get("ConfidenceInterval") or {}
        parameters = f"({benchmark['Parameters']})" if benchmark.get("Parameters") else ""
        results[benchmark["DisplayInfo"]] = Result(
            name=f"{benchmark['Type']}.{benchmark['Method']}{parameters}",
            mean=statistics["Mean"],
            lower=number(interval.get("Lower")),
            upper=number(interval.get("Upper")),
            allocated=(benchmark.get("Memory") or {}).get("BytesAllocatedPerOperation"),
        )
    return results


def number(value: object) -> float | None:
    """Return a number of the report, or None where BenchmarkDotNet wrote an empty text, as for a single iteration."""
    return float(value) if isinstance(value, int | float) else None


def verdict(base: Result, new: Result) -> str:
    """Say whether the new time is faster, slower or the same as the base, or `?` without confidence intervals."""
    if base.lower is None or base.upper is None or new.lower is None or new.upper is None:
        return "?"
    change = new.mean / base.mean
    if new.upper < base.lower and change < 1 - NOISE:
        return "faster"
    if new.lower > base.upper and change > 1 + NOISE:
        return "slower"
    return "same"


def duration(nanoseconds: float) -> str:
    """Write a time with the unit that keeps it short."""
    for unit, scale in (("s", 1e9), ("ms", 1e6), ("us", 1e3)):
        if nanoseconds >= scale:
            return f"{nanoseconds / scale:.2f} {unit}"
    return f"{nanoseconds:.1f} ns"


def size(count: int | None) -> str:
    """Write a number of bytes with the unit that keeps it short, as the Allocated column does (1 KB = 1024 B)."""
    if count is None:
        return "-"
    for unit, scale in (("GB", 1024**3), ("MB", 1024**2), ("KB", 1024)):
        if count >= scale:
            return f"{count / scale:.2f} {unit}"
    return f"{count} B"


def ratio(new: float | None, base: float | None) -> str:
    """Write new / base, or `-` when one is missing or the base is zero."""
    return f"{new / base:.2f}" if new is not None and base else "-"


def compare(base: dict[str, Result], new: dict[str, Result]) -> list[str]:
    """Lay out the comparison as the lines of a Markdown table, then how many benchmarks only one run has."""
    lines = [
        "| Benchmark | Base | New | Ratio | Time | Base allocated | New allocated | Ratio |",
        "|-----------|-----:|----:|------:|------|---------------:|--------------:|------:|",
    ]
    for key in sorted(base.keys() & new.keys(), key=lambda key: base[key].name):
        old, now = base[key], new[key]
        lines.append(
            f"| {old.name} | {duration(old.mean)} | {duration(now.mean)} | {ratio(now.mean, old.mean)} "
            f"| {verdict(old, now)} | {size(old.allocated)} | {size(now.allocated)} "
            f"| {ratio(now.allocated, old.allocated)} |"
        )
    if base.keys() != new.keys():
        lines.append(
            f"Not compared, in one run only: {len(base.keys() - new.keys())} of the base run, "
            f"{len(new.keys() - base.keys())} of the new run."
        )
    return lines


def self_test() -> None:
    """Check the pairing, the verdicts and the units on two made-up runs; raise AssertionError on a wrong answer."""

    def benchmark(method: str, mean: float, margin: float | str, allocated: int) -> dict[str, Any]:
        bounds = (mean - margin, mean + margin) if isinstance(margin, float) else ("", "")
        return {
            "DisplayInfo": f"LexerBenchmarks.{method}: DefaultJob [Source=Examples1M]",
            "Type": "LexerBenchmarks",
            "Method": method,
            "Parameters": "Source=Examples1M",
            "Statistics": {"Mean": mean, "ConfidenceInterval": {"Lower": bounds[0], "Upper": bounds[1]}},
            "Memory": {"BytesAllocatedPerOperation": allocated},
        }

    base = parse_report(
        {
            "Benchmarks": [
                benchmark("Faster", 100e6, 1e6, 2048),
                benchmark("Slower", 100e6, 1e6, 2048),
                benchmark("Noise", 100e6, 1e6, 2048),
                benchmark("Overlap", 100e6, 30e6, 2048),
                benchmark("Single", 100e6, "", 2048),
                benchmark("Gone", 100e6, 1e6, 2048),
                {"DisplayInfo": "LexerBenchmarks.Failed: DefaultJob", "Statistics": None},
            ]
        }
    )
    new = parse_report(
        {
            "Benchmarks": [
                benchmark("Faster", 50e6, 1e6, 1024),
                benchmark("Slower", 150e6, 1e6, 4096),
                benchmark("Noise", 103e6, 1e6, 2048),
                benchmark("Overlap", 70e6, 30e6, 2048),
                benchmark("Single", 50e6, "", 2048),
                benchmark("Added", 100e6, 1e6, 2048),
            ]
        }
    )
    verdicts = {
        base[key].name.split(".")[1].split("(")[0]: verdict(base[key], new[key]) for key in base.keys() & new.keys()
    }
    assert verdicts == {"Faster": "faster", "Slower": "slower", "Noise": "same", "Overlap": "same", "Single": "?"}, (
        verdicts
    )
    lines = compare(base, new)
    assert lines[2].startswith("| LexerBenchmarks.Faster(Source=Examples1M) | 100.00 ms | 50.00 ms | 0.50 | faster"), (
        lines[2]
    )
    assert lines[2].endswith("| 2.00 KB | 1.00 KB | 0.50 |"), lines[2]
    assert lines[-1] == "Not compared, in one run only: 1 of the base run, 1 of the new run.", lines[-1]
    assert (duration(1.5e9), duration(999.0), size(512), size(3 * 1024**2)) == (
        "1.50 s",
        "999.0 ns",
        "512 B",
        "3.00 MB",
    )
    print("compare-benchmarks: 12 cases pass")


def main() -> None:
    """Compare the two runs given on the command line, or run the self-test."""
    if sys.argv[1:] == ["--test"]:
        self_test()
        return
    if len(sys.argv) != 3:
        sys.exit("usage: compare-benchmarks.py <base run folder> <new run folder> | --test")
    base, new = (read_run(Path(folder)) for folder in sys.argv[1:])
    for folder, run in zip(sys.argv[1:], (base, new), strict=True):
        if not run:
            sys.exit(f"No results of BenchmarkDotNet in {folder}: no *-report-full.json under it.")
    if not base.keys() & new.keys():
        sys.exit("No benchmark ran in both with the same job and parameters: run both with the same options.")
    print("\n".join(compare(base, new)))


if __name__ == "__main__":
    main()
