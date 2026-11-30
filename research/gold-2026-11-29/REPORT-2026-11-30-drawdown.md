# Lowering the drawdown: losing trades, trade management, money management (30 November 2026)

Research only. Nothing here places an order or reads the account. Not financial advice; past
results do not promise future results. Third pass of the gold search; it builds on
`REPORT-2026-11-29.md` and uses the same data, costs, stand-in news calendar and bot rules.

## Result

Two rule changes lower the largest drawdown of the 0.6 / 0.6 / 0.5 plan from 6.9% to about 4.1%
over 6.5 years while the average month stays about the same (+0.83% to +0.88%). Both are insurance
rather than extra edge: they were chosen on the development years, most of their benefit comes from
2021 and 2023, and in strongly trending years they cost a little.

1. **SessionRange, daily confirmation.** Trade only when the last D1 close is on the trend side of
   the fast EMA: above EMA(20) for a buy, below it for a sell (on top of EMA(20) against EMA(50)).
2. **LevelBreak, five-hour exit.** Five hours after the fill, close the position if price is on the
   losing side of its entry.

## How it was done

- Every trade of the three rules got 21 values known when its order is placed (volatility, trend
  strength, distance to recent highs and lows, weekday, the rule's own recent results). For each
  rule and value: mean result by development tercile, then the same cut points on the holdout.
  62 tests, so about three would look significant by luck.
- 18 ways of managing an open trade, replayed minute by minute, for SessionRange and LevelBreak.
- Money-management overlays on the plan: drawdown brake, lower risk after losses, monthly limit.
- All 4,318 variants of the screen as possible diversifiers, with their monthly results.
- In all about 100 ideas. Selection on the development years (to October 2024) only.

## Where the drawdowns came from

Plan 0.6 / 0.6 / 0.5, stand-in calendar: the largest drawdown, 7.3% without the daily budget, ran
from 19 January to 8 August 2023 and was recovered in December 2023: SessionRange −3.3%, LevelBreak
−3.1%, Overnight −0.9%, buys and sells alike. The second, 5.0%, ran from July to November 2020.
Losses do not come in streaks: after a losing trade the next trade of the same rule lost 42% to 49%
of the time, the same as after any trade.

## 1. SessionRange: daily confirmation

The 64 trades (of 206, stand-in calendar) taken when the last D1 close was on the wrong side of
EMA(20) made −5.2R in all, with 24 full stops; the other 142 made +52.2R, +0.37R a trade.

| | As built | With the confirmation |
|---|---|---|
| Trades (a month) | 206 (2.6) | 142 (1.8) |
| Total | +47.0R | +52.2R |
| Largest drawdown | 6.1R | 4.2R |
| Development (t-value) | +17.7R (1.4) | +23.8R (2.3) |
| Holdout | +29.3R | +28.4R |
| Without a calendar: total, drawdown | +60.9R, 7.1R | +61.0R, 5.3R |

By year, as built and with the confirmation: 2020 −0.1 / −2.4, 2021 +6.7 / +13.4, 2022 +10.0 / +8.2,
2023 −2.8 / +0.5, 2024 +3.4 / +2.3, 2025 +18.5 / +16.5, 2026 +11.2 / +13.7. In four of seven years
the removed trades were winners on balance.

In the holdout the removed 25 trades made +0.8R (+0.03R a trade) against +0.38R a trade for the
kept ones, so the rule still separated good from dead trades there, without adding profit.
Related tests gave the same picture (close within 2.5 ATR of the 20-day extreme, RSI on the trade's
side of 50, positive 20-day return); the EMA form was taken because it adds no new number.
For LevelBreak the same test changes nothing (its entries are at the 20-day extreme already); for
Overnight every trend filter lowered the result.

## 2. LevelBreak: five-hour exit

Of 211 trades (stand-in calendar) 87 were on the losing side of their entry five hours after the
fill. As built those 87 made −24.3R, 25 of them at the full stop; closed at five hours −20.3R.

| | As built | With the five-hour exit |
|---|---|---|
| Total | +40.5R | +44.5R |
| Largest drawdown | 8.7R | 3.8R |
| Winners | 58% | 47% |
| Full stops | 36 | 11 |
| Average loss | −0.56R | −0.31R |
| Development (t-value) | +12.6R (1.3) | +19.9R (2.5) |
| Holdout | +28.0R | +24.6R |
| Without a calendar: total, drawdown | +47.6R, 8.0R | +51.6R, 4.5R |

- Of the 87 closed trades, 43 would have ended better if left alone (23 as winners, 18.2R given up)
  and 44 worse (22.2R saved). The trades that made more than 0.5R as built fall from 75.5R to 66.1R.
- By year, as built and with the rule: 2020 +4.2 / +6.3, 2021 +0.8 / +1.1, 2022 −1.6 / +3.1,
  2023 +4.2 / +6.0, 2024 +4.0 / +3.1, 2025 +18.9 / +15.7, 2026 +10.0 / +9.2.
- Three to six hours all roughly halve the drawdown (3.8R to 5.6R); two hours and eight or more
  do not. Five is the middle of that range.
- For SessionRange an exit of this kind is harmful (its stop is half as wide): with four hours
  +45.7R against +61.3R.

## What did not help

- **SessionRange trade management.** Stop to entry at +0.5R, +0.75R or +1R, half off at +0.5R or
  +1R, trailing stops, exits after one, two or four hours, targets of 1.5R, 3R or none, exits at
  12:00 or 14:00 New York: every one lowered the result (to between +23R and +56R from +61R) and
  none lowered the drawdown by more than 0.9R.
- **Lower risk after losses.** Half risk after two losses of a rule: drawdown 4.05% to 3.4%, average
  month +0.88% to +0.81%. A mechanical cut of risk, not an edge, since losses do not cluster.
- **Volatility filter.** SessionRange was poor in development when ATR(D1) stood high in its last
  100 days (−0.14R a trade); in the holdout that tercile made +0.45R a trade.
- **A diversifier.** 51 variants passed on development (positive, not correlated with the plan,
  earning in its worst months); only 15 lowered the holdout drawdown. Two clusters: buying dips to
  the lower H4 band in an uptrend (development +37R to +68R, holdout between −1R and +18R and a
  higher drawdown for the plan), and the New York open hour range (about 0.1R a trade over ten trades a month, in the
  hour of the US releases: too dependent on cost and on fills the bot does not take).
- **Drawdown brake on the plan.** Half risk from 2% below the peak: drawdown 4.05% to 3.3%, average
  month +0.88% to +0.83%. At 3% and 4% almost no effect. Optional; not taken for the funded plan.

## The plans with both changes

Daily budget 2%, monthly limit 2%, stand-in calendar unless said.

| | 0.6 / 0.6 / 0.5 as built | 0.6 / 0.6 / 0.5 with both | 0.7 / 0.7 / 0.5 with both |
|---|---|---|---|
| Average month, 6.5 years | +0.83% | +0.88% | +1.01% |
| Average month, to October 2024 | +0.51% | +0.62% | +0.71% |
| Average month, holdout | +1.54% | +1.44% | +1.66% |
| Worst month | −2.1% | −1.7% | −1.9% |
| Largest drawdown | 6.9% | 4.05% | 4.55% |
| Worst day | −1.4% | −1.2% | −1.4% |
| Worst calendar year | +2.2% | +2.1% | +2.5% |
| Average month, stress costs | +0.69% | +0.75% | +0.86% |
| Largest drawdown, stress costs | 8.0% | 4.9% | 5.55% |
| Without a calendar: average month, drawdown | +0.99%, 6.6% | +1.00%, 4.5% | +1.15%, 5.0% |

Years of 0.6 / 0.6 / 0.5, as built and with both: 2020 +2.2 / +2.1, 2021 +7.2 / +10.2,
2022 +5.6 / +7.3, 2023 +3.1 / +5.8, 2024 +8.6 / +7.4, 2025 +24.9 / +21.8, 2026 +14.2 / +15.2.

## FTMO 2-Step Challenge with both changes

Starts every two weeks from June 2020 to June 2025, static 10% loss limit, targets 10% and 5%.
Risks in the order SessionRange / LevelBreak / Overnight; in brackets the stress costs.

| Plan | Median | Within 12 months | Within 18 | Slowest | Failed | Deepest dip |
|---|---|---|---|---|---|---|
| 1.25 / 0.5 / 1.0, daily budget 2.5%, monthly limit 2%, quarter risk from 4% below the peak (the owner's choice) | 10.7 months (12.9) | 57% (44%) | 73% (60%) | 28 (52) | 0% (0%) | −5.9% (−5.8%) |
| The same plan as built, without the two changes | 12.2 (18.9) | 50% (38%) | 69% (48%) | 28 (59) | 0% (0%) | −6.2% (−7.4%) |
| 1.75 / 0.75 / 1.0, daily budget 3%, half risk from 3% below the peak | 8.4 (10.8) | 76% (57%) | 97% (76%) | 19 (27) | 0% (0%) | −6.8% (−7.7%) |
| 0.6 / 0.6 / 0.5, daily budget 2%, monthly limit 2% | 20.3 (27.3) | 19% (15%) | 42% (37%) | 30 (43) | 0% (0%) | −4.0% (−4.7%) |

Half of the starts of the chosen plan dipped no more than about 2%, and 95% no more than 5.3%.

## Addendum of the same day: the Monday order ends at Monday 00:00 UTC

The independent review of the LevelBreak build (pull request 116) found that the order of the Monday
trading day is placed on Sunday evening, at 18:15 New York, while the news calendar the bot trusts
then ends at Monday 00:00 UTC. The bot cannot know Monday's news windows at that moment. From spec
v0.23 (row CD) no order rests beyond the end of the trusted calendar, so this order lives 45 minutes
in US winter time and 1 hour 45 minutes in summer time instead of about 18 hours. All figures above
were computed with the full life. `dd_monday_cap.py` computes them again with the short life, both
changes applied.

| | Stand-in calendar, full life | Stand-in calendar, short life | No calendar, full life | No calendar, short life |
|---|---|---|---|---|
| LevelBreak trades | 211 | 176 | 256 | 215 |
| LevelBreak total | +44.5R | +39.6R | +51.6R | +46.0R |
| of it development / holdout | +19.9R / +24.6R | +21.1R / +18.5R | +27.4R / +24.2R | +28.1R / +17.9R |
| Trades of the Monday trading day | 47, +12.0R | 12, +7.1R | 53, +12.7R | 12, +7.1R |
| Plan 0.6 / 0.6 / 0.5: average month, largest drawdown | +0.88%, 4.05% | +0.85%, 3.79% | +1.00%, 4.49% | +0.96%, 4.24% |
| Plan 0.7 / 0.7 / 0.5 (funded stage): average month, largest drawdown | +1.01%, 4.55% | +0.97%, 4.24% | +1.15%, 5.02% | +1.10%, 4.72% |
| the same with costs +50% | +0.86%, 5.55% | +0.82%, 5.09% | | |

Funded plan with the short life, stand-in calendar: +0.72% a month in the development years and
+1.49% in the holdout (full life: +0.71% and +1.66%), worst month −1.9%, worst day −1.4%, no losing
calendar year (2020 +3.0, 2021 +11.8, 2022 +9.5, 2023 +6.7, 2024 +6.9, 2025 +20.7, 2026 +17.7).

The Challenge plan of the owner's choice (1.25 / 0.5 / 1.0, daily budget 2.5%, monthly limit 2%,
quarter risk from 4% below the peak), stress costs in brackets:

| Monday order | Median | Within 12 months | Within 18 | Slowest | Failed | Deepest dip |
|---|---|---|---|---|---|---|
| Full life (the table above) | 10.7 months (12.9) | 57% (44%) | 73% (60%) | 28 (52) | 0% (0%) | −5.9% (−5.8%) |
| Ends at Monday 00:00 UTC | 11.2 months (13.4) | 55% (43%) | 73% (63%) | 25 (38) | 0% (0%) | −5.8% (−6.7%) |

What this says. The 35 Monday trades that the short life removes made +4.9R in 6.5 years, about a
tenth of LevelBreak's total, so the plan loses about 0.04 percentage points a month and its largest
drawdown is a little smaller. The 12 trades that remain filled within the first one or two hours
after the Sunday reopening; they made +7.1R, which is too few trades to mean anything, and the
research's fixed spread of 0.30 USD understates the cost at that hour. With stress costs the deepest
dip of the Challenge plan is 6.7% instead of 5.8%: one sequence of trades, not a trend. The full life
comes back only if the bot's news week is changed so that the calendar of Sunday evening holds
Monday's events; that is a news rule of its own and is not built.

## Limits of this work

- Both changes were found and tuned on the same development years they improve. The holdout shows
  that they do little harm in a trending market, not that they will help again.
- About 100 ideas were tried to find two; some of the improvement is luck.
- The news days are a stand-in, and the five-hour exit was simulated on minute bars while the bot
  acts on closed M15 bars.

## Files

`README.md` in this folder lists the scripts of this pass (`dd_*.py`, `challenge_safe*.py`) and how to
run them. `results/` holds the result tables (statistics only).
