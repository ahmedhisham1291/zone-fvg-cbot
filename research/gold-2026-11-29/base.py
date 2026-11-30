"""Bot-faithful variants of the three gold rules (research of 29 November 2026, second pass).
Adds what the first pass left out: the timed exit at 16:30 New York (not 16:40), the Friday rule for
resting orders (expiry not later than Friday 12:00 UTC), and gold's smallest stop measured as the bot
measures it (stop distance = k x ATR + spread)."""
import sys, os
import _paths
import numpy as np, pandas as pd
import cands
from cands import M1, CTX, MK, MKS, DEFS
T, NYT = M1["t"], M1["nyt"]; N = len(T)
HOLD = pd.Timestamp("2024-11-01")

def tday(a):
    aa = np.minimum(np.asarray(a, dtype=np.int64), N - 1)
    return (NYT[aa] + 420) // 1440

def faithful(od, exit_min=1410, fri_cut=True, cut=None):
    """exit_min: timed exit in minutes since 17:00 NY (None = leave). fri_cut: Friday orders end at 12:00 UTC.
    cut: optional dict trading-day -> minutes since 17:00 NY at which the day's order dies (news)."""
    od = od.copy()
    a = od.act.values.astype(np.int64); td = tday(a)
    if exit_min is not None:
        tex = np.searchsorted(NYT, td * 1440 - 420 + exit_min)
        od["tex"] = np.minimum(tex, CTX.friday(a))
    exp = od.exp.values.astype(np.int64).copy()
    if fri_cut:
        isfri = (td + 3) % 7 == 4
        f12 = np.searchsorted(T, td * 1440 + 720)
        exp[isfri] = np.minimum(exp[isfri], f12[isfri])
    if cut is not None:
        c = np.array([cut.get(int(x), 10 ** 9) for x in td])
        ci = np.searchsorted(NYT, np.where(c < 10 ** 9, td * 1440 - 420 + c, NYT[-1] + 10))
        exp = np.where(c < 10 ** 9, np.minimum(exp, ci), exp)
    od["exp"] = exp
    return od[od.exp > od.act].reset_index(drop=True)

def run(od, stress=False, minstop=5.0):
    sp = 0.45 if stress else 0.30
    if minstop:
        od = od[od.risk + sp >= minstop].reset_index(drop=True)
    tr = (MKS if stress else MK).run(od)
    return od, tr

def stat(tr, lab=""):
    r = tr.r.values
    if len(r) == 0: return f"{lab} n=0"
    eq = np.r_[0, np.cumsum(r)]; dd = (np.maximum.accumulate(eq) - eq).max()
    sd = r.std(ddof=1)
    return f"{lab} n={len(r)} win={100*(r>0).mean():.0f}% avg={r.mean():+.3f} t={r.mean()/sd*np.sqrt(len(r)):+.2f} PF={r[r>0].sum()/-r[r<0].sum():.2f} sum={r.sum():+.1f} dd={dd:.1f}"

def three(tr, lab):
    d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
    yrs = tr.groupby(tr.et.dt.year).r.sum().round(1).to_dict()
    return f"{lab:34s} {stat(tr,'all')} | {stat(d,'dev')} | {stat(h,'hold')} | {yrs}"
