# Gold-only search of 29 November 2026

Research only. Nothing here places an order or reads the account. The report is
`REPORT-2026-11-29.md`; the spec change it led to is v0.21 (rows BO to BW, section 3.11).

The price data is not in the repository. The scripts read the owner's FTMO one-minute bars as
`research/ExportBars` writes them, through the library of the first search (`research/search/lib`).

## Running

```bash
export EXPORTBARS_DIR=/path/to/ExportBars      # folder with ExportBars_XAUUSD_*.csv.gz and the info file
export GOLD_CACHE=/path/to/cache               # optional; default research/search/cache
export GOLD_RESULTS=/path/to/results           # optional; default results/ in this folder
cd research/gold-2026-11-29
python3 screen.py            # first pass: 4,318 variants -> all.csv (about two minutes on two cores)
python3 cands.py             # the candidate rules, first-pass rules -> od_*.pkl, tr_*.pkl
python3 news_bounds.py       # the stand-in news calendar -> cal.pkl; bounds of the news rule
python3 build.py             # order sets with the bot's rules -> sets.pkl
python3 plans.py             # the risk plans -> portfolio.csv
python3 plans_stop.py        # LevelBreak stop sizes in the plan -> portfolio2.csv
python3 neighbours.py        # 60 neighbouring LevelBreak settings -> neighbours.csv
python3 neighbours_grid.py   # lookback x stop x target -> neighbours2.csv
python3 figures.py           # the stand-alone figures quoted in the report
python3 fill_hours.py        # profit by fill hour, Friday rule and exit time step by step
python3 challenge_time.py    # 2-Step pass times of the plans
python3 challenge_grid.py    # which plans finish within 12 months -> challenge_grid.csv
python3 challenge_finalists.py
python3 challenge_brake.py   # the same with the drawdown brake -> challenge_brake.csv
python3 lgrid.py             # first pass: 896 day-break settings -> lgrid.csv
python3 placebo.py           # first pass: random-time entries with the same trend filter
```

Python 3 with numpy and pandas; nothing else.

## Third pass: lowering the drawdown (30 November 2026)

Report: `REPORT-2026-11-30-drawdown.md`. It led to spec v0.22 (rows BX to CC). Run after `build.py`:

```bash
python3 dd_features.py            # 21 values per trade, known when its order is placed -> feat_*.pkl
python3 dd_analysis.py cut        # drawdown episodes, loss streaks, development terciles and the holdout
python3 dd_filters.py B           # daily confirmation filters for a rule (B, L or N)
python3 dd_manage.py L cut        # 18 ways of managing an open trade, replayed minute by minute
python3 dd_time_stop.py           # the LevelBreak exit after 2 to 12 hours
python3 dd_describe.py            # the trades the two changes remove or cut short
python3 dd_plans.py               # the plans with the two changes -> portfolio_dd.csv
python3 dd_overlays.py            # brake, loss streaks, monthly limit on the improved rules
python3 dd_funded.py              # the funded-stage plans -> funded_plans.csv
python3 dd_monthly_screen.py      # all screen variants with monthly results -> monthly.npy
python3 dd_diversifiers.py        # diversifiers chosen on development, checked on the holdout
python3 challenge_safe.py         # Challenge plans by deepest dip (rules as built) -> challenge_safe.csv
python3 challenge_safe_finalists.py
python3 dd_challenge.py           # the Challenge with the two changes -> challenge_improved.csv
python3 dd_challenge_finalists.py
python3 dd_monday_cap.py          # Monday's LevelBreak order ending at Monday 00:00 UTC (spec v0.23) -> monday_cap.csv, challenge_monday_cap.csv
```

`dd_sim.py` is the portfolio simulation of `port.py` with a brake factor and the overlays.

## What the files are

| File | Content |
|---|---|
| `_paths.py` | Where data, cache and results are |
| `fam.py` | The rule families added to `research/search/lib/strats.py` for this search |
| `screen.py` | The screen of all variants, development and holdout statistics per variant |
| `cands.py` | The four candidates: B SessionRange, N Overnight, L LevelBreak, Y New York open range |
| `port.py` | Several rules as separate bot instances on one account: daily budget, monthly limit |
| `base.py` | The bot's rules the first pass left out: Friday rule, 16:30 exit, smallest stop |
| `news_bounds.py` | The stand-in calendar of red USD releases, and the news rule's bounds |
| `build.py` | Order sets for no calendar, the bot's news rule, and placing again after the window |
| `plans*.py`, `neighbours*.py`, `figures.py`, `fill_hours.py` | The tables of the report |
| `challenge_*.py` | FTMO 2-Step pass times |
| `d1_freshness.py`, `daily_break.py` | Stand-alone checks on the exported bars, each run with the export folder as its argument: the D1 rule of spec v0.24 row CJ, and where M15 bars of gold are absent (spec v0.25 rows CL and CM). They print counts only |
| `results/*.csv`, `results/all.csv.gz` | The result tables (statistics only, no prices) |

## Two passes

The first pass (`screen.py`, `cands.py`, `lgrid.py`, `placebo.py`) chose the rule. Its figures
left out the bot's Friday rule for resting orders, the news rule and the 16:30 exit. The second
pass (`base.py` onwards) adds them; the report and the spec quote the second pass.
