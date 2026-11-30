"""Challenge plans judged by their deepest dip: risk per rule, the drawdown brake (threshold and factor)
and the monthly loss limit. Stand-in calendar, Friday rule, 16:30 exit, smallest stop 5 USD."""
import os
import sys
import _paths
import itertools, numpy as np, pandas as pd
from multiprocessing import Pool
import port, challenge_grid
T = port.T_UTC; SETS = challenge_grid.SETS; N = port.N; CET_DAY, CET_MON = port.CET_DAY, port.CET_MON
STEP = sys.argv[1] if len(sys.argv) > 1 else "21D"
STARTS = pd.date_range("2020-06-01", "2025-06-01", freq=STEP)

def simulate(sets, w, budget=2.0, mstop=0.0, brake=None, factor=0.5):
    """port.simulate with a brake factor (RSK-019: RiskPercent x factor while the balance is brake or more below its peak)."""
    od = pd.concat([sets[k] for k in w if w[k] > 0]).sort_values(["act", "rule"], kind="stable")
    act, end, r, rule = od.act.values.astype(np.int64), od.end.values, od.r.values, od.rule.values
    live, day_real, mon_real, led = [], {}, {}, []
    eq = peak = 0.0
    for i in range(len(act)):
        a = act[i]
        if a >= N: continue
        still = []
        for it in sorted(live):
            if it[0] <= a:
                e = min(it[0], N - 1)
                if it[2] != 0.0 or it[4]:
                    day_real[CET_DAY[e]] = day_real.get(CET_DAY[e], 0.0) + it[2]
                    mon_real[CET_MON[e]] = mon_real.get(CET_MON[e], 0.0) + it[2]
                    if it[4]:
                        led.append((e, it[2])); eq += it[2]; peak = max(peak, eq)
            else: still.append(it)
        live = still
        d, mo = CET_DAY[a], CET_MON[a]
        if mstop and mon_real.get(mo, 0.0) <= -mstop: continue
        wk = w[rule[i]]
        if brake and peak - eq >= brake: wk *= factor
        if -day_real.get(d, 0.0) + sum(it[1] for it in live) + wk > budget + 1e-9: continue
        filled = not np.isnan(r[i])
        live.append((int(end[i]), wk, wk * r[i] if filled else 0.0, rule[i], filled))
    for it in sorted(live):
        if it[4]: led.append((min(it[0], N - 1), it[2]))
    L = pd.DataFrame(led, columns=["end", "pnl"]).sort_values("end", kind="stable").reset_index(drop=True)
    L["xt"] = pd.to_datetime(T[L.end.values], unit="m"); L["day"] = CET_DAY[L.end.values]
    return L

def phase(SA, w, start_ts, target, budget, mstop, brake, factor):
    a0 = int(np.searchsorted(T, int(start_ts.value // 60_000_000_000)))
    L = simulate({k: v[v.act >= a0] for k, v in SA.items()}, w, budget, mstop, brake, factor)
    if len(L) == 0: return "open", None, None, 0.0, 0.0
    eq = np.cumsum(L.pnl.values); days = L.day.values
    hit = np.flatnonzero(eq >= target); fail = np.flatnonzero(eq <= -10.0)
    f = fail[0] if len(fail) else 10 ** 9
    upto = min(hit[0] if len(hit) else len(eq) - 1, f if f < 10 ** 9 else len(eq) - 1)
    e0 = np.r_[0.0, eq[:upto + 1]]; low = float(e0.min()); ddp = float((np.maximum.accumulate(e0) - e0).max())
    for i in hit:
        if i > f: break
        if len(np.unique(days[:i + 1])) >= 4: return "pass", (L.xt.iloc[i] - start_ts).days, L.xt.iloc[i], low, ddp
    if f < 10 ** 9: return "fail", (L.xt.iloc[f] - start_ts).days, L.xt.iloc[f], low, ddp
    return "open", None, None, low, ddp

def one(args):
    mode, stress, wb, wl, wn, budget, mstop, brake, factor = args
    SA = SETS[(mode, stress)]; w = dict(B=wb, L=wl, N=wn); res = []
    for s in STARTS:
        st, d1, t1, lo1, dd1 = phase(SA, w, s, 10.0, budget, mstop, brake, factor)
        if st != "pass": res.append((st, np.nan, lo1, dd1, s)); continue
        st2, d2, _, lo2, dd2 = phase(SA, w, t1.normalize() + pd.Timedelta(days=1), 5.0, budget, mstop, brake, factor)
        res.append((st2, (d1 + d2) if st2 == "pass" else np.nan, min(lo1, lo2), max(dd1, dd2), s))
    d = pd.DataFrame(res, columns=["st", "tot", "low", "dd", "start"]); ok = d.tot.dropna(); q = lambda p: round(ok.quantile(p) / 30.44, 1) if len(ok) else np.nan
    return dict(stress=stress, B=wb, L=wl, N=wn, budget=budget, mstop=mstop, brake=brake or 0, factor=factor if brake else 1.0,
                fail=round(100 * (d.st == "fail").mean()), open=round(100 * (d.st == "open").mean()), in12=round(100 * (d.tot <= 365).mean()), in18=round(100 * (d.tot <= 548).mean()),
                p25=q(.25), median=q(.5), p75=q(.75), p90=q(.9), slowest=q(1.0), dip=round(d.low.min(), 1), dip95=round(d.low.quantile(.05), 1), dip_med=round(d.low.median(), 1), maxdd=round(d.dd.max(), 1))

if __name__ == "__main__":
    W = [(1.0, 0, 1.0, 2.0), (1.25, 0, 1.0, 2.0), (1.5, 0, 1.0, 2.0), (1.5, 0, 0.5, 2.0), (1.75, 0, 1.0, 3.0), (2.0, 0, 1.0, 3.0), (1.25, 0.5, 1.0, 2.5), (1.5, 0.5, 1.0, 2.5), (1.5, 0.5, 0.5, 2.5), (1.0, 0.5, 0.5, 2.0)]
    BR = [(None, 0.5), (2.0, 0.5), (3.0, 0.5), (2.0, 0.25), (3.0, 0.25), (4.0, 0.25)]
    grid = [("cut", False, b, l, n, bud, ms, br, f) for (b, l, n, bud) in W for (br, f) in BR for ms in (0.0, 2.0)]
    with Pool(2) as p: rows = p.map(one, grid, chunksize=2)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_safe.csv"), index=False)
    pd.set_option("display.width", 260); pd.set_option("display.max_rows", 300)
    print(g.sort_values("dip", ascending=False).to_string(index=False))
