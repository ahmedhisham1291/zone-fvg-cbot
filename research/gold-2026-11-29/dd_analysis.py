import os
import sys
import _paths
import pickle, numpy as np, pandas as pd
from dd_features import NUM, HOLD, MID
mode = sys.argv[1] if len(sys.argv) > 1 else "none"
F = pickle.load(open(os.path.join(_paths.RESULTS, f"feat_{mode}.pkl"), "rb"))
pd.set_option("display.width", 250); pd.set_option("display.max_rows", 200)
W = dict(B=0.6, L=0.6, N=0.5)
# ---- 1. drawdown anatomy of the plan (no budget refusals here: they are rare at these weights)
led = pd.concat([f.assign(pnl=f.r * W[k])[["et", "rule", "side", "pnl", "r"]] for k, f in F.items()]).sort_values("et").reset_index(drop=True)
eq = led.pnl.cumsum().values; pk = np.maximum.accumulate(np.r_[0, eq])[1:]; dd = pk - eq
print(f"[{mode}] plan 0.6/0.6/0.5 without budget: total {eq[-1]:.1f}%  maxDD {dd.max():.2f}%")
eps = []; i = 0; n = len(led)
while i < n:
    if dd[i] > 0:
        j = i
        while j < n and dd[j] > 0: j += 1
        seg = slice(i, j); k = i + int(np.argmax(dd[seg]))
        eps.append((dd[k], led.et[i - 1] if i > 0 else led.et[0], led.et[k], led.et[j] if j < n else pd.NaT, i - 1, k))
        i = j
    else: i += 1
eps.sort(reverse=True)
for depth, t0, t1, t2, i0, k in eps[:6]:
    seg = led.iloc[max(i0, 0) + 1:k + 1]
    by = seg.groupby("rule").pnl.agg(["size", "sum"]).round(2).to_dict("index")
    ls = seg.groupby(np.where(seg.side > 0, "long", "short")).pnl.sum().round(2).to_dict()
    print(f"  DD {depth:5.2f}%  peak {str(t0)[:10]} -> trough {str(t1)[:10]} ({(t1 - t0).days}d) -> recovered {str(t2)[:10]} | by rule {by} | {ls}")
# ---- 2. outcome anatomy per rule
for k, f in F.items():
    d = f[f.dev]
    ex = f.groupby("why").r.agg(["size", "sum", "mean"]).round(2).to_dict("index")
    r = f.r.values; loss = r < 0
    pl = loss.mean(); pll = (loss[1:] & loss[:-1]).sum() / max(loss[:-1].sum(), 1)
    ac = np.corrcoef(r[1:], r[:-1])[0, 1]
    big = (r <= -0.9).sum()
    print(f"[{mode}] {k}: n={len(f)} exits {ex} | P(loss)={pl:.2f} P(loss|prev loss)={pll:.2f} lag1 autocorr={ac:+.2f} | full stop-outs (<=-0.9R): {big} = {r[r <= -0.9].sum():.1f}R | losers total {r[loss].sum():.1f}R winners {r[~loss].sum():.1f}R")
# ---- 3. features: development terciles, then the same cut points on the holdout
def tstat(a, b):
    if len(a) < 5 or len(b) < 5: return 0.0
    return (a.mean() - b.mean()) / np.sqrt(a.var(ddof=1) / len(a) + b.var(ddof=1) / len(b))
rows = []
for k, f in F.items():
    d, h = f[f.dev], f[~f.dev]
    for col in NUM:
        x = d[col].dropna()
        if x.nunique() < 6: continue
        q1, q2 = x.quantile([1 / 3, 2 / 3])
        if q1 == q2: continue
        def buckets(g):
            lo, mi, hi = g[g[col] <= q1], g[(g[col] > q1) & (g[col] <= q2)], g[g[col] > q2]
            return lo, mi, hi
        lo, mi, hi = buckets(d); hl, hm, hh = buckets(h)
        d1, d2 = d[d.et < MID], d[d.et >= MID]
        s1 = buckets(d1)[2].r.mean() - buckets(d1)[0].r.mean(); s2 = buckets(d2)[2].r.mean() - buckets(d2)[0].r.mean()
        rows.append(dict(rule=k, dd_features=col, q1=round(q1, 2), q2=round(q2, 2), dev_lo=round(lo.r.mean(), 3), dev_mid=round(mi.r.mean(), 3), dev_hi=round(hi.r.mean(), 3),
                         t=round(tstat(hi.r, lo.r), 2), halves_agree=bool(np.sign(s1) == np.sign(s2)), n=len(lo),
                         hold_lo=round(hl.r.mean(), 3), hold_mid=round(hm.r.mean(), 3), hold_hi=round(hh.r.mean(), 3), hold_t=round(tstat(hh.r, hl.r), 2), hn=f"{len(hl)}/{len(hm)}/{len(hh)}"))
g = pd.DataFrame(rows); g["abs_t"] = g.t.abs()
print(f"\n[{mode}] features by development tercile (mean R per trade); {len(g)} tests, about {len(g) * 0.05:.0f} would pass |t|>=2 by luck")
print(g.sort_values("abs_t", ascending=False).drop(columns="abs_t").head(24).to_string(index=False))
# ---- 4. categories
for k, f in F.items():
    for col in ("wd", "side", "fill_h"):
        t = f.groupby(["dev", col]).r.agg(["size", "sum"]).round(1).unstack(0)
        t.columns = [f"{a}_{'dev' if b else 'hold'}" for a, b in t.columns]
        print(f"[{mode}] {k} by {col}:", t.T.to_dict() if col != "fill_h" else ""); 
        if col == "fill_h": print(t.T.to_string())
