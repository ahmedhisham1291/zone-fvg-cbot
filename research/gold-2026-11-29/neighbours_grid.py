import os
import _paths
from base import *
import pickle, itertools, port, fam
from build import with_news, to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
def dd(r):
    eq = np.r_[0, np.cumsum(r)]; return (np.maximum.accumulate(eq) - eq).max()
def tt(x): return x.r.mean() / x.r.std(ddof=1) * np.sqrt(len(x)) if len(x) > 2 else 0
rows = []
for n, stop, rr in itertools.product((5, 10, 15, 20, 30, 40, 60), (0.75, 1.0, 1.25, 1.5, 2.0), (1.5, 2.0, 3.0)):
    for stress in (False, True):
        sp = 0.45 if stress else 0.30
        raw = fam.level_break(CTX, kind="pd", n=n, start=75, cutoff=1140, trend="ema20_50", void=False, nr=0, stop=stop, stop_tf="h4", rr=rr, hold="eod", keep_unfilled=True, spread=sp)
        od, tr = run(with_news(raw, "cut", sp), stress=stress, minstop=5.0)
        d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
        d1, d2 = d[d.et < pd.Timestamp("2022-08-01")], d[d.et >= pd.Timestamp("2022-08-01")]
        rows.append(dict(n=n, stop=stop, rr=rr, stress=stress, orders=len(od), trades=len(tr), win=round(100 * (tr.r > 0).mean()), all=round(tr.r.sum(), 1),
                         dev=round(d.r.sum(), 1), dev_t=round(tt(d), 2), dev_dd=round(dd(d.r.values), 1), dev1=round(d1.r.sum(), 1), dev2=round(d2.r.sum(), 1),
                         hold=round(h.r.sum(), 1), hold_t=round(tt(h), 2), dd=round(dd(tr.r.values), 1),
                         long=round(tr.r[tr.side > 0].sum(), 1), short=round(tr.r[tr.side < 0].sum(), 1), dev_min_year=round(d.groupby(d.et.dt.year).r.sum().min(), 1)))
g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "neighbours2.csv"), index=False)
pd.set_option("display.width", 250); pd.set_option("display.max_rows", 300)
b = g[~g.stress]
print("dev R by lookback x stop (rr 2):"); print(b[b.rr == 2.0].pivot(index="n", columns="stop", values="dev").to_string())
print("dev t:"); print(b[b.rr == 2.0].pivot(index="n", columns="stop", values="dev_t").to_string())
print("dev dd:"); print(b[b.rr == 2.0].pivot(index="n", columns="stop", values="dev_dd").to_string())
print("dev first half / second half (rr 2, n 20):"); print(b[(b.rr == 2.0) & (b.n == 20)][["stop", "trades", "win", "dev", "dev1", "dev2", "dev_t", "dev_dd", "dev_min_year", "hold", "hold_t", "dd", "long", "short"]].to_string(index=False))
print("stress dev R (rr 2):"); print(g[g.stress & (g.rr == 2.0)].pivot(index="n", columns="stop", values="dev").to_string())
print("by rr (n 20):"); print(b[b.n == 20].pivot(index="rr", columns="stop", values="dev").to_string()); print(b[b.n == 20].pivot(index="rr", columns="stop", values="dev_t").to_string())
