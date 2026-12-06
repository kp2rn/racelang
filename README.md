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
Race program, written by hand from its rules. [benchmarks/programs](benchmarks/programs/) holds the pandas demo and four
programs of [pyperformance](https://github.com/python/pyperformance) that the project did not write, each as the
original Python, the best version that stays in Python, Rust written by hand, a port to Race and its Rust.
`just bench` builds them in the dev container, checks that every version prints the same result, and measures the
work, the whole program, the build and the memory.

The best of ten runs of the work, as times of the Rust written by hand (lower is better); the last column is the same
Rust without the overflow checks that rule 28 of the specification adds:

| Workload          | CPython 3.15t | Best Python     | Race spec | Race spec without rule 28 |
|-------------------|---------------|-----------------|-----------|---------------------------|
| pandas-best-trade | 224x          | Numba, 1.3x     | 1x        | 1x                        |
| richards          | 84x           | PyPy 3.12, 2.4x | 0.86x     | 0.87x                     |
| raytrace          | 278x          | PyPy 3.12, 9.7x | 4.3x      | 4.3x                      |
| go                | 18x           | PyPy 3.12, 6.2x | 1x        | 1x                        |
| nbody             | 124x          | Numba, 1.7x     | 4.3x      | 4.3x                      |

- Something that stays in Python comes within three times of Rust on three programs: Numba on the two numeric loops,
  PyPy on richards. On raytrace and go, PyPy stays 6 to 10 times slower.
- The Rust of the specification loses on two programs, and two rules cause it: `**` becomes `powf` (nbody), and an
  interface becomes `Box<dyn>` (raytrace). Without them, both come to 1.5 times the Rust written by hand.
- The pandas demo runs its loop as fast as Rust, but its whole program takes 403 ms, against 4.96 ms for the Rust
  written by hand: starting Python and importing pandas take it.

Measured in the dev container, on a laptop (AMD Ryzen 5 5500H, 8 logical cores, 6.7 GiB of memory for the container)
on which another engineer was building at the same time: the table is the first of three runs, and the two others gave
the same counts. `just bench` prints the machine, every version, the medians and the cost of each rule.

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
