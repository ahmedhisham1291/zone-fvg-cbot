import _paths
import os
from cands import *  # noqa: F401,F403
from cands import M1, CTX, MK, MKS, DEFS, HOLD, nyt
rng = np.random.default_rng(11)
def placebo(lo, hi, stop_k, rr=2.0, trend="ema20_50", draws=60, side_mode="trend"):
    """Random market entry between lo and hi (minutes since 17:00 NY) on every weekday trading day,
    in the direction of the D1 trend, stop stop_k x ATR(H4), target rr, out at the session end."""
    a0, tds, wd = fam.day_index(CTX, lo, tol=60)
    res = []
    for _ in range(draws):
        off = rng.integers(0, hi - lo, len(a0))
        a = np.searchsorted(nyt, tds * 1440 - 420 + lo + off)
        ok = (a < CTX.n - 1); a = a[ok]
        ok = (nyt[a] - (tds[ok] * 1440 - 420 + lo + off[ok])) < 20; a = a[ok]
        di = CTX.closed("d1", a); hi4 = CTX.closed("h4", a)
        k = (di >= 25) & (hi4 >= 14); a, di, hi4 = a[k], di[k], hi4[k]
        tr = CTX.trend(trend, di)
        if side_mode == "anti": tr = -tr
        m = tr != 0; a, s, hi4 = a[m], tr[m], hi4[m]
        risk = stop_k * CTX.b["h4"]["atr"][hi4]; px = M1["o"][a]
        od = strats._orders(a, s, "M", np.nan, -1, px - s * risk, px + s * rr * risk, strats._exit_index(CTX, a, "eod"), risk)
        t_ = MK.run(od)
        res.append((t_.r[t_.et < HOLD].mean(), t_.r[t_.et >= HOLD].mean(), t_.r[(t_.et < HOLD) & (t_.side > 0)].mean(), t_.r[(t_.et < HOLD) & (t_.side < 0)].mean(),
                    t_.r[(t_.et >= HOLD) & (t_.side > 0)].mean(), t_.r[(t_.et >= HOLD) & (t_.side < 0)].mean(), len(t_)))
    r = np.array(res)
    return r
def show(name, key, lo, hi, stop_k):
    tr = pd.read_pickle(f"{_paths.RESULTS}/tr_{key}.pkl"); d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
    p = placebo(lo, hi, stop_k)
    print(f"{name}: rule avg R dev {d.r.mean():+.3f} (long {d.r[d.side>0].mean():+.3f} n={int((d.side>0).sum())}, short {d.r[d.side<0].mean():+.3f} n={int((d.side<0).sum())}) hold {h.r.mean():+.3f} (long {h.r[h.side>0].mean():+.3f}, short {h.r[h.side<0].mean():+.3f} n={int((h.side<0).sum())})")
    print(f"   placebo (random time, with trend): dev {p[:,0].mean():+.3f} [5-95%: {np.percentile(p[:,0],5):+.3f}..{np.percentile(p[:,0],95):+.3f}]  hold {p[:,1].mean():+.3f} [{np.percentile(p[:,1],5):+.3f}..{np.percentile(p[:,1],95):+.3f}]  | dev long {p[:,2].mean():+.3f} short {p[:,3].mean():+.3f} | hold long {p[:,4].mean():+.3f} short {p[:,5].mean():+.3f} | trades/draw {p[:,6].mean():.0f}")
    print(f"   share of placebo draws the rule beats: dev {100*(p[:,0] < d.r.mean()).mean():.0f}%  hold {100*(p[:,1] < h.r.mean()).mean():.0f}%")
show("L 20-day break", "L", 75, 1140, 2.0)
show("B Asian range", "B", 600, 1140, 1.0)
show("Y NY open range", "Y", 1050, 1260, 1.0)
