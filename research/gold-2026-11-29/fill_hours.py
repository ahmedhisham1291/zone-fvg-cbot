import _paths
from base import *
raw = {k: DEFS[k](0.30) for k in "BNL"}
print("orders", {k: len(v) for k, v in raw.items()})
# 1. as tested (first pass) vs faithful steps
for k in "BL":
    od0 = raw[k]
    print(three(MK.run(od0), f"{k} first pass (16:40, no Fri cut)"))
    print(three(run(od0, minstop=8.0)[1], f"{k} first pass, min stop 8"))
    print(three(run(od0, minstop=5.0)[1], f"{k} first pass, min stop 5"))
    print(three(run(faithful(od0, 1410, False), minstop=5.0)[1], f"{k} exit 16:30, min 5"))
    print(three(run(faithful(od0, 1410, True), minstop=5.0)[1], f"{k} exit 16:30, Fri cut, min 5"))
    print(three(run(faithful(od0, 1410, True), minstop=8.0)[1], f"{k} exit 16:30, Fri cut, min 8"))
print(three(MK.run(raw["N"]), "N as in the bot"))
# 2. where the profit comes from: fill time in New York hours
for k in "BL":
    od, tr = run(faithful(raw[k], 1410, True), minstop=5.0)
    hh = ((NYT[tr.ei.values] % 1440) // 60)
    tr = tr.assign(h=hh, dev=tr.et < HOLD)
    g = tr.groupby(["h"]).agg(n=("r", "size"), r=("r", "sum")).round(1)
    gd = tr[tr.dev].groupby("h").r.sum().round(1); gh = tr[~tr.dev].groupby("h").r.sum().round(1)
    g["dev"] = gd; g["hold"] = gh
    print(k, "fills by New York hour:"); print(g.fillna(0).T.to_string())
    late = tr.h.between(8, 11)
    print(k, "fills 08:00-12:00 NY:", int(late.sum()), "trades", round(tr.r[late].sum(), 1), "R of", round(tr.r.sum(), 1),
          "| dev", round(tr.r[late & tr.dev].sum(), 1), "of", round(tr.r[tr.dev].sum(), 1), "| hold", round(tr.r[late & ~tr.dev].sum(), 1), "of", round(tr.r[~tr.dev].sum(), 1))
    wd = (tday(tr.act.values) + 3) % 7
    print(k, "by trading day Mon..Fri:", tr.groupby(wd).r.agg(["size", "sum"]).round(1).T.to_dict())
