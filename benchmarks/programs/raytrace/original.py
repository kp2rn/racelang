"""raytrace of pyperformance 1.14.0, run unchanged from ../pyperformance/bm_raytrace, as every version runs.

    python original.py <runs>   renders the scene <runs> times into raytrace.ppm, prints the time of each run to
                                 standard error ("loop <seconds>") and sums of the bytes of the file to standard output
"""

import sys
import time
import types
from pathlib import Path

# The benchmark imports pyperf for its clock and its runner only: this script is the runner.
sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_raytrace"))

import run_benchmark as raytrace  # noqa: E402

WIDTH = 200
HEIGHT = 200

for _ in range(int(sys.argv[1])):
    print(f"loop {raytrace.bench_raytrace(1, WIDTH, HEIGHT, 'raytrace.ppm')!r}", file=sys.stderr)
data = Path("raytrace.ppm").read_bytes()
weighted = sum((i % 255 + 1) * byte for i, byte in enumerate(data))
print(f"{len(data)} bytes, sum {sum(data)}, weighted sum {weighted}")
