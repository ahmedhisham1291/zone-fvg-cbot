import os
import _paths
import pandas as pd, challenge_grid
from multiprocessing import Pool
challenge_grid.STARTS = pd.date_range("2020-06-01", "2025-06-01", freq="14D")
PL = [(1.25, 0.0, 1.25, 2.0), (1.5, 0.0, 1.0, 2.0), (1.5, 0.75, 1.0, 3.0), (1.75, 0.75, 1.0, 3.0), (2.0, 0.75, 0.5, 3.0), (0.6, 0.6, 0.5, 2.0), (1.5, 0.5, 1.0, 2.5), (1.5, 0.75, 1.0, 2.5), (1.75, 0.0, 1.0, 3.0)]
grid = [(m, st, b, l, n, bud) for (m, st) in (("cut", False), ("cut", True), ("none", False)) for (b, l, n, bud) in PL]
if __name__ == "__main__":
    with Pool(2) as p: rows = p.map(challenge_grid.one, grid, chunksize=1)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_finalists.csv"), index=False)
    pd.set_option("display.width", 250)
    print(g.to_string(index=False))
