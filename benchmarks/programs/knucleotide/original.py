"""k-nucleotide of the Computer Language Benchmarks Game, run unchanged from ../benchmarksgame/knucleotide.python3.

    python original.py <runs>   runs the program <runs> times on knucleotide-input.txt, the output of
                                 ../benchmarksgame/fasta.python3, as its standard input; prints the time of each run to
                                 standard error ("loop <seconds>") and the output of each run to standard output

The program reads its standard input and runs main() when it is loaded: it is loaded once on the input with its output
thrown away, then each run gives main() the input again.
"""

import contextlib
import importlib.machinery
import importlib.util
import io
import sys
import time
from pathlib import Path

SOURCE = Path(__file__).resolve().parent.parent / "benchmarksgame" / "knucleotide.python3"
INPUT = "knucleotide-input.txt"

loader = importlib.machinery.SourceFileLoader("knucleotide", str(SOURCE))
knucleotide = importlib.util.module_from_spec(importlib.util.spec_from_loader("knucleotide", loader))
with open(INPUT) as first, contextlib.redirect_stdout(io.StringIO()):
    sys.stdin = first
    loader.exec_module(knucleotide)
    sys.stdin = sys.__stdin__
for _ in range(int(sys.argv[1])):
    with open(INPUT) as knucleotide.stdin:
        start = time.perf_counter()
        knucleotide.main()
        print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)
