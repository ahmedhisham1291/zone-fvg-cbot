"""Plans with the two drawdown changes: SessionRange only when the last D1 close is on the trend side of the
fast EMA, and LevelBreak closed after 5 hours when it is below its entry."""
import os
import sys
import _paths
import pickle, numpy as np, pandas as pd
import port
from build import to_set
from dd_manage import replay, S, MK, MKS
from dd_filters import ofeat
def b_conf(mode, stress):
    od, tr = S[("B", mode, stress)]; f = ofeat(od); keep = set(f.act[np.asarray(f.ext20 > 0)])
    return od[od.act.isin(keep)].reset_index(drop=True), tr[tr.act.isin(keep)].reset_index(drop=True)
def l_stale(mode, stress, hrs=5):
    od, tr = S[("L", mode, stress)]; rp = replay(od, tr, mk=MKS if stress else MK, tstop_h=hrs)
    t2 = tr.copy(); t2["r"] = rp.r.values; t2["xi"] = rp.xi.values
    return od, t2
def sets(mode, stress, bconf, lstale):
    b = b_conf(mode, stress) if bconf else S[("B", mode, stress)]
    l = l_stale(mode, stress) if lstale else S[("L", mode, stress)]
    return {"B": to_set(*b, "B"), "N": to_set(*S[("N", mode, stress)], "N"), "L": to_set(*l, "L")}
if __name__ == "__main__":
    rows = []
    PLANS = [("0.6/0.6/0.5", dict(B=0.6, L=0.6, N=0.5)), ("0.75/0.75/0.5", dict(B=0.75, L=0.75, N=0.5)), ("0.9/0.6/0.5", dict(B=0.9, L=0.6, N=0.5)), ("1.0/0.75/0.5", dict(B=1.0, L=0.75, N=0.5)), ("0.75/0/1.0 (v0.20)", dict(B=0.75, L=0.0, N=1.0))]
    for mode in ("cut", "none"):
        for bconf, lstale in ((False, False), (True, False), (False, True), (True, True)):
            SB, SS = sets(mode, False, bconf, lstale), sets(mode, True, bconf, lstale)
            for name, w in PLANS:
                if name.startswith("0.75/0/1.0") and lstale: continue
                if name in ("0.9/0.6/0.5", "1.0/0.75/0.5") and not (bconf and lstale): continue
                L = port.simulate(SB, w); Ls = port.simulate(SS, w); d, h = port.split(L)
                ma, md, mh, ms = port.metrics(L), port.metrics(d, "2020-05", "2024-10"), port.metrics(h, "2024-11", "2026-11"), port.metrics(Ls)
                rows.append(dict(news=mode, B_confirm=bconf, L_stale=lstale, plan=name, avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], worst_m=ma["worst_m"], dd=ma["dd"], dev_dd=md["dd"], hold_dd=mh["dd"],
                                 day=ma["worst_day"], min_yr=ma["min_year"], pos_m=ma["pos_m"], s_avg=ms["avg_m"], s_dd=ms["dd"], yrs=str(list(ma["years"].values()))))
    r = pd.DataFrame(rows); pd.set_option("display.width", 300); pd.set_option("display.max_colwidth", 70)
    print(r.to_string(index=False)); r.to_csv(os.path.join(_paths.RESULTS, "portfolio_dd.csv"), index=False)
