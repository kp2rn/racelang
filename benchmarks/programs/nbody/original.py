"""nbody of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_nbody, as every version runs.

    python original.py <runs>   runs the work <runs> times, prints the time of each run to standard error
                                 ("loop <seconds>") and the energy at the end to standard output
"""

import sys
import time
import types
from pathlib import Path

# The benchmark imports pyperf for its clock and its runner only: this script is the runner.
sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_nbody"))

import run_benchmark as nbody  # noqa: E402

ITERATIONS = 100_000

for _ in range(int(sys.argv[1])):
    print(f"loop {nbody.bench_nbody(1, 'sun', ITERATIONS)!r}", file=sys.stderr)
print(f"{nbody.report_energy():.9f}")
