"""Challenge plans with and without the bot's drawdown brake (RSK-019: half risk while the balance is
`brake` percent or more below its peak). Stand-in calendar; base and stress costs."""
import os
import _paths
import numpy as np, pandas as pd
from multiprocessing import Pool
import port, challenge_grid
T = port.T_UTC; SETS = challenge_grid.SETS
STARTS = pd.date_range("2020-06-01", "2025-06-01", freq="14D")
def phase(SA, w, start_ts, target, budget, brake):
    a0 = int(np.searchsorted(T, int(start_ts.value // 60_000_000_000)))
    L = port.simulate({k: v[v.act >= a0] for k, v in SA.items()}, w, budget=budget, mstop=0.0, brake=brake)
    if len(L) == 0: return "open", None, None, 0.0, 0.0
    eq = np.cumsum(L.pnl.values); days = L.day.values
    hit = np.flatnonzero(eq >= target); fail = np.flatnonzero(eq <= -10.0)
    f = fail[0] if len(fail) else 10 ** 9
    upto = min(hit[0] if len(hit) else len(eq) - 1, f if f < 10 ** 9 else len(eq) - 1)
    low = float(eq[:upto + 1].min()); e0 = np.r_[0.0, eq[:upto + 1]]; ddp = float((np.maximum.accumulate(e0) - e0).max())
    for i in hit:
        if i > f: break
        if len(np.unique(days[:i + 1])) >= 4: return "pass", (L.xt.iloc[i] - start_ts).days, L.xt.iloc[i], low, ddp
    if f < 10 ** 9: return "fail", (L.xt.iloc[f] - start_ts).days, L.xt.iloc[f], low, ddp
    return "open", None, None, low, ddp
def one(args):
    mode, stress, wb, wl, wn, budget, brake = args
    SA = SETS[(mode, stress)]; w = dict(B=wb, L=wl, N=wn); res = []
    for s in STARTS:
        st, d1, t1, lo1, dd1 = phase(SA, w, s, 10.0, budget, brake)
        if st != "pass": res.append((st, np.nan, lo1, dd1, s)); continue
        st2, d2, _, lo2, dd2 = phase(SA, w, t1.normalize() + pd.Timedelta(days=1), 5.0, budget, brake)
        res.append((st2, (d1 + d2) if st2 == "pass" else np.nan, min(lo1, lo2), max(dd1, dd2), s))
    d = pd.DataFrame(res, columns=["st", "tot", "low", "dd", "start"]); ok = d.tot.dropna(); early = d[d.start < pd.Timestamp("2023-07-01")]
    return dict(stress=stress, B=wb, L=wl, N=wn, budget=budget, brake=brake or 0, fail=round(100 * (d.st == "fail").mean()), open=round(100 * (d.st == "open").mean()),
                in12=round(100 * (d.tot <= 365).mean()), in12_early=round(100 * (early.tot <= 365).mean()), fail_early=round(100 * (early.st == "fail").mean()),
                median=round(ok.median() / 30.44, 1), p75=round(ok.quantile(.75) / 30.44, 1), slowest=round(ok.max() / 30.44, 1), dip=round(d.low.min(), 1), kill8=round(100 * (d.dd >= 8.0).mean()))
if __name__ == "__main__":
    PL = [(1.25, 0.0, 1.25, 2.0), (1.5, 0.0, 1.0, 2.0), (1.75, 0.0, 1.0, 3.0), (2.0, 0.0, 1.0, 3.0), (1.5, 0.5, 1.0, 2.5), (1.75, 0.75, 1.0, 3.0), (2.0, 0.75, 0.5, 3.0), (2.0, 0.0, 0.5, 3.0)]
    grid = [("cut", st, b, l, n, bud, br) for st in (False, True) for (b, l, n, bud) in PL for br in (None, 3.0, 4.0, 5.0)]
    with Pool(2) as p: rows = p.map(one, grid, chunksize=1)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_brake.csv"), index=False)
    pd.set_option("display.width", 250); pd.set_option("display.max_rows", 200)
    print(g.to_string(index=False))
