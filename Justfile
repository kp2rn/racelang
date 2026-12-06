#!/usr/bin/env -S just --justfile
# The commands of the repository: `just --list` shows them, `just ci` runs what CI runs. Needs just 1.56.0 or later
# (`[windows]` on a setting); eng/pyproject.toml pins the version that CI and the dev container run.

[windows]
set shell := ["powershell.exe", "-NoLogo", "-Command"]

alias ff := format-full
alias r := restore

# A tool of eng/pyproject.toml, at its version of eng/uv.lock, installed on first use.
tool := "uv run --project eng --locked --quiet"

[group("setup")]
[doc("Prepare a clone: .NET tools and packages, the pinned tools of eng/, and the git hooks of .githooks/.")]
setup: restore
    uv sync --project eng --locked
    git config core.hooksPath .githooks

[group("setup")]
[doc("Restore the .NET tools and the packages of the projects.")]
restore:
    dotnet tool restore
    dotnet restore

[group("checks")]
[doc("Run what CI runs: restore, check formatting, lint, then test (in order).")]
ci: restore format-check lint test

[group("checks")]
[doc("Check the formatting of C#, of the expected Rust, of race-std, of the Rust and the Race of the benchmark and of the scripts of eng/ (fails if a file needs formatting).")]
format-check:
    dotnet csharpier check .
    cargo fmt --all --check --manifest-path examples/Cargo.toml
    cargo fmt --all --check --manifest-path benchmarks/programs/Cargo.toml
    dotnet run --project apps/Cartable.Cli -- fmt --check benchmarks/programs
    {{ tool }} ruff format --check eng

[group("checks")]
[doc("Lint the scripts of eng/ (ruff, mypy), the spelling (typos), the Markdown (rumdl) and the workflows (actionlint, zizmor).")]
lint:
    {{ tool }} ruff check eng
    {{ tool }} mypy --config-file eng/pyproject.toml eng/commit-message.py eng/smoke.py eng/compare-benchmarks.py eng/bench.py
    {{ tool }} typos
    {{ tool }} rumdl check .
    {{ tool }} actionlint
    {{ tool }} zizmor --offline --quiet .github

[group("checks")]
[doc("Run every test: the self-tests of eng/, then .NET, the golden examples included (they need cargo). tests/README.md")]
test: test-scripts
    dotnet test

[group("checks")]
[doc("The tests of Cartable.Syntax: lexer, parser, formatter, diagnostics, languages, the cases of tests/, properties.")]
test-syntax:
    dotnet test --project tests/Cartable.Syntax.Tests

[group("checks")]
[doc("The tests of the cartable command, run inside the test process, in every language.")]
test-cli:
    dotnet test --project tests/Cartable.Cli.Tests

[group("checks")]
[doc("The golden examples: each source reads and is canonical; each expected crate passes cargo check and its doctests, and its program is built, run, and its output compared with expected/stdout.txt (the three that call Python run only when CARTABLE_PYTHON_EXAMPLES is 1); and the tests of race-std.")]
test-examples:
    dotnet test --project tests/Cartable.Examples.Tests

[group("checks")]
[doc("The self-tests of the scripts of eng/.")]
test-scripts:
    uv run --quiet eng/commit-message.py --test
    uv run --quiet eng/smoke.py --test
    uv run --quiet eng/compare-benchmarks.py --test
    uv run --quiet eng/bench.py --test

[group("checks")]
[doc("The .NET tests with code coverage, as Cobertura files in TestResults/: the paths no test reaches.")]
coverage:
    dotnet test --project tests/Cartable.Syntax.Tests --coverage --coverage-output-format cobertura --coverage-output syntax.cobertura.xml
    dotnet test --project tests/Cartable.Cli.Tests --coverage --coverage-output-format cobertura --coverage-output cli.cobertura.xml

[group("checks")]
[doc("Check a published cartable binary as a release does: just smoke artifacts/linux-x64/cartable")]
smoke binary:
    uv run --quiet eng/smoke.py {{ binary }}

[group("checks")]
[doc("Rewrite every expected output (tests/errors and the snapshots of the tests) from the current code; review with git diff.")]
update-expected $CARTABLE_UPDATE_EXPECTED="1":
    dotnet test

[group("hooks")]
[doc("The checks of the pre-commit hook: formatting, lint and spelling, without cargo.")]
pre-commit: lint
    dotnet csharpier check .
    {{ tool }} ruff format --check eng

[group("hooks")]
[doc("The tests of the pre-push hook: the .NET tests, without the golden examples that need cargo.")]
pre-push: test-syntax test-cli

[group("formatting")]
[doc("Format C#, the expected Rust of the golden examples, race-std, the Rust of the benchmark and the scripts of eng/.")]
format:
    dotnet csharpier format .
    cargo fmt --all --manifest-path examples/Cargo.toml
    cargo fmt --all --manifest-path benchmarks/programs/Cargo.toml
    {{ tool }} ruff format eng

[group("formatting")]
[doc("Sort .NET files with dotnet-sort, format every file, then check the formatting (in order).")]
format-full: sort format format-check

[group("formatting")]
[doc("Sort .NET files with dotnet-sort.")]
sort:
    dotnet dotnet-sort -a=ri -s=a

[group("cartable")]
[doc("Run the cartable command from the sources, for example: just cartable fmt --check examples")]
cartable *args:
    dotnet run --project apps/Cartable.Cli -- {{ args }}

[group("benchmarks")]
[doc("Run the benchmarks of cartable (benchmarks/README.md): a filter picks the families, the options of BenchmarkDotNet follow, such as --job short, or --runtimes nativeaot10.0 for Native AOT: just bench-cartable '*Lexer*'")]
bench-cartable filter="*" *args:
    dotnet run --project benchmarks/Cartable.Benchmarks --configuration Release -- --filter "{{ filter }}" {{ args }}

[group("release")]
[doc("Publish cartable with Native AOT for a platform into artifacts/, as a release does: just publish linux-x64")]
publish rid:
    dotnet publish apps/Cartable.Cli --configuration Release --runtime {{ rid }} --output artifacts/{{ rid }}

[group("bench")]
[doc("Measure the workloads of benchmarks/programs in every version and print the tables, in the dev container: just bench --only nbody")]
bench *args:
    uv run --quiet eng/bench.py {{ args }}
