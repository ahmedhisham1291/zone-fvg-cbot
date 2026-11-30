# WP47 test record: the two drawdown rules on the Free Trial with the Challenge files (spec v0.22, rows BX to CC)

Spec v0.22 adds two rules, both on in the cBot's defaults and in every file:

- **SessionRange daily confirmation** (`RangeTrendConfirm=true`, row BX): the
  Asian-range strategy trades only when yesterday's daily close is on the
  trend side of the 20-day average. A buy needs the close of the last closed
  D1 bar above the D1 EMA(20); a sell needs it below.
- **LevelBreak five-hour exit** (`LevelStaleHours=5.0`, row BY): a
  20-day-break trade that is still on the losing side of its entry five hours
  after the fill is closed at market. A buy is compared by the bid and a sell
  by the ask, at the first M15 bar that closes five hours or more after the
  fill. That is the only check.

The automated tests prove both against a simulated broker. This record is
the check on a real cTrader account: at least ten trading days on the
**FTMO Free Trial with the three Challenge files** of the 2-Step account
(row CC), before the Challenge. It runs in the same weeks as the records
`WP46-three-instances.md`, `WP26-stop-orders.md` and
`WP43-overnight-spread.md`. This record is the owner's gate; no agent fills
it in.

| Field | Value |
|---|---|
| Period | (fill in: first and last date) |
| Run by | (fill in) |
| Account | FTMO Free Trial, size (fill in; 200,000 USD matches the files' `InitialCapital`. With another size, write it here: the limits in USD are those of 200,000) |
| Bot version | `ZoneFvgBot 0.1.0`, commit (fill in) |
| `RiskEpochDate` in the three files | (fill in: the first day of the trial) |

## The three instances and their `start` lines

| Instance (container) | File | `mode=` | `hash=` | Ends with | Seen (fill in) |
|---|---|---|---|---|---|
| SessionRange (`xauusd`) | `deploy/params/xauusd-challenge2step.cbotset.example` | `mode=SessionRange` | `hash=ce28e5f0` | `brake=4/0.25` | |
| LevelBreak (`xauusd-levelbreak`) | `deploy/params/xauusd-levelbreak-challenge2step.cbotset.example` | `mode=LevelBreak` | `hash=305b6342` | `brake=4/0.25` | |
| Overnight (`xauusd-overnight`) | `deploy/params/xauusd-overnight-challenge2step.cbotset.example` | `mode=Overnight` | `hash=caac2d93` | `brake=4/0.25` | |

The hashes are those of the files as they are, at a pip of 1 and of 0.01.
They are the same as those of the Instant files, because risk and account
values are not in the hash. A different hash means a value differs from the
file: stop that instance and compare. (The table of
`WP46-three-instances.md` shows the hashes of v0.21, `1707751a` and
`6c676875`. With the files of v0.22 the SessionRange and LevelBreak
instances show `ce28e5f0` and `305b6342`.)

## Automatic evidence (no owner action)

| Item | Requirement | Evidence |
|---|---|---|
| The daily confirmation: long or short only with the last closed D1 close beyond the fast EMA, equal and the wrong side give no setup, a forming D1 bar does not count, one evaluation per day, refused with `RangeTrendFastEma=0`, the hash | SIG-045 | `build-test` job, tests tagged SIG-045 |
| The five-hour exit: the one-bar window, bid and ask, a gap, a replayed bar, a missing quote, a failed close, the other families, 0 = off, the values allowed, the hash | EXE-035 | `build-test` job, tests tagged EXE-035 |
| The two cBot parameters, the two lines in all thirteen files, the six stage files line by line against their Instant files, the nine gold files through the core with their hashes | PLT-024 | `build-test` job, tests tagged PLT-024 |

## What to read, and where

All lines are in the Log tab of each instance (on the VPS:
`docker compose logs <service>`).

- **SessionRange, each trading day.** After 03:00 New York the instance
  writes one `signal` line with `zone=RH-yyyyMMdd` (buy) or `zone=RL-yyyyMMdd`
  (sell) when the day has a setup: `result=taken` means the order was sent,
  `result=skipped` shows the reason after `skip=`. A day without a setup has
  no such line; a day refused by the confirmation is such a day (no
  direction, so no setup). Write the reason as the log shows it: the `skip=`
  value, or "no setup", and read the D1 chart as below also on those days.
- **SessionRange, the daily close and the EMA(20).** For each day with an
  order, open the XAUUSD **D1** chart in cTrader with an EMA(20) indicator
  (source: close) and read, for the last D1 bar that closed before 03:00 New
  York of that trading day, its close and the EMA(20) value. A buy order
  needs the close above the EMA, a sell order below it.
- **LevelBreak, each position.** The fill time is the entry time of the
  position in cTrader (History or Positions). At the first M15 bar that
  closes five hours or more after it, the instance writes one line
  `action duty=level-stale id=<position> outcome=<...> side=<Buy|Sell>
  entryTime=<UTC> entry=<price> bid=<...>` (a sell: `ask=`). `outcome=` is:
  `Closed` (the position was closed by this rule), `Kept` (at or beyond its
  entry; it keeps its stop, target and 16:30 exit), `CloseFailed` (the broker
  refused the close; an `OrderProblem` alert follows) or `PriceUnusable` (no
  usable bid or ask; nothing closed). No line at all means the bot was not
  running at that bar, or the position had already ended by its stop, its
  target, the Friday close or its timed exit.
- **"In profit at that bar".** For a `Closed` line: a buy was in profit when
  the `bid=` of the line is above `entry=`, a sell when the `ask=` is below
  `entry=`. Write both values.

## SessionRange: trading days (at least ten)

| # | Trading day | Order placed (id) or reason when not (`skip=` value or "no setup") | Side | Last closed D1 close | D1 EMA(20) | Close on the side of the order (yes / no / no order) |
|---|---|---|---|---|---|---|
| 1 | | | | | | |
| 2 | | | | | | |
| 3 | | | | | | |
| 4 | | | | | | |
| 5 | | | | | | |
| 6 | | | | | | |
| 7 | | | | | | |
| 8 | | | | | | |
| 9 | | | | | | |
| 10 | | | | | | |

## LevelBreak: every position of the period

| # | Position id | Side | Entry time (UTC) | Entry price | `level-stale` line seen (yes / no) | `outcome=` | `bid=` or `ask=` of the line | Closed by the rule while in profit at that bar (yes / no) | How the position ended |
|---|---|---|---|---|---|---|---|---|---|
| 1 | | | | | | | | | |
| 2 | | | | | | | | | |
| 3 | | | | | | | | | |
| 4 | | | | | | | | | |
| 5 | | | | | | | | | |

Add rows as needed. A period without any LevelBreak position is possible
(most LevelBreak orders end without a fill); then write "none" and extend
the period until at least one position has been checked by the rule, or
write down why not.

## Pass or fail

**Pass** when both hold over the whole period:

1. No LevelBreak position was closed by the five-hour rule while it was in
   profit at that bar: in the second table every row with `outcome=Closed`
   has "no" in the column "Closed by the rule while in profit at that bar".
2. No SessionRange order was placed on a day whose last closed D1 close was
   on the wrong side of the D1 EMA(20) (or exactly on it): in the first
   table every row with an order has "yes" in the last column.

Any other result is a fail: stop the instance concerned and send the log
lines of that day and the chart values to the developer.

| Result | Pass / fail (fill in) |
|---|---|
| Rule 1 (five-hour exit) | |
| Rule 2 (daily confirmation) | |
| Signed by the owner, date | |
