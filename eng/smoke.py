# /// script
# requires-python = ">=3.15"
# ///
"""Check a published cartable binary: it starts, speaks its languages, formats, explains, and gives its exit codes.

The tests of tests/Cartable.Cli.Tests run the command inside the test process; this script runs the binary itself. CI
runs it on the binary of Linux where `just publish` leaves it, and the release workflow on the binary of each platform,
copied alone as its archive ships it. The texts it expects come from apps/Cartable.Cli/Resources, so a change of wording
does not break it.

    uv run eng/smoke.py artifacts/linux-x64/cartable    check a binary; exit 1 with what failed
    uv run eng/smoke.py --test                          the self-test
"""

import os
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ElementTree
from pathlib import Path
from typing import NamedTuple

RESOURCES = Path(__file__).resolve().parent.parent / "apps" / "Cartable.Cli" / "Resources"


class Run(NamedTuple):
    """What a run of cartable gave: its exit code, its standard output and its standard error."""

    code: int
    output: str
    error: str


def resource(key: str, language: str = "") -> str:
    """Return the text of a key of Strings.resx, or of its translation into `language`."""
    name = f"Strings.{language}.resx" if language else "Strings.resx"
    for data in ElementTree.parse(RESOURCES / name).getroot().iter("data"):
        if data.get("name") == key:
            return data.findtext("value") or ""
    raise KeyError(f"{key} is not in {name}")


def expect(what: str, run: Run, code: int, text: str = "") -> list[str]:
    """List the failures of one run: a wrong exit code, or a missing text in its output or its error."""
    found = []
    if run.code != code:
        found.append(f"{what}: exit {run.code}, expected {code}\n{run.error}")
    if text and text not in run.output + run.error:
        found.append(f"{what}: {text!r} missing from:\n{run.output}{run.error}")
    return found


def check(cartable: Path) -> list[str]:
    """Run cartable through its main paths and give what failed."""
    environment = {key: value for key, value in os.environ.items() if key != "CARTABLE_LANG"}

    def run(*args: str, language: str | None = None, folder: Path | None = None) -> Run:
        env = environment | ({"CARTABLE_LANG": language} if language else {})
        done = subprocess.run(
            [str(cartable), *args], capture_output=True, text=True, encoding="utf-8", env=env, cwd=folder, check=False
        )
        return Run(done.returncode, done.stdout, done.stderr)

    found: list[str] = []
    start = time.perf_counter()
    version = run("--version")
    print(f"cartable --version: {(time.perf_counter() - start) * 1000:.0f} ms, {version.output.strip()}")
    found += expect("--version", version, 0, "cartable ")
    found += expect("--lang en --help", run("--lang", "en", "--help"), 0, resource("HelpCommands"))
    found += expect("--lang fr --help", run("--lang", "fr", "--help"), 0, resource("HelpCommands", "fr"))
    found += expect("CARTABLE_LANG=fr --help", run("--help", language="fr"), 0, resource("HelpCommands", "fr"))
    found += expect("an unknown command", run("--lang", "en", "build"), 2, "error[invalid-command-line]")
    found += expect("explain", run("--lang", "en", "explain", "invalid-declaration"), 0, "invalid-declaration")
    with tempfile.TemporaryDirectory() as temporary:
        folder = Path(temporary)
        (folder / "ok.race").write_text("private fn main()\n    pass\n", encoding="utf-8", newline="\n")
        found += expect("fmt --check, canonical", run("--lang", "en", "fmt", "--check", ".", folder=folder), 0)
        (folder / "messy.race").write_text("private fn  main( )\n    pass\n", encoding="utf-8", newline="\n")
        found += expect("fmt --check, not canonical", run("--lang", "en", "fmt", "--check", ".", folder=folder), 1)
        found += expect("fmt", run("--lang", "en", "fmt", ".", folder=folder), 0)
        (folder / "broken.race").write_text("private fn main()\n    x: int = 1\n", encoding="utf-8", newline="\n")
        found += expect(
            "fmt, an error", run("--lang", "en", "fmt", ".", folder=folder), 1, "error[invalid-declaration]"
        )
        (folder / "broken.race").unlink()
        (folder / "wide.race").write_text(f'private const X is "{"a" * 128}"\n', encoding="utf-8", newline="\n")
        found += expect("fmt, a warning", run("--lang", "en", "fmt", ".", folder=folder), 0, "warning[line-too-long]")
        found += expect(
            "fmt --check, a warning",
            run("--lang", "en", "fmt", "--check", ".", folder=folder),
            1,
            "warning[line-too-long]",
        )
    return found


def self_test() -> None:
    """Check `resource` and `expect` without a binary; raise AssertionError on the first wrong answer."""
    assert resource("HelpCommands") == "Commands:", resource("HelpCommands")
    assert resource("HelpCommands", "fr") not in ("", "Commands:")
    good = Run(0, "cartable 0.1.0-alpha.1\n", "")
    assert not expect("good", good, 0, "cartable ")
    assert expect("code", good, 1)
    assert expect("text", good, 0, "missing")
    print("smoke: 5 cases pass")


def main() -> None:
    """Check the binary given on the command line, or run the self-test."""
    if sys.argv[1:] == ["--test"]:
        self_test()
        return
    if len(sys.argv) != 2:
        sys.exit("usage: smoke.py <cartable binary> | --test")
    cartable = Path(sys.argv[1]).resolve()
    if not cartable.exists() and cartable.with_suffix(".exe").exists():
        cartable = cartable.with_suffix(".exe")
    found = check(cartable)
    for failure in found:
        print(f"FAIL {failure}", file=sys.stderr)
    if found:
        sys.exit(1)
    print(f"smoke: {cartable} passes")


if __name__ == "__main__":
    main()
