"""What it costs when the LevelBreak order of the Monday trading day ends at Monday 00:00 UTC.

The order is placed on Sunday evening (18:15 New York). The news calendar the bot trusts then ends at
Monday 00:00 UTC, so from spec v0.23 (row CD) the order ends there too. Both drawdown changes of v0.22
are applied (SessionRange daily confirmation, LevelBreak five-hour exit).
Writes monday_cap.csv (LevelBreak alone and the two plans) and challenge_monday_cap.csv (2-Step pass times)."""
import os
import sys
import _paths
sys.argv = [sys.argv[0], "14D"]
import numpy as np, pandas as pd
import port, challenge_safe
from base import T, tday, MK, MKS, HOLD
from dd_manage import replay, S
from build import to_set
from dd_plans import b_conf
from multiprocessing import Pool

def l_set(mode, stress, cap):
    """LevelBreak orders and trades with the five-hour exit; cap: Monday's order ends at Monday 00:00 UTC."""
    od, tr = S[("L", mode, stress)]; od = od.copy(); mk = MKS if stress else MK
    if cap:
        td = tday(od.act.values); mon = (td + 3) % 7 == 0
        m0 = np.searchsorted(T, td * 1440)
        od.loc[mon, "exp"] = np.minimum(od.exp.values[mon], m0[mon]); od = od[od.exp > od.act].reset_index(drop=True)
        tr = mk.run(od)
    rp = replay(od, tr, mk=mk, tstop_h=5); t2 = tr.copy(); t2["r"] = rp.r.values; t2["xi"] = rp.xi.values
    return od, t2

def sets(mode, stress, cap):
    return {"B": to_set(*b_conf(mode, stress), "B"), "N": to_set(*S[("N", mode, stress)], "N"), "L": to_set(*l_set(mode, stress, cap), "L")}

KEYS = [("cut", False), ("cut", True), ("none", False)]
for _k in KEYS:
    challenge_safe.SETS[(_k[0] + "+cap", _k[1])] = sets(_k[0], _k[1], True)
    challenge_safe.SETS[_k] = sets(_k[0], _k[1], False)
# RiskPercent B / L / N, daily budget, monthly limit, brake threshold, brake factor
F = [(1.25, 0.5, 1.0, 2.5, 2.0, 4.0, 0.25), (1.75, 0.75, 1.0, 3.0, 0.0, 3.0, 0.5), (0.6, 0.6, 0.5, 2.0, 2.0, None, 0.5), (0.7, 0.7, 0.5, 2.0, 2.0, None, 0.5)]
grid = [(m + c, st, b, l, n, bud, ms, br, f) for (m, st) in KEYS for c in ("", "+cap") for (b, l, n, bud, ms, br, f) in F]

if __name__ == "__main__":
    pd.set_option("display.width", 260); pd.set_option("display.max_colwidth", 80)
    rows = []
    for (m, st) in KEYS:
        for cap in (False, True):
            od, tr = l_set(m, st, cap); d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
            wd = (tday(tr.act.values) + 3) % 7
            row = dict(news=m, stress=st, cap=cap, what="LevelBreak alone (R)", trades=len(tr), total=round(tr.r.sum(), 1), dev=round(d.r.sum(), 1), hold=round(h.r.sum(), 1),
                       monday_trades=int((wd == 0).sum()), monday_total=round(tr.r[wd == 0].sum(), 1))
            rows.append(row)
            SA = challenge_safe.SETS[(m + ("+cap" if cap else ""), st)]
            for w in (dict(B=0.6, L=0.6, N=0.5), dict(B=0.7, L=0.7, N=0.5)):
                L = port.simulate(SA, w); dv, ho = port.split(L)
                ma, md, mh = port.metrics(L), port.metrics(dv, "2020-05", "2024-10"), port.metrics(ho, "2024-11", "2026-11")
                rows.append(dict(news=m, stress=st, cap=cap, what=f"plan {w['B']}/{w['L']}/{w['N']} (% a month)", avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], dd=ma["dd"], worst_m=ma["worst_m"],
                                 day=ma["worst_day"], min_yr=ma["min_year"], pos_m=ma["pos_m"], yrs=str(list(ma["years"].values()))))
    r = pd.DataFrame(rows); print(r.to_string(index=False)); r.to_csv(os.path.join(_paths.RESULTS, "monday_cap.csv"), index=False)
    print()
    with Pool(2) as p: rows = p.map(challenge_safe.one, grid, chunksize=1)
    g = pd.DataFrame(rows); g.insert(0, "news", [x[0] for x in grid]); g.to_csv(os.path.join(_paths.RESULTS, "challenge_monday_cap.csv"), index=False)
    print(g.drop(columns=["open", "dip_med"]).to_string(index=False))
