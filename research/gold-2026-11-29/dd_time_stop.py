import os
import sys
import _paths
from dd_manage import *
pd.set_option("display.width", 250)
for mode in ("none", "cut"):
    od, tr = S[("L", mode, False)]; rows = []
    for hrs in (2, 3, 4, 5, 6, 8, 10, 12):
        for thr in (-0.25, 0.0, 0.25):
            x = line(replay(od, tr, tstop_h=hrs, tstop_r=thr), f"{hrs}h < {thr:+.2f}R"); x.pop("exits"); rows.append(x)
    rows.append({k: v for k, v in line(replay(od, tr), "as built").items() if k != "exits"})
    print(f"--- L time stop [{mode}]"); print(pd.DataFrame(rows).to_string(index=False))
