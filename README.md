<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="branding/logo/racelang-logo-dark.svg">
    <img alt="RaceLang" src="branding/logo/racelang-logo.svg" width="360">
  </picture>
</p>

RaceLang, Race for short, is a typed, indentation-based programming language meant to compile to Rust that you can
read and keep. Race is the language and Cartable its tool, with the command `cartable`, as cargo is the tool of Rust.
It is an early experiment.

## Status

**No Race program runs yet.** The compiler, written in C#, reads Race and formats it:

- `cartable fmt` gives a `.race` file its one canonical layout;
- `cartable explain` explains an error, given its name or its code;
- each syntax error is explained on its line, in English or French.

Type checking, ownership analysis, Rust generation, `cartable run`, Python interop and editor support do not exist yet,
and there is no release. The [golden examples](examples/) show Race programs beside the Rust the compiler should
generate for them; that Rust is written by hand.

The [specification](docs/spec/race-v0.md) is frozen until five outside users have given feedback, apart from its
section 17, the Rust it asks for, which is corrected before an emitter is written: the
[measures](#what-has-been-measured) found it too slow on two programs. The first version will implement a core of the
language; the features that the specification lists as deferred wait for that feedback.

## The bet

A Python program that works on objects, text and dictionaries, the kind NumPy cannot vectorize and Numba cannot
compile, can be rewritten in Race line by line, compiled to idiomatic Rust with ownership worked out by the compiler,
and run close to the speed of hand-written Rust, while it still calls its Python libraries through an embedded
interpreter. The output is meant to be a Rust crate that a person can read, review and keep: if Race stopped, the
code would still be Rust.

None of this is proven. The [roadmap](docs/roadmap.md) tests it in three steps, each with a stop criterion written in
advance: measure the speed-up by hand, run a first Race program, then put Race in front of five outside users.
If the numbers or the users say the bet is wrong, this page will say so.

## Who writes it

One person, Killian Pierron, builds Race with an AI coding assistant, Claude, which writes most of the code and the
documents. He decides the design and what is merged, and answers for it.

## What has been measured

No Race program runs yet: the Race spec column is the Rust that the specification asks the compiler to emit for each
Race program, written by hand from its rules. [benchmarks/programs](benchmarks/programs/) holds the pandas demo, four
programs of [pyperformance](https://github.com/python/pyperformance) and two more, which the project did not write,
each as the original Python, the best version that stays in Python, Rust written by hand, a port to Race and its Rust.
`just bench` builds them in the dev container, checks that every version prints the same result, and measures the
work, the whole program, the build and the memory, in rounds that run every version in turn.

The best run of the work, as times of the Rust written by hand (lower is better). CPython 3.15 is the default build,
and beside it is its free-threaded build; PyPy is PyPy 8.0.1, which implements Python 3.12; the last column is the
Race spec without the overflow checks that rule 28 adds:

| Workload          | CPython 3.15 | Free-threaded | Best Python | Race spec | Without rule 28 |
|-------------------|--------------|---------------|-------------|-----------|-----------------|
| pandas-best-trade | 169x         | 220x          | Numba, 1.3x | 1x        | 1x              |
| richards          | 86x          | 99x           | PyPy, 2.82x | 1x        | 1x              |
| raytrace          | 239x         | 277x          | PyPy, 8.4x  | 4.4x      | 4.3x            |
| go                | 16x          | 18x           | PyPy, 6.8x  | 1.2x      | 1.2x            |
| nbody             | 101x         | 126x          | Numba, 1.8x | 4.4x      | 4.3x            |

Both tests of K1 measure against the same baseline: the fastest Rust by hand that was found for the same algorithm.
raytrace keeps its shapes in an enum, nbody computes `d ** -1.5` with a square root, and richards is tuned. A Rust
developer could as well write raytrace with `Box<dyn Shape>`, or nbody with `powf`, and the verdict depends on that
choice:

| Rust by hand                                            | Best Python within 3 times | Race spec over 1.5 times |
|---------------------------------------------------------|----------------------------|--------------------------|
| The fastest found: an enum in raytrace, `sqrt` in nbody | 3 of 5                     | 2 of 5                   |
| `Box<dyn>` in raytrace                                  | 4 of 5                     | 1 of 5                   |
| `powf` in nbody                                         | 3 of 5                     | 1 of 5                   |
| Both                                                    | 4 of 5                     | 0 of 5                   |

- Something that stays in Python comes within three times of Rust on three programs: Numba on the two numeric loops,
  and PyPy on richards, near the line. On raytrace and go, PyPy stays 7 to 8 times slower.
- The Rust of the specification loses on two programs, and two rules cause most of it: `**` becomes `powf` (nbody),
  and an interface becomes `Box<dyn>` (raytrace). Without them, raytrace comes to 1.47 times, and nbody to 1.53, still
  on the line: the rest of nbody's gap comes from the port, which reads its pairs of bodies by their positions in a
  list.
- nbody's square root, by hand and in Numba, rounds `d ** -1.5` otherwise than Python's `pow`: it trades the last bits
  of the result for speed. With `powf`, the Rust by hand takes 3.8 times as long, and Numba about three times.
- The Rust of the specification runs the loop of the pandas demo as fast as the Rust by hand, but its whole program
  takes 389 ms, against 5 ms: starting Python and importing pandas take it. Every version keeps the quadratic pairs of
  the demo; one line of NumPy with a running minimum would beat them all.

Two more programs, which K1 does not count since they came after it: k-nucleotide of the Computer Language
Benchmarks Game, a map with text keys, and generators of pyperformance, recursive generators in Python itself.

| Workload    | CPython 3.15 | Best Python | Race spec | Race spec without what it undoes                    |
|-------------|--------------|-------------|-----------|-----------------------------------------------------|
| knucleotide | 3.23x        | PyPy, 2.98x | 25x       | 1.9x without rule 47; 1.43x without rules 47 and 18 |
| generators  | 161x         | PyPy, 117x  | 76x       | 64x without `dyn`                                   |

- k-nucleotide: rule 47 walks a text from its start for each bound of a slice, so the loop becomes quadratic. With
  slices of bytes it comes to 1.9 times, and without the copy of its key that rule 18 makes at each update, to 1.43.
  Python itself comes within about three times here.
- generators: rule 29 makes a generator of each subtree, kept in a `Box<dyn Iterator>`, where the Rust by hand walks
  the tree with a stack; without `dyn`, 64 times. The walk by hand takes 0.2 ms, so these ratios moved the most: the
  Race spec at 29 to 76 times over three runs. The copy that rule 29 makes at each `yield` costs nothing on these
  integers, and no program measures a constant text returned with an allocation (rule 26).

What this does not show: no emitter exists, so the Rust of the specification was written by hand from its rules; the
ports are restructured where Race's memory rules ask for it; the loop leaves out the start of a JIT, while PyPy's whole
program of richards takes 150 ms, 17 times that of the Rust by hand; Cython, mypyc, GraalPy and Nuitka were not tried;
and all of it ran on one shared laptop.

Measured in the dev container, on a laptop (AMD Ryzen 5 5500H, 8 logical cores, 6.7 GiB of memory in the virtual
machine of Docker Desktop), while another engineer ran BenchmarkDotNet and .NET builds on it, with an editor and the
antivirus busy too and 1.7 GiB of its 13.9 GiB of memory free. The rounds run the versions of a workload in turn, so
that such load hits them alike. The tables are the first of three runs: the third gave the same counts; the second,
under heavier load, made PyPy up to 2.6 times slower and counted 2 of 5 on the first test, under every baseline.
`just bench` prints the machine, every version with its median, and the rows without rules 28, 22, 47 and 18 and
without `dyn`.

## Try it

`cartable fmt` and `cartable explain` run from the sources with the .NET SDK of [global.json](global.json):

```sh
git clone https://github.com/kp2rn/racelang && cd racelang
dotnet run --project apps/Cartable.Cli -- explain invalid-declaration
dotnet run --project apps/Cartable.Cli -- fmt --check examples
```

[docs/getting-started.md](docs/getting-started.md) takes a first file through both commands. This is what Race looks
like:

```race
private fn main()
    names is ["Ada", "Linus"]
    for name in names
        print("Hello, {name}!")
```

## Contributing

Questions and bug reports are welcome as [issues](https://github.com/kp2rn/racelang/issues).
[CONTRIBUTING.md](CONTRIBUTING.md) explains how to propose a change, and [AGENTS.md](AGENTS.md) how the repository
works.

## License

RaceLang is created and developed by Killian Pierron (<contact@kp2rn.cloud>) and available under either the
[MIT license](LICENSE-MIT) or the [Apache License 2.0](LICENSE-APACHE), at your option.
