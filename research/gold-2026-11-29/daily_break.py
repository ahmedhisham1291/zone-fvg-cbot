# Run: python3 -I daily_break.py <folder with ExportBars_XAUUSD_Minute15.csv.gz>
"""Where M15 bars of gold are absent in the owner's FTMO history, in New York time (spec v0.25, rows CL and CM).
A break is a pair of consecutive M15 bars more than 15 minutes apart. The weekend is left out. The regular daily
break has its last bar at 16:45 and its next bar at 18:00 New York time; the bar that closes at 18:15 is the bar on
which Overnight (3.10) and LevelBreak (3.11) decide. Prints counts only, no prices."""
import gzip, sys, collections
import datetime as dt
from zoneinfo import ZoneInfo
D = sys.argv[1]
NY = ZoneInfo("America/New_York"); UTC = dt.timezone.utc
M15 = dt.timedelta(minutes=15)
bars = []
with gzip.open(f"{D}/ExportBars_XAUUSD_Minute15.csv.gz", "rt") as f:
    f.readline()
    for line in f:
        bars.append(dt.datetime.strptime(line.split(",", 1)[0], "%Y-%m-%d %H:%M").replace(tzinfo=UTC))
print("M15 bars", len(bars), "from", bars[0].strftime("%Y-%m-%d"), "to", bars[-1].strftime("%Y-%m-%d"))
def ny(t): return t.astimezone(NY).strftime("%H:%M")
weekend = 0; breaks = []
for a, b in zip(bars, bars[1:]):
    if b - a <= M15: continue
    if a.weekday() == 4 and b.weekday() in (6, 0) and b - a > dt.timedelta(hours=40):
        weekend += 1; continue
    breaks.append((a, b))
print("weekend closures", weekend, "| breaks on trading days", len(breaks))
pattern = collections.Counter((ny(a), ny(b)) for a, b in breaks)
print("\nlast bar before -> first bar after (New York time), the ten most frequent:")
for (x, y), n in pattern.most_common(10): print(f"  {x} -> {y}  {n}")
regular = [(a, b) for a, b in breaks if (ny(a), ny(b)) == ("16:45", "18:00")]
print("\nregular daily break 16:45 -> 18:00:", len(regular), "of", len(breaks))
print("  by weekday of the last bar:", dict(sorted(collections.Counter(a.strftime("%a") for a, _ in regular).items())))
def dst_weeks(a):   # the weeks in which the United States and Europe are on different daylight-saving rules
    return (a.month == 3 and a.day >= 8) or (a.month == 10 and a.day >= 25) or (a.month == 11 and a.day <= 7)
mixed = [(a, b) for a, b in breaks if dst_weeks(a)]
print("  in the weeks around the clock changes:", sum(1 for a, b in mixed if (ny(a), ny(b)) == ("16:45", "18:00")), "of", len(mixed))
# A fixed closed hour 17:00-18:00 New York would leave these: a longer closure that also ends with the 18:00 bar.
longer = [(a, b) for a, b in breaks if ny(b) == "18:00" and ny(a) < "16:45"]
print("\nlonger closures that end with the 18:00 bar (early closes, holidays):", len(longer))
print("  per year:", dict(sorted(collections.Counter(b.year for _, b in longer).items())))
print("  last bar before:", dict(collections.Counter(ny(a) for a, _ in longer).most_common(6)))
other = [(a, b) for a, b in breaks if ny(b) != "18:00"]
print("breaks that do not end with the 18:00 bar:", len(other), "| per year:", dict(sorted(collections.Counter(b.year for _, b in other).items())))
