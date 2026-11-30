"""Candidate strategies on gold: orders, trades (base and stress costs), placebo checks."""
import sys, os, json
import _paths
import numpy as np, pandas as pd
from lib import data, sim, strats, costs
import fam
data.RAW, data.CACHE = _paths.RAW, _paths.CACHE
M1 = data.load_m1("XAUUSD"); CTX = strats.Ctx(M1)
MK = costs.market(M1, "XAUUSD"); MKS = costs.market(M1, "XAUUSD", stress=True)
HOLD = pd.Timestamp("2024-11-01")
t, nyt = M1["t"], M1["nyt"]

def overnight(sp=0.30):
    """Buy stop just above the 18:15 New York price, Monday to Thursday evenings, out at 02:45 (spec 3.10)."""
    a, tds, wd = fam.day_index(CTX, 75)
    m = np.isin(wd, (1, 2, 3, 4)); a, tds = a[m], tds[m]            # trading days that start Mon..Thu evening
    d = CTX.b["d1"]; di = CTX.closed("d1", a); ok = di >= 14; a, tds, di = a[ok], tds[ok], di[ok]
    risk = 1.0 * d["atr"][di]
    px = M1["o"][a] + sp + 0.10
    exp = np.searchsorted(t, t[a] + 60)
    tex = np.searchsorted(nyt, tds * 1440 - 420 + 585)             # 02:45 New York
    return strats._orders(a, np.ones(len(a), int), "S", px, exp, px - risk, np.nan, tex, risk)

# every builder takes the spread, because a buy stop sits one spread above its level (bot convention)
DEFS = {
 "B": lambda sp=0.30: fam.session_range(CTX, r0=120, r1=600, cutoff=1140, stop=1.0, rr=2.0, trend="ema20_50", wmin=0.5, spread=sp),
 "N": overnight,
 "Y": lambda sp=0.30: fam.session_range(CTX, r0=990, r1=1050, cutoff=1260, stop=1.0, rr=2.0, trend="ema20_50", wmin=0.0, spread=sp),
 "L": lambda sp=0.30: fam.level_break(CTX, kind="pd", n=20, start=75, cutoff=1140, trend="ema20_50", void=False, nr=0, stop=2.0, stop_tf="h4", rr=2.0, hold="eod", keep_unfilled=True, spread=sp),
}

def stat(tr, lab=""):
    r = tr.r.values
    if len(r) == 0: return f"{lab} n=0"
    eq = np.r_[0, np.cumsum(r)]; dd = (np.maximum.accumulate(eq) - eq).max()
    loss = -r[r < 0].sum(); sd = r.std(ddof=1)
    return f"{lab} n={len(r)} win={100*(r>0).mean():.0f}% avg={r.mean():+.3f} t={r.mean()/sd*np.sqrt(len(r)):+.2f} PF={r[r>0].sum()/loss:.2f} sum={r.sum():+.1f} dd={dd:.1f}"

if __name__ == "__main__":
    for k, f in DEFS.items():
        od = f(0.30); ods = f(0.45)
        tr = MK.run(od).assign(rule=k); trs = MKS.run(ods).assign(rule=k)
        tr.to_pickle(os.path.join(_paths.RESULTS, f"tr_{k}.pkl")); trs.to_pickle(os.path.join(_paths.RESULTS, f"trs_{k}.pkl"))
        od.to_pickle(os.path.join(_paths.RESULTS, f"od_{k}.pkl")); ods.to_pickle(os.path.join(_paths.RESULTS, f"ods_{k}.pkl"))
        print(k, stat(tr, "all"), "|", stat(tr[tr.et < HOLD], "dev"), "|", stat(tr[tr.et >= HOLD], "hold"))
        print("   stress:", stat(trs, "all"), "| long", round(tr.r[tr.side > 0].sum(), 1), "short", round(tr.r[tr.side < 0].sum(), 1),
              "| orders", len(od), "| years", tr.groupby(tr.et.dt.year).r.sum().round(1).to_dict())
