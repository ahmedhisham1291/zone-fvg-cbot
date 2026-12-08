# WP49 test record: the first bar after gold's daily break (spec v0.25, rows CL to CN)

## What was wrong, in plain words

Gold has no prices from 17:00 to 18:00 New York time every trading day. The
bot took that missing hour for missing data. At the first bar after the
break (the bar that closes at 18:15 New York) it went to Blocked for up to a
minute. That bar is exactly the bar on which the Overnight and LevelBreak
instances decide, so on a Monday to Thursday evening neither could place an
order, live or in a cTrader backtest. The Free Trial showed it on its first
evening, 7 December 2026.

## What the bot does now

When bars are missing between two live bars, the bot now asks the broker for
its 8 newest bars of that series. If the broker has no bar in between either
(gold's daily break, an early close, a holiday), the market was closed: the
bot writes one line, stays Running and treats the bar like any other bar, so
the two modes decide and place their orders. If the broker does have a bar
the bot never received, or the broker's list cannot be read, the bot blocks
new entries until the next recovery, as before.

A bar that the platform passes twice is still ignored. The log line now ends
with `same=yes`, `same=no` or `same=unknown`. `same=no` means the platform
gave two different bars for one time: report it to the orchestrating session.

**Nothing about entries, exits, risk or the settings files changed.** No
parameter was added and the parameter hashes are the same.

## Automatic evidence (no owner action)

| Item | Requirement | Evidence |
|---|---|---|
| A gap the broker confirms is accepted at once (gold winter, summer and the early close of 26 November 2026; Overnight and LevelBreak place their orders at that bar), the list boundaries, every value of `broker=`, a failed read, H4 and D1, the weekend, a holiday and a reported session read nothing, a missed bar the broker has still blocks, live and restarted bots agree, the five-hour exit after a gap | REC-022 | `build-test` job, tests tagged REC-022 |
| A repeated bar says `same=yes`, `same=no` or `same=unknown` | REC-023 | `build-test` job, tests tagged REC-023 |

## 1. One Free Trial evening (the owner)

Install this build on all three gold instances. Then, on one Monday to
Thursday evening, look in each gold instance's log at the first bar after
the daily break: **23:15 UTC in US winter time, 22:15 UTC in summer time.**

| Check | SessionRange | LevelBreak | Overnight |
|---|---|---|---|
| Date of the evening | | | |
| A line `bar event=no-bars-at-broker timeframe=M15 from=... to=...` at that time (fill in the line) | | | |
| No `DataGap` alert and no `StateChanged` to Blocked at that time (yes / no) | | | |
| A `signal` line for that bar with `skip=none` (not applicable to SessionRange) | n/a | | |
| An order placed at that time (label `LH-`/`LL-` or `ON-` and the date of the trading day) | n/a | | |
| Any `bar event=ignored ... same=` line that evening (fill in the value) | | | |

If the LevelBreak or Overnight instance has no setup that evening (for
example no D1 direction), its `signal` line says why; then repeat on
another evening.

## 2. A cTrader backtest of each of the two modes with this build (the owner)

As `docs/backtest-howto.md` Part 5b, steps 25 and 26, with this build. A
backtest of these two modes made with an earlier build shows almost no
trades and proves nothing.

| Item | LevelBreak | Overnight |
|---|---|---|
| Period (first and last date) | | |
| Bot version and commit | | |
| `hash=` in the `start` line | | |
| Number of `bar event=no-bars-at-broker` lines | | |
| Number of `bar event=gap` lines (expected 0 or close to it) | | |
| Orders placed | | |
| Trades | | |
| Expected from the research | about 250 resting orders and 30 to 40 trades a year | about 200 trades a year |
| Trades per year in this backtest | | |
| Result in R and largest drawdown | | |
| Go / no-go (the owner) | | |
