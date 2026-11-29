import os
import _paths
from base import *
import pickle, itertools, port, fam
from build import with_news, to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
rows = []
for n, stop, rr in itertools.product((10, 15, 20, 30, 40), (1.0, 1.5, 2.0, 2.5), (1.5, 2.0, 3.0)):
    raw = fam.level_break(CTX, kind="pd", n=n, start=75, cutoff=1140, trend="ema20_50", void=False, nr=0, stop=stop, stop_tf="h4", rr=rr, hold="eod", keep_unfilled=True, spread=0.30)
    for mode in ("none", "cut"):
        od, tr = run(with_news(raw, mode, 0.30), minstop=5.0)
        d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
        t = lambda x: x.r.mean() / x.r.std(ddof=1) * np.sqrt(len(x)) if len(x) > 2 else 0
        sets = {"B": to_set(*S[("B", mode, False)], "B"), "N": to_set(*S[("N", mode, False)], "N"), "L": to_set(od, tr, "L")}
        Lg = port.simulate(sets, dict(B=0.6, N=0.5, L=0.6)); m = port.metrics(Lg); md = port.metrics(port.split(Lg)[0], "2020-05", "2024-10")
        rows.append(dict(n=n, stop=stop, rr=rr, news=mode, trades=len(tr), all=round(tr.r.sum(), 1), dev=round(d.r.sum(), 1), dev_t=round(t(d), 2), hold=round(h.r.sum(), 1),
                         pf_avg=m["avg_m"], pf_dev=md["avg_m"], pf_dd=m["dd"], pf_minyr=m["min_year"]))
g = pd.DataFrame(rows); g.to_csv(os.path.join(_paths.RESULTS, "neighbours.csv"), index=False)
pd.set_option("display.width", 250)
for mode in ("none", "cut"):
    x = g[g.news == mode]
    print(f"news={mode}: {len(x)} variants | dev>0: {(x.dev > 0).sum()} | dev R median {x.dev.median()} min {x.dev.min()} max {x.dev.max()} | dev t median {x.dev_t.median()} >=2: {(x.dev_t >= 2).sum()} | hold>0: {(x.hold > 0).sum()} median {x.hold.median()}")
    print(f"   low plan with each: avg median {x.pf_avg.median():.2f} min {x.pf_avg.min():.2f} max {x.pf_avg.max():.2f} | dev avg median {x.pf_dev.median():.2f} min {x.pf_dev.min():.2f} | dd median {x.pf_dd.median():.1f} min {x.pf_dd.min():.1f} max {x.pf_dd.max():.1f} | worst year median {x.pf_minyr.median()} min {x.pf_minyr.min()}")
print(g[(g.news == "cut") & (g.rr == 2.0)].pivot(index="n", columns="stop", values="dev").to_string())
print(g[(g.news == "cut") & (g.rr == 2.0)].pivot(index="n", columns="stop", values="hold").to_string())
print(g[(g.n == 20) & (g.stop == 2.0)].to_string(index=False))
