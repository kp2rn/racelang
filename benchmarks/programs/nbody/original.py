"""nbody of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_nbody, as every version runs.

    python original.py <runs>   runs the work <runs> times, prints the time of each run to standard error
                                 ("loop <seconds>") and the energy at the end to standard output

Each run starts from the same bodies, which the benchmark leaves where they ended: over many runs, the order in which
a version rounds would show in the energy, since the movement of five bodies is chaotic.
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

start = [(list(position), list(velocity)) for position, velocity, _ in nbody.SYSTEM]
for _ in range(int(sys.argv[1])):
    for (position, velocity, _), (first_position, first_velocity) in zip(nbody.SYSTEM, start, strict=True):
        position[:] = first_position
        velocity[:] = first_velocity
    print(f"loop {nbody.bench_nbody(1, 'sun', ITERATIONS)!r}", file=sys.stderr)
print(f"{nbody.report_energy():.9f}")
