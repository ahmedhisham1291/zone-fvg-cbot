"""Extra rule families for the gold-only search (research, 29 November 2026).
Same conventions as lib/strats.py: signals use closed bars only, orders become live at `act`."""
import sys
import _paths
import numpy as np
import pandas as pd
from lib import data, strats
from lib.strats import _orders, _exit_index, _next_true

TFMIN = {"m15": 15, "h1": 60, "h4": 240, "d1": 1440}
_RSI = {}


def _cat(out):
    out = [o for o in out if len(o)]
    if not out:
        return pd.DataFrame(columns=strats.COLS)
    return pd.concat(out).sort_values("act", kind="stable").reset_index(drop=True)


def close_td(b, tf):
    """Bar close time in minutes since 17:00 New York (15 .. 1440)."""
    return (b["nyt"] + 420) % 1440 + TFMIN[tf]


def day_index(ctx, td_minute, tol=20):
    """m1 index of the first bar at or after td_minute (minutes since 17:00 NY) of each weekday trading day."""
    nyt = ctx.m1["nyt"]
    tds = np.unique(ctx.m1["td"])
    target = tds * 1440 - 420 + td_minute
    a = np.searchsorted(nyt, target)
    ok = a < ctx.n - 1
    a, target, tds = a[ok], target[ok], tds[ok]
    ok = (nyt[a] - target) < tol
    a, tds = a[ok], tds[ok]
    wd = (tds + 3) % 7
    ok = wd <= 4
    return a[ok], tds[ok], wd[ok]


def rsi_of(ctx, tf, n):
    k = (id(ctx), tf, n)
    if k not in _RSI:
        _RSI[k] = strats.rsi(ctx.b[tf]["c"], n)
    return _RSI[k]


def _sess(ok, b, tf, sess):
    if sess is not None:
        ct = close_td(b, tf)
        ok = ok & (ct >= sess[0]) & (ct <= sess[1])
    return ok


def donch(ctx, tf="h1", n=55, trend="none", stop_k=3.0, rr=0.0, exit="ch", hold="fri", sess=None):
    """Close above the high of the previous n bars (below the low for shorts), first bar of the run.
    exit "ch": leave at the first close beyond the opposite n/2-bar channel (and at the timed exit)."""
    b = ctx.b[tf]
    c, h, l = b["c"], b["h"], b["l"]
    hh = np.r_[np.nan, data.rolling_max(h, n)[:-1]]
    ll = np.r_[np.nan, data.rolling_min(l, n)[:-1]]
    di = ctx.closed("d1", b["act"])
    tr = ctx.trend(trend, di)
    m = max(n // 2, 2)
    xl = np.r_[np.nan, data.rolling_min(l, m)[:-1]]
    xh = np.r_[np.nan, data.rolling_max(h, m)[:-1]]
    out = []
    for side, cond in ((1, c > hh), (-1, c < ll)):
        prev = np.r_[False, cond[:-1]]
        ok = cond & ~prev & np.isfinite(b["atr"])
        if trend != "none":
            ok &= tr == side
        ok = _sess(ok, b, tf, sess)
        j = np.flatnonzero(ok)
        risk = stop_k * b["atr"][j]
        px, act = c[j], b["act"][j]
        tex = _exit_index(ctx, act, hold)
        if exit == "ch":
            back = _next_true((c < xl) if side > 0 else (c > xh))[j]
            tex = np.minimum(tex, np.r_[b["act"], ctx.n][np.minimum(back, len(c))])
        out.append(_orders(act, side, "M", np.nan, -1, px - side * risk, px + side * rr * risk if rr else np.nan, tex, risk))
    return _cat(out)


def macross(ctx, tf="h1", fast=20, slow=50, trend="none", stop_k=3.0, hold="fri"):
    """EMA(fast) crosses EMA(slow); leave at the opposite cross or the timed exit."""
    b = ctx.b[tf]
    c = b["c"]
    ef, es = data.ema(c, fast), data.ema(c, slow)
    up = ef > es
    pu = np.r_[up[0], up[:-1]]
    cu, cd = up & ~pu, ~up & pu
    cu[:slow * 3] = False
    cd[:slow * 3] = False
    di = ctx.closed("d1", b["act"])
    tr = ctx.trend(trend, di)
    out = []
    for side, ent, ext in ((1, cu, cd), (-1, cd, cu)):
        ok = ent & np.isfinite(b["atr"])
        if trend != "none":
            ok &= tr == side
        j = np.flatnonzero(ok)
        risk = stop_k * b["atr"][j]
        px, act = c[j], b["act"][j]
        back = _next_true(ext)[j]
        tex = np.minimum(_exit_index(ctx, act, hold), np.r_[b["act"], ctx.n][np.minimum(back, len(c))])
        out.append(_orders(act, side, "M", np.nan, -1, px - side * risk, np.nan, tex, risk))
    return _cat(out)


def mom_day(ctx, n=1, mode="with", kmin=0.0, entry=600, risk_k=1.0, hold="eod", rr=0.0):
    """At `entry` (minutes since 17:00 NY): trade with (or against) the sign of the last n closed days'
    move, if it is larger than kmin x ATR(D1) x sqrt(n). Stop risk_k x ATR(D1)."""
    a, tds, wd = day_index(ctx, entry)
    d = ctx.b["d1"]
    di = ctx.closed("d1", a)
    ok = di >= max(15, n + 1)
    a, di = a[ok], di[ok]
    ret = d["c"][di] - d["c"][di - n]
    atr = d["atr"][di]
    thr = kmin * atr * np.sqrt(n)
    sig = np.where(ret > thr, 1, np.where(ret < -thr, -1, 0))
    if mode == "fade":
        sig = -sig
    m = (sig != 0) & np.isfinite(atr)
    a, s, atr = a[m], sig[m], atr[m]
    px = ctx.m1["o"][a]
    risk = risk_k * atr
    return _orders(a, s, "M", np.nan, -1, px - s * risk, px + s * rr * risk if rr else np.nan, _exit_index(ctx, a, hold), risk)


def move(ctx, check=990, ref=0, k=0.5, mode="with", risk_k=0.5, rr=0.0, hold="eod"):
    """At `check`: if price moved more than k x ATR(D1) since `ref` (0 = start of the trading day, else a
    time in minutes since 17:00 NY), enter with the move or against it."""
    m1 = ctx.m1
    a, tds, wd = day_index(ctx, check)
    if ref == 0:
        r = np.searchsorted(m1["td"], tds)
        okr = np.ones(len(a), bool)
    else:
        ra, rtd, _ = day_index(ctx, ref)
        pos = np.searchsorted(rtd, tds)
        okr = (pos < len(rtd))
        pos = np.minimum(pos, len(rtd) - 1)
        okr &= rtd[pos] == tds
        r = ra[pos]
    d = ctx.b["d1"]
    di = ctx.closed("d1", a)
    keep = okr & (di >= 14)
    a, r, di = a[keep], r[keep], di[keep]
    mv = m1["o"][a] - m1["o"][r]
    atr = d["atr"][di]
    sig = np.where(mv > k * atr, 1, np.where(mv < -k * atr, -1, 0))
    if mode == "fade":
        sig = -sig
    m = sig != 0
    a, s, atr = a[m], sig[m], atr[m]
    px = m1["o"][a]
    risk = risk_k * atr
    return _orders(a, s, "M", np.nan, -1, px - s * risk, px + s * rr * risk if rr else np.nan, _exit_index(ctx, a, hold), risk)


def bounce(ctx, tf="m15", n=2, lo=10, trend="none", sess=None, stop_k=3.0, rr=0.0, exit="rsi", hold="1d"):
    """RSI(n) crosses below lo: buy (above 100 - lo: sell). trend: only with the D1 trend.
    exit "rsi": leave when RSI is back across 50 (and at the timed exit)."""
    b = ctx.b[tf]
    c = b["c"]
    r = rsi_of(ctx, tf, n)
    pr = np.r_[50, r[:-1]]
    di = ctx.closed("d1", b["act"])
    tr = ctx.trend(trend, di)
    out = []
    for side, cond, ex in ((1, (r < lo) & (pr >= lo), r > 50), (-1, (r > 100 - lo) & (pr <= 100 - lo), r < 50)):
        ok = cond & np.isfinite(b["atr"])
        ok[:50] = False
        if trend != "none":
            ok &= tr == side
        ok = _sess(ok, b, tf, sess)
        j = np.flatnonzero(ok)
        risk = stop_k * b["atr"][j]
        px, act = c[j], b["act"][j]
        tex = _exit_index(ctx, act, hold)
        if exit == "rsi":
            back = _next_true(ex)[j]
            tex = np.minimum(tex, np.r_[b["act"], ctx.n][np.minimum(back, len(c))])
        out.append(_orders(act, side, "M", np.nan, -1, px - side * risk, px + side * rr * risk if rr else np.nan, tex, risk))
    return _cat(out)


def ema_pull(ctx, tf="h1", n=20, trend="ema20_50", stop="bar", rr=2.0, hold="2d", sess=None):
    """Pullback to the EMA(n) of tf that is rejected: the bar touches the EMA and closes back beyond it
    in the direction of the trade, after a close on the right side. Stop: beyond the bar, or k x ATR."""
    b = ctx.b[tf]
    o, h, l, c, atr = b["o"], b["h"], b["l"], b["c"], b["atr"]
    e = data.ema(c, n)
    pc, pe = np.r_[c[0], c[:-1]], np.r_[e[0], e[:-1]]
    di = ctx.closed("d1", b["act"])
    tr = ctx.trend(trend, di)
    out = []
    for side, cond in ((1, (l <= e) & (c > e) & (c > o) & (pc > pe)), (-1, (h >= e) & (c < e) & (c < o) & (pc < pe))):
        ok = cond & np.isfinite(atr)
        ok[:n * 3] = False
        if trend != "none":
            ok &= tr == side
        ok = _sess(ok, b, tf, sess)
        j = np.flatnonzero(ok)
        px, act = c[j], b["act"][j]
        if stop == "bar":
            sl = (l[j] - 0.1 * atr[j]) if side > 0 else (h[j] + 0.1 * atr[j])
            risk = np.abs(px - sl)
            risk = np.where((risk >= 0.3 * atr[j]) & (risk <= 3 * atr[j]), risk, np.nan)
        else:
            risk = float(stop) * atr[j]
        out.append(_orders(act, side, "M", np.nan, -1, px - side * risk, px + side * rr * risk if rr else np.nan,
                           _exit_index(ctx, act, hold), risk))
    return _cat(out)


def sweep(ctx, r0=120, r1=600, cutoff=1140, trend="ema20_50", wmin=0.0, stop="ext", rr=2.0, hold="eod"):
    """False break of the session range: after r1 an M15 bar trades beyond the range low (high) and a bar
    closes back inside: market entry back into the range. With a trend: only towards the D1 trend.
    stop "ext": beyond the extreme of the false break (0.1 x ATR(H4) further), else k x ATR(H4)."""
    m1 = ctx.m1
    h, l = m1["h"], m1["l"]
    t = m1["nyt"] + 420
    days = np.unique(t // 1440)
    a0 = np.searchsorted(t, days * 1440 + r0)
    a1 = np.searchsorted(t, days * 1440 + r1)
    a2 = np.searchsorted(t, days * 1440 + cutoff)
    b, d, h4 = ctx.b["m15"], ctx.b["d1"], ctx.b["h4"]
    rows = []
    for k in range(len(days)):
        s, e, c = a0[k], a1[k], a2[k]
        if e - s < (r1 - r0) * 0.5 or c - e < 5 or e >= ctx.n or (days[k] + 3) % 7 > 4:
            continue
        hi, lo = h[s:e].max(), l[s:e].min()
        w = hi - lo
        di = ctx.closed("d1", e)
        hi4 = ctx.closed("h4", e)
        if di < 14 or hi4 < 14 or w <= 0 or w < wmin * d["atr"][di]:
            continue
        a4 = h4["atr"][hi4]
        tr = ctx.trend(trend, np.array([di]))[0] if trend != "none" else 0
        j0 = np.searchsorted(b["s"], e)
        j1 = np.searchsorted(b["act"], c, side="right")
        if j1 - j0 < 2:
            continue
        bh, bl, bc = b["h"][j0:j1], b["l"][j0:j1], b["c"][j0:j1]
        cands = []
        for side in (1, -1):
            if trend != "none" and tr != side:
                continue
            sw = np.flatnonzero(bl < lo) if side > 0 else np.flatnonzero(bh > hi)
            if len(sw) == 0:
                continue
            i = sw[0]
            back = np.flatnonzero(bc[i:] > lo) if side > 0 else np.flatnonzero(bc[i:] < hi)
            if len(back) == 0:
                continue
            j = i + back[0]
            ext = bl[i:j + 1].min() if side > 0 else bh[i:j + 1].max()
            cands.append((j, side, ext))
        if not cands:
            continue
        j, side, ext = min(cands)
        px = bc[j]
        act = b["act"][j0 + j]
        if stop == "ext":
            sl = ext - side * 0.1 * a4
            risk = abs(px - sl)
            if risk < 0.25 * a4 or risk > 2 * a4:
                continue
        else:
            risk = float(stop) * a4
            sl = px - side * risk
        rows.append((act, side, sl, px + side * rr * risk if rr else np.nan, risk))
    if not rows:
        return pd.DataFrame(columns=strats.COLS)
    act, side, sl, tp, risk = map(np.array, zip(*rows))
    return _orders(act, side, "M", np.nan, -1, sl, tp, _exit_index(ctx, act, hold), risk)


def level_break(ctx, kind="pd", n=1, start=600, cutoff=1140, trend="ema20_50", void=True, nr=0, k=0.5,
                stop=1.0, stop_tf="h4", rr=2.0, hold="eod", keep_unfilled=False, spread=0.0):
    """Stop orders at two levels from `start` to `cutoff` (minutes since 17:00 NY) of each trading day.
    kind "pd": high / low of the previous n trading days (nr 4 / 7: only after the narrowest day of 4 / 7,
    nr -1: only after an inside day). "open": the trading day's open +/- k x ATR(D1). "mon": Monday's range
    (Tuesday to Friday). void: whichever level is touched first counts; against the trend it gives no trade.
    Without void only the trend side is watched."""
    m1 = ctx.m1
    h, l, o = m1["h"], m1["l"], m1["o"]
    d = ctx.b["d1"]
    a, tds, wd = day_index(ctx, start)
    nyt = m1["nyt"]
    cut = np.searchsorted(nyt, tds * 1440 - 420 + cutoff)
    rng = d["h"] - d["l"]
    rows = []
    for i in range(len(a)):
        s, c = a[i], min(cut[i], ctx.n)
        di = ctx.closed("d1", s)
        if di < max(25, n) or c - s < 5:
            continue
        datr = d["atr"][di]
        if kind == "pd":
            if nr > 0 and rng[di] > rng[di - nr + 1:di + 1].min() + 1e-12:
                continue
            if nr == -1 and not (d["h"][di] < d["h"][di - 1] and d["l"][di] > d["l"][di - 1]):
                continue
            up, dn = d["h"][di - n + 1:di + 1].max(), d["l"][di - n + 1:di + 1].min()
        elif kind == "open":
            if di + 1 >= len(d["o"]):
                continue
            op = d["o"][di + 1]
            up, dn = op + k * datr, op - k * datr
        else:
            if wd[i] == 0:
                continue
            mi = np.searchsorted(d["td"], tds[i] - wd[i])
            if mi >= len(d["td"]) or d["td"][mi] != tds[i] - wd[i]:
                continue
            up, dn = d["h"][mi], d["l"][mi]
        tr = ctx.trend(trend, np.array([di]))[0] if trend != "none" else 0
        p0 = o[s]
        can_up, can_dn = p0 < up, p0 > dn
        ku = np.flatnonzero(h[s:c] >= up) if can_up else []
        kd = np.flatnonzero(l[s:c] <= dn) if can_dn else []
        fu = ku[0] if len(ku) else 10 ** 9
        fd = kd[0] if len(kd) else 10 ** 9
        if trend != "none" and not void:
            side = tr
            if side == 0 or (side > 0 and not can_up) or (side < 0 and not can_dn):
                continue
            if not keep_unfilled and ((side > 0 and fu == 10 ** 9) or (side < 0 and fd == 10 ** 9)):
                continue
        else:
            if fu == fd:
                continue
            side = 1 if fu < fd else -1
            if trend != "none" and tr != side:
                continue
        px = up if side > 0 else dn
        if stop_tf == "d1":
            risk = stop * datr
        else:
            hi4 = ctx.closed("h4", s)
            risk = stop * ctx.b["h4"]["atr"][hi4] if hi4 >= 14 else np.nan
        rows.append((s, side, px + (spread if side > 0 else 0.0), c, px - side * risk, px + side * rr * risk if rr else np.nan, risk))
    if not rows:
        return pd.DataFrame(columns=strats.COLS)
    act, side, px, exp, sl, tp, risk = map(np.array, zip(*rows))
    return _orders(act, side, "S", px, exp, sl, tp, _exit_index(ctx, act, hold), risk)


def candle(ctx, tf="h4", pat="engulf", trend="ema20_50", rr=2.0, hold="2d"):
    """Candle patterns at the close of the signal bar. Stop beyond the bar (0.1 x ATR further)."""
    b = ctx.b[tf]
    o, h, l, c, atr = b["o"], b["h"], b["l"], b["c"], b["atr"]
    po, pc, ph, pl = np.r_[o[0], o[:-1]], np.r_[c[0], c[:-1]], np.r_[h[0], h[:-1]], np.r_[l[0], l[:-1]]
    rng = h - l
    if pat == "engulf":
        bull = (c > o) & (pc < po) & (c >= po) & (o <= pc)
        bear = (c < o) & (pc > po) & (c <= po) & (o >= pc)
    elif pat == "pin":
        lw, uw, bd = np.minimum(o, c) - l, h - np.maximum(o, c), np.abs(c - o)
        bull = (lw >= 2 * bd) & (lw >= 0.6 * rng) & (rng >= 0.8 * atr)
        bear = (uw >= 2 * bd) & (uw >= 0.6 * rng) & (rng >= 0.8 * atr)
    else:
        bull = (h > ph) & (l < pl) & (c > o)
        bear = (h > ph) & (l < pl) & (c < o)
    di = ctx.closed("d1", b["act"])
    tr = ctx.trend(trend, di)
    out = []
    for side, cond in ((1, bull), (-1, bear)):
        ok = cond & np.isfinite(atr)
        ok[:20] = False
        if trend != "none":
            ok &= tr == side
        j = np.flatnonzero(ok)
        px, act = c[j], b["act"][j]
        sl = (l[j] - 0.1 * atr[j]) if side > 0 else (h[j] + 0.1 * atr[j])
        risk = np.abs(px - sl)
        risk = np.where((risk >= 0.5 * atr[j]) & (risk <= 3 * atr[j]), risk, np.nan)
        out.append(_orders(act, side, "M", np.nan, -1, px - side * risk, px + side * rr * risk if rr else np.nan,
                           _exit_index(ctx, act, hold), risk))
    return _cat(out)


def tod_ny(ctx, start=75, hold=510, side=1, risk_k=1.0, wdays=None):
    """Every weekday trading day: market entry at `start` (minutes since 17:00 NY), exit `hold` minutes
    later (never past Friday 20:00 UTC). Stop risk_k x ATR(D1), no target."""
    a, tds, wd = day_index(ctx, start)
    if wdays is not None:
        m = np.isin(wd, wdays)
        a, tds, wd = a[m], tds[m], wd[m]
    d = ctx.b["d1"]
    di = ctx.closed("d1", a)
    ok = di >= 14
    a, di = a[ok], di[ok]
    risk = risk_k * d["atr"][di]
    px = ctx.m1["o"][a]
    nyt = ctx.m1["nyt"]
    tex = np.minimum(np.searchsorted(nyt, nyt[a] + hold), ctx.friday(a))
    s = np.full(len(a), side)
    return _orders(a, s, "M", np.nan, -1, px - s * risk, np.nan, tex, risk)


def nday_close(ctx, n=20, start=75, end=1140, trend="ema20_50", stop_k=2.0, rr=2.0, hold="eod", buf=0.10, exp_min=60, tf="m15"):
    """An M15 bar closes beyond the high (low) of the previous n trading days, inside the window
    [start, end] (bar close time, minutes since 17:00 NY), first one of the trading day, with the D1 trend.
    Entry like the bot's Overnight order: a stop order at the bar's close + spread + buf, alive exp_min
    minutes. Stop stop_k x ATR(H4) from the entry, target rr x risk, out at the session end."""
    b, d = ctx.b[tf], ctx.b["d1"]
    di = ctx.closed("d1", b["act"])
    hh = np.r_[np.nan, data.rolling_max(d["h"], n)][di + 1]
    ll = np.r_[np.nan, data.rolling_min(d["l"], n)][di + 1]
    ct = close_td(b, tf)
    inwin = (ct >= start) & (ct <= end)
    tr = ctx.trend(trend, di)
    hi = ctx.closed("h4", b["act"])
    atr = np.where(hi >= 14, ctx.b["h4"]["atr"][np.maximum(hi, 0)], np.nan)
    wd = (b["td"] + 3) % 7
    out = []
    for side in (1, -1):
        cond = inwin & (wd <= 4) & ((b["c"] > hh) if side > 0 else (b["c"] < ll)) & np.isfinite(atr)
        if trend != "none":
            cond &= tr == side
        j = strats._first_per_day(cond, b["td"])
        act = b["act"][j]
        ok = act < ctx.n - 1
        j, act = j[ok], act[ok]
        risk = stop_k * atr[j]
        if side > 0:
            px = b["c"][j] + 0.30 + buf                  # close (bid) + assumed spread + buffer
        else:
            px = b["c"][j] - buf
        exp = np.searchsorted(ctx.t, ctx.t[act] + exp_min)
        out.append(_orders(act, side, "S", px, exp, px - side * risk, px + side * rr * risk if rr else np.nan,
                           _exit_index(ctx, act, hold), risk))
    return _cat(out)


def session_range(ctx, r0=120, r1=600, cutoff=1140, stop=1.0, rr=2.0, hold="eod", trend="ema20_50", wmin=0.5, spread=0.0):
    """The bot's SessionRange rule (spec 3.8) with every order of the trend side, also the ones that never
    fill: an order lives from r1 until it fills, until price touches the other side of the range first
    (void), or until the cutoff. Times in minutes since 17:00 New York."""
    m1 = ctx.m1
    h, l = m1["h"], m1["l"]
    t = m1["nyt"] + 420
    days = np.unique(t // 1440)
    a0 = np.searchsorted(t, days * 1440 + r0)
    a1 = np.searchsorted(t, days * 1440 + r1)
    a2 = np.searchsorted(t, days * 1440 + cutoff)
    d = ctx.b["d1"]
    rows = []
    for k in range(len(days)):
        s, e, c = a0[k], a1[k], a2[k]
        if e - s < (r1 - r0) * 0.5 or c - e < 5 or e >= ctx.n or (days[k] + 3) % 7 > 4 or e - s < 3:
            continue
        hi, lo = h[s:e].max(), l[s:e].min()
        w = hi - lo
        di = ctx.closed("d1", e)
        if di < 14 or w <= 0 or w < wmin * d["atr"][di]:
            continue
        side = ctx.trend(trend, np.array([di]))[0]
        if side == 0:
            continue
        ku = np.flatnonzero(h[e:c] >= hi)
        kd = np.flatnonzero(l[e:c] <= lo)
        fu = ku[0] if len(ku) else 10 ** 9
        fd = kd[0] if len(kd) else 10 ** 9
        mine, other = (fu, fd) if side > 0 else (fd, fu)
        if mine == other and mine < 10 ** 9:
            continue                                            # both sides in the same minute: no trade
        exp = c if mine < other else (e + other if other < 10 ** 9 else c)
        px = hi if side > 0 else lo
        if stop == "range":
            risk = w
        else:
            hi4 = ctx.closed("h4", e)
            risk = float(stop) * ctx.b["h4"]["atr"][hi4] if hi4 >= 14 else np.nan
        rows.append((e, side, px + (spread if side > 0 else 0.0), exp, px - side * risk, px + side * rr * risk if rr else np.nan, risk))
    act, side, px, exp, sl, tp, risk = map(np.array, zip(*rows))
    return _orders(act, side, "S", px, exp, sl, tp, _exit_index(ctx, act, hold), risk)
