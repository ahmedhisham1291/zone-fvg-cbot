"""port.simulate with money-management overlays: brake factor, lower risk after a loss streak of a rule,
and a cap on the risk open in one direction."""
import os
import sys
import _paths
import numpy as np, pandas as pd
import port
N, CET_DAY, CET_MON, T_UTC = port.N, port.CET_DAY, port.CET_MON, port.T_UTC
def simulate(sets, w, budget=2.0, mstop=2.0, brake=None, factor=0.5, streak=None, streak_f=0.5, dircap=None):
    od = pd.concat([sets[k] for k in w if w[k] > 0]).sort_values(["act", "rule"], kind="stable")
    act, end, r, rule, side = od.act.values.astype(np.int64), od.end.values, od.r.values, od.rule.values, od.side.values
    live, day_real, mon_real, led = [], {}, {}, []
    refused = {"budget": 0, "month": 0, "dir": 0}; eq = peak = 0.0; run = {k: 0 for k in w}
    for i in range(len(act)):
        a = act[i]
        if a >= N: continue
        still = []
        for it in sorted(live, key=lambda z: z[0]):
            if it[0] <= a:
                e = min(it[0], N - 1)
                if it[2] != 0.0 or it[4]:
                    day_real[CET_DAY[e]] = day_real.get(CET_DAY[e], 0.0) + it[2]; mon_real[CET_MON[e]] = mon_real.get(CET_MON[e], 0.0) + it[2]
                    if it[4]:
                        led.append((e, it[2], it[3], it[1])); eq += it[2]; peak = max(peak, eq)
                        run[it[3]] = run[it[3]] + 1 if it[2] < 0 else 0
            else: still.append(it)
        live = still
        d, mo = CET_DAY[a], CET_MON[a]
        if mstop and mon_real.get(mo, 0.0) <= -mstop: refused["month"] += 1; continue
        wk = w[rule[i]]
        if brake and peak - eq >= brake: wk *= factor
        if streak and run[rule[i]] >= streak: wk *= streak_f
        if dircap is not None and sum(it[1] for it in live if it[5] == side[i]) + wk > dircap + 1e-9: refused["dir"] += 1; continue
        if -day_real.get(d, 0.0) + sum(it[1] for it in live) + wk > budget + 1e-9: refused["budget"] += 1; continue
        filled = not np.isnan(r[i])
        live.append((int(end[i]), wk, wk * r[i] if filled else 0.0, rule[i], filled, side[i]))
    for it in sorted(live, key=lambda z: z[0]):
        if it[4]: led.append((min(it[0], N - 1), it[2], it[3], it[1]))
    L = pd.DataFrame(led, columns=["end", "pnl", "rule", "risk"]).sort_values("end", kind="stable").reset_index(drop=True)
    L["xt"] = pd.to_datetime(T_UTC[L.end.values], unit="m"); L["day"] = CET_DAY[L.end.values]; L["mon"] = CET_MON[L.end.values]; L.attrs["refused"] = refused
    return L
