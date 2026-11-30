import os
import sys
import _paths
import numpy as np, pandas as pd, port
from dd_plans import sets
pd.set_option("display.width", 260); pd.set_option("display.max_colwidth", 110)
M = np.load(os.path.join(_paths.RESULTS, "monthly.npy")); meta = pd.read_csv(os.path.join(_paths.RESULTS, "monthly_meta.csv"))
MONTHS = pd.period_range("2020-05", "2026-11", freq="M"); ND = 54                      # development months: 2020-05 .. 2024-10
W = dict(B=0.6, L=0.6, N=0.5)
L = port.simulate(sets("none", False, True, True), W)
per = pd.PeriodIndex(L.mon.values.astype("datetime64[M]"), freq="M")
P = L.groupby(per).pnl.sum().reindex(MONTHS, fill_value=0.0).values                    # the improved plan, percent per month
def dd(x):
    eq = np.r_[0, np.cumsum(x)]; return (np.maximum.accumulate(eq) - eq).max()
print(f"plan (improved rules, no calendar): dev avg {P[:ND].mean():.3f}%/mo dd {dd(P[:ND]):.2f} | hold avg {P[ND:].mean():.3f} dd {dd(P[ND:]):.2f} (monthly steps)")
worst = np.argsort(P[:ND])[:10]
print("plan's ten worst development months:", [f"{MONTHS[i]} {P[i]:+.1f}" for i in sorted(worst)])
d, h = M[:, :ND], M[:, ND:]
mu, sd = d.mean(1), d.std(1, ddof=1); t = np.where(sd > 0, mu / sd * np.sqrt(ND), 0)
corr = np.array([np.corrcoef(d[i], P[:ND])[0, 1] if sd[i] > 0 else 0 for i in range(len(M))])
meta["dev_R"] = d.sum(1).round(1); meta["dev_t"] = t.round(2); meta["dev_corr"] = corr.round(2); meta["dev_worst10"] = d[:, worst].sum(1).round(1)
meta["hold_R"] = h.sum(1).round(1); hs = h.std(1, ddof=1); meta["hold_t"] = np.where(hs > 0, h.mean(1) / hs * np.sqrt(h.shape[1]), 0).round(2)
meta["hold_corr"] = np.array([np.corrcoef(h[i], P[ND:])[0, 1] if hs[i] > 0 else 0 for i in range(len(M))]).round(2)
# how much adding the variant at risk x improves the plan in development: x chosen so that the variant's own dev drawdown costs 2%
gain = []
for i in range(len(M)):
    if meta.n[i] < 80 or meta.dd[i] <= 0: gain.append((np.nan,) * 6); continue
    x = 2.0 / max(meta.dd[i], 1e-9)                                                    # percent risk per R of the variant
    c = P + x * M[i]
    gain.append((round(x, 2), round(c[:ND].mean() - P[:ND].mean(), 3), round(dd(c[:ND]) - dd(P[:ND]), 2), round(c[ND:].mean() - P[ND:].mean(), 3), round(dd(c[ND:]) - dd(P[ND:]), 2), round(dd(c) - dd(P), 2)))
meta[["x", "dev_avg_add", "dev_dd_add", "hold_avg_add", "hold_dd_add", "all_dd_add"]] = gain
ok = meta[(meta.n >= 80)]
print(f"\n{len(ok)} variants with 80+ trades. Development filters: t>=2: {(ok.dev_t >= 2).sum()}; t>=2 and corr<=0.1: {((ok.dev_t >= 2) & (ok.dev_corr <= 0.1)).sum()}; t>=1.5, corr<=0 and positive in the plan's worst months: {((ok.dev_t >= 1.5) & (ok.dev_corr <= 0) & (ok.dev_worst10 > 0)).sum()}")
sel = ok[(ok.dev_t >= 1.5) & (ok.dev_corr <= 0.1) & (ok.dev_worst10 > 0) & (ok.dev_dd_add < 0)].sort_values("dev_dd_add")
print(f"selected on development (t>=1.5, corr<=0.1, earns in the plan's worst months, lowers the plan's dev drawdown): {len(sel)}; of them positive in the holdout: {(sel.hold_R > 0).sum()}, lowering the holdout drawdown: {(sel.hold_dd_add < 0).sum()}")
cols = ["vid", "fam", "n", "dd", "dev_R", "dev_t", "dev_corr", "dev_worst10", "hold_R", "hold_t", "hold_corr", "x", "dev_avg_add", "dev_dd_add", "hold_avg_add", "hold_dd_add", "all_dd_add", "params"]
print(sel[cols].head(25).to_string(index=False))
print("\nby family among the selected:", sel.fam.value_counts().to_dict())
meta.to_csv(os.path.join(_paths.RESULTS, "diversifiers.csv"), index=False)
