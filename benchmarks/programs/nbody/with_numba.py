"""nbody of pyperformance with Numba: the bodies of ../pyperformance/bm_nbody in NumPy arrays, the same steps compiled.

The distance is raised to -1.5 with a square root, as the Rust written by hand does, which changes the last bits of the
energy: with `**`, as the original does, Numba takes three times as long.

    python with_numba.py <runs>   as original.py
"""

import math
import sys
import time
import types
from pathlib import Path

import numpy as np
from numba import njit

sys.modules["pyperf"] = types.SimpleNamespace(perf_counter=time.perf_counter)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "pyperformance" / "bm_nbody"))

import run_benchmark as nbody  # noqa: E402

ITERATIONS = 100_000


@njit
def advance(dt, n, positions, velocities, masses, pairs):
    for _ in range(n):
        for k in range(pairs.shape[0]):
            a, b = pairs[k, 0], pairs[k, 1]
            dx = positions[a, 0] - positions[b, 0]
            dy = positions[a, 1] - positions[b, 1]
            dz = positions[a, 2] - positions[b, 2]
            distance2 = dx * dx + dy * dy + dz * dz
            mag = dt / (distance2 * math.sqrt(distance2))
            b1m = masses[a] * mag
            b2m = masses[b] * mag
            velocities[a, 0] -= dx * b2m
            velocities[a, 1] -= dy * b2m
            velocities[a, 2] -= dz * b2m
            velocities[b, 0] += dx * b1m
            velocities[b, 1] += dy * b1m
            velocities[b, 2] += dz * b1m
        for i in range(positions.shape[0]):
            positions[i, 0] += dt * velocities[i, 0]
            positions[i, 1] += dt * velocities[i, 1]
            positions[i, 2] += dt * velocities[i, 2]


@njit
def report_energy(positions, velocities, masses, pairs):
    e = 0.0
    for k in range(pairs.shape[0]):
        a, b = pairs[k, 0], pairs[k, 1]
        dx = positions[a, 0] - positions[b, 0]
        dy = positions[a, 1] - positions[b, 1]
        dz = positions[a, 2] - positions[b, 2]
        e -= (masses[a] * masses[b]) / math.sqrt(dx * dx + dy * dy + dz * dz)
    for i in range(positions.shape[0]):
        vx, vy, vz = velocities[i, 0], velocities[i, 1], velocities[i, 2]
        e += masses[i] * (vx * vx + vy * vy + vz * vz) / 2.0
    return e


@njit
def offset_momentum(reference, velocities, masses):
    px = py = pz = 0.0
    for i in range(velocities.shape[0]):
        px -= velocities[i, 0] * masses[i]
        py -= velocities[i, 1] * masses[i]
        pz -= velocities[i, 2] * masses[i]
    velocities[reference, 0] = px / masses[reference]
    velocities[reference, 1] = py / masses[reference]
    velocities[reference, 2] = pz / masses[reference]


first_positions = np.array([body[0] for body in nbody.SYSTEM])
first_velocities = np.array([body[1] for body in nbody.SYSTEM])
masses = np.array([body[2] for body in nbody.SYSTEM])
pairs = np.array([(i, j) for i in range(len(masses) - 1) for j in range(i + 1, len(masses))])
positions, velocities = first_positions.copy(), first_velocities.copy()
for _ in range(int(sys.argv[1])):
    positions, velocities = first_positions.copy(), first_velocities.copy()  # each run starts from the same bodies
    offset_momentum(0, velocities, masses)
    start = time.perf_counter()
    report_energy(positions, velocities, masses, pairs)
    advance(0.01, ITERATIONS, positions, velocities, masses, pairs)
    report_energy(positions, velocities, masses, pairs)
    print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)
print(f"{report_energy(positions, velocities, masses, pairs):.9f}")
