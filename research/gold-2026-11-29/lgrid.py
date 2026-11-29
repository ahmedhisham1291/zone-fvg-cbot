import _paths
import os
from cands import *  # noqa: F401,F403
from cands import M1, CTX, MK, MKS, DEFS, HOLD, nyt
rows = []
for n in (5, 10, 15, 20, 30, 40, 55):
    for stop in (1.0, 1.5, 2.0, 3.0):
        for rr in (1.0, 2.0, 3.0, 0.0):
            for start in (75, 600):
                for cut in (1140, 1320):
                    for trend in ("ema20_50", "ema50"):
                        od = fam.level_break(CTX, kind="pd", n=n, start=start, cutoff=cut, trend=trend, void=True, nr=0, stop=stop, stop_tf="h4", rr=rr, hold="eod")
                        tr = MK.run(od); d, h = tr[tr.et < HOLD], tr[tr.et >= HOLD]
                        def s(x):
                            r = x.r.values; eq = np.r_[0, np.cumsum(r)]
                            return len(r), r.mean(), r.mean() / r.std(ddof=1) * np.sqrt(len(r)), r.sum(), (np.maximum.accumulate(eq) - eq).max()
                        rows.append((n, stop, rr, start, cut, trend) + s(d) + s(h) + (d.r[d.et < "2022-08-01"].sum(), d.r[d.et >= "2022-08-01"].sum()))
g = pd.DataFrame(rows, columns=["n","stop","rr","start","cut","trend","dn","davg","dt","dsum","ddd","hn","havg","ht","hsum","hdd","s1","s2"])
g.to_csv(os.path.join(_paths.RESULTS, "lgrid.csv"), index=False)
pd.set_option("display.width", 220)
for col in ("n", "stop", "rr", "start", "cut", "trend"):
    print(g.groupby(col).agg(variants=("dt","size"), dev_t_med=("dt","median"), dev_t_min=("dt","min"), dev_pos=("davg", lambda x: (x>0).mean()), dev_sum_med=("dsum","median"), dev_dd_med=("ddd","median"),
                             both_halves=("s1", lambda x: ((x>0)&(g.loc[x.index,"s2"]>0)).mean()), hold_t_med=("ht","median"), hold_sum_med=("hsum","median")).round(2).to_string()); print()
