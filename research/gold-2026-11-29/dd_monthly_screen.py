"""Diversifier search: monthly results of every screen variant (first-pass rules, no calendar)."""
import os
import sys
import _paths
import json, time
import numpy as np, pandas as pd
import screen
from multiprocessing import Pool
MONTHS = pd.period_range("2020-05", "2026-11", freq="M"); MIDX = {str(p): i for i, p in enumerate(MONTHS)}
def one(args):
    i, src, f, kw = args
    try:
        od = screen.build(src, f, kw); tr = screen.MK.run(od)
    except Exception as e:
        return i, None, 0, 0.0
    v = np.zeros(len(MONTHS), dtype=np.float32)
    if len(tr):
        g = tr.groupby(tr.xt.dt.to_period("M").astype(str)).r.sum()
        for k, x in g.items():
            if k in MIDX: v[MIDX[k]] = x
    eq = np.r_[0, np.cumsum(tr.r.values)] if len(tr) else np.zeros(1)
    return i, v, len(tr), float((np.maximum.accumulate(eq) - eq).max())
if __name__ == "__main__":
    screen.setup(); g = screen.old_grids() + screen.new_grid()
    jobs = [(i, s, f, kw) for i, (s, f, kw) in enumerate(g)]; t = time.time()
    with Pool(2) as p: res = p.map(one, jobs, chunksize=20)
    M = np.zeros((len(jobs), len(MONTHS)), dtype=np.float32); n = np.zeros(len(jobs), dtype=int); dd = np.zeros(len(jobs))
    for i, v, k, d in res:
        if v is not None: M[i] = v; n[i] = k; dd[i] = d
    meta = pd.DataFrame([dict(vid=i, src=s, fam=f, params=json.dumps(kw)) for i, s, f, kw in jobs]); meta["n"] = n; meta["dd"] = dd
    np.save(os.path.join(_paths.RESULTS, "monthly.npy"), M); meta.to_csv(os.path.join(_paths.RESULTS, "monthly_meta.csv"), index=False)
    print("variants", len(jobs), "in", round(time.time() - t), "s")
