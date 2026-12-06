"""generators of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_generators, as every version runs.

    python original.py <runs>   runs bench_generators(1), one walk of a tree of 100,000 values by recursive
                                 generators, <runs> times; prints the time of each walk to standard error
                                 ("loop <seconds>") and the count and sum of the values of one more walk to standard
                                 output
"""

import sys
import time
import types
from pathlib import Path

# The benchmark imports pyperf for its clock and its runner only: this script is the runner.
sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_generators"))

import run_benchmark as generators  # noqa: E402

for _ in range(int(sys.argv[1])):
    print(f"loop {generators.bench_generators(1)!r}", file=sys.stderr)
values = list(generators.tree(range(100000)))
print(f"{len(values)} values, sum {sum(values)}")
