import _paths
from base import *
import datetime as dt
raw = {k: DEFS[k](0.30) for k in "BNL"}

def synth_calendar():
    """Rough stand-in for the red USD releases of the Forex Factory calendar (no real history here):
    trading day -> minute since 17:00 NY at which a resting order dies (30 minutes before the release)."""
    cut = {}
    d0, d1 = dt.date(2020, 5, 1), dt.date(2026, 11, 30)
    days = [d0 + dt.timedelta(n) for n in range((d1 - d0).days + 1)]
    bym = {}
    for d in days:
        if d.weekday() < 5: bym.setdefault((d.year, d.month), []).append(d)
    def put(d, hhmm):
        m = (hhmm[0] * 60 + hhmm[1] - 30) + 420            # minutes since 17:00 NY of the previous evening
        k = (d - dt.date(1970, 1, 1)).days
        cut[k] = min(cut.get(k, 10 ** 9), m)
    for (y, mth), bd in bym.items():
        put(bd[0], (10, 0)); put(bd[2], (10, 0))                         # ISM manufacturing, ISM services
        ff = next(d for d in bd if d.weekday() == 4)                    # first Friday: payrolls
        put(ff, (8, 30))
        w = ff - dt.timedelta(2); t = ff - dt.timedelta(3)
        if w.month == mth: put(w, (8, 15))                              # ADP
        if t.month == mth: put(t, (10, 0))                              # JOLTS
        cpi = [d for d in bd if d.day >= 10 and d.weekday() in (1, 2)][:2]
        for d in cpi: put(d, (8, 30))                                   # CPI, PPI
        rs = [d for d in bd if d.day >= 15 and d.weekday() < 3][:1]
        for d in rs: put(d, (8, 30))                                    # retail sales
        put([d for d in bd if d.weekday() == 1][-1], (10, 0))           # CB consumer confidence
        fl = [d for d in bd if d.day >= 21 and d.weekday() < 3][:1]
        for d in fl: put(d, (9, 45))                                    # flash PMIs
        for d in bd:
            if d.weekday() == 3: put(d, (8, 30))                        # weekly claims
    return cut
CAL = synth_calendar()
alld = sorted(CAL); import collections
wd = collections.Counter((k + 3) % 7 for k in alld)
print("synthetic news days per month:", round(len(CAL) / 79, 1), "by weekday Mon..Fri", dict(sorted(wd.items())))
EVERY = {int(k): 900 for k in np.unique(M1["td"])}                      # 08:00 NY every day
THU = {int(k): 900 for k in np.unique(M1["td"]) if (k + 3) % 7 == 3}
res = {}
for k in "BL":
    for name, cut in (("no news rule", None), ("typical calendar", CAL), ("cut 08:00 NY every day", EVERY)):
        od, tr = run(faithful(raw[k], 1410, True, cut), minstop=5.0)
        res[(k, name)] = (od, tr)
        print(three(tr, f"{k} {name}"))
    od, tr = res[(k, "no news rule")]
    h8 = tr[((NYT[tr.ei.values] % 1440) // 60).astype(int) == 8]
    mm = (NYT[h8.ei.values] % 60)
    print(k, "hour-8 fills: n", len(h8), "R", round(h8.r.sum(), 1), "| fill minute 30-44:", int(((mm >= 30) & (mm < 45)).sum()), "R", round(h8.r[(mm >= 30) & (mm < 45)].sum(), 1),
          "| on Thu/Fri:", int((((tday(h8.act.values) + 3) % 7) >= 3).sum()))
import pickle; pickle.dump({"CAL": CAL}, open(os.path.join(_paths.RESULTS, "cal.pkl"), "wb"))
