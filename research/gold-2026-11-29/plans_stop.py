import os
import _paths
from base import *
import pickle, itertools, port, fam
from build import with_news, to_set
S = pickle.load(open(os.path.join(_paths.RESULTS, "sets.pkl"), "rb"))
def lset(stop, mode, stress, n=20, rr=2.0):
    sp = 0.45 if stress else 0.30
    raw = fam.level_break(CTX, kind="pd", n=n, start=75, cutoff=1140, trend="ema20_50", void=False, nr=0, stop=stop, stop_tf="h4", rr=rr, hold="eod", keep_unfilled=True, spread=sp)
    return run(with_news(raw, mode, sp), stress=stress, minstop=5.0)
LS = {(stop, mode, stress): lset(stop, mode, stress) for stop in (1.0, 1.5, 2.0) for mode in ("cut", "none") for stress in (False, True)}
pickle.dump(LS, open(os.path.join(_paths.RESULTS, "lsets.pkl"), "wb"))
rows = []
for mode in ("cut", "none"):
    for stop, wl, wb, wn in [(2.0, 0.6, 0.6, 0.5), (1.5, 0.6, 0.6, 0.5), (1.5, 0.5, 0.6, 0.5), (1.5, 0.4, 0.6, 0.5), (1.0, 0.6, 0.6, 0.5), (1.0, 0.5, 0.6, 0.5), (1.0, 0.4, 0.6, 0.5), (1.0, 0.3, 0.6, 0.5),
                            (1.0, 0.5, 0.5, 0.5), (1.0, 0.4, 0.5, 0.4), (1.0, 0.5, 0.75, 0.5), (1.0, 0.0, 0.75, 1.0), (1.0, 0.0, 0.6, 0.5)]:
        out = {}
        for stress in (False, True):
            sets = {"B": to_set(*S[("B", mode, stress)], "B"), "N": to_set(*S[("N", mode, stress)], "N"), "L": to_set(*LS[(stop, mode, stress)], "L")}
            Lg = port.simulate(sets, dict(B=wb, N=wn, L=wl)); d, h = port.split(Lg)
            out[stress] = (port.metrics(Lg), port.metrics(d, "2020-05", "2024-10"), port.metrics(h, "2024-11", "2026-11"), Lg.attrs["refused"])
        ma, md, mh, ref = out[False]; ms, msd, _, _ = out[True]
        rows.append(dict(news=mode, Lstop=stop, B=wb, L=wl, N=wn, avg=ma["avg_m"], dev=md["avg_m"], hold=mh["avg_m"], worst_m=ma["worst_m"], dd=ma["dd"], dev_dd=md["dd"], day=ma["worst_day"],
                         min_yr=ma["min_year"], pos=ma["pos_m"], s_avg=ms["avg_m"], s_dev=msd["avg_m"], s_dd=ms["dd"], s_minyr=ms["min_year"], ref=f"{ref['budget']}/{ref['month']}", yrs=str(list(ma["years"].values()))))
r = pd.DataFrame(rows); pd.set_option("display.width", 330); pd.set_option("display.max_colwidth", 80)
print(r.to_string(index=False)); r.to_csv(os.path.join(_paths.RESULTS, "portfolio2.csv"), index=False)
