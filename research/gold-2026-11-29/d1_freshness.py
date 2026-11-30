# Run: python3 -I d1_freshness.py <folder with ExportBars_XAUUSD_Minute15.csv.gz and ExportBars_XAUUSD_Daily.csv.gz>
"""D1 freshness rule R3 for LevelBreak on the owner's FTMO gold bars (spec v0.24 row CJ).
c = close of the last closed D1 bar (open + 24 h); q = the latest c + n x 24 h (n = 0, 1, ...) not after the open
of the evaluation bar. The D1 series is behind when an M15 bar opens at or after c and before q."""
import gzip, sys, bisect, collections
import datetime as dt
from zoneinfo import ZoneInfo
D = sys.argv[1]
NY = ZoneInfo("America/New_York"); UTC = dt.timezone.utc
def load(name):
    out = []
    with gzip.open(f"{D}/{name}", "rt") as f:
        f.readline()
        for line in f:
            out.append(dt.datetime.strptime(line.split(",", 1)[0], "%Y-%m-%d %H:%M").replace(tzinfo=UTC))
    return out
m15 = load("ExportBars_XAUUSD_Minute15.csv.gz"); d1 = load("ExportBars_XAUUSD_Daily.csv.gz")
H24 = dt.timedelta(hours=24); M15 = dt.timedelta(minutes=15)
def trading_date(open_utc):
    return (open_utc.astimezone(NY) + dt.timedelta(hours=7)).date()
days = collections.OrderedDict()
for t in m15:
    td = trading_date(t)
    start = dt.datetime.combine(td - dt.timedelta(days=1), dt.time(18, 15), tzinfo=NY)
    if td not in days and (t + M15).astimezone(NY) >= start:
        days[td] = t
d1_close = [x + H24 for x in d1]
first_ok = m15[0] + dt.timedelta(days=21)
def behind_r3(e, c):
    if e < c: return False
    q = c + ((e - c) // H24) * H24
    j = bisect.bisect_left(m15, c)
    return j < len(m15) and m15[j] < q
def behind_24h(e, c):
    j = bisect.bisect_left(m15, c)
    return (e - m15[j]) >= H24
res = collections.Counter(); bad = []
for td, e in days.items():
    if td.weekday() >= 5 or e < first_ok: continue
    k = bisect.bisect_right(d1_close, e + M15) - 1
    if k < 3: continue
    res["trading days"] += 1
    for name, fn in (("R3", behind_r3), ("24h", behind_24h)):
        if fn(e, d1_close[k]): res[name + ": false alarm with the full series"] += 1; bad.append((name, "false alarm", str(td), str(e), str(d1[k])))
        if not fn(e, d1_close[k - 1]): res[name + ": miss with one bar behind"] += 1; bad.append((name, "miss one behind", str(td), str(e), str(d1[k - 1])))
        if not fn(e, d1_close[k - 2]): res[name + ": miss with two bars behind"] += 1; bad.append((name, "miss two behind", str(td), str(e), str(d1[k - 2])))
for k in sorted(res): print(res[k], k)
for b in bad[:30]: print(b)
# the same with every later bar of the trading day as the evaluation bar (a late start of the day's bars)
late = collections.Counter()
idx = {t: i for i, t in enumerate(m15)}
for td, e in days.items():
    if td.weekday() >= 5 or e < first_ok: continue
    i0 = idx[e]
    for step in (1, 2, 4, 8, 20, 40, 60):
        if i0 + step >= len(m15): continue
        e2 = m15[i0 + step]
        if trading_date(e2) != td: continue
        k = bisect.bisect_right(d1_close, e2 + M15) - 1
        late["cases"] += 1
        if behind_r3(e2, d1_close[k]): late["false alarm"] += 1
        if not behind_r3(e2, d1_close[k - 1]): late["miss one behind"] += 1
print("later evaluation bars of the same trading day:", dict(late))
