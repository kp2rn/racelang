# Tests

For contributors who change the compiler or its tests: what each family of tests checks, how to run it, and how to
accept a changed output. Each family of tests has one role and one command. `just test` runs
them all; CI runs `just ci` on Windows and Linux.

| Family | What it checks | Where | Command |
|--------|----------------|-------|---------|
| Unit | The lexer, layout, parser, tree, formatter, RaceDoc reader, diagnostics and languages | `Cartable.Syntax.Tests` | `just test-syntax` |
| File cases | A broken file gives the errors its first line names, shown as its expected output holds them in each language; a source and its tokens and tree; a messy source and its canonical form | `errors/`, `syntax/`, `format/` | `just test-syntax` |
| Properties | Variations of the examples and of the cases of `tests/`, made from a fixed seed, read without an exception and give back their text, and their errors show in every language; those made to keep a valid source valid read without errors; formatting is stable and changes only spaces, line breaks, trailing commas and the order of modifiers, also at a width of 40 columns, where a `line-too-long` names each line still wider | `Cartable.Syntax.Tests/Properties` | `just test-syntax` |
| Catalog and languages | Every diagnostic is explained in every language and reached by a test; every text exists in every language with the same arguments and is a valid template; plurals follow CLDR | `Cartable.Syntax.Tests/Diagnostics`, `Cartable.Cli.Tests/LanguageTests.cs` | `just test-syntax`, `just test-cli` |
| Documentation | Every `race` block of the documentation reads | `Cartable.Syntax.Tests/Documentation` | `just test-syntax` |
| Command line | The whole output of `cartable` in English, French and two pseudo-languages, with its exit codes, run inside the test process | `Cartable.Cli.Tests` | `just test-cli` |
| Published binary | The binary as it ships: it starts, speaks its languages, formats, explains, gives its exit codes | `eng/smoke.py` | `just smoke <binary>` |
| Golden examples | The examples read without errors, give back their text, are canonical; their expected Rust passes `cargo check` and its doctests, its traces name the lines of the source, and each program prints its `expected/stdout.txt`; the crate `race-std` passes its tests | `Cartable.Examples.Tests`, `packages/race-std/tests` | `just test-examples` |
| Scripts | The self-test of each script of `eng/` | `eng/*.py --test` | `just test-scripts` |
| Coverage | The paths no test reaches, as Cobertura files in `TestResults/` | all .NET tests | `just coverage` |

## Expected outputs

An expected output is a file of the repository: `tests/errors/*.txt`, `tests/syntax/*.txt`, `tests/format/*.txt`, the
snapshots of `Cartable.Cli.Tests/Expected/` and `Cartable.Syntax.Tests/Expected/`, `docs/diagnostics.md`, and the
`expected/stdout.txt` of each example. A test compares the output with its file ([Expected.cs](Expected.cs)). To
accept a change:

1. when the change alters the errors of a case of `errors/`, edit its `// expect:` line first: until that line names
   them, `just update-expected` fails on that case and leaves its `.txt` as it was;
2. run `just update-expected`, which rewrites every expected file from the current code;
3. review the change with `git diff`: each line that changed is a change users will see;
4. commit the files with the change that made them.

Adding a case is adding a file: a `.race` file in `errors/`, `syntax/` or `format/`, then `just update-expected`
writes its expected output beside it. A case of `errors/` starts with a line that a person writes, such as
`// expect: invalid-declaration:DeclareWithEquals`: the slugs of the errors it must give, in order, each with its
message where its entry holds several, as in `invalid-inheritance:ExtendsFirst`. The test checks them, and
`just update-expected` never changes that line.

## Teaching errors

Each file of `errors/` shows one kind of mistake, most of them habits from Python, C#, Rust or JavaScript; the `.txt`
file beside it is exactly what Cartable prints for it in English, and the `.fr.txt` file in French. A message says what
is wrong and how to fix it, in Race terms. One mistake gives one error, and a line at most one: the parser reads on
without reporting what follows from it. The output shows a message that comes back with the same values once, with a
note that lists its other lines, while the `// expect:` line names every error.

## Rules

- Tests are deterministic: variations come from a fixed seed, every test project runs in English with invariant
  number formats ([TestCulture.cs](TestCulture.cs)), and a test that needs another language or `CARTABLE_LANG` asks for
  it rather than reading the machine's.
- Tests run in parallel and in any order: none writes outside its own temporary folder, but `just update-expected`.
- The golden examples need cargo (trait `Requires=cargo`): without it, they are skipped and say why. Their first run
  downloads the crates of `examples/Cargo.lock` from crates.io; the examples that use Python need the CPython of
  `.python-version` (`uv python install`). The dev container and CI have all three. The programs that call Python run
  only with `CARTABLE_PYTHON_EXAMPLES=1`, where that CPython links and has numpy, pandas and matplotlib, as in the Linux
  job of CI: elsewhere they are skipped.
- Fuzzing waits for later; speed is measured apart, by the benchmarks of [benchmarks/](../benchmarks/README.md).
