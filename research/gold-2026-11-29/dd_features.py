"""Trade-level features, known when the order is placed, for the three gold rules (bot-faithful sets)."""
import os
import sys
import _paths
import pickle, numpy as np, pandas as pd
from base import M1, CTX, NYT, T, N, HOLD, tday
import port
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
D = CTX.b["d1"]; H4 = CTX.b["h4"]
MID = pd.Timestamp("2022-08-01")

def rsi(c, n=14):
    d = np.diff(c, prepend=c[0]); up = np.where(d > 0, d, 0.0); dn = np.where(d < 0, -d, 0.0)
    au = np.zeros(len(c)); ad = np.zeros(len(c)); au[n] = up[1:n + 1].mean(); ad[n] = dn[1:n + 1].mean()
    for i in range(n + 1, len(c)):
        au[i] = (au[i - 1] * (n - 1) + up[i]) / n; ad[i] = (ad[i - 1] * (n - 1) + dn[i]) / n
    return 100 - 100 / (1 + au / np.maximum(ad, 1e-12))
RSI = rsi(D["c"])
def roll(x, n, f):
    out = np.full(len(x), np.nan)
    for i in range(n - 1, len(x)): out[i] = f(x[i - n + 1:i + 1])
    return out
ATRRANK = roll(D["atr"], 100, lambda w: (w[-1] >= w).mean())
HI20, LO20 = roll(D["h"], 20, np.max), roll(D["l"], 20, np.min)
def eff(n):
    c = D["c"]; out = np.full(len(c), np.nan)
    for i in range(n, len(c)):
        out[i] = abs(c[i] - c[i - n]) / max(np.abs(np.diff(c[i - n:i + 1])).sum(), 1e-9)
    return out
EFF10, EFF20 = eff(10), eff(20)

def features(od, tr, rule):
    m = tr.merge(od[["act", "risk", "px"]], on="act", how="left", suffixes=("", "_o"))
    a = m.act.values.astype(np.int64); s = m.side.values.astype(float)
    di = CTX.closed("d1", a); hi = CTX.closed("h4", a)
    c, atr = D["c"][di], D["atr"][di]
    f = pd.DataFrame(dict(rule=rule, act=a, et=m.et.values, r=m.r.values, side=m.side.values, why=m.why.values, risk=m.risk.values))
    f["dev"] = f.et < HOLD
    f["wd"] = ((tday(a) + 3) % 7).astype(int); f["month"] = pd.DatetimeIndex(f.et).month
    f["fill_h"] = ((NYT[m.ei.values] % 1440) // 60).astype(int)
    f["wait_h"] = (m.ei.values - a) / 60.0
    f["hold_h"] = (m.xi.values - m.ei.values) / 60.0
    f["atr_pct"] = 100 * atr / c
    f["vol_rank"] = ATRRANK[di]
    f["h4_d1"] = H4["atr"][hi] / atr
    f["ema_gap"] = s * (D["ema20"][di] - D["ema50"][di]) / atr
    f["ext20"] = s * (c - D["ema20"][di]) / atr
    f["ext50"] = s * (c - D["ema50"][di]) / atr
    f["ret1"] = s * (c - D["c"][di - 1]) / atr
    f["ret5"] = s * (c - D["c"][di - 5]) / atr
    f["ret20"] = s * (c - D["c"][di - 20]) / atr
    f["eff10"] = EFF10[di]; f["eff20"] = EFF20[di]
    f["prev_range"] = (D["h"][di] - D["l"][di]) / atr
    f["rsi_dir"] = np.where(s > 0, RSI[di], 100 - RSI[di])
    f["room20"] = np.where(s > 0, HI20[di] - c, c - LO20[di]) / atr
    f["lvl_room"] = np.where(s > 0, m.px.values - HI20[di], LO20[di] - m.px.values) / atr     # entry beyond the 20-day extreme (>0) or inside
    f["lvl_dist"] = s * (m.px.values - M1["o"][np.minimum(a, N - 1)]) / atr                  # how far the entry is from price at placement
    stk = np.zeros(len(a))
    up = np.sign(D["c"] - D["o"])
    for i, (j, sd) in enumerate(zip(di, s)):
        k = 0
        while j - k >= 0 and up[j - k] == sd: k += 1
        stk[i] = k
    f["streak"] = stk
    f["prev_r"] = f.r.shift(1); f["prev2"] = f.r.shift(1).rolling(2).sum(); f["prev5"] = f.r.shift(1).rolling(5).sum()
    lossrun = np.zeros(len(f)); k = 0
    for i, x in enumerate(f.r.values):
        lossrun[i] = k; k = k + 1 if x < 0 else 0
    f["lossrun"] = lossrun
    return f

def all_features(mode="none"):
    return {k: features(*S[(k, mode, False)], k) for k in "BNL"}

NUM = ["atr_pct", "vol_rank", "h4_d1", "ema_gap", "ext20", "ext50", "ret1", "ret5", "ret20", "eff10", "eff20", "prev_range", "rsi_dir", "room20", "lvl_room", "lvl_dist", "streak", "prev_r", "prev5", "lossrun", "wait_h"]
if __name__ == "__main__":
    for mode in ("none", "cut"):
        F = all_features(mode); pickle.dump(F, open(os.path.join(_paths.RESULTS, f"feat_{mode}.pkl"), "wb"))
        print(mode, {k: (len(v), round(v.r.sum(), 1)) for k, v in F.items()})
