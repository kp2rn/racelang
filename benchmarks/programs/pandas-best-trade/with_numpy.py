"""The pandas demo with NumPy: the inner loop of original.py as one operation on an array, the same pairs compared.

    python with_numpy.py <runs>   as original.py
"""

import sys
import time

import pandas as pd


def main():
    prices = pd.read_csv("trades.csv")["price"].to_numpy()

    best = 0.0
    for _ in range(int(sys.argv[1])):
        start = time.perf_counter()
        best = 0.0
        for i in range(len(prices) - 1):
            best = max(best, float((prices[i + 1 :] - prices[i]).max()))
        print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)

    print(f"Best trade: {best}")


main()
