import os
import _paths
import pickle, numpy as np, pandas as pd
from base import HOLD, stat
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
for mode in ("none", "cut"):
    for k in "BL":
        od, tr = S[(k, mode, False)]
        d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
        print(mode, k, "orders", len(od), stat(tr, "all"), "| long", round(tr.r[tr.side > 0].sum(), 1), "short", round(tr.r[tr.side < 0].sum(), 1), "| n long/short", int((tr.side > 0).sum()), int((tr.side < 0).sum()),
              "| dev", round(d.r.sum(), 1), "hold", round(h.r.sum(), 1), "| stress", round(S[(k, mode, True)][1].r.sum(), 1), "| exits", tr.why.value_counts().to_dict(), "| per month", round(len(tr) / 78.5, 1))
od, tr = S[("N", "none", False)]; print("N", stat(tr, "all"), "stress", round(S[("N", "none", True)][1].r.sum(), 1))
# B: trades between 5 and 8 USD stop distance (risk + spread)
od, tr = S[("B", "none", False)]
m = tr.merge(od[["act", "risk"]], on="act")
small = m[m.risk + 0.30 < 8.0]
print("B trades with stop distance under 8 USD:", len(small), "R", round(small.r.sum(), 1), "years", small.groupby(small.et.dt.year).r.agg(["size", "sum"]).round(1).to_dict(), "min stop distance", round((m.risk + 0.30).min(), 2))
for k in "L":
    od, tr = S[(k, "none", False)]; m = tr.merge(od[["act", "risk"]], on="act"); print("L min stop distance", round((m.risk + 0.3).min(), 2), "median", round((m.risk + .3).median(), 1), "recent 2026 median", round((m.risk[m.et.dt.year == 2026] + .3).median(), 1))
