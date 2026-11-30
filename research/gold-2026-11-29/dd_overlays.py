import os
import sys
import _paths
import pandas as pd, port, dd_sim
from dd_plans import sets
pd.set_option("display.width", 260)
OV = [("none", {}), ("brake 2% x0.5", dict(brake=2.0)), ("brake 3% x0.5", dict(brake=3.0)), ("brake 4% x0.5", dict(brake=4.0)), ("brake 3% x0.25", dict(brake=3.0, factor=0.25)), ("brake 4% x0.25", dict(brake=4.0, factor=0.25)),
      ("half risk after 2 losses of the rule", dict(streak=2)), ("half risk after 3 losses", dict(streak=3)), ("same-direction risk <= 1.0", dict(dircap=1.0)), ("same-direction risk <= 0.8", dict(dircap=0.8)),
      ("no monthly limit", dict(mstop=0.0)), ("monthly limit 1.5%", dict(mstop=1.5)), ("monthly limit 3%", dict(mstop=3.0))]
for mode in ("cut",):
    SB, SS = sets(mode, False, True, True), sets(mode, True, True, True)
    for wname, w in (("0.6/0.6/0.5", dict(B=0.6, L=0.6, N=0.5)), ("0.75/0.75/0.5", dict(B=0.75, L=0.75, N=0.5))):
        rows = []
        for name, kw in OV:
            L = dd_sim.simulate(SB, w, **kw); Ls = dd_sim.simulate(SS, w, **kw); d, h = port.split(L)
            ma, md, mh, ms = port.metrics(L), port.metrics(d, "2020-05", "2024-10"), port.metrics(h, "2024-11", "2026-11"), port.metrics(Ls)
            rows.append(dict(overlay=name, avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], worst_m=ma["worst_m"], dd=ma["dd"], day=ma["worst_day"], min_yr=ma["min_year"], s_avg=ms["avg_m"], s_dd=ms["dd"], ratio=round(ma["avg_m"] * 12 / ma["dd"], 2), refused=str(L.attrs["refused"])))
        print(f"--- improved rules, {wname} [{mode}]"); print(pd.DataFrame(rows).to_string(index=False))
