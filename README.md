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

The [specification](docs/spec/race-v0.md) is frozen until five outside users have given feedback, apart from two
removals that the roadmap plans first. The first version will implement a core of the language; the features that the
specification lists as deferred wait for that feedback.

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

Nothing about Race itself, since no Race program runs. A first check of the pandas demo
([example 28](examples/28-pandas-best-trade/)), made on one laptop with scripts outside this repository, found that:

- the hand-written Rust loop ran about 200 times faster than the same loop in CPython;
- the whole program would gain less than 2 times, because starting Python and importing pandas take most of its time;
- Numba matched the Rust loop with one added line, and one line of NumPy beat both.

That demo does not make the case for Race. The next step measures five programs with scripts kept in this repository,
and publishes the table here, losing rows included.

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
