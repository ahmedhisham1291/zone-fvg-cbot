"""Gold-only screen: every variant of every family on the owner's FTMO gold m1 bars.
Writes results/all.csv with development (to 2024-10-31) and holdout (from 2024-11-01) statistics.
Selection must look at the dev_* columns only."""
import sys, os, json, time
import _paths
import numpy as np, pandas as pd
from lib import data, sim, strats, costs
import fam
import importlib.util
data.RAW, data.CACHE = _paths.RAW, _paths.CACHE

HOLD = pd.Timestamp("2024-11-01")
MID = pd.Timestamp("2022-08-01")


def old_grids():
    spec = importlib.util.spec_from_file_location("oldscreen", os.path.join(_paths.SEARCH, "screen.py"))
    m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
    return [("old1", f, kw) for f, kw in m.grid()] + [("old2", f, kw) for f, kw in m.grid2()]


def new_grid():
    g = []
    add = lambda fam_, **kw: g.append(("new", fam_, kw))
    # A. session opening ranges in New York time (minutes since 17:00 NY)
    sess = [(120, 180, 600, 0.15), (120, 240, 600, 0.15), (120, 600, 1140, 0.5),
            (600, 615, 780, 0.08), (600, 630, 780, 0.1), (600, 660, 840, 0.15), (600, 630, 1140, 0.1),
            (600, 900, 1140, 0.4), (600, 900, 1260, 0.4),
            (920, 935, 1140, 0.08), (920, 950, 1140, 0.1),
            (990, 995, 1140, 0.05), (990, 1005, 1140, 0.08), (990, 1005, 1260, 0.08), (990, 1020, 1260, 0.1), (990, 1050, 1260, 0.15)]
    for r0, r1, cut, wq in sess:
        for stop in ("range", 0.5, 1.0):
            for rr in (1.0, 2.0, 3.0, 0.0):
                for tr in ("none", "ema20_50"):
                    for wmin in (0.0, wq):
                        add("opening_range", r0=r0, r1=r1, cutoff=cut, stop=stop, rr=rr, hold="eod", trend=tr, wmin=wmin, wmax=9.0, clock="td")
    # B. Donchian channel breakouts
    for tf in ("m15", "h1", "h4"):
        for n in (20, 55, 100):
            for tr in ("none", "ema20_50"):
                for sk in (1.5, 3.0):
                    for rr in (0.0, 2.0):
                        for ex, hold in (("ch", "fri"), ("time", "eod"), ("time", "2d"), ("time", "fri")):
                            for ss in (None, (600, 1140)):
                                add("donch", tf=tf, n=n, trend=tr, stop_k=sk, rr=rr, exit=ex, hold=hold, sess=ss)
    # C. moving-average crosses
    for tf in ("h1", "h4"):
        for fast, slow in ((10, 30), (20, 50), (50, 200)):
            for tr in ("none", "ema20_50"):
                for sk in (2.0, 4.0):
                    for hold in ("fri", "10D"):
                        add("macross", tf=tf, fast=fast, slow=slow, trend=tr, stop_k=sk, hold=hold)
    # D. daily momentum / contrarian into the next session
    for n in (1, 2, 3, 5, 10, 20):
        for mode in ("with", "fade"):
            for kmin in (0.0, 0.5, 1.0):
                for entry in (75, 600, 930):
                    for rk in (0.5, 1.0):
                        add("mom_day", n=n, mode=mode, kmin=kmin, entry=entry, risk_k=rk, hold="eod")
    # E. intraday move so far -> rest of the day
    for check in (600, 780, 900, 990, 1050, 1140, 1260):
        for ref in (0, 600):
            if ref >= check:
                continue
            for k in (0.25, 0.5, 0.75, 1.0):
                for mode in ("with", "fade"):
                    for rk in (0.5, 1.0):
                        add("move", check=check, ref=ref, k=k, mode=mode, risk_k=rk, rr=0.0, hold="eod")
    # F. bounces (RSI) and band fades on m15 / h1
    for tf in ("m15", "h1"):
        for n, lo in ((2, 5), (2, 10), (14, 25), (14, 30)):
            for tr in ("none", "ema20_50"):
                for ss in (None, (120, 600), (600, 1260)):
                    for sk in (2.0, 4.0):
                        for ex, hold in (("rsi", "1d"), ("time", "eod")):
                            add("bounce", tf=tf, n=n, lo=lo, trend=tr, sess=ss, stop_k=sk, rr=0.0, exit=ex, hold=hold)
        for k in (2.0, 2.5):
            for tr in ("none", "ema20_50"):
                for sk in (2.0, 4.0):
                    for ex in ("mid", "time"):
                        add("fade", tf=tf, n=20, k=k, stop_k=sk, rr=0.0, hold="1d", trend=tr, direction="fade", exit=ex)
    # G. rejected pullbacks to an EMA
    for tf in ("h1", "h4"):
        for n in (20, 50):
            for tr in ("ema20_50", "none"):
                for stop in ("bar", 1.5):
                    for rr in (1.5, 3.0):
                        for hold in ("2d", "fri"):
                            add("ema_pull", tf=tf, n=n, trend=tr, stop=stop, rr=rr, hold=hold)
    # H. false breaks of the Asian range
    for cut in (1140, 1320):
        for tr in ("none", "ema20_50"):
            for wmin in (0.0, 0.5):
                for stop in ("ext", 1.0):
                    for rr in (1.0, 2.0, 3.0):
                        add("sweep", r0=120, r1=600, cutoff=cut, trend=tr, wmin=wmin, stop=stop, rr=rr, hold="eod")
    # I-K. stop orders at daily / weekly levels
    for n, nrs in ((1, (0, 4, 7, -1)), (5, (0,)), (20, (0,))):
        for nr in nrs:
            for start in (75, 600):
                for tr, void in (("none", True), ("ema20_50", True), ("ema20_50", False)):
                    for stop, stf in ((1.0, "h4"), (2.0, "h4")):
                        for rr in (1.0, 2.0, 0.0):
                            for hold in ("eod", "2d"):
                                add("level_break", kind="pd", n=n, start=start, cutoff=1140, trend=tr, void=void, nr=nr, stop=stop, stop_tf=stf, rr=rr, hold=hold)
    for k in (0.3, 0.5, 0.75):
        for start in (75, 600):
            for tr, void in (("none", True), ("ema20_50", True), ("ema20_50", False)):
                for stop, stf in ((0.5, "d1"), (1.0, "h4")):
                    for rr in (2.0, 0.0):
                        add("level_break", kind="open", k=k, start=start, cutoff=1140, trend=tr, void=void, stop=stop, stop_tf=stf, rr=rr, hold="eod")
    for start in (75, 600):
        for tr, void in (("none", True), ("ema20_50", True), ("ema20_50", False)):
            for stop, stf in ((0.5, "d1"), (1.0, "h4")):
                for rr in (2.0, 0.0):
                    for hold in ("eod", "fri"):
                        add("level_break", kind="mon", start=start, cutoff=1140, trend=tr, void=void, stop=stop, stop_tf=stf, rr=rr, hold=hold)
    # L. candle patterns
    for tf in ("h1", "h4", "d1"):
        for pat in ("engulf", "pin", "outside"):
            for tr in ("none", "ema20_50"):
                for rr in (1.5, 3.0):
                    for hold in ("2d", "fri"):
                        add("candle", tf=tf, pat=pat, trend=tr, rr=rr, hold=hold)
    # M. time of day in New York time
    for start in range(60, 1440, 60):
        for hold in (60, 120, 240, 480):
            for side in (1, -1):
                add("tod_ny", start=start, hold=hold, side=side, risk_k=1.0)
    return g


def st(tr, months, pre=""):
    n = len(tr)
    if n == 0:
        return {pre + "n": 0}
    r = tr["r"].values
    eq = np.r_[0.0, np.cumsum(r)]
    dd = float((np.maximum.accumulate(eq) - eq).max())
    sd = r.std(ddof=1) if n > 1 else np.nan
    loss = -r[r < 0].sum()
    return {pre + "n": n, pre + "win": round(100 * (r > 0).mean(), 1), pre + "avg": round(r.mean(), 4), pre + "sum": round(r.sum(), 1),
            pre + "pf": round(r[r > 0].sum() / loss, 2) if loss > 0 else 99.0,
            pre + "t": round(r.mean() / sd * np.sqrt(n), 2) if sd and sd > 0 else np.nan,
            pre + "dd": round(dd, 1), pre + "rmo": round(r.sum() / months, 2),
            pre + "long": round(tr.r[tr.side > 0].sum(), 1), pre + "short": round(tr.r[tr.side < 0].sum(), 1)}


def build(src, f, kw):
    kw = dict(kw)
    if "sess" in kw and kw["sess"] is not None:
        kw["sess"] = tuple(kw["sess"])
    fn = getattr(fam, f, None) if src == "new" and hasattr(fam, f) else getattr(strats, f)
    return fn(CTX, **kw)


def one(args):
    i, src, f, kw = args
    try:
        od = build(src, f, kw)
        tr = MK.run(od)
    except Exception as e:                              # a broken variant must not stop the screen
        return dict(vid=i, src=src, fam=f, params=json.dumps(kw), err=repr(e)[:200])
    dev, hold = tr[tr.et < HOLD], tr[tr.et >= HOLD]
    row = dict(vid=i, src=src, fam=f, params=json.dumps(kw))
    row.update(st(dev, DEV_M, "dev_"))
    row.update(dev_s1=round(dev.r[dev.et < MID].sum(), 1), dev_s2=round(dev.r[dev.et >= MID].sum(), 1),
               dev_years=json.dumps({int(y): round(float(v), 1) for y, v in dev.groupby(dev.et.dt.year).r.sum().items()}),
               risk_med=round(float(od["risk"].median()), 2) if len(od) else np.nan,
               risk_lt8=round(float((od["risk"] < 8).mean()), 2) if len(od) else np.nan)
    row.update(st(hold, HOLD_M, "hold_"))
    row.update(hold_years=json.dumps({int(y): round(float(v), 1) for y, v in hold.groupby(hold.et.dt.year).r.sum().items()}))
    return row


def setup():
    global CTX, MK, DEV_M, HOLD_M, M1
    M1 = data.load_m1("XAUUSD")
    CTX = strats.Ctx(M1)
    MK = costs.market(M1, "XAUUSD")
    t0, t1 = data.dt(M1["t"][0]), data.dt(M1["t"][-1])
    DEV_M = (HOLD - t0).days / 30.44
    HOLD_M = (t1 - HOLD).days / 30.44


if __name__ == "__main__":
    setup()
    g = old_grids() + new_grid()
    jobs = [(i, s, f, kw) for i, (s, f, kw) in enumerate(g)]
    print("variants", len(jobs), "old", sum(1 for j in jobs if j[1] != "new"), "new", sum(1 for j in jobs if j[1] == "new"), flush=True)
    t = time.time()
    from multiprocessing import Pool
    with Pool(2) as p:
        rows = p.map(one, jobs, chunksize=20)
    df = pd.DataFrame(rows)
    df.to_csv(os.path.join(_paths.RESULTS, "all.csv"), index=False)
    print("done in", round(time.time() - t), "s; errors:", int(df["err"].notna().sum()) if "err" in df else 0, flush=True)
    if "err" in df:
        print(df[df.err.notna()][["vid", "fam", "params", "err"]].head(10).to_string())
