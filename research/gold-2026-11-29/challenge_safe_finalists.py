import os
import sys
import _paths
sys.argv = [sys.argv[0], "14D"]
import pandas as pd, challenge_safe
from multiprocessing import Pool
F = [(1.25, 0.5, 1.0, 2.5, 2.0, 4.0, 0.25), (1.25, 0.5, 1.0, 2.5, 0.0, 4.0, 0.25), (1.5, 0, 1.0, 2.0, 2.0, 4.0, 0.25), (1.5, 0, 1.0, 2.0, 0.0, 4.0, 0.25), (1.5, 0, 1.0, 2.0, 2.0, 3.0, 0.25),
     (1.5, 0, 1.0, 2.0, 0.0, 3.0, 0.25), (1.0, 0.5, 0.5, 2.0, 2.0, 3.0, 0.25), (1.0, 0, 1.0, 2.0, 0.0, 4.0, 0.25), (1.25, 0, 1.0, 2.0, 0.0, 3.0, 0.5), (1.5, 0, 1.0, 2.0, 0.0, 5.0, 0.5),
     (1.25, 0.5, 1.0, 2.5, 2.0, 3.0, 0.25), (1.25, 0.5, 1.0, 2.5, 0.0, 5.0, 0.25), (1.25, 0.5, 1.0, 2.5, 2.0, 5.0, 0.25), (1.25, 0.5, 1.0, 2.5, 0.0, 4.0, 0.5), (1.0, 0.5, 1.0, 2.5, 0.0, 4.0, 0.25), (1.5, 0.5, 1.0, 2.5, 2.0, 4.0, 0.25)]
grid = [("cut", st, b, l, n, bud, ms, br, f) for st in (False, True) for (b, l, n, bud, ms, br, f) in F]
if __name__ == "__main__":
    with Pool(2) as p: rows = p.map(challenge_safe.one, grid, chunksize=1)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_safe_finalists.csv"), index=False)
    pd.set_option("display.width", 260)
    print(g.to_string(index=False))
