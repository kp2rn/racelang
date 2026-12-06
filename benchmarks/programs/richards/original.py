"""richards of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_richards, as every version runs.

    python original.py <runs>   runs Richards().run(20) <runs> times, prints the time of each run to standard error
                                 ("loop <seconds>") and the counts of the work area to standard output
"""

import sys
import time
import types
from pathlib import Path

# The benchmark imports pyperf for its clock and its runner only: this script is the runner.
sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_richards"))

import run_benchmark as richards  # noqa: E402

ITERATIONS = 20

ok = True
for _ in range(int(sys.argv[1])):
    start = time.perf_counter()
    ok = richards.Richards().run(ITERATIONS)
    print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)
area = richards.taskWorkArea
tasks, task = 0, area.taskList
while task is not None:
    tasks, task = tasks + 1, task.link
print(f"{'ok' if ok else 'failed'}, holds {area.holdCount}, packets queued {area.qpktCount}, tasks {tasks}")
