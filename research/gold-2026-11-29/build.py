"""Order sets of B, N, L under three treatments of news (all with the Friday rule, the 16:30 exit and a
smallest stop of 5 USD): none (a backtest without calendar), cut (the bot today: the order dies 30 minutes
before the day's first red USD release and is not placed again), rearm (the order is placed again 30
minutes after the release if price did not reach its level meanwhile)."""
import os
import _paths
from base import *
import pickle, port
CAL = pickle.load(open(os.path.join(_paths.RESULTS, "cal.pkl"), "rb"))["CAL"]
H, L_, O = M1["h"], M1["l"], M1["o"]

def touch(od, sp):
    """First m1 index in [act, exp) at which the order would fill, or -1."""
    out = np.full(len(od), -1, dtype=np.int64)
    for i, r in enumerate(od.itertuples(index=False)):
        a, e = int(r.act), int(min(r.exp, N))
        if e <= a: continue
        seg = (H[a:e] + MK.sp[a:e] >= r.px) if r.side > 0 else (L_[a:e] <= r.px)
        k = np.flatnonzero(seg)
        if len(k): out[i] = a + k[0]
    return out

def with_news(od, mode, sp):
    od = faithful(od, 1410, True)
    if mode == "none": return od
    td = tday(od.act.values)
    c = np.array([CAL.get(int(x), 10 ** 9) for x in td])
    has = c < 10 ** 9
    w0 = np.searchsorted(NYT, np.where(has, td * 1440 - 420 + c, NYT[-1] + 10))
    w1 = np.searchsorted(NYT, np.where(has, td * 1440 - 420 + c + 60, NYT[-1] + 10))
    first = od.copy(); exp0 = od.exp.values.astype(np.int64)
    cutnow = has & (w0 < exp0) & (w0 > od.act.values)
    first.loc[cutnow, "exp"] = w0[cutnow]
    dead = has & (w0 <= od.act.values)                       # placed inside or after the window start: B never is
    first = first[~dead]
    if mode == "cut": return first.reset_index(drop=True)
    # rearm: a second order after the window when the first did not fill and the level was not reached in the window
    full_touch = touch(od, sp)
    again = cutnow & (w1 < exp0) & ((full_touch < 0) | (full_touch >= w1))
    second = od[again].copy(); second["act"] = w1[again]
    out = pd.concat([first, second]).sort_values("act", kind="stable").reset_index(drop=True)
    return out

def to_set(od, tr, rule):
    m = od.merge(tr[["act", "ei", "xi", "r"]], on="act", how="left")
    m["exp"] = np.where(m.exp < 0, N - 1, np.minimum(m.exp, N - 1))
    m["end"] = np.where(m.r.notna(), m.xi, m.exp).astype(np.int64)
    m["rule"] = rule
    return m[["act", "end", "r", "rule", "side", "risk"]]

if __name__ == "__main__":
    out = {}
    for stress in (False, True):
        sp = 0.45 if stress else 0.30
        raw = {k: DEFS[k](sp) for k in "BNL"}
        for mode in ("none", "cut", "rearm"):
            for k in "BL":
                od, tr = run(with_news(raw[k], mode, sp), stress=stress, minstop=5.0)
                out[(k, mode, stress)] = (od, tr)
                if not stress: print(three(tr, f"{k} news={mode}"))
        od, tr = run(raw["N"], stress=stress, minstop=5.0)
        for mode in ("none", "cut", "rearm"): out[("N", mode, stress)] = (od, tr)
        if not stress: print(three(tr, "N"))
        else:
            for mode in ("none", "cut", "rearm"):
                print("stress", mode, {k: round(out[(k, mode, True)][1].r.sum(), 1) for k in "BNL"})
    pickle.dump(out, open(os.path.join(_paths.RESULTS, "sets.pkl"), "wb"))
