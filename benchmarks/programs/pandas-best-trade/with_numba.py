"""The pandas demo with Numba: the double loop of original.py compiled, on a NumPy array of the prices.

    python with_numba.py <runs>   as original.py
"""

import sys
import time

import pandas as pd
from numba import njit


@njit
def best_trade(prices):
    best = 0.0
    for i in range(len(prices)):
        for j in range(i + 1, len(prices)):
            best = max(best, prices[j] - prices[i])
    return best


def main():
    prices = pd.read_csv("trades.csv")["price"].to_numpy()

    best = 0.0
    for _ in range(int(sys.argv[1])):
        start = time.perf_counter()
        best = best_trade(prices)
        print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)

    print(f"Best trade: {best}")


main()
