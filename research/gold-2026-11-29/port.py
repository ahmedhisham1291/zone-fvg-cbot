"""Portfolio simulation of several gold strategies run as separate bot instances on one account.
Each instance keeps its own one position; the account rules of the bot are applied to all together:
- daily risk budget (RSK-006): a new order is allowed only if the loss of the CE(S)T day so far plus the
  risk of every open position and pending order plus the new risk stays within 2% of initial capital;
- monthly loss limit (RSK-020): no new entries once the closed result of the CE(S)T month is -2% or worse.
Money is in percent of the initial capital (no compounding)."""
import sys, os
import _paths
import numpy as np, pandas as pd

R = _paths.RESULTS
HOLD = pd.Timestamp("2024-11-01")
_z = np.load(os.path.join(_paths.CACHE, "XAUUSD_m1.npz")); T_UTC = _z["t"]
_loc = pd.to_datetime(T_UTC, unit="m").tz_localize("UTC").tz_convert("Europe/Prague").tz_localize(None)
CET_DAY = (_loc.values.astype("datetime64[D]").astype(np.int64))
CET_MON = (_loc.values.astype("datetime64[M]").astype(np.int64))
N = len(T_UTC)


def load(keys="BNLY", stress=False, minstop=None):
    """Per strategy: every order with its own outcome (filled or not), from the independent runs."""
    out = {}
    for k in keys:
        od = pd.read_pickle(f"{R}/{'ods' if stress else 'od'}_{k}.pkl")
        tr = pd.read_pickle(f"{R}/{'trs' if stress else 'tr'}_{k}.pkl")
        if minstop is not None:
            od = od[od.risk >= minstop]
        m = od.merge(tr[["act", "ei", "xi", "r", "side"]].rename(columns={"side": "tside"}), on="act", how="left")
        m["exp"] = np.where(m.exp < 0, N - 1, np.minimum(m.exp, N - 1))
        m["end"] = np.where(m.r.notna(), m.xi, m.exp).astype(np.int64)
        m["rule"] = k
        out[k] = m[["act", "end", "r", "rule", "side", "risk"]]
    return out


def simulate(sets, w, budget=2.0, mstop=2.0, brake=None):
    """w: risk percent per strategy. Returns the ledger of closed trades (end index, pnl percent, rule)."""
    od = pd.concat([sets[k] for k in w if w[k] > 0]).sort_values(["act", "rule"], kind="stable")
    act, end, r, rule = od.act.values.astype(np.int64), od.end.values, od.r.values, od.rule.values
    live = []                                  # (end, risk, pnl, rule)
    day_real, mon_real = {}, {}
    led = []
    refused = {"budget": 0, "month": 0}
    eq = peak = 0.0
    for i in range(len(act)):
        a = act[i]
        if a >= N:
            continue
        still = []
        for it in sorted(live):                # settle what ended before this order
            if it[0] <= a:
                e = min(it[0], N - 1)
                if it[2] != 0.0 or it[4]:
                    day_real[CET_DAY[e]] = day_real.get(CET_DAY[e], 0.0) + it[2]
                    mon_real[CET_MON[e]] = mon_real.get(CET_MON[e], 0.0) + it[2]
                    if it[4]:
                        led.append((e, it[2], it[3], it[1]))
                        eq += it[2]; peak = max(peak, eq)
            else:
                still.append(it)
        live = still
        d, mo = CET_DAY[a], CET_MON[a]
        if mstop and mon_real.get(mo, 0.0) <= -mstop:
            refused["month"] += 1
            continue
        wk = w[rule[i]]
        if brake and peak - eq >= brake:
            wk *= 0.5
        open_risk = sum(it[1] for it in live)
        if -day_real.get(d, 0.0) + open_risk + wk > budget + 1e-9:
            refused["budget"] += 1
            continue
        filled = not np.isnan(r[i])
        live.append((int(end[i]), wk, wk * r[i] if filled else 0.0, rule[i], filled))
    for it in sorted(live):
        if it[4]:
            led.append((min(it[0], N - 1), it[2], it[3], it[1]))
    L = pd.DataFrame(led, columns=["end", "pnl", "rule", "risk"]).sort_values("end", kind="stable").reset_index(drop=True)
    L["xt"] = pd.to_datetime(T_UTC[L.end.values], unit="m")
    L["day"] = CET_DAY[L.end.values]; L["mon"] = CET_MON[L.end.values]
    L.attrs["refused"] = refused
    return L


def months_index(first="2020-05", last="2026-11"):
    return pd.period_range(first, last, freq="M")


def metrics(L, first="2020-05", last="2026-11"):
    if len(L) == 0:
        return dict(avg_m=0, worst_m=0, dd=0, worst_day=0, min_year=0, pos_m=0, total=0)
    per = pd.PeriodIndex(L.mon.values.astype("datetime64[M]"), freq="M")
    m = L.groupby(per).pnl.sum().reindex(months_index(first, last), fill_value=0.0)
    eq = np.r_[0.0, np.cumsum(L.pnl.values)]
    dd = float((np.maximum.accumulate(eq) - eq).max())
    day = L.groupby("day").pnl.sum()
    y = m.groupby(m.index.year).sum()
    return dict(avg_m=round(m.mean(), 3), worst_m=round(m.min(), 2), dd=round(dd, 2), worst_day=round(day.min(), 2),
                min_year=round(y.min(), 1), pos_m=round((m > 0).mean(), 2), total=round(L.pnl.sum(), 1), n=len(L),
                years={int(k): round(float(v), 1) for k, v in y.items()})


def split(L):
    return L[L.xt < HOLD], L[L.xt >= HOLD]
