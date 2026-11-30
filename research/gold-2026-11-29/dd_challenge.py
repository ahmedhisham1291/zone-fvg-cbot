"""2-Step Challenge with the improved rules (SessionRange confirmation, LevelBreak 5-hour exit)."""
import os
import sys
import _paths
sys.argv = [sys.argv[0]] + (sys.argv[1:] or ["21D"])
import itertools, pandas as pd
import challenge_safe
from dd_plans import sets
from multiprocessing import Pool
for mode in ("cut",):
    for st in (False, True):
        challenge_safe.SETS[(mode, st)] = sets(mode, st, True, True)
if __name__ == "__main__":
    BR = [(None, 0.5), (4.0, 0.25), (3.0, 0.5), (5.0, 0.5)]
    grid = [("cut", False, b, l, n, 3.0, ms, br, f) for b, l, n in itertools.product((1.25, 1.5, 1.75, 2.0), (0.5, 0.75, 1.0), (0.5, 1.0)) for (br, f) in BR for ms in (0.0, 2.0)]
    grid += [("cut", False, 1.25, 0.5, 1.0, 2.5, 2.0, 4.0, 0.25), ("cut", False, 0.6, 0.6, 0.5, 2.0, 2.0, None, 0.5), ("cut", False, 1.0, 1.0, 0.5, 3.0, 0.0, None, 0.5), ("cut", False, 1.0, 0.75, 0.5, 2.5, 2.0, None, 0.5)]
    with Pool(2) as p: rows = p.map(challenge_safe.one, grid, chunksize=2)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_improved.csv"), index=False)
    pd.set_option("display.width", 260); pd.set_option("display.max_rows", 300)
    cols = ["B", "L", "N", "budget", "mstop", "brake", "factor", "fail", "in12", "in18", "p25", "median", "p75", "p90", "slowest", "dip", "dip95", "maxdd"]
    print(g.sort_values(["in12"], ascending=False)[cols].head(30).to_string(index=False))
    for lo in (-5.0, -6.0, -6.5, -7.0, -8.0):
        x = g[(g.dip >= lo) & (g.fail == 0)]
        if len(x): print(f"deepest dip >= {lo}: fastest"); print(x.sort_values(["in12", "median"], ascending=[False, True])[cols].head(4).to_string(index=False))
