import os
import sys
import _paths
sys.argv = [sys.argv[0], "14D"]
import pandas as pd, challenge_safe
from dd_plans import sets
from multiprocessing import Pool
for st in (False, True): challenge_safe.SETS[("cut", st)] = sets("cut", st, True, True)
challenge_safe.SETS[("none", False)] = sets("none", False, True, True)
F = [(1.75, 0.75, 1.0, 3.0, 0.0, 3.0, 0.5), (1.75, 0.75, 1.0, 3.0, 0.0, 4.0, 0.25), (1.5, 1.0, 1.0, 3.0, 0.0, 3.0, 0.5), (1.5, 1.0, 1.0, 3.0, 0.0, None, 0.5), (1.5, 0.75, 0.5, 3.0, 0.0, 4.0, 0.25),
     (1.25, 0.5, 1.0, 2.5, 2.0, 4.0, 0.25), (0.6, 0.6, 0.5, 2.0, 2.0, None, 0.5), (1.5, 0.75, 1.0, 3.0, 0.0, 3.0, 0.5), (2.0, 0.75, 0.5, 3.0, 0.0, 3.0, 0.5), (1.5, 0.75, 0.75, 3.0, 0.0, 3.0, 0.5), (1.25, 0.75, 0.75, 3.0, 0.0, 3.0, 0.5), (1.75, 0.75, 1.0, 3.0, 0.0, 2.0, 0.5)]
grid = [(m, st, b, l, n, bud, ms, br, f) for (m, st) in (("cut", False), ("cut", True), ("none", False)) for (b, l, n, bud, ms, br, f) in F]
if __name__ == "__main__":
    with Pool(2) as p: rows = p.map(challenge_safe.one, grid, chunksize=1)
    g = pd.DataFrame(rows); g.insert(0, "news", [x[0] for x in grid]); g.to_csv(os.path.join(_paths.RESULTS, "challenge_improved_finalists.csv"), index=False)
    pd.set_option("display.width", 260)
    print(g.drop(columns=["open", "dip_med"]).to_string(index=False))
