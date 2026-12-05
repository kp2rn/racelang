# /// script
# requires-python = ">=3.15"
# ///
"""Measure the bet of Race: each workload of benchmarks/programs in every version, each checked against the others.

A workload is a folder of benchmarks/programs. Its versions are `original.py`, the Python program, run on CPython 3.15t
(the one of the dev container), on CPython 3.15 and on PyPy; `with_numba.py` and `with_numpy.py`, the same work with
those libraries; `hand/`, Rust written by hand; and `spec/`, the Rust that section 17 of the specification asks the
compiler to emit for `main.race`, built as rule 28 asks, then again without each thing that ABLATIONS undoes. Each
program takes a number of runs, prints the time of each run to standard error (`loop <seconds>`) and its result to
standard output: the results of a workload must be the same. The runtimes and packages that the dev container lacks
are those of benchmarks/programs/pins.toml, installed with uv into a work folder outside the repository, beside the
builds.

Run it in the dev container. It checks the Race sources with `race fmt --check` and the Rust with rustfmt and Clippy,
builds, measures, and prints the machine and the tables in Markdown; it stops with an error when two versions of a
workload print different results.

    uv run eng/bench.py                 build, check and measure every workload
    uv run eng/bench.py --only nbody    some workloads
    uv run eng/bench.py --test          the self-test
"""

import os
import platform
import re
import shutil
import statistics
import subprocess
import sys
import tempfile
import tomllib
from collections.abc import Callable, Mapping, Sequence
from pathlib import Path
from typing import Any, NamedTuple

ROOT = Path(__file__).resolve().parent.parent
PROGRAMS = ROOT / "benchmarks" / "programs"
WORK = Path(tempfile.gettempdir()) / "racelang-bench"
WORKLOADS = ("pandas-best-trade", "richards", "raytrace", "go", "nbody")
ENVIRONMENT = {key: value for key, value in os.environ.items() if key != "VIRTUAL_ENV"}
"""The environment of the tools and the programs: without the environment of this script, which uv would choose."""
PYTHON_ENVIRONMENT = ENVIRONMENT | {"PYTHONPYCACHEPREFIX": str(WORK / "pycache")}
"""The environment of the Python versions: their bytecode cache stays out of the repository."""

RUNS = 15
"""How many times the process that measures the loop runs the work; the first WARMUP runs are left out."""
WARMUP = 5
WHOLE = 5
"""How many processes run the work once each, to measure the whole program."""

DATA = {"pandas-best-trade": [ROOT / "examples" / "28-pandas-best-trade" / "trades.csv"]}
"""The files that a workload reads, copied into the folder where its versions run."""
NO_PYPY = {"pandas-best-trade"}
"""The workloads that PyPy cannot run: pandas 3.1.2 has no wheel for it."""

SPEC_LINTS = ["approx_constant", "excessive_precision", "manual_range_contains", "precedence", "redundant_slicing"]
"""The lints of Clippy that the Rust of the spec fails, each a finding: the hand-written Rust passes them all."""


def plain_indexes(source: str) -> str:
    """Undo rule 12: an index that is not proven is `&xs[i as usize]`, checked by Rust alone, not by race-std."""
    group = r"(?:[^()]|\((?:[^()]|\([^()]*\))*\))"
    call = re.compile(rf"race_std::item(_mut)?\(\s*(?:&(?:mut )?)?({group}+?),\s*({group}+?),?\s*\)")
    while True:
        source, count = call.subn(lambda m: f"(&{'mut ' if m[1] else ''}{m[2]}[({m[3]}) as usize])", source)
        if not count:
            return source


def square_roots(source: str) -> str:
    """Undo rule 22 in nbody: `x ** (-1.5)` and `x ** 0.5` with a square root, as the Rust by hand, not `powf`."""
    source = re.sub(r"dt \* \(([^()]+)\)\.powf\(-1\.5\)", r"dt / ((\1) * (\1).sqrt())", source)
    return re.sub(r"\(([^()]+)\)\.powf\(0\.5\)", r"(\1).sqrt()", source)


SCENE_ENUM = """#[derive(Debug)]
enum SceneObject {
    Sphere(Sphere),
    Halfspace(Halfspace),
}

impl SceneObject {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        match self {
            SceneObject::Sphere(object) => object.intersection_time(ray),
            SceneObject::Halfspace(object) => object.intersection_time(ray),
        }
    }

    fn normal_at(&self, p: Point) -> Vector {
        match self {
            SceneObject::Sphere(object) => object.normal_at(p),
            SceneObject::Halfspace(object) => object.normal_at(p),
        }
    }
}"""


def scene_enum(source: str) -> str:
    """Undo `Box<dyn>` in raytrace: the objects of the scene are an enum of their two classes, as the Rust by hand."""
    changes = [
        (
            "trait SceneObject: fmt::Debug {\n    fn intersection_time(&self, ray: Ray) -> Option<f64>;\n"
            "    fn normal_at(&self, p: Point) -> Vector;\n}",
            SCENE_ENUM,
        ),
        ("impl SceneObject for Sphere {", "impl Sphere {"),
        ("impl SceneObject for Halfspace {", "impl Halfspace {"),
        ("Box<dyn SceneObject>", "SceneObject"),
        ("Box::new(Sphere {", "SceneObject::Sphere(Sphere {"),
        ("Box::new(Halfspace::new(", "SceneObject::Halfspace(Halfspace::new("),
    ]
    for old, new in changes:
        if old not in source:
            sys.exit(f"bench: raytrace/spec has no {old!r}")
        source = source.replace(old, new)
    return source


INDEXES = "rule 12: an index that is not proven is `&xs[i as usize]`, checked by Rust alone, not by race-std"
ABLATIONS: dict[str, list[tuple[str, str, Callable[[str], str]]]] = {
    "richards": [("rule 12", INDEXES, plain_indexes)],
    "raytrace": [
        ("rule 12", INDEXES, plain_indexes),
        ("`dyn`", "`dyn`: the objects of the scene are an enum of their two classes, not `Box<dyn>`", scene_enum),
        ("`dyn` and rule 12", "`dyn` and rule 12: both changes", lambda source: plain_indexes(scene_enum(source))),
    ],
    "go": [("rule 12", INDEXES, plain_indexes)],
    "nbody": [
        ("rule 12", INDEXES, plain_indexes),
        ("rule 22", "rule 22: `** (-1.5)` and `** 0.5` with a square root, as by hand, not `powf`", square_roots),
        ("rules 22 and 12", "rules 22 and 12: both changes", lambda source: plain_indexes(square_roots(source))),
    ],
}
"""For a workload, changes of its spec crate that each undo something that section 17 asks: what it costs."""


class Run(NamedTuple):
    """A process that ran: its exit code, its outputs, its wall time and its peak memory in bytes."""

    code: int
    output: str
    error: str
    seconds: float
    peak: int


class Version(NamedTuple):
    """A way to run a workload: its name in the tables, its command without the number of runs, its environment."""

    name: str
    command: list[str]
    env: dict[str, str]
    build: tuple[float, float] | None = None


class Row(NamedTuple):
    """What a version gave: the loop times after the warm-up, the whole-program times and the peak memory."""

    version: Version
    loop: list[float]
    whole: list[float]
    peak: int


def capture(*command: str, env: Mapping[str, str] | None = None) -> str:
    """Run a tool from the root of the repository and give its standard output; stop on a failure."""
    done = subprocess.run(command, cwd=ROOT, env=env, capture_output=True, text=True, check=False)
    if done.returncode:
        sys.exit(f"bench: {' '.join(command[:3])} failed:\n{done.stdout}{done.stderr}")
    return done.stdout.strip()


def execute(command: Sequence[str], folder: Path, env: Mapping[str, str]) -> Run:
    """Run a command through the peak helper, which measures its wall time and the peak of its memory."""
    done = subprocess.run([str(WORK / "peak"), *command], cwd=folder, env=env, capture_output=True, check=False)
    error = done.stderr.decode()
    measured = dict(line.split(" ", 1) for line in error.splitlines()[-2:])
    return Run(done.returncode, done.stdout.decode(), error, float(measured["wall"]), int(measured["peak"]))


def loop_times(error: str) -> list[float]:
    """Read the times that a program prints to standard error, one `loop <seconds>` line per run."""
    return [float(line.split()[1]) for line in error.splitlines() if line.startswith("loop ")]


def duration(seconds: float) -> str:
    """Write a time with three significant digits and its unit."""
    for unit, scale in (("s", 1.0), ("ms", 1e-3)):
        if seconds >= scale * 0.9995:  # 999.7 ms is "1 s": three digits would write it "1e+03 ms"
            return f"{seconds / scale:.3g} {unit}"
    return f"{seconds * 1e6:.3g} µs"


def ratio(value: float, reference: float) -> str:
    """Write how many times a value is the reference."""
    return f"{value / reference:.2g}x" if value / reference < 10 else f"{value / reference:.0f}x"


def table(header: Sequence[str], rows: Sequence[Sequence[str]]) -> str:
    """Write a Markdown table whose columns are aligned."""
    widths = [max(len(cell) for cell in column) for column in zip(header, *rows, strict=True)]

    def line(cells: Sequence[str]) -> str:
        return "| " + " | ".join(cell.ljust(width) for cell, width in zip(cells, widths, strict=True)) + " |"

    return "\n".join([line(header), "|" + "|".join("-" * (width + 2) for width in widths) + "|", *map(line, rows)])


def machine(pythons: Mapping[str, Path]) -> str:
    """Describe the machine and the version of each tool, without a host name, a user name or a path."""
    info = {
        key.strip(): value.strip()
        for key, value in (line.split(":", 1) for line in Path("/proc/cpuinfo").read_text().splitlines() if ":" in line)
    }
    memory = next(int(line.split()[1]) for line in Path("/proc/meminfo").read_text().splitlines() if "MemTotal" in line)
    system = platform.freedesktop_os_release().get("PRETTY_NAME", platform.system())
    base = [
        line.split()[1]
        for line in (ROOT / ".devcontainer" / "Dockerfile").read_text().splitlines()
        if line.startswith("FROM ")
    ][-1]
    where = f"in a container (the dev container is built on {base})" if Path("/.dockerenv").exists() else "no container"
    pythons_text = []
    for name, python in pythons.items():
        script = (
            "import importlib.metadata as m, importlib.util as u, sys; v = sys.version.split(' (')[0]; "
            "p = getattr(sys, 'pypy_version_info', None); "
            "print(f'PyPy {p.major}.{p.minor}.{p.micro} (Python {v})' if p else f'CPython {v}', "
            "*(f'{n} {m.version(n)}' for n in ('numba', 'numpy', 'pandas') if u.find_spec(n)), sep=', ')"
        )
        pythons_text.append(f"{name}: {capture(str(python), '-c', script)}")
    return "\n".join(
        [
            f"- CPU: {info.get('model name', platform.processor())}, {os.cpu_count()} logical cores; "
            f"memory: {memory / 2**20:.1f} GiB",
            f"- System: {system}, Linux {platform.release()}, {where}",
            f"- Rust: {capture('rustc', '--version')}; {capture('cargo', '--version')}",
            f"- Python: {'; '.join(pythons_text)}; installed by {capture('uv', '--version')}",
            "- Rust by hand: `cargo build --release` with the settings of examples/, which are the defaults: "
            "opt-level 3, 16 codegen units, no LTO, no overflow checks, the default target CPU",
            "- Race spec: the same with `overflow-checks = true` (rule 28)",
            f"- Each loop: {RUNS} runs in one process, the first {WARMUP} left out; each whole program: {WHOLE} "
            "processes, one run each; the ratios compare the best runs. Python keeps its bytecode cache in the work "
            "folder, so only its first run compiles",
        ]
    )


def environments(pins: Mapping[str, Any]) -> dict[str, Path]:
    """Install the runtimes and packages of pins.toml with uv; give the Python of each environment."""
    env = ENVIRONMENT | {"UV_PYTHON_INSTALL_DIR": str(WORK / "python")}
    capture("uv", "python", "install", "--quiet", "--no-bin", *pins["runtimes"].values(), env=env)
    runtimes = {"cpython-ft": capture("uv", "python", "find", env=env)}
    runtimes |= {name: capture("uv", "python", "find", pin, env=env) for name, pin in pins["runtimes"].items()}
    pythons = {}
    for name, runtime in runtimes.items():
        pythons[name] = Path(runtime)
        if pins["packages"][name]:
            venv = WORK / "venv" / name
            capture("uv", "venv", "--quiet", "--clear", "--python", runtime, str(venv), env=env)
            python = str(venv / "bin" / "python")
            capture("uv", "pip", "install", "--quiet", "--python", python, *pins["packages"][name], env=env)
            version = "import sys; print(sys.version)"
            if capture(python, "-c", version) != capture(runtime, "-c", version):
                sys.exit(f"bench: the environment {name} is not built on {runtime}")
            pythons[name] = venv / "bin" / "python"
    return pythons


def cargo(subcommand: str, *args: str) -> float:
    """Run a command of cargo on the workspace of benchmarks/programs, offline; give the time it took."""
    command = ["cargo", subcommand, "--quiet", "--offline", "--manifest-path", str(PROGRAMS / "Cargo.toml"), *args]
    done = subprocess.run([str(WORK / "peak"), *command], cwd=ROOT, capture_output=True, text=True, check=False)
    if done.returncode:
        sys.exit(f"bench: cargo {' '.join(args)} failed:\n{done.stdout}{done.stderr}")
    return float(done.stderr.splitlines()[-2].split()[1])


def build(workload: str, kind: str, profile: str) -> tuple[Path, tuple[float, float]]:
    """Build a crate from nothing, then again after a change of its source; give its program and both times."""
    crate = f"{workload}-{kind}"
    target = WORK / "target" / crate
    shutil.rmtree(target, ignore_errors=True)
    cold = cargo("build", "--locked", "-p", crate, "--profile", profile, "--target-dir", str(target))
    os.utime(PROGRAMS / workload / kind / "src" / "main.rs")
    warm = cargo("build", "--locked", "-p", crate, "--profile", profile, "--target-dir", str(target))
    return target / profile / crate, (cold, warm)


def ablation(workload: str, number: int, change: Callable[[str], str]) -> Path:
    """Build a copy of the spec crate of a workload with one change, as a crate of its own; give its program."""
    crate = WORK / "ablation" / f"{workload}-{number}"
    shutil.rmtree(crate, ignore_errors=True)
    (crate / "src").mkdir(parents=True)
    spec = PROGRAMS / workload / "spec"
    original = (spec / "src" / "main.rs").read_text(encoding="utf-8")
    source = change(original)
    if source == original:
        sys.exit(f"bench: ablation {number} changes nothing in {workload}/spec")
    (crate / "src" / "main.rs").write_text(source, encoding="utf-8", newline="\n")
    manifest = (spec / "Cargo.toml").read_text(encoding="utf-8").replace("../../../..", ROOT.as_posix())
    workspace = (PROGRAMS / "Cargo.toml").read_text(encoding="utf-8")
    profile = workspace[workspace.index("[profile.race]") :]
    (crate / "Cargo.toml").write_text(f"{manifest}\n[workspace]\n\n{profile}", encoding="utf-8", newline="\n")
    shutil.copy(PROGRAMS / "Cargo.lock", crate / "Cargo.lock")
    target = WORK / "target" / f"ablation-{workload}-{number}"
    capture(
        "cargo",
        "build",
        "--quiet",
        "--offline",
        "--profile",
        "race",
        "--manifest-path",
        str(crate / "Cargo.toml"),
        "--target-dir",
        str(target),
    )
    return target / "race" / f"{workload}-spec"


def versions(workload: str, pythons: Mapping[str, Path]) -> list[Version]:
    """Build what a workload needs and list its versions, the original on CPython 3.15t first."""
    folder = PROGRAMS / workload
    plain = PYTHON_ENVIRONMENT
    found = [
        Version("CPython 3.15t", [str(pythons["cpython-ft"]), str(folder / "original.py")], plain),
        Version("CPython 3.15", [str(pythons["cpython"]), str(folder / "original.py")], plain),
    ]
    if workload not in NO_PYPY:
        found.append(Version("PyPy 3.12", [str(pythons["pypy"]), str(folder / "original.py")], plain))
    if (folder / "with_numba.py").exists():
        found.append(Version("Numba", [str(pythons["cpython"]), str(folder / "with_numba.py")], plain))
    if (folder / "with_numpy.py").exists():
        found.append(Version("NumPy", [str(pythons["cpython-ft"]), str(folder / "with_numpy.py")], plain))
    # The spec crate that calls Python finds libpython and the packages of CPython 3.15t as CI gives them.
    python = str(pythons["cpython-ft"])
    native = ENVIRONMENT | {
        "LD_LIBRARY_PATH": capture(python, "-c", "import sysconfig; print(sysconfig.get_config_var('LIBDIR'))"),
        "PYTHONPATH": capture(python, "-c", "import site; print(site.getsitepackages()[0])"),
    }
    program, times = build(workload, "hand", "release")
    found.append(Version("Rust by hand", [str(program)], native, times))
    program, times = build(workload, "spec", "race")
    found.append(Version("Race spec", [str(program)], native, times))
    cargo("build", "--locked", "-p", f"{workload}-spec", "--release", "--target-dir", str(program.parent.parent))
    found.append(Version("Race spec without rule 28", [str(program.parent.parent / "release" / program.name)], native))
    for number, (undone, _, change) in enumerate(ABLATIONS.get(workload, []), 1):
        found.append(Version(f"Race spec without {undone}", [str(ablation(workload, number, change))], native))
    return found


def measure(version: Version, folder: Path) -> tuple[Row, str, str]:
    """Run a version once for its loop, then WHOLE times for the whole program; give its row and its two outputs."""
    print(f"  {version.name}", file=sys.stderr)
    loop = execute([*version.command, str(RUNS)], folder, version.env)
    wholes = [execute([*version.command, "1"], folder, version.env) for _ in range(WHOLE)]
    for run in [loop, *wholes]:
        if run.code:
            sys.exit(f"bench: {version.name} exited with {run.code}:\n{run.error}")
    times = loop_times(loop.error)
    if len(times) != RUNS or len({run.output for run in wholes}) != 1:
        sys.exit(f"bench: {version.name} printed {len(times)} loop times, or two results:\n{loop.error}")
    row = Row(version, times[WARMUP:], [run.seconds for run in wholes], max(run.peak for run in wholes))
    return row, loop.output, wholes[0].output


def results(workload: str, rows: Sequence[Row]) -> str:
    """Write the table of a workload, and what each line without a rule changes.

    Its ratios compare the best runs: the work is the same at each run, and another load of the machine only adds time.
    """
    hand = next(min(row.loop) for row in rows if row.version.name == "Rust by hand")
    lines = []
    for row in rows:
        build = row.version.build
        lines.append(
            [
                row.version.name,
                duration(min(row.loop)),
                duration(statistics.median(row.loop)),
                ratio(min(row.loop), hand),
                duration(min(row.whole)),
                f"{duration(build[0])}, {duration(build[1])}" if build else "",
                f"{row.peak / 2**20:.0f} MiB",
            ]
        )
    header = ["Version", "Loop, best", "Loop, median", "Best vs hand", "Whole, best", "Build, cold, warm", "Memory"]
    legend = [f"- Without {what}." for _, what, _ in ABLATIONS.get(workload, [])]
    return "\n\n".join([f"### {workload}", table(header, lines), *(["\n".join(legend)] if legend else [])])


def verdict(bests: Mapping[str, Mapping[str, float]]) -> str:
    """Write the test K1 of the roadmap from the best loop of each version of each workload."""
    lines, close, slow = [], 0, 0
    for workload, times in bests.items():
        hand, spec = times["Rust by hand"], times["Race spec"]
        python = {name: value for name, value in times.items() if not name.startswith(("Rust", "Race"))}
        best = min(python, key=python.__getitem__)
        close += python[best] <= 3 * hand
        slow += spec > 1.5 * hand
        lines.append(
            [
                workload,
                ratio(times["CPython 3.15t"], hand),
                f"{best}, {ratio(python[best], hand)}",
                ratio(spec, hand),
                ratio(times["Race spec without rule 28"], hand),
            ]
        )
    header = ["Workload", "CPython 3.15t", "Best Python", "Race spec", "Race spec without rule 28"]
    return "\n\n".join(
        [
            "The best loops, as times of the best loop of the Rust written by hand:",
            table(header, lines),
            f"- The best Python is within 3 times of the Rust by hand on {close} of {len(bests)} workloads: "
            "K1 changes the first audience, or stops, at 4 of 5.\n"
            f"- The Race spec is over 1.5 times slower than the Rust by hand on {slow} of {len(bests)} workloads: "
            "K1 fixes section 17 before an emitter at 2.",
        ]
    )


def startup(pythons: Mapping[str, Path], rows: Sequence[Row]) -> str:
    """Write what loading Python costs the pandas demo: a bare start, an import of pandas, and both Rust programs."""
    python = str(pythons["cpython-ft"])
    lines = []
    for name, code in (("CPython 3.15t: start and exit", "pass"), ("CPython 3.15t: import pandas", "import pandas")):
        runs = [execute([python, "-c", code], WORK, PYTHON_ENVIRONMENT) for _ in range(WHOLE)]
        lines.append([name, duration(min(run.seconds for run in runs))])
    for row in rows:
        if row.version.name in ("Rust by hand", "Race spec"):
            lines.append([f"{row.version.name}: the whole program", duration(min(row.whole))])
    return "The start of the pandas demo, best of five:\n\n" + table(["Process", "Wall time"], lines)


def main() -> None:
    """Measure the workloads named on the command line, or all of them, or run the self-test."""
    arguments = sys.argv[1:]
    if arguments == ["--test"]:
        self_test()
        return
    chosen = list(WORKLOADS) if not arguments else arguments[1:] if arguments[0] == "--only" else []
    if not chosen or not set(chosen) <= set(WORKLOADS):
        sys.exit(f"usage: bench.py [--only {'|'.join(WORKLOADS)}...] | --test")
    if sys.platform != "linux":
        sys.exit("bench: run it in the dev container, on Linux")
    WORK.mkdir(parents=True, exist_ok=True)
    print("race fmt --check benchmarks/programs", file=sys.stderr)
    capture(
        "dotnet", "run", "--project", "apps/Race.Cli", "--", "--lang", "en", "fmt", "--check", "benchmarks/programs"
    )
    print("tools", file=sys.stderr)
    capture("cc", "-O2", "-o", str(WORK / "peak"), str(PROGRAMS / "peak.c"))
    with (PROGRAMS / "pins.toml").open("rb") as file:
        pythons = environments(tomllib.load(file))
    capture("cargo", "fetch", "--locked", "--manifest-path", str(PROGRAMS / "Cargo.toml"))
    print("rustfmt and Clippy", file=sys.stderr)
    capture("cargo", "fmt", "--all", "--check", "--manifest-path", str(PROGRAMS / "Cargo.toml"))
    clippy = ["--locked", "--target-dir", str(WORK / "target" / "clippy")]
    cargo("clippy", *clippy, *(f"--package={workload}-hand" for workload in chosen), "--", "-D", "warnings")
    allowed = [f"--allow=clippy::{lint}" for lint in SPEC_LINTS]
    cargo("clippy", *clippy, *(f"--package={workload}-spec" for workload in chosen), "--", "-D", "warnings", *allowed)
    sections, bests, pandas = [], {}, ""
    for workload in chosen:
        print(workload, file=sys.stderr)
        folder = WORK / "run" / workload
        shutil.rmtree(folder, ignore_errors=True)
        folder.mkdir(parents=True)
        for data in DATA.get(workload, []):
            shutil.copy(data, folder)
        rows, outputs = [], {}
        for version in versions(workload, pythons):
            row, loop_output, whole_output = measure(version, folder)
            rows.append(row)
            outputs[version.name] = (loop_output, whole_output)
        if len(set(outputs.values())) != 1:
            sys.exit(f"bench: the versions of {workload} disagree:\n{outputs}")
        print(f"  result: {whole_output.strip()}", file=sys.stderr)
        sections.append(results(workload, rows))
        bests[workload] = {row.version.name: min(row.loop) for row in rows}
        if workload == "pandas-best-trade":
            pandas = startup(pythons, rows)
    print(
        "\n\n".join(
            [
                "## Machine",
                machine(pythons),
                "## Results",
                *sections,
                "## K1",
                verdict(bests),
                *([pandas] if pandas else []),
            ]
        )
    )


def self_test() -> None:
    """Check the parts that need no tool: times, tables, ablations and the verdict; raise AssertionError if wrong."""
    assert loop_times("warming up\nloop 0.5\nloop 1e-3\n") == [0.5, 0.001]
    assert [duration(x) for x in (2.5, 0.9997, 0.0123, 0.0000042)] == ["2.5 s", "1 s", "12.3 ms", "4.2 µs"]
    assert [ratio(x, 2.0) for x in (2.0, 3.1, 60.0)] == ["1x", "1.6x", "30x"]
    assert table(["a", "bb"], [["ccc", "d"]]) == "| a   | bb |\n|-----|----|\n| ccc | d  |"
    source = "a(race_std::item(xs, i).m, *race_std::item(\n    &race_std::item(&ys, n).zs,\n    zs.len() - 1,\n));"
    expected = "a((&xs[(i) as usize]).m, *(&(&ys[(n) as usize]).zs[(zs.len() - 1) as usize]));"
    assert plain_indexes(source) == expected, plain_indexes(source)
    assert plain_indexes("*race_std::item_mut(&mut xs, j) = 1;") == "*(&mut xs[(j) as usize]) = 1;"
    assert square_roots("y = (x).powf(0.5);") == "y = (x).sqrt();"
    assert "Box" not in scene_enum(
        "trait SceneObject: fmt::Debug {\n    fn intersection_time(&self, ray: Ray) -> Option<f64>;\n"
        "    fn normal_at(&self, p: Point) -> Vector;\n}impl SceneObject for Sphere {impl SceneObject for Halfspace {"
        "Box<dyn SceneObject>Box::new(Sphere {Box::new(Halfspace::new("
    )
    times = {
        "CPython 3.15t": 50.0,
        "PyPy 3.12": 2.5,
        "Rust by hand": 1.0,
        "Race spec": 1.6,
        "Race spec without rule 28": 1.2,
    }
    text = verdict({"a": times, "b": times | {"PyPy 3.12": 3.5}})
    assert "within 3 times of the Rust by hand on 1 of 2" in text and "by hand on 2 of 2" in text, text
    print("bench: 9 cases pass")


if __name__ == "__main__":
    main()
