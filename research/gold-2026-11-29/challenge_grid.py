"""2-Step Challenge: which plans finish both phases within 12 months, and how often they fail.
Stand-in news calendar, Friday rule, 16:30 exit, smallest stop 5 USD. No monthly limit."""
import os
import _paths
import pickle, itertools, numpy as np, pandas as pd
from multiprocessing import Pool
import port
from build import to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb")); T = port.T_UTC
SETS = {(m, st): {k: to_set(*S[(k, m, st)], k) for k in "BNL"} for m in ("cut", "none") for st in (False, True)}
STARTS = pd.date_range("2020-06-01", "2025-06-01", freq="21D")

def phase(SA, w, start_ts, target, budget):
    a0 = int(np.searchsorted(T, int(start_ts.value // 60_000_000_000)))
    L = port.simulate({k: v[v.act >= a0] for k, v in SA.items()}, w, budget=budget, mstop=0.0)
    if len(L) == 0: return "open", None, None, 0.0, 0.0
    eq = np.cumsum(L.pnl.values); days = L.day.values
    hit = np.flatnonzero(eq >= target); fail = np.flatnonzero(eq <= -10.0)
    f = fail[0] if len(fail) else 10 ** 9
    upto = min(hit[0] if len(hit) else len(eq) - 1, f if f < 10 ** 9 else len(eq) - 1)
    low = float(eq[:upto + 1].min())
    pk = np.maximum.accumulate(np.r_[0.0, eq[:upto + 1]]); ddp = float((pk - np.r_[0.0, eq[:upto + 1]]).max())
    for i in hit:
        if i > f: break
        if len(np.unique(days[:i + 1])) >= 4:
            return "pass", (L.xt.iloc[i] - start_ts).days, L.xt.iloc[i], low, ddp
    if f < 10 ** 9: return "fail", (L.xt.iloc[f] - start_ts).days, L.xt.iloc[f], low, ddp
    return "open", None, None, low, ddp

def one(args):
    mode, stress, wb, wl, wn, budget = args
    SA = SETS[(mode, stress)]; w = dict(B=wb, L=wl, N=wn); res = []
    for s in STARTS:
        st, d1, t1, lo1, dd1 = phase(SA, w, s, 10.0, budget)
        if st != "pass": res.append((st, np.nan, lo1, dd1, s)); continue
        st2, d2, _, lo2, dd2 = phase(SA, w, t1.normalize() + pd.Timedelta(days=1), 5.0, budget)
        res.append((st2, (d1 + d2) if st2 == "pass" else np.nan, min(lo1, lo2), max(dd1, dd2), s))
    d = pd.DataFrame(res, columns=["st", "tot", "low", "dd", "start"]); ok = d.tot.dropna()
    early = d[d.start < pd.Timestamp("2023-07-01")]
    return dict(news=mode, stress=stress, B=wb, L=wl, N=wn, budget=budget, passed=round(100 * (d.st == "pass").mean()), fail=round(100 * (d.st == "fail").mean()), open=round(100 * (d.st == "open").mean()),
                in12=round(100 * (d.tot <= 365).mean()), in9=round(100 * (d.tot <= 274).mean()), in12_early=round(100 * (early.tot <= 365).mean()), fail_early=round(100 * (early.st == "fail").mean()),
                median=round(ok.median() / 30.44, 1) if len(ok) else np.nan, p75=round(ok.quantile(.75) / 30.44, 1) if len(ok) else np.nan, slowest=round(ok.max() / 30.44, 1) if len(ok) else np.nan,
                dip=round(d.low.min(), 1), kill8=round(100 * (d.dd >= 8.0).mean()))

if __name__ == "__main__":
    grid = [("cut", False, b, l, n, bud) for b, l, n, bud in itertools.product((1.0, 1.25, 1.5, 1.75, 2.0), (0.0, 0.75, 1.0, 1.25, 1.5), (0.0, 0.5, 1.0), (2.0, 3.0))]
    grid += [("cut", False, 1.25, 0.0, 1.25, 2.0)]
    with Pool(4) as p: rows = p.map(one, grid, chunksize=4)
    g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "challenge_grid.csv"), index=False)
    pd.set_option("display.width", 250); pd.set_option("display.max_rows", 400)
    print(g.sort_values(["in12", "fail"], ascending=[False, True]).head(45).to_string(index=False))
    print("\nno failure at all, best by in12:"); print(g[g.fail == 0].sort_values("in12", ascending=False).head(15).to_string(index=False))
    print("\nfail <= 5:"); print(g[g.fail <= 5].sort_values("in12", ascending=False).head(15).to_string(index=False))
