"""go of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_go, as every version runs.

    python original.py <runs>   calls versus_cpu() 4 times in each of <runs> runs, prints the time of each run to
                                 standard error ("loop <seconds>"), then the last move chosen, the number of moves
                                 played and the next random number to standard output
"""

import random
import sys
import time
import types
from pathlib import Path

# The benchmark imports pyperf for its clock and its runner only: this script is the runner.
sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_go"))

import run_benchmark as go  # noqa: E402

CALLS = 4

best = go.PASS
for _ in range(int(sys.argv[1])):
    start = time.perf_counter()
    for _ in range(CALLS):
        best = go.versus_cpu()
    print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)
print(f"best move {best}, moves {go.MOVES}, next random {random.random()!r}")
