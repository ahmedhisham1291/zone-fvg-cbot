import os
import sys
import _paths
import pandas as pd, port, dd_sim
from dd_plans import sets
pd.set_option("display.width", 260)
SB, SS, SN = sets("cut", False, True, True), sets("cut", True, True, True), sets("none", False, True, True)
rows = []
for w in ((0.6, 0.6, 0.5), (0.7, 0.7, 0.5), (0.75, 0.75, 0.5), (0.8, 0.8, 0.5), (0.9, 0.75, 0.5), (0.75, 0.75, 0.75)):
    for br in (None, 2.0, 3.0):
        W = dict(B=w[0], L=w[1], N=w[2]); kw = dict(brake=br) if br else {}
        L = dd_sim.simulate(SB, W, **kw); Ls = dd_sim.simulate(SS, W, **kw); Ln = dd_sim.simulate(SN, W, **kw); d, h = port.split(L)
        ma, md, mh, ms, mn = port.metrics(L), port.metrics(d, "2020-05", "2024-10"), port.metrics(h, "2024-11", "2026-11"), port.metrics(Ls), port.metrics(Ln)
        rows.append(dict(plan="/".join(map(str, w)), brake=br or 0, avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], worst_m=ma["worst_m"], dd=ma["dd"], day=ma["worst_day"], min_yr=ma["min_year"], pos_m=ma["pos_m"],
                         s_avg=ms["avg_m"], s_dd=ms["dd"], nocal_avg=mn["avg_m"], nocal_dd=mn["dd"], yrs=str(list(ma["years"].values()))))
r = pd.DataFrame(rows); print(r.to_string(index=False)); r.to_csv(os.path.join(_paths.RESULTS, "funded_plans.csv"), index=False)
