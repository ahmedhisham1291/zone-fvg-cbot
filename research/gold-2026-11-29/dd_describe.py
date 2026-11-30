import os
import sys
import _paths
import numpy as np, pandas as pd
from dd_manage import replay, S, MK, HOLD
from dd_filters import ofeat
for mode in ("cut", "none"):
    od, tr = S[("B", mode, False)]; f = ofeat(od); bad = set(f.act[np.asarray(f.ext20 <= 0)])
    x = tr[tr.act.isin(bad)]; k = tr[~tr.act.isin(bad)]
    for nm, g in (("removed", x), ("kept", k)):
        d, h = g[g.et < HOLD], g[g.et >= HOLD]
        print(f"[{mode}] B {nm}: n={len(g)} R={g.r.sum():+.1f} avg={g.r.mean():+.3f} win={100*(g.r>0).mean():.0f}% | dev n={len(d)} R={d.r.sum():+.1f} avg={d.r.mean():+.3f} | hold n={len(h)} R={h.r.sum():+.1f} avg={h.r.mean():+.3f} | stops: {(g.why=='SL').sum()}")
    print(f"[{mode}] B orders: {len(od)} -> {len(od) - int((f.ext20 <= 0).sum())}; removed by year:", x.groupby(x.et.dt.year).r.agg(['size','sum']).round(1).T.to_dict())
    od, tr = S[("L", mode, False)]; rp = replay(od, tr, tstop_h=5); base = replay(od, tr)
    cut_ = rp.why.values == "TSTOP"
    d = (tr.et < HOLD).values
    print(f"[{mode}] L: {cut_.sum()} of {len(tr)} trades closed by the 5-hour rule; as built they made {base.r.values[cut_].sum():+.1f}R (stops among them: {(base.why.values[cut_]=='SL').sum()}), with the rule {rp.r.values[cut_].sum():+.1f}R | dev: {cut_[d].sum()} trades {base.r.values[cut_ & d].sum():+.1f} -> {rp.r.values[cut_ & d].sum():+.1f} | hold: {cut_[~d].sum()} trades {base.r.values[cut_ & ~d].sum():+.1f} -> {rp.r.values[cut_ & ~d].sum():+.1f}")
    print(f"[{mode}] L all: as built {base.r.sum():+.1f}R stops {(base.why=='SL').sum()} | with rule {rp.r.sum():+.1f}R stops {(rp.why=='SL').sum()} | largest loss as built {base.r.min():.2f} with rule {rp.r.min():.2f} | avg loss {base.r[base.r<0].mean():.2f} -> {rp.r[rp.r<0].mean():.2f}")
