"""Trade management variants replayed minute by minute on the filled trades of a rule.
Conventions as lib/sim.py: prices are bid, a buy leaves at bid and a sell at ask, the stop wins a tie,
a stop fills with slippage, a target or a partial at its level. A stop moved in one minute acts from the next."""
import os
import sys
import _paths
import pickle, numpy as np, pandas as pd
from base import M1, CTX, MK, MKS, NYT, N, HOLD, tday
from dd_features import S, MID
O, Hh, Ll = M1["o"], M1["h"], M1["l"]

def replay(od, tr, mk=MK, be_at=None, be_off=0.0, part_at=None, part_frac=0.5, trail_after=None, trail=1.0, tstop_h=None, tstop_r=0.0, rr=None, exit_min=None):
    sp, slip = mk.sp, mk.slip
    m = tr.merge(od[["act", "sl", "tp", "tex", "risk"]], on="act", suffixes=("", "_o"))
    out = np.zeros(len(m)); why = []; xidx = np.zeros(len(m), dtype=np.int64)
    for i, t in enumerate(m.itertuples(index=False)):
        k, side, epx, risk, sl = int(t.ei), int(t.side), t.epx, t.risk, t.sl
        tex = int(t.tex)
        if exit_min is not None:
            tex = min(tex, int(np.searchsorted(NYT, tday(np.array([t.act]))[0] * 1440 - 420 + exit_min)))
        tex = max(min(tex, N - 1), k + 1)
        tp = t.tp if rr is None else (epx + side * rr * risk if rr else np.nan)
        j0, j1 = k + 1, tex
        hi = Hh[j0:j1] if side > 0 else -(Ll[j0:j1] + sp[j0:j1])          # favourable extreme, sign-adjusted
        lo = Ll[j0:j1] if side > 0 else -(Hh[j0:j1] + sp[j0:j1])          # adverse extreme, sign-adjusted
        op = O[j0:j1] if side > 0 else -(O[j0:j1] + sp[j0:j1])
        e, stop, tgt = side * epx, side * sl, (side * tp if tp == tp else np.inf)
        # worst case in the entry minute, as the engine assumes
        first_lo = (Ll[k] if side > 0 else -(Hh[k] + sp[k]))
        pnl, left, done, reason = 0.0, 1.0, False, "TIME"; xq = tex
        if first_lo <= stop:
            pnl, left, done, reason = (stop - slip - e), 0.0, True, "SL"; xq = k
        best = e; armed_be = False; parted = False
        if not done:
            for q in range(len(hi)):
                if lo[q] <= stop:                                         # stop first
                    pnl += left * (min(stop, op[q]) - slip - e); left = 0.0; reason = "SL" if stop < e - 1e-9 else "BE"; done = True; xq = j0 + q; break
                if hi[q] >= tgt:
                    pnl += left * (tgt - e); left = 0.0; reason = "TP"; done = True; xq = j0 + q; break
                if part_at is not None and not parted and hi[q] >= e + part_at * risk:
                    pnl += part_frac * (part_at * risk); left -= part_frac; parted = True
                best = max(best, hi[q])
                if be_at is not None and not armed_be and best >= e + be_at * risk:
                    stop = max(stop, e + be_off * risk); armed_be = True
                if trail_after is not None and best >= e + trail_after * risk:
                    stop = max(stop, best - trail * risk)
                if tstop_h is not None and q + 1 == int(tstop_h * 60) and (op[q] - e) < tstop_r * risk:
                    nxt = op[q + 1] if q + 1 < len(op) else op[q]
                    pnl += left * (nxt - e); left = 0.0; reason = "TSTOP"; done = True; xq = min(j0 + q + 1, N - 1); break
        if not done:
            last = (O[tex] if side > 0 else -(O[tex] + sp[tex]))
            pnl += left * (last - e)
        cost = mk.comm + mk.comm_rate * epx
        out[i] = (pnl - cost) / risk; why.append(reason); xidx[i] = xq
    r = m[["act", "et", "side", "ei"]].copy(); r["r"] = out; r["why"] = why; r["xi"] = xidx
    return r

def dd(r):
    eq = np.r_[0, np.cumsum(r)]; return (np.maximum.accumulate(eq) - eq).max()
def tt(r): return r.mean() / r.std(ddof=1) * np.sqrt(len(r)) if len(r) > 2 else 0
def line(tr, name):
    d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]; d1, d2 = d[d.et < MID], d[d.et >= MID]
    yrs = tr.groupby(tr.et.dt.year).r.sum().round(1)
    return dict(variant=name, all=round(tr.r.sum(), 1), dd=round(dd(tr.r.values), 1), win=round(100 * (tr.r > 0).mean()), dev=round(d.r.sum(), 1), dev_t=round(tt(d.r.values), 2), dev_dd=round(dd(d.r.values), 1),
                h1=round(d1.r.sum(), 1), h2=round(d2.r.sum(), 1), hold=round(h.r.sum(), 1), hold_dd=round(dd(h.r.values), 1), worst_yr=yrs.min(), exits=str(tr.why.value_counts().to_dict()))
VARIANTS = [
 ("as built", {}),
 ("stop to entry at +1R", dict(be_at=1.0)),
 ("stop to entry at +0.75R", dict(be_at=0.75)),
 ("stop to entry at +0.5R", dict(be_at=0.5)),
 ("stop to +0.25R at +1R", dict(be_at=1.0, be_off=0.25)),
 ("half off at +1R", dict(part_at=1.0)),
 ("half off at +1R, stop to entry", dict(part_at=1.0, be_at=1.0)),
 ("half off at +0.5R", dict(part_at=0.5)),
 ("trail 1R behind after +1R", dict(trail_after=1.0, trail=1.0)),
 ("trail 0.75R behind after +0.75R", dict(trail_after=0.75, trail=0.75)),
 ("out after 2h if below entry", dict(tstop_h=2)),
 ("out after 4h if below entry", dict(tstop_h=4)),
 ("out after 1h if below entry", dict(tstop_h=1)),
 ("target 1.5R", dict(rr=1.5)),
 ("target 3R", dict(rr=3.0)),
 ("no target", dict(rr=0)),
 ("exit 14:00 NY", dict(exit_min=1260)),
 ("exit 12:00 NY", dict(exit_min=1140)),
]
if __name__ == "__main__":
    pd.set_option("display.width", 260); pd.set_option("display.max_colwidth", 70)
    rule = sys.argv[1]; mode = sys.argv[2] if len(sys.argv) > 2 else "none"
    od, tr = S[(rule, mode, False)]
    base = replay(od, tr)
    print(f"check: engine total {tr.r.sum():.2f}R, replay 'as built' {base.r.sum():.2f}R, max abs diff per trade {np.abs(base.r.values - tr.r.values).max():.4f}")
    rows = [line(replay(od, tr, **kw), name) for name, kw in VARIANTS]
    print(f"--- {rule} [{mode}]"); print(pd.DataFrame(rows).to_string(index=False))
