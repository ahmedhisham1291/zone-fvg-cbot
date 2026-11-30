import os
import _paths
import pickle, numpy as np, pandas as pd
import port
from build import to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
def sets(mode, stress=False):
    return {k: to_set(*S[(k, mode, stress)], k) for k in "BNL"}
PLANS = (("now  B.75 N1.0", dict(B=0.75, N=1.0, L=0.0)),
         ("     B.75 N.5 ", dict(B=0.75, N=0.5, L=0.0)),
         ("     B.6  N.5 ", dict(B=0.6, N=0.5, L=0.0)),
         ("low  B.6 N.5 L.6", dict(B=0.6, N=0.5, L=0.6)),
         ("     B.75 N.5 L.75", dict(B=0.75, N=0.5, L=0.75)),
         ("     B.6 N.5 L.3", dict(B=0.6, N=0.5, L=0.3)),
         ("     L only .6", dict(B=0.0, N=0.0, L=0.6)))
rows = []
for mode in ("none", "cut", "rearm"):
    base, strs = sets(mode), sets(mode, True)
    for name, w in PLANS:
        L = port.simulate(base, w); Ls = port.simulate(strs, w)
        d, h = port.split(L); ds, hs = port.split(Ls)
        ma, md, mh = port.metrics(L), port.metrics(d, "2020-05", "2024-10"), port.metrics(h, "2024-11", "2026-11")
        ms, msd = port.metrics(Ls), port.metrics(ds, "2020-05", "2024-10")
        rows.append(dict(news=mode, plan=name, avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], worst_m=ma["worst_m"], dd=ma["dd"], dev_dd=md["dd"], day=ma["worst_day"],
                         min_yr=ma["min_year"], pos_m=ma["pos_m"], s_avg=ms["avg_m"], s_dev=msd["avg_m"], s_dd=ms["dd"], ref=str(L.attrs["refused"]), years=str(ma["years"])))
r = pd.DataFrame(rows); pd.set_option("display.width", 320); pd.set_option("display.max_colwidth", 120)
print(r.drop(columns=["years", "ref"]).to_string(index=False))
print(r[["news", "plan", "ref", "years"]].to_string(index=False))
r.to_csv(os.path.join(_paths.RESULTS, "portfolio.csv"), index=False)
