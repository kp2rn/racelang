# Working on RaceLang

For anyone who changes this repository, people and AI agents alike: how it is built, the commands, the rules and the
traps. The same rules apply to every contribution, whoever or whatever wrote it; [CONTRIBUTING.md](CONTRIBUTING.md)
says how to propose a change.

## What this is

Race is a typed, indentation-based language that will compile to Rust; its tool is Cartable, with the command
`cartable` and the `Cartable.*` projects below. The compiler is written in C# on the Roslyn model; today it reads,
checks and formats Race (`cartable fmt`), and no Race program runs yet. The plan is in
[docs/roadmap.md](docs/roadmap.md), the language in [docs/spec/](docs/spec/), the designs of what is not built in
[docs/design/](docs/design/), the reasons in [docs/decisions/](docs/decisions/), and the code in
[docs/architecture.md](docs/architecture.md).

| Path | Content |
|------|---------|
| `packages/Cartable.Syntax/` | Lexer, layout, parser, syntax trees (generated from `Syntax.xml`), formatter, RaceDoc reader, diagnostics |
| `packages/Cartable.Syntax.Generator/` | The source generator of the syntax tree |
| `packages/race-std/` | A Rust crate: the Rust side of the Race library, in the cargo workspace of `examples/` |
| `apps/Cartable.Cli/` | The `cartable` command, published with Native AOT |
| `tests/` | The tests ([tests/README.md](tests/README.md)); `tests/errors/` holds broken files and the exact errors they give |
| `benchmarks/Cartable.Benchmarks/` | The benchmarks of Cartable, on BenchmarkDotNet: each stage and the command ([benchmarks/README.md](benchmarks/README.md)) |
| `examples/` | Golden examples: `main.race` and the Rust crate, written by hand, that the compiler should generate for it |
| `benchmarks/programs/` | The workloads of step 2 in every version, which `just bench` (`eng/bench.py`) measures in the dev container |
| `branding/` | Logos, icons and colors; `branding/README.md` has the rules for using them |
| `eng/` | Scripts (Python, run with `uv run`) and the pinned command-line tools (`pyproject.toml`, `uv.lock`) |

## Commands

Every command goes through the [Justfile](Justfile) (`just --list`). The [dev container](.devcontainer/) has every
tool at its pinned version; outside it, install the .NET SDK of `global.json`, rustup, uv and just 1.56 or later.

```sh
just setup            # once per clone: .NET tools and packages, the tools of eng/, the git hooks
just ci               # what CI runs: restore, format-check, lint, test
just test             # every test, the golden examples included (they need cargo); test-syntax, test-cli,
                      # test-examples, test-scripts run one family (tests/README.md)
just format           # format C#, the expected Rust, race-std and the scripts of eng/
just update-expected  # rewrite the expected outputs (tests/errors, snapshots), then review them with git diff
just smoke artifacts/win-x64/cartable.exe   # check a published binary, after just publish win-x64
just cartable fmt --check examples
just bench            # measure the workloads of benchmarks/programs/ in every version, in the dev container (about 20 min)
```

## Rules

- Read before writing: behavior comes from the code, not from a file name or a document that may be stale.
- `just ci` passes before a pull request. Commits follow Conventional Commits with the types and scopes of
  `eng/commit-message.py`; branches are `<type>/<topic>`; never skip the hooks (`--no-verify`).
- A decision record (`docs/decisions/`) is written only for a choice that is costly to reverse and has held for a
  week, and a decision on a topic that already has a record edits that record. Until then, the spec states the rule
  and the commit message gives the reason.
- The spec is frozen until five outside users have given feedback: no feature is added before then, and after that a
  feature starts with `.race` examples and their expected Rust. The expected crates of `examples/*/expected/` change
  only to fix a defect or to follow the spec.
- A document describes what exists, or says first that it is a plan; there is no status file, and ideas for later go
  to `IDEAS.md`.
- One fact, one place: no counts of tests, examples or diagnostics in prose, and no decision number in a text a user
  reads.
- A change updates the code, tests, `tests/errors`, spec and grammar it reaches, and only the documents its reader
  needs.
- Every text a user reads is a `.resx` key, in English and in French, in the same change ([Texts](#texts)).

## Code

- C#: CSharpier formats; `.editorconfig` and the analyzers of `Directory.Build.props` run in every build, and a
  warning fails it. One type per file, partial classes by topic, models as records, comments that say why.
- Nothing that Native AOT cannot compile: no reflection over types, no code generated at run time.
- Code, comments and docs are in English.
- An invalid input gives a diagnostic, never an exception; exceptions are bugs or environment failures.
- A diagnostic is an entry of `DiagnosticCatalog`, a rule of Race whose messages include the habits that break it: its
  slug names what is wrong, its code is the digit of its category then a number, and from the first release on neither
  is renamed nor reused. Its explanation is in `Resources/Explanations.resx`, and `just update-expected` writes
  `docs/diagnostics.md` and every output that shows codes.
- Python scripts in `eng/`: a PEP 723 header, type annotations, PEP 257 docstrings, a `--test` self-test; ruff and
  mypy check them.

## Texts

Cartable speaks English and French. The texts are in `packages/Cartable.Syntax/Resources/Messages.resx` (the compiler),
`Explanations.resx` beside it (`cartable explain`) and `apps/Cartable.Cli/Resources/Strings.resx` (the `cartable`
command). English is the `.resx` file; French is the `.fr.resx` file beside it, with the same keys. Each key has a
comment: where the text appears and what each hole holds.

Each text of `Messages.resx` and `Strings.resx` is one ICU MessageFormat template; `Explanations.resx` holds plain
text. A plural lists the CLDR categories of its language, and `other` is required. Each branch is a whole sentence,
`{count, plural, one {# file formatted} other {# files formatted}}`, never `# file{count, plural, ...}`: a text is
never joined from pieces. Code, options, paths, keywords and diagnostic names are never translated.

A message of `Messages.resx` says what is wrong, on the first line of its diagnostic; it may have parts, keys beside
it, each a whole template that takes the arguments of the message: `Key_help`, what to write, `Key_note`, why, and
`Key_label`, the label of its second place. They speak in one voice, in both languages:

- The first line says what is wrong in one clause, its subject the marked code ("this `(` is never closed"), or Race
  when it answers a habit ("Race writes `and`, not `&&`"). The help starts with a verb and shows the user's own code
  when the parser has it; the note says why. Each is one sentence, in lower case, without a final period, and the help
  and the note appear only when they add to the first line.
- Present tense and facts: no "must", "should", "please", "you", "invalid" or "illegal", and "expected X, found Y"
  only in `unexpected-token`. Never suggest code that Race refuses, and never name another language: quote the habit.
- One word per idea, the spec's: text, name, value, block, header, hole, arm, pattern, field, property, method,
  constructor; in French texte, nom, valeur, bloc, en-tête, emplacement, branche, motif, champ, propriété, méthode,
  constructeur. French uses the imperative with *vous*, a space before `:` and `;`, and avoids agreeing with a hole:
  "il faut un nom ici, pas `=>`".

To add a text, add its key and comment to the English file, to `MessageId` (compiler) or `UiText` (command line), and
to the French file; then run `just update-expected` and review the new outputs with `git diff`. Tests check that both
languages have every key, with the same holes, and that each template is valid.

## Traps

- Every text file is LF (`.gitattributes`); the golden tests compare bytes. On Windows, write files with LF, and from
  Python pass `newline="\n"`.
- Versions are pinned in one file each: `global.json`, `rust-toolchain.toml`, `.python-version`,
  `.config/dotnet-tools.json`, `eng/pyproject.toml`, and for the benchmark, `benchmarks/programs/pyproject.toml`.
  Never copy a version elsewhere.
- Without rustup, `rust-toolchain.toml` is ignored: a machine with another Rust checks the examples with it. CI and
  the dev container use the pinned one.
- A Native AOT publish needs the C++ tools of the platform: Visual Studio's on Windows (from Git Bash, the Visual
  Studio Installer folder must be on the `PATH` for `vswhere`), clang on Linux, Xcode's on macOS.
