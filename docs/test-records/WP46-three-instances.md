# WP46 test record: the three gold instances on the Free Trial (spec v0.21, rows BO to BW)

From spec v0.21 gold runs as three cBot instances on one account and symbol:
SessionRange, LevelBreak and Overnight. Each instance holds its own one
order or position (row BP), while the daily budget, the monthly loss limit,
the kill switch and the FTMO guard count the trades of all three together
(row BQ). The automated tests prove this against a simulated broker. This
record is the check on a real cTrader account: at least ten trading days on
the **FTMO Free Trial**, before any funded or Challenge account (row BW).

You run the three instances with the three files below and write one row
per trading day and instance. This record is the owner's gate; no agent
fills it in.

| Field | Value |
|---|---|
| Period | (fill in: first and last date) |
| Run by | (fill in) |
| Account | FTMO Free Trial |
| Bot version | `ZoneFvgBot 0.1.0`, commit (fill in) |
| Pip size of XAUUSD (adapter start line `pipSize`) | (fill in: 1 or 0.01) |

## The three instances and their `start` lines

Each instance writes a core `start` line when it starts. Check the three
values of your lines against this table and write down what you see.

| Instance | File | `mode=` | `hash=` | Ends with | Seen (fill in) |
|---|---|---|---|---|---|
| SessionRange | `deploy/params/xauusd.cbotset.example` | `mode=SessionRange` | `hash=ce28e5f0` | `brake=off` | |
| LevelBreak | `deploy/params/xauusd-levelbreak.cbotset.example` | `mode=LevelBreak` | `hash=305b6342` | `brake=off` | |
| Overnight | `deploy/params/xauusd-overnight.cbotset.example` | `mode=Overnight` | `hash=caac2d93` | `brake=off` | |

The SessionRange and LevelBreak hashes above are those of the files after WP47 (spec v0.22: `RangeTrendConfirm=true`, `LevelStaleHours=5.0`). Before WP47 they were `1707751a` and `6c676875`; a log line with an old hash means an old build or an old file.

The hashes are those of the files as they are (all day, the four
symbol-dependent values automatic), at a pip of 1 and of 0.01. The profile
part of each line shows the smallest stop of 5 USD: `minStopPips=5` at a pip
of 1, `minStopPips=500` at a pip of 0.01. A different hash means a value of
that instance differs from its file: stop the instance and compare.

## Automatic evidence (no owner action)

| Item | Requirement | Evidence |
|---|---|---|
| The LevelBreak signal: the evaluation bar, the direction, the levels, stop, target, expiry and ids | SIG-044 | `build-test` job, tests tagged SIG-044 |
| The LevelBreak stop order, its checks, the timed exit, the three families, one slot for each instance, recovery, and the three instances over six trading days | EXE-034 | `build-test` job, tests tagged EXE-034 |
| No order beyond the end of the trusted news calendar: the Monday LevelBreak order ends at Monday 00:00 UTC in winter and summer time, every mode's expiry bounded | EXE-036 | `build-test` job, tests tagged EXE-036 |
| The entries per symbol and day counted by family, the account count unchanged | RSK-022 | `build-test` job, tests tagged RSK-022 |
| The six cBot parameters, the risk default 0.6, gold's smallest stop of 5 USD, the nine parameter files and their hashes | PLT-023 | `build-test` job, tests tagged PLT-023 |

## What to read, and where

All lines are in the Log tab of each instance (on the VPS:
`docker compose logs <service>` with the services `xauusd`,
`xauusd-levelbreak` and `xauusd-overnight`).

- **An order was placed or not.** Each instance writes one `signal` line
  for the setup of a trading day: `zone=RH-yyyyMMdd` or `zone=RL-yyyyMMdd`
  (SessionRange, after 03:00 New York), `zone=LH-yyyyMMdd` or
  `zone=LL-yyyyMMdd` (LevelBreak, at 18:15 New York the evening before;
  for Monday on Sunday evening) and `zone=ON-yyyyMMdd` (Overnight, at 18:15
  New York on Monday to Thursday evenings). The date in the id names the
  trading day. `result=taken` means the instance sent the order;
  `result=skipped` shows the reason after `skip=`. A day without a setup
  has no `signal` line for that instance: write "no setup". After a start
  the instance writes the signals of the days before once more, with
  `skip=SignalFromReplay`: these lines are its replay of the history, not
  new decisions; leave them out.
- **`SymbolBusy`.** An instance may show `skip=SymbolBusy` only while an
  order or a position **of its own labels** is open on XAUUSD. For every
  such line, look in the cTrader app at what was open at that time and
  write it down. `SymbolBusy` while only orders or positions of the other
  two instances were open is a failure of this record.
- **An instance touched another's trade.** An instance writes one `action`
  line for every order it cancels and every position it closes, with
  `duty=` (`range-exit`, `level-exit`, `night-exit`, `friday-close`,
  `weekend-close`, `daily-budget`, `monthly-limit`, `protection`, `halt`,
  `emergency`, `range-void`) and `id=` the order or
  position number. Find that number in the cTrader app (History, or the
  open orders and positions) and read its label: it must carry the ids of
  the instance that wrote the line (SessionRange `RH-`/`RL-`, LevelBreak
  `LH-`/`LL-`, Overnight `ON-`). Also read each `report` line (written at a
  start or reconnect): `strangers=[]` must stay empty, and `adopted=`,
  `orders-kept=`, `orders-cancelled=` and `catch-up=` must name only that
  instance's own orders and positions. The one exception is the emergency
  guard, which closes every bot trade of the account; if it fires, stop and
  tell the developer.
- **The daily budget.** The budget is 2% of the initial capital: 2,000 USD
  at 100,000. Two places show it. (1) Every `report` line carries
  `daily-budget=ok used <U> limit 2000`: U is the day's worst case in USD,
  the loss already closed today plus the risk of every open position and
  pending order of the account at its stop, for all three instances
  together. (2) Every order and position of the bot carries its own risk in
  its comment in the cTrader app, as `r=<USD>`. Once a day, at a time when
  the instances have their orders in, add the `r=` values of all open bot
  orders and positions of the account and write the sum down. With the three
  files the sum is at most about 1,700 USD (0.6 + 0.6 + 0.5% of 100,000).
  A `signal` line with `skip=DailyBudgetExceeded` means the budget refused
  an order; its `skip` line shows `measured=` (with the refused order) and
  `limit=2000`. That is the limit working, not a failure: write it down.

## Trading days (at least ten)

One row per trading day and instance. "Order" is the label id of the
`signal` line when `result=taken`, otherwise the skip reason or "no setup".
"Outcome" is: not filled (ended at its time), stopped, target, timed exit,
Friday close, or cancelled (say by what).

| # | Trading day | Instance | Order (id) or skip reason | Filled (yes / no) | Outcome | Another instance's trade touched (yes / no) | Sum of `r=` of all open bot orders and positions, USD | Largest `used` seen in a `daily-budget=` text, USD |
|---|---|---|---|---|---|---|---|---|
| 1 | | SessionRange | | | | | | |
| 1 | | LevelBreak | | | | | | |
| 1 | | Overnight | | | | | | |
| 2 | | SessionRange | | | | | | |
| 2 | | LevelBreak | | | | | | |
| 2 | | Overnight | | | | | | |
| 3 | | SessionRange | | | | | | |
| 3 | | LevelBreak | | | | | | |
| 3 | | Overnight | | | | | | |
| 4 | | SessionRange | | | | | | |
| 4 | | LevelBreak | | | | | | |
| 4 | | Overnight | | | | | | |
| 5 | | SessionRange | | | | | | |
| 5 | | LevelBreak | | | | | | |
| 5 | | Overnight | | | | | | |
| 6 | | SessionRange | | | | | | |
| 6 | | LevelBreak | | | | | | |
| 6 | | Overnight | | | | | | |
| 7 | | SessionRange | | | | | | |
| 7 | | LevelBreak | | | | | | |
| 7 | | Overnight | | | | | | |
| 8 | | SessionRange | | | | | | |
| 8 | | LevelBreak | | | | | | |
| 8 | | Overnight | | | | | | |
| 9 | | SessionRange | | | | | | |
| 9 | | LevelBreak | | | | | | |
| 9 | | Overnight | | | | | | |
| 10 | | SessionRange | | | | | | |
| 10 | | LevelBreak | | | | | | |
| 10 | | Overnight | | | | | | |

## Sunday evenings (the LevelBreak order of the Monday trading day)

From spec v0.24 (WP48, rows CG and CH) a Forex Factory file downloaded on a
Sunday (UTC) that holds an event of the coming week is accepted and covers
Monday, so the LevelBreak order of the Monday trading day keeps its own
expiry, 12:00 New York on Monday (17:00 UTC in US winter time, 16:00 UTC in
summer time), or ends at the start of Monday's first USD news window. Only
when the new week's file has not been accepted by Sunday evening does it end
at Monday 00:00 UTC, 45 minutes after it is placed in US winter time (23:15
UTC), 1 hour 45 minutes in summer time (22:15 UTC) (spec v0.23, rows CD and
CE). For each Sunday evening of the Free Trial write down: whether the
LevelBreak order was placed (the `signal` line with `zone=LH-` or `zone=LL-`
and the Monday's date), its expiry in the cTrader app or, if none was
placed, the `skip=` reason of the `signal` line, or a `level
event=d1-behind` line (row CJ), and the `news` lines of the LevelBreak
instance from 12:00 UTC to Monday 01:00 UTC (an accepted download of the new
week's file says "next week included").

| Sunday (date) | Order placed (id) or `skip=` reason | Expiry in the cTrader app | Expected expiry (12:00 New York, Monday's first window start, or Monday 00:00 UTC without the new file) | `news` lines of that evening |
|---|---|---|---|---|
| | | | | |
| | | | | |

**A restart on a Sunday (row CI, optional).** If the LevelBreak instance is
restarted on a Sunday evening after its Monday order was placed, write down
the `report` line: it should name the order in `weekend-kept=[order ...]`,
and the order should still be in the cTrader app afterwards.

| Sunday (date) | Restart time (UTC) | `weekend-kept=` of the `report` line | Order still there (yes / no) |
|---|---|---|---|
| | | | |

## Things to watch for and write down

| Observation | Seen (fill in: date and what) |
|---|---|
| Two instances held a position at the same time (expected sometimes: LevelBreak with SessionRange or with Overnight) | |
| Three positions open at the same time (not expected: SessionRange and Overnight do not overlap by their hours) | |
| A `skip=SymbolBusy` line of any instance | |
| A `skip=DailyBudgetExceeded` line of any instance | |
| A `skip=SymbolEntryLimitReached` or `skip=AccountEntryLimitReached` line | |
| A LevelBreak order ended early by a news window (`duty=` none: the broker ends it at its expiry) and was not placed again that day | |
| A restart or reconnect of the LevelBreak instance on a Sunday evening between 18:15 New York and 00:00 UTC: the weekend close of recovery cancels the order just placed for Monday **and closes a LevelBreak position that has already filled** (spec v0.23, row CF (1); the `report` line names it under `catch-up=` with `weekend close`), and Monday has no LevelBreak order | |
| A `report` line with `strangers=` not empty | |

## Result

| Measure | Value |
|---|---|
| Trading days recorded | (fill in, at least 10) |
| Orders placed: SessionRange / LevelBreak / Overnight | (fill in) |
| Orders filled: SessionRange / LevelBreak / Overnight | (fill in) |
| Cases of an instance touching another instance's order or position | (fill in, must be 0) |
| `SymbolBusy` skips while only another instance's trade was open | (fill in, must be 0) |
| Largest sum of `r=` of all open bot orders and positions, USD | (fill in, must be at most 2,000) |
| Largest `used` in a `daily-budget=` text, USD | (fill in, must be at most 2,000) |

**Pass** when, over at least ten trading days with the three instances
running: no instance touched another instance's order or position; no entry
was refused as `SymbolBusy` because of a trade of another instance; and the
daily budget never showed more than 2% of the initial capital at risk (no
sum of `r=` and no `used` above 2,000 USD at 100,000). **Fail** otherwise:
stop the three instances while they are flat, send the developer the three
logs, and do not start them on a funded or Challenge account.

This record is one of the gates of row BW. The others stay as they are: the
Free Trial weeks of row AX, the stop-order record
(`docs/test-records/WP26-stop-orders.md`) and the cost gate of the Overnight
instance (`docs/test-records/WP43-overnight-spread.md`).

| Pass / fail | Signed (owner) | Date |
|---|---|---|
| (fill in) | | |
