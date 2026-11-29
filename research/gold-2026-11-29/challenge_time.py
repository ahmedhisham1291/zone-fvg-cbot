import os
import _paths
import pickle, numpy as np, pandas as pd
import port
from build import to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb")); T = port.T_UTC
def sets(mode, stress=False): return {k: to_set(*S[(k, mode, stress)], k) for k in "BNL"}
def phase(SA, w, start_ts, target, budget, mstop):
    a0 = int(np.searchsorted(T, int(start_ts.value // 60_000_000_000)))
    L = port.simulate({k: v[v.act >= a0] for k, v in SA.items()}, w, budget=budget, mstop=mstop)
    if len(L) == 0: return "open", None, None, 0.0
    eq = np.cumsum(L.pnl.values); days = L.day.values
    hit = np.flatnonzero(eq >= target); fail = np.flatnonzero(eq <= -10.0)
    f = fail[0] if len(fail) else 10 ** 9
    low = float(np.minimum.accumulate(eq)[min(hit[0], len(eq) - 1)]) if len(hit) else float(eq.min())
    for i in hit:
        if i > f: break
        if len(np.unique(days[:i + 1])) >= 4:
            return "pass", (L.xt.iloc[i] - start_ts).days, L.xt.iloc[i], low
    if f < 10 ** 9: return "fail", (L.xt.iloc[f] - start_ts).days, L.xt.iloc[f], low
    return "open", None, None, low
def run(SA, name, w, budget=2.0, mstop=0.0, step="14D", last="2025-06-01"):
    res = []
    for s in pd.date_range("2020-06-01", last, freq=step):
        st, d1, t1, lo1 = phase(SA, w, s, 10.0, budget, mstop)
        if st != "pass": res.append((st, None, None, lo1, s)); continue
        st2, d2, _, lo2 = phase(SA, w, t1.normalize() + pd.Timedelta(days=1), 5.0, budget, mstop)
        res.append((st2, d1, (d1 + d2) if st2 == "pass" else None, min(lo1, lo2), s))
    d = pd.DataFrame(res, columns=["st", "p1", "tot", "low", "start"]); ok = d.tot.dropna(); p1 = d.p1.dropna()
    q = lambda x, p: x.quantile(p) / 30.44
    print(f"{name:44s} pass {100*(d.st=='pass').mean():3.0f}% fail {100*(d.st=='fail').mean():3.0f}% open {100*(d.st=='open').mean():3.0f}% | phase1 med {p1.median()/30.44:4.1f} | both: fastest {ok.min()/30.44:4.1f} p25 {q(ok,.25):4.1f} median {ok.median()/30.44:4.1f} p75 {q(ok,.75):4.1f} p90 {q(ok,.9):4.1f} slowest {ok.max()/30.44:4.1f} mo | deepest dip {d.low.min():5.1f}%", flush=True)
    return d
if __name__ == "__main__":
    for mode in ("cut", "none"):
        SA = sets(mode); print("=== news:", mode)
        run(SA, "lowest risk B.6 L.6 N.5, monthly stop 2", dict(B=0.6, L=0.6, N=0.5), mstop=2.0)
        run(SA, "lowest risk B.6 L.6 N.5, no monthly stop", dict(B=0.6, L=0.6, N=0.5))
        run(SA, "B.75 L.75 N.5", dict(B=0.75, L=0.75, N=0.5))
        run(SA, "B1 L1 N.5 (budget 2%)", dict(B=1.0, L=1.0, N=0.5))
        run(SA, "B1 L1 N.5 (budget 3%)", dict(B=1.0, L=1.0, N=0.5), budget=3.0)
        run(SA, "B1.25 L1.25 N.5 (budget 3%)", dict(B=1.25, L=1.25, N=0.5), budget=3.0)
        run(SA, "now, 2 strategies: B1.25 N1.25 (files)", dict(B=1.25, N=1.25, L=0.0))
        run(SA, "2 strategies funded: B.75 N1, mstop 2", dict(B=0.75, N=1.0, L=0.0), mstop=2.0)
