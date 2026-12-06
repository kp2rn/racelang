"""The pandas demo, examples/28-pandas-best-trade/original.py, timed as every version is.

    python original.py <runs>   runs the double loop <runs> times, prints the time of each run to standard error
                                 ("loop <seconds>") and the best trade to standard output
"""

import sys
import time

import pandas as pd


def main():
    prices = pd.read_csv("trades.csv")["price"].to_list()

    best = 0.0
    for _ in range(int(sys.argv[1])):
        start = time.perf_counter()
        best = 0.0
        for i in range(len(prices)):
            for j in range(i + 1, len(prices)):
                best = max(best, prices[j] - prices[i])
        print(f"loop {time.perf_counter() - start!r}", file=sys.stderr)

    print(f"Best trade: {best}")


main()
