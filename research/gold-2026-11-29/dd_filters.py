import os
import sys
import _paths
import pickle, numpy as np, pandas as pd
import dd_features
from dd_features import S, D, CTX, HOLD, MID, RSI, HI20, LO20, EFF20, ATRRANK
pd.set_option("display.width", 250)
def ofeat(od):
    a = od.act.values.astype(np.int64); s = od.side.values.astype(float); di = CTX.closed("d1", a); c, atr = D["c"][di], D["atr"][di]
    return pd.DataFrame(dict(act=a, ext20=s * (c - D["ema20"][di]) / atr, room20=np.where(s > 0, HI20[di] - c, c - LO20[di]) / atr,
                             rsi=np.where(s > 0, RSI[di], 100 - RSI[di]), ret20=s * (c - D["c"][di - 20]) / atr, ret5=s * (c - D["c"][di - 5]) / atr,
                             ext50=s * (c - D["ema50"][di]) / atr, eff20=EFF20[di], vol_rank=ATRRANK[di], gap=s * (D["ema20"][di] - D["ema50"][di]) / atr))
def dd(r):
    eq = np.r_[0, np.cumsum(r)]; return (np.maximum.accumulate(eq) - eq).max()
def tt(r): return r.mean() / r.std(ddof=1) * np.sqrt(len(r)) if len(r) > 2 else 0
def line(tr, name):
    d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]; d1, d2 = d[d.et < MID], d[d.et >= MID]
    yrs = tr.groupby(tr.et.dt.year).r.sum().round(1).to_dict()
    return dict(filter=name, n=len(tr), all=round(tr.r.sum(), 1), dd=round(dd(tr.r.values), 1), dev_n=len(d), dev=round(d.r.sum(), 1), dev_t=round(tt(d.r.values), 2), dev_dd=round(dd(d.r.values), 1),
                h1=round(d1.r.sum(), 1), h2=round(d2.r.sum(), 1), hold_n=len(h), hold=round(h.r.sum(), 1), hold_dd=round(dd(h.r.values), 1), worst_yr=min(yrs.values()), yrs=str(list(yrs.values())))
FILTERS = {
 "none": lambda f: np.ones(len(f), bool),
 "close beyond EMA20": lambda f: f.ext20 > 0,
 "close beyond EMA20 by 0.25 ATR": lambda f: f.ext20 > 0.25,
 "room to 20d extreme <= 3.0 ATR": lambda f: f.room20 <= 3.0,
 "room <= 2.5": lambda f: f.room20 <= 2.5,
 "room <= 2.0": lambda f: f.room20 <= 2.0,
 "room <= 1.5": lambda f: f.room20 <= 1.5,
 "RSI side of 50": lambda f: f.rsi > 50,
 "RSI > 55": lambda f: f.rsi > 55,
 "20d return > 0": lambda f: f.ret20 > 0,
 "5d return > 0": lambda f: f.ret5 > 0,
 "close beyond EMA50": lambda f: f.ext50 > 0,
 "EMA20 or room<=2.5": lambda f: (f.ext20 > 0) | (f.room20 <= 2.5),
 "EMA20 and room<=3": lambda f: (f.ext20 > 0) & (f.room20 <= 3.0),
 "vol rank <= 0.8 (dev-only effect)": lambda f: f.vol_rank <= 0.8,
 "EMA20 beyond EMA50": lambda f: f.gap > 0,
 "EMA20>EMA50 and close>EMA20": lambda f: (f.gap > 0) & (f.ext20 > 0),
 "eff20 > 0.2": lambda f: f.eff20 > 0.2,
}
if __name__ == "__main__":
    rule = sys.argv[1] if len(sys.argv) > 1 else "B"
    for mode in ("none", "cut"):
        od, tr = S[(rule, mode, False)]; f = ofeat(od); rows = []
        for name, fn in FILTERS.items():
            keep = set(f.act[np.asarray(fn(f))]); rows.append(line(tr[tr.act.isin(keep)], name))
        print(f"--- {rule} [{mode}]"); print(pd.DataFrame(rows).to_string(index=False))
