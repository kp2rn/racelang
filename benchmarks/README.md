# Benchmarks

For contributors who make Cartable faster or lighter: what the benchmarks of `Cartable.Benchmarks` measure, how to run
them on the JIT and on Native AOT, how to compare two versions of the code, and how to read the results. They run on
BenchmarkDotNet. Every build compiles them, but neither `dotnet test` nor CI runs them, and no result is kept in the
repository: each run writes its own to `artifacts/`, which git ignores.

## What they measure

Each family is a class, which the filter of `just bench-cartable` picks by name.

| Family | What it measures | Sources |
|--------|------------------|---------|
| `LexerBenchmarks` | `Lexer.Lex`: the text into tokens and trivia | all |
| `LayoutBenchmarks` | `Layout.Apply`: the NEWLINE, INDENT and DEDENT tokens added | all |
| `ParserBenchmarks` | `Parser.Parse`: the tokens into the green tree | all |
| `RedTreeBenchmarks` | A new red tree read whole: every token and its span (`Tokens`), every node and its span (`Nodes`) | all |
| `FormatterBenchmarks` | `Formatter.Format` on a text in canonical form (`AlreadyFormatted`) and on one that changes (`Changing`), and the check of its output alone (`Check`) | all but `ErrorPerLine` |
| `PipelineBenchmarks` | `SyntaxTree.Parse`, then parse and format: the stages together | the examples |
| `DiagnosticsBenchmarks` | `DiagnosticFormatter.Layout` of each error of `ErrorPerLine`, in English and in French; the time is per diagnostic | `ErrorPerLine` |
| `RaceDocBenchmarks` | `DocComment.Of` on every member, and `DocComment.OfModule` | `Examples1M`, `DocTags` |
| `MessagesBenchmarks` | The message of a diagnostic: its template found (`Lookup`), written by ICU MessageFormat (`Format`), both (`Message`), in English and in French | |
| `FmtBenchmarks` | `cartable fmt --check` and `cartable fmt` run in the process, as `CartableApp` runs them, on a temporary folder that holds the examples several times (`Copies`) | the examples |
| `ExplainBenchmarks` | `cartable explain` run in the process | |
| `StartupBenchmarks` | `cartable --version` of the published Native AOT binary, run as a process | |

The sources are built at set-up, the same on every run (`Inputs.cs`), all in canonical form but the last:

- `Examples100K`, `Examples1M`, `Examples10M`: the golden examples one after the other up to each size, so that a
  slope can be read;
- shapes of about a megabyte that stress one path each: one list literal of many elements (`LongList`), lines of
  brackets nested as deep as the parser takes (`DeepNesting`), one doc comment of many tags (`DocTags`), many one-line
  constants (`ManyDeclarations`), a function with an error on each line (`ErrorPerLine`).

`StartupBenchmarks` runs the binary that `just publish <rid>` leaves in `artifacts/<rid>/`: publish it first, and
again after each change, as the benchmark measures the binary it finds, and fails, saying why, when there is none.

## Running them

`just bench-cartable` runs every family on the JIT and prints a table for each. A filter on the full name of the
benchmarks runs some of them, and the options of BenchmarkDotNet follow it:

```sh
just bench-cartable                                     # everything, for numbers to keep; it takes long
just bench-cartable '*Lexer*'                           # one family
just bench-cartable '*Formatter*' --job short           # a quick look: fewer iterations, a wider error
just bench-cartable '*Lexer*' --job short --inProcess   # quicker still: no copy of the project built first
just bench-cartable '*' --runtimes nativeaot10.0        # on Native AOT, as cartable ships
just bench-cartable '*' --list flat                     # the names, without running anything
```

By default each benchmark runs in a process of its own, warms up, then repeats until the error of its mean is small:
those are the numbers to keep. Before each run, BenchmarkDotNet builds a copy of the project, which `--inProcess`
skips by running every benchmark in the process of the command, less isolated.

With `--runtimes nativeaot10.0`, BenchmarkDotNet compiles that copy with Native AOT first, which takes minutes and
needs the C++ tools that `just publish` needs ([AGENTS.md](../AGENTS.md#traps)). On Windows, the linker cannot open a
path of more than 260 characters, and the copy lies deep in `bin/`: from a clone at a long path, give it a drive of
its own, `subst W: <clone>`, run from `W:\`, then remove the drive, `subst W: /D`.

## Comparing two versions

Keep a run of the code before the change in a folder of `artifacts/`, run the code after it, and compare the JSON
results of both with `eng/compare-benchmarks.py`:

```sh
just bench-cartable '*Lexer*' --artifacts artifacts/bench-base   # before the change
just bench-cartable '*Lexer*'                                    # after it, into artifacts/bench-cartable
uv run eng/compare-benchmarks.py artifacts/bench-base artifacts/bench-cartable
```

The script prints a Markdown table of the benchmarks that ran in both with the same options: each mean time, their
ratio, and whether the new one is faster, slower or the same, then the bytes allocated and their ratio. A time is
faster or slower only when the confidence intervals of the two means do not overlap and the means differ by more than
the noise between two runs of the same code (`NOISE` in the script). Run both on the same machine, plugged in, with
nothing else running: allocation is exact, time is not.

## Reading the tables

BenchmarkDotNet explains its columns under each table; three are added:

| Column | Meaning |
|--------|---------|
| Mean | The mean time of one operation: one run of the method on its whole source |
| Error, StdDev | Half the 99.9 % confidence interval of the mean, and the standard deviation of the iterations |
| Gen0, Gen1, Gen2 | Garbage collections per 1,000 operations, by generation |
| Allocated | Managed bytes allocated by one operation |
| Time/MB | The mean time per megabyte of source (1 MB = 1,048,576 bytes): the stages and the sizes compare on it |
| Allocated/B | Bytes allocated per byte of source |
| Time/file | The mean time per file of the folder, for `FmtBenchmarks` |

A stage that scales linearly has about the same Time/MB on `Examples100K`, `Examples1M` and `Examples10M`; a Time/MB
that grows with the size is a path to look at, and so is a shape whose Time/MB is far above the examples'.
