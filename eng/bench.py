# /// script
# requires-python = ">=3.15"
# ///
"""Measure the bet of Race: each workload of benchmarks/programs in every version, each checked against the others.

A workload is a folder of benchmarks/programs. Its versions are `original.py`, the Python program, run on CPython 3.15,
on CPython 3.15t (the free-threaded build of the dev container) and on PyPy; `with_numba.py` and `with_numpy.py`, the
same work with those libraries; `hand/`, Rust written by hand, the fastest that its author found for the same
algorithm, then again written another way where HAND_VARIANTS says so; and `spec/`, the Rust that section 17 of the
specification asks the compiler to emit for `main.race`, built as rule 28 asks, then again without each thing that
ABLATIONS undoes. Each program takes a number of runs, prints the time of each run to standard error (`loop <seconds>`)
and its result to standard output: the results of a workload must be the same. The test K1 of the roadmap counts the
workloads of K1_WORKLOADS; the others are shown apart. The runtimes and packages that the dev container lacks are
those of benchmarks/programs/pyproject.toml and its uv.lock, installed with uv into a work folder outside the
repository, beside the builds.

Run it in the dev container. It checks the Race sources with `cartable fmt --check` and the Rust with rustfmt and
Clippy, builds, measures, and prints the machine and the tables in Markdown; it stops with an error when two versions
of a workload print different results. `just ci` checks the format of the Rust of benchmarks/programs and runs the
self-test of this script; it builds none of the programs and never measures them.

    uv run eng/bench.py                 build, check and measure every workload
    uv run eng/bench.py --only nbody    some workloads
    uv run eng/bench.py --test          the self-test
"""

import functools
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
K1_WORKLOADS = ("pandas-best-trade", "richards", "raytrace", "go", "nbody")
"""The workloads for which the test K1 of the roadmap was written: it counts these, and only these."""
OTHER_WORKLOADS = ("knucleotide", "generators")
"""Workloads that the five do not cover, added after the test was written: a map with text keys, and generators."""
WORKLOADS = K1_WORKLOADS + OTHER_WORKLOADS
ENVIRONMENT = {key: value for key, value in os.environ.items() if key != "VIRTUAL_ENV"}
"""The environment of the tools and the programs: without the environment of this script, which uv would choose."""
PYTHON_ENVIRONMENT = ENVIRONMENT | {"PYTHONPYCACHEPREFIX": str(WORK / "pycache")}
"""The environment of every Python, the one that a Rust program embeds included: one bytecode cache, outside the
repository and outside the CPython 3.15t of the dev container, which only root may write."""

ROUNDS = 5
"""How many rounds run every version of a workload in turn, so that a period of load hits them alike."""
RUNS = 15
"""How many times the process that measures the loop runs the work in each round; the first WARMUP runs are left out."""
WARMUP = 5
BOUNDARIES = (1.5, 3.0)
"""The ratios at which the test K1 changes: a ratio near one of them is written with two decimals."""

DATA = {"pandas-best-trade": [ROOT / "examples" / "28-pandas-best-trade" / "trades.csv"]}
"""The files that a workload reads, copied into the folder where its versions run."""
INPUTS = {"knucleotide": ("knucleotide-input.txt", [str(PROGRAMS / "benchmarksgame" / "fasta.python3"), "2500"])}
"""The files that a workload reads, written there by a program that CPython 3.15 runs: the output of fasta."""
NO_PYPY = {"pandas-best-trade"}
"""The workloads that PyPy cannot run: pandas 3.1.2 has no wheel for it."""

SPEC_LINTS = ["approx_constant", "excessive_precision", "manual_range_contains", "precedence", "redundant_slicing"]
"""The lints of Clippy that the Rust of the spec fails, each a finding: the hand-written Rust passes them all."""


def replace_once(source: str, changes: Sequence[tuple[str, str]], where: str) -> str:
    """Make each change of a source, whose old text must be there once: a change that finds nothing is a bug."""
    for old, new in changes:
        if source.count(old) != 1:
            sys.exit(f"bench: {where} has {source.count(old)} times {old!r}")
        source = source.replace(old, new)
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
    trait = (
        "trait SceneObject: fmt::Debug {\n    fn intersection_time(&self, ray: Ray) -> Option<f64>;\n"
        "    fn normal_at(&self, p: Point) -> Vector;\n}"
    )
    source = replace_once(source, [(trait, SCENE_ENUM)], "raytrace/spec")
    changes = [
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


def text_bytes(source: str) -> str:
    """Undo rule 47 in knucleotide: a slice of the sequence is a slice of its bytes, which an ASCII text allows."""
    return replace_once(
        source, [("race_std::slice(seq, ii..ii + frame)", "&seq[ii as usize..(ii + frame) as usize]")], "knucleotide"
    )


def key_kept(source: str) -> str:
    """Undo rules 47 and 18 in knucleotide: also, a count that is there is updated without a copy of its key."""
    old = "*frequences.entry(nucleo.to_string()).or_default() += 1;"
    return replace_once(text_bytes(source), [(old, "*frequences.get_mut(nucleo).unwrap() += 1;")], "knucleotide")


def generator_struct(source: str) -> str:
    """Undo `dyn` in generators: the generator of a subtree is kept as its struct, not as a `Box<dyn Iterator>`."""
    old = "Option<Box<dyn Iterator<Item = i64> + 'a>>"
    if source.count(old) != 2:
        sys.exit(f"bench: generators/spec has {source.count(old)} times {old!r}")
    return source.replace(old, "Option<Box<TreeIter<'a>>>")


ABLATIONS: dict[str, list[tuple[str, str, Callable[[str], str]]]] = {
    "raytrace": [
        ("`dyn`", "`dyn`: the objects of the scene are an enum of their two classes, not `Box<dyn>`", scene_enum),
    ],
    "nbody": [
        ("rule 22", "rule 22: `** (-1.5)` and `** 0.5` with a square root, as by hand, not `powf`", square_roots),
    ],
    "knucleotide": [
        (
            "rule 47",
            "rule 47: a slice of the sequence is a slice of its bytes, `&seq[a as usize..b as usize]`, which an ASCII "
            "text allows, not `race_std::slice`, which walks the text from its start for each bound",
            text_bytes,
        ),
        (
            "rules 47 and 18",
            "rules 47 and 18: the same, and a count that is there is updated through `get_mut`, without the copy of "
            "its key that `entry` takes at each update",
            key_kept,
        ),
    ],
    "generators": [
        (
            "`dyn`",
            "`dyn`: the generator of a subtree is kept as its struct, `Box<TreeIter>`, not as the "
            "`Box<dyn Iterator>` of a stored `Iterator<T>`",
            generator_struct,
        ),
    ],
}
"""For a workload, changes of its spec crate that each undo something that section 17 asks: what it costs.

Rule 12 has no such row: an index of race-std makes the one test of `xs[i as usize]` and calls a cold function when it
fails. Built with plain indexes instead, richards, raytrace, go and nbody ran at most 1% faster, best against best.
"""

SHAPES = """trait Shape {
    fn intersection_time(&self, ray: Ray) -> Option<f64>;
    fn normal_at(&self, p: Vec3) -> Vec3;
}

struct Sphere {
    centre: Vec3,
    radius: f64,
}

struct Halfspace {
    normal: Vec3,
}

impl Shape for Sphere {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        let cp = self.centre - ray.point;
        let v = cp.dot(ray.vector);
        let discriminant = (self.radius * self.radius) - (cp.dot(cp) - v * v);
        (discriminant >= 0.0).then(|| v - discriminant.sqrt())
    }

    fn normal_at(&self, p: Vec3) -> Vec3 {
        (p - self.centre).normalized()
    }
}

impl Shape for Halfspace {
    fn intersection_time(&self, ray: Ray) -> Option<f64> {
        let v = ray.vector.dot(self.normal);
        (v != 0.0).then(|| 1.0 / -v)
    }

    fn normal_at(&self, _p: Vec3) -> Vec3 {
        self.normal
    }
}

"""


def shapes_behind_dyn(source: str) -> str:
    """Write raytrace by hand with its shapes behind `Box<dyn Shape>`, as idiomatic as the enum, and slower."""
    source = source[: source.index("enum Shape {")] + SHAPES + source[source.index("struct Surface {") :]
    changes = [
        ("objects: Vec<(Shape, Surface)>,", "objects: Vec<(Box<dyn Shape>, Surface)>,"),
        ("Option<(&(Shape, Surface), f64)>", "Option<(&(Box<dyn Shape>, Surface), f64)>"),
        ("let mut objects = vec![(", "let mut objects: Vec<(Box<dyn Shape>, Surface)> = vec![("),
        ("},\n        Surface::simple", "}),\n        Surface::simple"),
        ("},\n            Surface::simple", "}),\n            Surface::simple"),
        ("},\n        Surface::checkerboard", "}),\n        Surface::checkerboard"),
        ("        Shape::Halfspace {", "        Box::new(Halfspace {"),
    ]
    source = replace_once(source, changes, "raytrace/hand")
    if source.count("Shape::Sphere {") != 2:
        sys.exit("bench: raytrace/hand does not build two spheres")
    return source.replace("Shape::Sphere {", "Box::new(Sphere {")


def powers(source: str) -> str:
    """Write nbody by hand with `powf`, as rule 22 writes `**`: the rounding of `pow`, which the Python has."""
    changes = [
        ("let mag = dt / (distance2 * distance2.sqrt());", "let mag = dt * distance2.powf(-1.5);"),
        ("(dx * dx + dy * dy + dz * dz).sqrt()", "(dx * dx + dy * dy + dz * dz).powf(0.5)"),
    ]
    return replace_once(source, changes, "nbody/hand")


HAND_VARIANTS: dict[str, list[tuple[str, str, Callable[[str], str]]]] = {
    "raytrace": [("`Box<dyn>`", "`Box<dyn>`: the shapes behind `Box<dyn Shape>`, not in an enum", shapes_behind_dyn)],
    "nbody": [("`powf`", "`powf`: the powers of the Python with `powf`, not with a square root", powers)],
}
"""For a workload, the Rust by hand written another way that a Rust developer could choose: the baselines of K1 that
were not taken, since the fastest is."""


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
    """Write how many times a value is the reference: with two decimals near a boundary of K1, where it counts."""
    times = value / reference
    if any(abs(times - boundary) < 0.1 * boundary for boundary in BOUNDARIES):
        return f"{times:.2f}x"
    return f"{times:.2g}x" if times < 10 else f"{times:.0f}x"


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
    where = "no container"
    if Path("/.dockerenv").exists():
        # The base image says what it is in the container that runs, whatever the Dockerfile of the repository says now.
        meta = Path("/usr/local/etc/vscode-dev-containers/meta.env")
        lines = meta.read_text().splitlines() if meta.exists() else []
        image = {key: value.strip("'") for key, _, value in (line.partition("=") for line in lines)}
        base = (
            f"devcontainers {image['DEFINITION_ID']} {image['VERSION']} ({image['VARIANT']}), built "
            f"{image['BUILD_TIMESTAMP']}"
            if {"DEFINITION_ID", "VERSION", "VARIANT", "BUILD_TIMESTAMP"} <= image.keys()
            else "an image that does not name its base"
        )
        where = f"in a container whose base image is {base}"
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
            f"memory as Linux sees it: {memory / 2**20:.1f} GiB",
            f"- System: {system}, Linux {platform.release()}, {where}",
            f"- Rust: {capture('rustc', '--version')}; {capture('cargo', '--version')}",
            f"- Python: {'; '.join(pythons_text)}; installed by {capture('uv', '--version')} from "
            "benchmarks/programs/uv.lock, which holds the hash of each package",
            "- Rust by hand: `cargo build --release` with the settings of examples/, which are the defaults: "
            "opt-level 3, 16 codegen units, no LTO, no overflow checks, the default target CPU",
            "- Race spec: the same with `overflow-checks = true` (rule 28). Rule 12 has no row of its own: an index of "
            "race-std makes the one test of `xs[i as usize]`",
            f"- Each loop: {ROUNDS} rounds, each of which runs every version of the workload in turn, alternately "
            f"forward and back: its loop, {RUNS} runs in one process with the first {WARMUP} left out, then its whole "
            "program, one run in one process. The tables give the best and the median of the loops and the best of "
            "the whole programs; the ratios compare the best loops. Python keeps its bytecode cache in the work "
            "folder, so only its first run compiles",
        ]
    )


def environments(pins: Mapping[str, Any]) -> dict[str, Path]:
    """Install the runtimes and the locked packages of benchmarks/programs/pyproject.toml; give each Python.

    Each dependency group is the environment of the Python of the same name: CPython 3.15t, the one of the dev
    container, or a runtime of [tool.racelang-bench.runtimes], which uv installs.
    """
    env = ENVIRONMENT | {"UV_PYTHON_INSTALL_DIR": str(WORK / "python")}
    pinned = pins["tool"]["racelang-bench"]["runtimes"]
    capture("uv", "python", "install", "--quiet", "--no-bin", *pinned.values(), env=env)
    runtimes = {"cpython-ft": capture("uv", "python", "find", env=env)}
    runtimes |= {name: capture("uv", "python", "find", pin, env=env) for name, pin in pinned.items()}
    pythons = {}
    for name, runtime in runtimes.items():
        pythons[name] = Path(runtime)
        if name in pins["dependency-groups"]:
            venv = WORK / "venv" / name
            group = ["--no-install-project", "--no-default-groups", "--group", name]
            command = ["uv", "sync", "--quiet", "--locked", *group, "--project", str(PROGRAMS), "--python", runtime]
            capture(*command, env=env | {"UV_PROJECT_ENVIRONMENT": str(venv)})
            python = str(venv / "bin" / "python")
            version = "import sys; print(sys.version)"
            if capture(python, "-c", version) != capture(runtime, "-c", version):
                sys.exit(f"bench: the environment {name} is not built on {runtime}")
            pythons[name] = venv / "bin" / "python"
    return pythons


@functools.cache
def pypy_name(python: Path) -> str:
    """Name PyPy by its own version and by the version of Python that it implements."""
    script = (
        "import sys; p, v = sys.pypy_version_info, sys.version_info; "
        "print(f'{p[0]}.{p[1]}.{p[2]} (Python {v[0]}.{v[1]})')"
    )
    return f"PyPy {capture(str(python), '-c', script)}"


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


def variant(workload: str, kind: str, number: int, change: Callable[[str], str]) -> Path:
    """Build a copy of the hand or spec crate of a workload with one change, as a crate of its own; give its program."""
    name = f"{workload}-{kind}-{number}"
    crate = WORK / "variant" / name
    shutil.rmtree(crate, ignore_errors=True)
    (crate / "src").mkdir(parents=True)
    folder = PROGRAMS / workload / kind
    original = (folder / "src" / "main.rs").read_text(encoding="utf-8")
    source = change(original)
    if source == original:
        sys.exit(f"bench: variant {number} changes nothing in {workload}/{kind}")
    (crate / "src" / "main.rs").write_text(source, encoding="utf-8", newline="\n")
    manifest = (folder / "Cargo.toml").read_text(encoding="utf-8").replace("../../../..", ROOT.as_posix())
    workspace = (PROGRAMS / "Cargo.toml").read_text(encoding="utf-8")
    profile = workspace[workspace.index("[profile.race]") :]
    (crate / "Cargo.toml").write_text(f"{manifest}\n[workspace]\n\n{profile}", encoding="utf-8", newline="\n")
    shutil.copy(PROGRAMS / "Cargo.lock", crate / "Cargo.lock")
    built = "race" if kind == "spec" else "release"
    target = WORK / "target" / name
    capture(
        "cargo",
        "build",
        "--quiet",
        "--offline",
        "--profile",
        built,
        "--manifest-path",
        str(crate / "Cargo.toml"),
        "--target-dir",
        str(target),
    )
    return target / built / f"{workload}-{kind}"


def versions(workload: str, pythons: Mapping[str, Path]) -> list[Version]:
    """Build what a workload needs and list its versions, the original on the default CPython 3.15 first."""
    folder = PROGRAMS / workload
    plain = PYTHON_ENVIRONMENT
    found = [
        Version("CPython 3.15", [str(pythons["cpython"]), str(folder / "original.py")], plain),
        Version("CPython 3.15 free-threaded", [str(pythons["cpython-ft"]), str(folder / "original.py")], plain),
    ]
    if workload not in NO_PYPY:
        found.append(Version(pypy_name(pythons["pypy"]), [str(pythons["pypy"]), str(folder / "original.py")], plain))
    if (folder / "with_numba.py").exists():
        found.append(Version("Numba", [str(pythons["cpython"]), str(folder / "with_numba.py")], plain))
    if (folder / "with_numpy.py").exists():
        found.append(Version("NumPy", [str(pythons["cpython"]), str(folder / "with_numpy.py")], plain))
    # The spec crate that calls Python finds libpython and the packages of CPython 3.15t as CI gives them, and the cache
    # of the Python versions, without which it compiles the standard library of CPython 3.15t at every run.
    python = str(pythons["cpython-ft"])
    native = PYTHON_ENVIRONMENT | {
        "LD_LIBRARY_PATH": capture(python, "-c", "import sysconfig; print(sysconfig.get_config_var('LIBDIR'))"),
        "PYTHONPATH": capture(python, "-c", "import site; print(site.getsitepackages()[0])"),
    }
    program, times = build(workload, "hand", "release")
    found.append(Version("Rust by hand", [str(program)], native, times))
    for number, (way, _, change) in enumerate(HAND_VARIANTS.get(workload, []), 1):
        found.append(Version(f"Rust by hand with {way}", [str(variant(workload, "hand", number, change))], native))
    program, times = build(workload, "spec", "race")
    found.append(Version("Race spec", [str(program)], native, times))
    cargo("build", "--locked", "-p", f"{workload}-spec", "--release", "--target-dir", str(program.parent.parent))
    found.append(Version("Race spec without rule 28", [str(program.parent.parent / "release" / program.name)], native))
    for number, (undone, _, change) in enumerate(ABLATIONS.get(workload, []), 1):
        found.append(Version(f"Race spec without {undone}", [str(variant(workload, "spec", number, change))], native))
    return found


def measure(found: Sequence[Version], folder: Path) -> tuple[list[Row], str]:
    """Run every version in each round, its loop then its whole program; give a row for each and the result.

    The order of the versions goes forward in a round and back in the next, so that neither a period of load nor its
    place in a round favours a version; each keeps its best over the rounds.
    """
    loops: dict[str, list[float]] = {version.name: [] for version in found}
    wholes: dict[str, list[float]] = {version.name: [] for version in found}
    peaks = dict.fromkeys(loops, 0)
    outputs: dict[tuple[str, str], list[str]] = {}
    for turn in range(ROUNDS):
        print(f"  round {turn + 1} of {ROUNDS}", file=sys.stderr)
        for version in found if turn % 2 == 0 else reversed(found):
            loop = execute([*version.command, str(RUNS)], folder, version.env)
            whole = execute([*version.command, "1"], folder, version.env)
            for run in (loop, whole):
                if run.code:
                    sys.exit(f"bench: {version.name} exited with {run.code}:\n{run.error}")
            times = loop_times(loop.error)
            if len(times) != RUNS:
                sys.exit(f"bench: {version.name} printed {len(times)} loop times:\n{loop.error}")
            loops[version.name] += times[WARMUP:]
            wholes[version.name].append(whole.seconds)
            peaks[version.name] = max(peaks[version.name], whole.peak)
            outputs.setdefault((loop.output, whole.output), []).append(version.name)
    if len(outputs) != 1:
        sys.exit(f"bench: the versions disagree, or one disagrees with itself:\n{outputs}")
    rows = [Row(version, loops[version.name], wholes[version.name], peaks[version.name]) for version in found]
    return rows, next(iter(outputs))[1]


def results(workload: str, rows: Sequence[Row]) -> str:
    """Write the table of a workload, and what each line without a rule or written another way changes.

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
    legend = [f"- By hand with {what}." for _, what, _ in HAND_VARIANTS.get(workload, [])]
    legend += [f"- Without {what}." for _, what, _ in ABLATIONS.get(workload, [])]
    return "\n\n".join([f"### {workload}", table(header, lines), *(["\n".join(legend)] if legend else [])])


def is_python(name: str) -> bool:
    """Tell whether a version stays in Python: the original on a Python, or a library of Python."""
    return not name.startswith(("Rust", "Race"))


def counts(bests: Mapping[str, Mapping[str, float]], baselines: Mapping[str, str]) -> tuple[int, int]:
    """Count the two tests of K1, against the Rust by hand or the version that `baselines` names for a workload."""
    close, slow = 0, 0
    for workload, times in bests.items():
        hand = times[baselines.get(workload, "Rust by hand")]
        close += min(value for name, value in times.items() if is_python(name)) <= 3 * hand
        slow += times["Race spec"] > 1.5 * hand
    return close, slow


def verdict(bests: Mapping[str, Mapping[str, float]]) -> str:
    """Write the test K1 of the roadmap from the best loop of each version of its workloads, under each baseline.

    The baseline is the fastest Rust by hand found for the same algorithm; HAND_VARIANTS gives the others that a Rust
    developer could write, and the counts under each show how much the verdict depends on that choice.
    """
    lines = []
    for workload, times in bests.items():
        hand = times["Rust by hand"]
        python = {name: value for name, value in times.items() if is_python(name)}
        best = min(python, key=python.__getitem__)
        lines.append(
            [
                workload,
                ratio(times["CPython 3.15"], hand),
                ratio(times["CPython 3.15 free-threaded"], hand),
                f"{best}, {ratio(python[best], hand)}",
                ratio(times["Race spec"], hand),
                ratio(times["Race spec without rule 28"], hand),
            ]
        )
    header = ["Workload", "CPython 3.15", "CPython 3.15 free-threaded", "Best Python", "Race spec"]
    header.append("Race spec without rule 28")
    close, slow = counts(bests, {})
    of = f" of {len(bests)}"
    alternatives = [["The fastest found: an enum in raytrace, `sqrt` in nbody", f"{close}{of}", f"{slow}{of}"]]
    ways = {
        workload: way for workload, variants in HAND_VARIANTS.items() if workload in bests for way, _, _ in variants
    }
    for workload, way in ways.items():
        close_other, slow_other = counts(bests, {workload: f"Rust by hand with {way}"})
        alternatives.append([f"{way} in {workload}", f"{close_other}{of}", f"{slow_other}{of}"])
    if len(ways) > 1:
        close_all, slow_all = counts(bests, {workload: f"Rust by hand with {way}" for workload, way in ways.items()})
        alternatives.append(["Both", f"{close_all}{of}", f"{slow_all}{of}"])
    return "\n\n".join(
        [
            "The best loops, as times of the best loop of the Rust written by hand:",
            table(header, lines),
            f"- The best Python is within 3 times of the Rust by hand on {close} of {len(bests)} workloads: "
            "K1 changes the first audience, or stops, at 4 of 5.\n"
            f"- The Race spec is over 1.5 times slower than the Rust by hand on {slow} of {len(bests)} workloads: "
            "K1 fixes section 17 before an emitter at 2.",
            "The counts with each Rust by hand of raytrace and nbody as the baseline of both tests:",
            table(["Rust by hand", "Best Python within 3 times", "Race spec over 1.5 times"], alternatives),
        ]
    )


def apart(bests: Mapping[str, Mapping[str, float]]) -> str:
    """Write the ratios of the workloads that K1 does not count, with the spec without each rule that it undoes."""
    lines = []
    for workload, times in bests.items():
        hand = times["Rust by hand"]
        python = {name: value for name, value in times.items() if is_python(name)}
        best = min(python, key=python.__getitem__)
        undone = [
            f"{ratio(times[f'Race spec without {name}'], hand)} without {name}" for name, _, _ in ABLATIONS[workload]
        ]
        lines.append(
            [
                workload,
                ratio(times["CPython 3.15"], hand),
                f"{best}, {ratio(python[best], hand)}",
                ratio(times["Race spec"], hand),
                "; ".join(undone),
            ]
        )
    header = ["Workload", "CPython 3.15", "Best Python", "Race spec", "Race spec without what it undoes"]
    return "Outside K1, the same ratios:\n\n" + table(header, lines)


def startup(pythons: Mapping[str, Path], rows: Sequence[Row]) -> str:
    """Write what loading Python costs the pandas demo: a bare start, an import of pandas, and both Rust programs."""
    python = str(pythons["cpython-ft"])
    lines = []
    for what, code in (("start and exit", "pass"), ("import pandas", "import pandas")):
        runs = [execute([python, "-c", code], WORK, PYTHON_ENVIRONMENT) for _ in range(ROUNDS)]
        lines.append([f"CPython 3.15 free-threaded: {what}", duration(min(run.seconds for run in runs))])
    for row in rows:
        if row.version.name in ("Rust by hand", "Race spec"):
            lines.append([f"{row.version.name}: the whole program", duration(min(row.whole))])
    return f"The start of the pandas demo, best of {ROUNDS}:\n\n" + table(["Process", "Wall time"], lines)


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
    print("cartable fmt --check benchmarks/programs", file=sys.stderr)
    capture(
        "dotnet", "run", "--project", "apps/Cartable.Cli", "--", "--lang", "en", "fmt", "--check", "benchmarks/programs"
    )
    print("tools", file=sys.stderr)
    capture("cc", "-O2", "-o", str(WORK / "peak"), str(PROGRAMS / "peak.c"))
    with (PROGRAMS / "pyproject.toml").open("rb") as file:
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
        if workload in INPUTS:
            name, command = INPUTS[workload]
            (folder / name).write_text(
                capture(str(pythons["cpython"]), *command) + "\n", encoding="utf-8", newline="\n"
            )
        rows, result = measure(versions(workload, pythons), folder)
        print(f"  result: {result.strip().splitlines()[-1]}", file=sys.stderr)
        sections.append(results(workload, rows))
        bests[workload] = {row.version.name: min(row.loop) for row in rows}
        if workload == "pandas-best-trade":
            pandas = startup(pythons, rows)
    k1 = {workload: times for workload, times in bests.items() if workload in K1_WORKLOADS}
    others = {workload: times for workload, times in bests.items() if workload in OTHER_WORKLOADS}
    print(
        "\n\n".join(
            [
                "## Machine",
                machine(pythons),
                "## Results",
                *sections,
                *(["## K1", verdict(k1)] if k1 else []),
                *([pandas] if pandas else []),
                *(["## What the five do not cover", apart(others)] if others else []),
            ]
        )
    )


def self_test() -> None:
    """Check the parts that need no tool: times, tables, variants and the verdict; raise AssertionError if wrong."""
    assert loop_times("warming up\nloop 0.5\nloop 1e-3\n") == [0.5, 0.001]
    assert [duration(x) for x in (2.5, 0.9997, 0.0123, 0.0000042)] == ["2.5 s", "1 s", "12.3 ms", "4.2 µs"]
    written = [ratio(x, 2.0) for x in (2.0, 3.1, 60.0, 2.92, 5.94, 6.06, 7.0)]
    assert written == ["1x", "1.55x", "30x", "1.46x", "2.97x", "3.03x", "3.5x"], written
    assert table(["a", "bb"], [["ccc", "d"]]) == "| a   | bb |\n|-----|----|\n| ccc | d  |"
    assert square_roots("y = (x).powf(0.5);") == "y = (x).sqrt();"
    assert "Box" not in scene_enum(
        "trait SceneObject: fmt::Debug {\n    fn intersection_time(&self, ray: Ray) -> Option<f64>;\n"
        "    fn normal_at(&self, p: Point) -> Vector;\n}impl SceneObject for Sphere {impl SceneObject for Halfspace {"
        "Box<dyn SceneObject>Box::new(Sphere {Box::new(Halfspace::new("
    )
    gen_freq = "race_std::slice(seq, ii..ii + frame)*frequences.entry(nucleo.to_string()).or_default() += 1;"
    assert key_kept(gen_freq) == "&seq[ii as usize..(ii + frame) as usize]*frequences.get_mut(nucleo).unwrap() += 1;"
    # At the boundaries: exactly 3 times counts as within 3 times, and exactly 1.5 times slower is not over 1.5.
    times = {"CPython 3.15": 50.0, "CPython 3.15 free-threaded": 60.0, "PyPy": 3.0, "Rust by hand": 1.0}
    times |= {"Race spec": 1.5, "Race spec without rule 28": 1.2}
    dyn = {"Rust by hand with `Box<dyn>`": 0.5}
    assert counts({"a": times}, {}) == (1, 0)
    assert counts({"a": times | dyn}, {"a": "Rust by hand with `Box<dyn>`"}) == (0, 1)
    text = verdict({"a": times, "b": times | {"PyPy": 3.5, "Race spec": 1.6}, "raytrace": times | dyn})
    assert "within 3 times of the Rust by hand on 2 of 3" in text and "by hand on 1 of 3" in text, text
    assert re.search(r"\| `Box<dyn>` in raytrace +\| 1 of 3 +\| 2 of 3 +\|", text), text
    print("bench: 9 cases pass")


if __name__ == "__main__":
    main()
