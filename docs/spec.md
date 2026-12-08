# Zone + FVG cBot: Technical Specification

Version 0.25 · 8 December 2026 (decision of the orchestrating session of 8 December 2026 on a defect that the owner's Free Trial showed on its first evening, 7 December 2026; no owner request and no money decision: a gap between two live bars that the broker's own series confirms is accepted at once, so the first bar after gold's daily break is traded and the Overnight and LevelBreak modes can place their orders, rows CL to CN. v0.24 of 30 November 2026, owner instruction of that day, in Arabic, "do not wait for anything from the Free Trial, you have data for six years anyway": the bot's week begins at the Sunday reopening, so the calendar of the new week is accepted on a Sunday and the Monday order gets its full life back, a start or reconnect on a Sunday leaves the trades of that Sunday alone, and LevelBreak takes its levels only from a D1 series that is up to date, rows CG to CK. v0.23 of the same day, decision of the orchestrating session of 30 November 2026 on the blocking finding of the independent review of WP46, pull request 116; no owner request and no money decision: no order rests beyond the end of the news calendar that was trusted when it was placed, so the LevelBreak order of the Monday trading day ends at Monday 00:00 UTC, rows CD to CF. v0.22 of the same day, owner decision of 30 November 2026, in Arabic, "set up the two changes" and "we will take the 200,000 USD two-step test": a daily confirmation for SessionRange, a five-hour exit for LevelBreak, and parameter files for the two stages of the FTMO 2-Step account, rows BX to CC, section 15.9. v0.21 of 29 November 2026, owner request of that day, in Arabic, "change the bot with the new things and make it with the lowest risk": a fifth entry mode, LevelBreak, for a third gold instance, one trade slot for each instance, gold's smallest stop at 5 USD, and risk 0.6% / 0.6% / 0.5%, rows BO to BW, section 3.11. v0.20 of 27 November 2026, owner decision of that day, "Yup": the account becomes an FTMO Instant account of 100,000 USD, rows BG to BM, section 15.8. v0.19 of the same day, "And add -2% monthly stop as you mentioned before": a monthly loss limit, row BF. v0.18 of the same day, "Sure": a fourth entry mode, Overnight, for a second gold instance, and the drawdown brake off by default, rows AZ to BE. v0.17 of the same day, "Yup do this": SessionRange decides its direction from the D1 EMA(20) against the D1 EMA(50), row AY. v0.16 of the same day: SessionRange on gold becomes the default setup, with a fixed 0.75% risk per trade and a drawdown brake, rows AS to AX. v0.15 of 26 November 2026, owner request of 26 November 2026: an offline backtest lab that runs the bot's own core over about six years of downloaded history in CI, searches entry settings and compares money-management plans against a target of about 1% a month, section 12.5, rows AH to AR; the trading rules do not change. v0.14 of 24 November 2026, v0.13 of the same day, with the owner's request of 24 November 2026: new defaults, so that a backtest needs no manual setting except `LadderEnabled`, and an automatic per-symbol profile for the values that differ between the currency pairs and gold, rows AA to AG. v0.13: the Recovery plan uses eight positions with step columns, starts from 1% of initial capital per losing run and resets after eight losses, section 4.1.1)

## 0. What changed in v0.2

A review of v0.1 found these gaps. Each is fixed in the section shown.

| Gap in v0.1 | Fix in v0.2 | Section |
|---|---|---|
| Bot state lived in memory; restart behaviour was only sketched | Two-layer design: signals are recomputed from price history, trades are read back from the broker. Full recovery procedure | 3.3, 8 |
| "Retry once" on a failed order could create duplicates | Idempotent order placement: always check the broker first, never resend blindly | 5.3 |
| Kill switch needed a remembered equity peak | All risk limits are recalculated from account history at any time | 4.2 |
| No behaviour defined for internet or power loss | Outage scenarios, safe mode, reconnect handling | 8 |
| No news filter | Calendar-based news filter, including for backtests | 6 |
| cTrader cloud recommended for live | Cloud sends no HTTP requests and wipes stored files on restart, so it cannot run the news feed or alerts. A VPS running cTrader CLI is now the primary host | 10 |
| Nothing watches the bot when the server itself is down | External heartbeat monitor and phone alerts | 11 |
| Trading costs not checked per trade | Cost-to-risk cap and spread-aware FVG size | 3.6 |
| No protection against a runaway bug | Circuit breakers and sanity caps | 4.3 |
| Only strategy tests were planned | Code tests, fault-injection tests and a soak test | 12 |
| No plan for detecting a fading edge in live trading | Live edge monitoring with automatic risk reduction | 13.3 |

**Decisions recorded so far (v0.3 and v0.4)**

| Topic | Decision | Section |
|---|---|---|
| Symbols | EURUSD, GBPUSD, USDJPY, AUDUSD; XAUUSD (gold) added on 17 November 2026 | 2 |
| Timeframes | D1 trend, H4 zones, M15 entries | 2, 3 |
| Stop placement | Beyond the whole zone | 3.5 |
| Account limits | 1.5% daily loss stop (2% from v0.12), 8% drawdown kill switch | 4.2 |
| Account | FTMO 2-Step Challenge, Swing type, cTrader, 100,000 USD simulated capital. Already bought, no trade placed yet. From v0.12 (owner decision of 24 November 2026): 200,000 USD | 15 |
| Hosting | Run on your laptop for a few days first (demo account), then move to a rented VPS | 10.2, 10.5 |
| Alerts | Telegram | 11 |
| News calendar | Two free feeds combined (Forex Factory weekly export and ShowMyTrades); Forex Factory history for backtests | 6.2, 6.4, 6.5 |

**Changes in v0.9 (owner decisions of 17 November 2026, after the audits of the adapter and the core)**

| Topic | Decision | Section |
|---|---|---|
| A. Data gaps | A gap that is still in the broker's history after reloading it (for example the early close on 24 and 31 December) is accepted. Recovery fails only on too few bars or stale data | 8.3, 8.4 |
| B. Duties while recovering | Friday close and the FTMO emergency guard run in every connected state, Recovering included | 8.5 |
| C. Halts in backtests | In a backtest a halt (kill switch, emergency guard, error storm, request limit) and the daily budget are only written to the Log as "would halt" or "would block", and the bot keeps trading, so the trade list is complete. The simulation tools apply the limits and FTMO's rules afterwards. Automatic in backtests; live behaviour unchanged | 8.5, 12.1 |
| D. Gold | XAUUSD is a fifth instance with its own spread, stop and volume limits; only USD news blocks it; a gold buy counts as short USD; the gap check uses the symbol's trading sessions (gold's daily break); prices are rounded to the symbol's tick size | 2, 4.3, 5.1, 6.1, 7, 8.3, 13.1 |
| Fixes without a rule change | Old chart drawings removed by name; repeated Log lines limited; refuse to start when RiskEpochDate is after the server time or, in a backtest, the starting balance differs from InitialCapital; no Friday close request while the market is closed (the weekend close does it at the reopen); daily counts of why zones end | 5.5, 9.4, 11 |

**Changes in v0.10 (owner request of 22 November 2026: a breakout entry mode)**

| Topic | Decision | Section |
|---|---|---|
| E. Entry mode | The bot has two entry modes, chosen per instance with `EntryMode`. **Breakout** (new, the default): in the direction of the D1 trend, the first M15 bar that closes beyond the previous day's high or low inside the trading window arms a stop order beyond that bar. **ZoneFvg**: the zone and gap entry of sections 3.2 to 3.5, unchanged. Everything outside section 3 (sizing, limits, news, recovery, FTMO guards, alerts) is the same in both modes | 1, 2, 3, 3.7, 7 |
| F. Stop-entry orders | Breakout entries are stop orders with stop loss, take profit and expiry attached at placement. They are placed, verified, recovered and cancelled by the same rules as limit orders | 5.2, 5.3, 6.1, 8.3 |
| G. Which mode goes live | Both modes are backtested on the same data and costs. A mode may go live only if it passes section 13.1 by itself. The Breakout mode is the simple trend-following benchmark that the ZoneFvg mode has to beat; the Breakout mode itself has no benchmark yet | 12.1, 13.1 |
| H. Order guards (added on 22 November 2026, after the review of the stop-order code) | After an unclear outcome nothing is resent when the broker's history since the signal's confirmation holds a closed trade with the label, or when that history cannot be read. An order whose type does not fit its signal's mode is never sent | 5.2, 5.3 |
| I. Recovery in Breakout mode (added on 22 November 2026, after the review of the wiring) | A D1 series that lacks the bar that closed last does not pass recovery in Breakout mode, because that bar is the reference. The automated fault scenarios 5, 6, 8 and 14 also run in Breakout mode. "Flat" for a deployment or a parameter change means no open position and no pending order of the bot | 8.3, 10.2, 12.3 |
| J. A reference serves one day (added on 22 November 2026, after the review of the guards) | An M15 bar that opens 24 hours or more after the first M15 bar following the reference bar's close is not checked. So a daily series that is one bar behind cannot make the bot trade the range of the day before. A history list with a missing entry counts as no history | 3.7, 5.3, 8.3 |
| K. What goes live (added on 23 November 2026, after the review of the cBot parameters and guides) | The live parameter files carry the chosen mode and the accepted settings, and the hash at start must equal the hash of the accepted run. When ZoneFvg is the chosen mode, Breakout is run once on the holdout as the benchmark input only | 13.1 |
| L. A backtest runs with the defaults (added on 23 November 2026, owner request) | In a backtest an empty `RiskEpochDate` means the backtest's first day, and `NewsEnabled` has no effect while the embedded news history has no events. Live, both stay as before: `RiskEpochDate` must be set and the news filter blocks without a calendar | 7 |
| M. Breakout filters (added on 23 November 2026, owner request after the first backtests) | Breakout trades only when the D1 EMA(50) is on the trade's side of the D1 EMA(200), and only on a breakout confirmed by a bar that closes before 08:00 UTC. Both are cBot settings; 0 and 17:00 switch them off | 3.1, 3.7, 7 |
| N. SessionRange mode (added on 23 November 2026, owner request after the strategy search) | A third entry mode: a stop order at the edge of the Asian-session range (19:00 to 03:00 New York) on the side of the D1 trend, when the range is at least half a daily ATR wide; stop 1.0 x ATR(H4), target 2R, the order ends at 12:00 New York and an open position is closed at 16:30 New York. It was the only rule of the search that held on the years the search had not used, and only on gold. Breakout stays the default. Gold's smallest stop and widest spread are restated in the platform's pip of 1 USD: 8 and 0.4 | 3, 3.6, 3.8, 5.5, 7, 13.1, 14 |
| O. CHoCH entry model (v0.11, owner's answers of 23 November 2026) | In ZoneFvg mode the entry trigger at a touched H4 zone is chosen with `EntryModel`: **Fvg** (sections 3.4 and 3.5, unchanged, the default until the owner switches after a backtest) or **Choch** (new, 3.9): at an H4 demand zone an M15 bar closes above the most recent M15 swing high (the change of character), and a buy limit waits at that broken level for the retest; the stop goes just below the lowest low since the touch; the target is just before the next opposing H4 zone or swing level and the trade is skipped when that gives less than 1:2. Supply zones mirror it. The direction comes from the zone. All day: `SessionStartUtc` 00:00 and `SessionEndUtc` 24:00 are accepted, and the owner's choice for Choch is all day; the Friday and news rules stay. No trailing stop. Values marked "proposal" in 3.9 and 7 were accepted by the owner on 23 November 2026 | 3.3, 3.6, 3.9, 5.1, 5.2, 6.1, 7, 14 |
| Proposed, marked in the plan pull request | Breakout values: entry buffer 0.1 x ATR(M15), stop 1.0 x ATR(H4), target 2R, order life 8 bars. No trailing stop in the baseline (it is the first variant to test). Symbols unchanged; index CFDs are an open question | 3.7, 7, 12.4, 14 |
| FTMO wording | The gap-trading rule is restated as FTMO's page reads on 22 November 2026: two separate situations joined by "or" | 15.2 |

**Changes in v0.12 (owner decisions of 24 November 2026, confirmed in chat)**

| Topic | Decision | Section |
|---|---|---|
| P. Account size | The owner starts with a 200,000 USD FTMO account. `InitialCapital` defaults to 200,000; FTMO's limits are computed from it as before (daily floor: 00:00 CE(S)T balance minus 10,000; overall floor 180,000). Backtests start with 200,000 | 2, 4.1, 4.2, 7, 15 |
| Q. Sizing plan | `SizingPlan` = `Ladder` (default, the behaviour of v0.11 unchanged) or `Recovery` (new, 4.1.1). Recovery: the first trade after a win, or from `RiskEpochDate`, risks `RecoveryFirstRiskUsd` (100 USD); after losses each trade risks (L + RewardRisk x first) / RewardRisk, L being the money lost in the current losing run, so that one 2R win recovers the run plus 2 x first; at most `RecoveryMaxRiskPercent` (1.28%) of balance; a win resets. The owner was told and accepted that continuing at 1.28% fails much more often than restarting (simulation at 40% winners: pass 59%, fail or stop 32% in 500 trades), that a long enough losing run breaks FTMO's 10% limit, and that the 8% kill switch stops trading after about 13 losses in a row. The amount rule of this row is replaced in v0.13 (row Z) | 4.1, 4.1.1, 7, 12.1 |
| R. Daily risk budget | 2% of initial capital (was 1.5%), in both sizing plans. FTMO's 5% and the emergency guard unchanged | 4.2, 7, 15.4 |
| S. Per-trade sanity cap | The check "calculated risk above 0.55% of balance" can be switched with `SanityCapEnabled`, **default off** (the owner's explicit choice after being told that it is the last protection against a sizing bug or bad price data). Its percent stays a parameter, `SanityCapPercent` (0.55), for when it is on. The other sanity checks (volume above `MaxVolumeUnits`, stop or target on the wrong side) always apply | 4.3, 7 |
| T. Unchanged | Kill switch 8%, FTMO emergency guard, the margin check, the circuit breakers and every other limit not named in rows V to X | 4.2, 4.3 |
| U. Simulator | The simulation tools offer `--sizing recovery` with the same rule, and their defaults follow the account: initial capital 200,000, daily budget 2%, open-risk and currency caps off | 12.1 |
| V. Each pair on its own (owner's answer of 24 November 2026: "don't check all other trades; calculate separately per pair; this money management per each pair separately") | The Recovery losing run and amount are computed per symbol: only the closed bot trades of the instance's own symbol count. The Ladder (RSK-013) stays account-wide, as before: the owner's words were given for the Recovery money management | 4.1.1 |
| W. Open-risk and currency caps off | The total open-risk cap (1.5%) and the same-direction currency cap (2) are switched off by default with `OpenRiskCapEnabled` and `CurrencyCapEnabled` (both false); their values stay parameters. Account-wide stay: the 2% daily risk budget (all symbols' open worst case plus today's results), the 8% kill switch and the FTMO emergency guard. The owner accepts that with five independent instances up to 6.4% (5 x 1.28%) could ask to be at risk at once; live the account-wide daily budget refuses every trade that would take the day's worst case beyond 2%, and that keeps a day inside FTMO's 5% | 4.2, 4.3, 7 |
| X. Size cap raised | `MaxVolumeUnits` defaults to 3,000,000 units (30 lots) for the currency pairs and 1,000 ounces for gold (was 500,000 and 200). The margin check is unchanged | 4.1, 4.3, 7, 15.3 |
| Y. Recovery divisor | The divisor stays the instance's `RewardRisk` (2.0) in every mode; a Choch win whose target is beyond 2R returns more than planned, accepted | 4.1.1 |

**Changes in v0.13 (owner decision of 24 November 2026, later the same day)**

| Topic | Decision | Section |
|---|---|---|
| Z. Recovery with step columns | Replaces the amount rule of row Q. A losing run has eight positions with base amounts B1 = F0 and Bk = (B1 + ... + B(k-1) + 2 x F0) / 2, F0 = 1% of initial capital / 49.2578125, so the eight sum to exactly 1% (`RecoveryRunLossPercent` 1.0 replaces `RecoveryFirstRiskUsd`): on 200,000 they are 40.60, 60.90, 91.36, 137.03, 205.55, 308.33, 462.49, 693.74. Each position has a step column (C to J); the risk is Bp x `LadderGrowth` (1.5924) ^ step; a win raises its position's column, never past a column still 0 (the ladder's rule, owner: "yes"); after eight losses in a row all columns go back to 0 and the run starts again at position 1. Per symbol (owner: yes). Kept as a proposal from the earlier plan: at most `RecoveryMaxRiskPercent` (1.28%) of balance per trade, and a raw amount above it freezes the symbol's steps until the reset. The continuation at 1.28% after the 8th loss is dropped. The Ladder plan and every other decision of v0.12 are unchanged | 4.1.1, 7, 12.1 |

**Changes in v0.14 (owner request of 24 November 2026: "make all default inputs you need, I don't want to modify any thing manually except ladder enable/disable"; values decided by the orchestrating session)**

Evidence: two backtests of XAUUSD on the owner's cTrader reported `Symbol.PipSize` 1 (spread 0.30) in one run and 0.01 (spread 0.08) in the other. With a pip of 0.01 the forex default `MaxSpreadPips` 1.5 means 0.015 USD and refused all 52 signals as SpreadTooWide, and `ChochMinStopPips` 3 would mean 0.03 USD. A value in pips is therefore only right for gold when the bot knows the pip size it is given.

| Topic | Decision | Section |
|---|---|---|
| AA. Default entry setup | The cBot defaults to `EntryMode` = ZoneFvg, `EntryModel` = Choch, `ChochUseBias` = true, `SessionStartUtc` 00:00 and `SessionEndUtc` 24:00: the setup the backtests showed best (gold, CHoCH with the trend filter). Breakout, SessionRange and the Fvg model stay selectable and unchanged; they are no longer the defaults. The refusal of `EntryModel` = Choch with another `EntryMode` stays (3.9), so choosing Breakout or SessionRange also needs `EntryModel` = Fvg, and Breakout needs a window that ends before 24:00 (as from v0.11); the refusal names the parameter. The core's own parameter records keep their defaults: the cBot passes every value to the core, so they are not what a run uses | 1, 2, 3.9, 7 |
| AB. Default sizing | `SizingPlan` = Ladder (unchanged) with `LadderEnabled` = **false** by default: every trade risks the fixed `RiskPercent` 0.5% of balance (RSK-001). `LadderEnabled` is the one setting the owner switches; true gives the ladder of RSK-013 as before. Recovery stays opt-in (`SizingPlan` = Recovery). `InitialCapital` 200,000 and the news behaviour are unchanged | 1, 4.1, 7 |
| AC. Automatic symbol profile | `MaxSpreadPips`, `MinStopPips`, `ChochMinStopPips` and `MaxVolumeUnits` default to **0, meaning automatic**. At start the bot picks the symbol's profile and computes the value from it, so it is right whatever pip size the broker reports: **currency pairs** in pips (spread 1.5, stop 12, Choch stop 5, size cap 3,000,000 units), **gold** in US dollars of price converted with `Symbol.PipSize` (spread 0.40 USD, stop 8.00 USD, Choch stop 3.00 USD, size cap 1,000 ounces). With a pip of 1 gold's values are 0.4, 8 and 3 pips; with a pip of 0.01 they are 40, 800 and 300. No other parameter is in pips: the ATR and R multiples scale by themselves (decision D). Section 7.1 | 3.6, 3.9, 4.3, 5.1, 7, 7.1 |
| AD. Values set by hand are checked | A value other than 0 is used as given, but the bot refuses to start (fail closed) when it is clearly inconsistent with the symbol: outside one tenth to ten times the automatic value, compared in price (section 7.1). The Log line names the parameter, the value, the symbol's pip size, the value in price and the automatic value. A currency pair whose pip size is not the standard one, and a symbol without a profile on an automatic value, are refused too | 7.1 |
| AE. Start line and parameter hash | The start line names the profile, the pip size and the effective value of each of the four, marking which are automatic. In the parameter hash an automatic value is written as the profile's value in its own unit, not in pips, so the same settings give the same hash whatever pip size the broker reports (7.1, 13.1). Values set by hand are written as before, so every existing hash stays what it was | 7.1, 13.1 |
| AF. Gold's stress slippage restated in price | The 15 pips of stress slippage and of the live slippage alert for gold (v0.9) were written for a pip of 0.01 USD: they mean 0.15 USD of price | 12.1, 13.3 |
| AG. What is still set by hand | In a backtest: `LadderEnabled` (if wanted) and cTrader's own backtest settings (Starting capital 200,000, period, data). Live, the values that cannot have a default stay in the parameter files: `RiskEpochDate`, the Telegram token and chat id, the heartbeat address and the news feed address (sections 7, 10.2, 11) | 7, 12.1 |

**Changes in v0.15 (owner request of 26 November 2026, verbatim: "We need to minimize these backtests, I need you to collect all needed data and candles info, 15m 4h and daily. For around 6 years. And do your calculations and checks what is the best trading strategy and money management strategy and our bot configurations will fit to give us around 1% monthly"; values marked "proposal" were decided by the orchestrating session's plan and can be reversed by the owner)**

Nothing in this version changes a trading rule, a default, a money decision or the cBot. It adds a research tool that runs in CI.

| Topic | Decision | Section |
|---|---|---|
| AH. Offline backtest lab | A console program (`src/ZoneFvg.Lab`) runs the bot's own `ZoneFvg.Core`, the same code the cBot runs, over downloaded history in GitHub Actions, so that entry settings and sizing plans can be explored without manual cTrader backtests. It drives `BotCore` exactly as the cBot does (closed bars, a one-minute timer, trade events) through a simulated broker. It is not part of the cBot and never places a real order | 12.5 |
| AI. Data | One-minute bid and ask candles of EURUSD, GBPUSD, USDJPY, AUDUSD and XAUUSD from Dukascopy's public datafeed, downloaded by a manually started workflow. Judged period 1 January 2020 to the last complete month; **proposal:** the download starts on 1 March 2019 so the bot's warm-up (about 9.5 months of D1 bars) is complete before 2020. M15, H4 and D1 bars are built from the bid candles with the platform's conventions (M15 on UTC quarter hours; H4 and D1 from 17:00 New York). Checksums are recorded. **Proposal:** the raw and the converted data are kept only in the workflow cache, never committed and never uploaded as an artifact, because the repository is public | 12.5 |
| AJ. Costs | Dukascopy's prices differ slightly from FTMO's feed, so FTMO's costs are modelled, not taken from the data. **Proposals:** commission 30 USD per million USD of notional per side for the currency pairs (about 6.6 USD per EURUSD lot round trip, what the owner's FTMO cTrader backtests charged) and 0.0007% of notional per side for gold; spread = the larger of Dukascopy's spread and a floor (EURUSD 0.3 pip, GBPUSD 0.6, AUDUSD 0.4, USDJPY 0.5, gold 0.30 USD), three times as wide from 16:55 to 18:10 New York; slippage on stop entries and stop losses 0.1 pip (gold 0.05 USD); swap not modelled by default and the report says so. Stress run: spread and commission +50%, slippage +0.5 pip (gold +0.15 USD), as 12.1 step 6 | 12.5 |
| AK. Fills | Fills are resolved inside each M15 bar from the one-minute candles (buys on the ask, sells and exits of buys on the bid). **Proposals, conservative on purpose:** a limit fills at its price, never better; a stop entry or a stop loss gapped through fills at the minute's open plus slippage; when the stop and the target are both touched in one minute the stop is taken; in the minute of the fill only the stop can be hit; pending orders expire at their expiry time before the minute is processed | 12.5 |
| AL. The core is reused exactly | The lab references `ZoneFvg.Core` only, builds `BotParameters` from the same key=value parameter files as `deploy/params` with the cBot's defaults, runs as a backtest (`isBacktest`, halts only logged, trade log lines written, news filter off as in the cBot's backtests while the embedded history is empty, row L) and turns the journal's trade lines into the trade log with the existing extractor. No core change is part of the lab except the two simulator additions of rows AO; any other need for a core change stops the work package | 12.5 |
| AM. Search and selection | A committed grid file lists the settings to try (entry model, `ChochUseBias`, trading window, `ChochWindowBars`, `EntryExpiryBars`, `MinRewardRisk`, `StopBufferAtr`); at most 48 combinations per grid file (hard limit). The choice is made on the development period only (January 2020 to October 2024) by a rule fixed before the sweep (rule LAB-SEL-1, **proposal**, 12.5): eligibility marks, a return-to-drawdown score and a plateau check against the neighbouring settings. One set of settings is chosen for all symbols; a symbol is kept or left out by its development result (**proposal**; per-symbol settings are not tried in v1). This search widens section 7's "Optimise" list at the owner's request; the number of combinations tried is recorded in every report (12.4) | 7, 12.4, 12.5 |
| AN. Holdout | The chosen settings are run once on the holdout (November 2024 to the last complete month) with no further tuning, only after the selection has been committed as a file in the repository. **The holdout is not unused:** the strategy search of 23 November 2026 measured other rules on it, and the owner's cTrader backtests that led to the Choch default (row AA) covered it. The report says so. **Proposal:** months after the first holdout run are reported as a forward segment | 12.1, 12.5, 13.1 |
| AO. Money management | The chosen settings' trade logs are replayed through the simulation tools for fixed risk 0.25, 0.5, 0.75 and 1.0%, the Ladder, Recovery, and a drawdown brake, and through FTMO's 2-Step rules on the 200,000 USD account (targets 10% and 5%, 5% daily, 10% overall, four trading days). The drawdown brake (owner liked the idea) is a **simulator-only** option first: risk per trade is halved while the closed balance is 3% or more below its highest closed balance; it is not a cBot setting. **Proposal:** the brake applies to fixed sizing only in v1. Monthly returns come from one continuous replay of each period | 12.5 |
| AP. Target | The target to report against is about 1% a month. The report states, for development and for holdout, whether any configuration and sizing plan reaches it and at what drawdown and FTMO breach rate; if none does on the holdout it says so in one plain sentence. A target is not a rule: nothing in the bot changes because of it | 12.5 |
| AQ. Workflow | The owner approves one new protected path for this: `.github/workflows/lab.yml`, started by hand (`workflow_dispatch`), plus checks of the lab's own code on pull requests that change it. No secret is used; the job token reads the repository and, only to post a report, writes an issue comment. The existing workflows are not changed | 12.5 |
| AR. What the lab does not replace | The lab explores and chooses. Going live still follows 13.1 and the owner's go / no-go. **Proposal:** before go / no-go 1 the chosen settings are confirmed by one cTrader backtest per symbol on FTMO's data (one run each, not a search); open question 5 of section 14 | 12.5, 13.1, 14 |

**Changes in v0.16 (owner request of 27 November 2026, verbatim: "Lets use this 0.75% please implement it and let's start using it", after the orchestrating session's study of the same day on the owner's exported FTMO bars, May 2020 to November 2026)**

Evidence: on gold the Asian range break with the D1 trend (the rule of 3.8) made 237 trades, 54% winners, +0.29R per trade, profit factor 1.79, +68.3R, largest drawdown 9.2R in the search's simulation; the owner's own cTrader backtest of this mode (row of 2026-11-23 in `docs/architecture.md` section 10) made 188 trades and +53.9R. On EURUSD and GBPUSD the same rule made +1.5R and +2.4R with drawdowns of 24.5R and 15.4R. Fixed risk and the ladder earned the same per unit of drawdown (fixed 0.75%: +0.65% a month, 6.9% largest drawdown; ladder 0.3% capped at 0.5%: +0.33% a month, 3.4%); the owner chose fixed 0.75%. A brake that halves risk while the closed balance is 3% or more below its peak cut the worst month of the combined study from −4.7% to −3.0%.

| Topic | Decision | Section |
|---|---|---|
| AS. Default entry setup | The cBot defaults to `EntryMode` = SessionRange and `EntryModel` = Fvg (the refusal of Choch with another mode stays, 3.9). `SessionStartUtc` 00:00 and `SessionEndUtc` 24:00 stay. ZoneFvg with Choch, ZoneFvg with Fvg and Breakout stay selectable and unchanged. The mode is meant for **gold only** (XAUUSD); the runbook says that no currency-pair instance is started with it | 3.8, 7 |
| AT. Default risk | `RiskPercent` default 0.75 (was 0.5). `LadderEnabled` stays false and `SizingPlan` Ladder, so a default run risks a fixed 0.75% of balance per trade. The ladder and Recovery are unchanged and stay opt-in. Every account limit of 4.2 and 4.3 is unchanged (daily budget 2%, kill switch 8%) | 4.1, 7 |
| AU. Drawdown brake | New, for fixed sizing only (`SizingPlan` = Ladder with `LadderEnabled` = false): while the account balance is `DrawdownBrakePercent` (default 3) percent or more below its peak, the risk of a new trade is `RiskPercent` x `DrawdownBrakeFactor` (default 0.5), so 0.375% by default; below that distance the full `RiskPercent` is used again. The peak is the kill switch's peak (RSK-008): the highest end-of-trade balance since `RiskEpochDate`, starting from the balance at the epoch. Recomputed from broker history for every new trade, nothing remembered. `DrawdownBrakePercent` 0 switches it off. The ladder and Recovery ignore it. Section 4.1 | 4.1, 7 |
| AV. What the brake does not change | The daily budget, the kill switch, the emergency floor, the open-risk and currency caps (when on) and the sanity cap (when on) are checked as before, after the brake. The open-risk sum of a bot position counts, as before, the full sizing-rule risk of balance x `RiskPercent` (conservative). The parameter hash does not contain risk values, so every hash stays what it was | 4.2, 4.3, 13.1 |
| AW. Parameter files | The five files under `deploy/params/` carry `EntryMode=SessionRange`, `EntryModel=Fvg`, `RiskPercent=0.75`, `DrawdownBrakePercent=3.0` and `DrawdownBrakeFactor=0.5`. Only the XAUUSD file is meant to be run; the currency-pair files stay as examples of the format | 7, 10.2 |
| AX. Open question 4 answered, and the way to live | The owner chose SessionRange on gold for use (27 November 2026). It goes live through the gates already written, not around them: the stop-order record of PLT-011 and the live gold spread check (architecture section 10, rows of 2026-11-22 and 2026-11-23) on a demo or FTMO Free Trial account, then the Challenge. **Proposal of the orchestrating session**, the owner's to accept or waive: two to four weeks on the Free Trial with these files before the first trade on the Challenge account. When the Challenge is started stays the owner's decision (15.7) | 13.4, 14, 15.7 |

**Changes in v0.17 (owner request of 27 November 2026, "Yup do this", answering the orchestrating session's proposal of the same day)**

Evidence (the search's simulation on the owner's FTMO gold bars, May 2020 to November 2026, rules of 3.8): with the direction from close against EMA(50), +68.3R, largest drawdown 9.2R, 2020 −7.2R, worst month −5.0R, longest losing run 9; with the direction from EMA(20) against EMA(50), +66.5R, largest drawdown 5.6R, 2020 +0.8R, worst month −3.0R, longest losing run 6; development years +0.48R a month (drawdown 5.6R) against +0.46R (9.2R), holdout +1.67R against +1.80R; with costs +50% +62.2R. The filter was chosen after the holdout had been seen, so the holdout is not clean evidence for it; the forward test is (row AX).

| Topic | Decision | Section |
|---|---|---|
| AY. Direction of SessionRange | New SessionRange parameter `RangeTrendFastEma` (cBot default **20**; 0 = off, the rule of v0.16). With a value above 0 the setup's side comes from the last closed D1 bar: buy when D1 EMA(`RangeTrendFastEma`) is above D1 EMA(`BiasEmaPeriod`, 50), sell when it is below, no setup when they are equal. The close against EMA(50) (3.1) is then not used by this mode. Allowed: 0, or from 2 to `BiasEmaPeriod` − 1. The EMAs are the bot's own D1 EMAs, computed as for 3.1. ZoneFvg, the Choch model and Breakout do not use it. The parameter hash of SessionRange gains the field only when it is not 0, so a configuration with 0 keeps its hash (`3f0f30a3`); the five parameter files carry `RangeTrendFastEma=20` | 3.8, 7 |

**Changes in v0.18 (owner request of 27 November 2026, "Sure", answering the orchestrating session's proposal of the same day: add the overnight long as a second gold strategy and switch the brake off)**

Evidence (the search's simulation on the owner's FTMO gold bars, May 2020 to November 2026; development years to October 2024): a buy at 18:15 New York held to 02:45 New York, Monday to Thursday evenings, stop 1 x ATR(D1): 1,342 trades, +23.0R, largest drawdown 5.4R, +15.6R in development and +7.5R in the holdout. Entered with a buy stop at the ask plus 0.10 USD that lives 60 minutes (the bot has no market order): 1,283 trades, +23.3R, drawdown 4.7R. Selling instead loses (−1.68R a month in development); the same hours in the day (08:00 to 16:30) lose; entries at 19:00 or later lose the effect in the holdout. **The effect depends on cost:** with a spread of 0.50 USD all day the total is +14.3R, with 0.80 USD +1.2R, with 1.20 USD −16.2R. The time rule comes from a published study on another broker's data (mql5 blog post 779464, October 2026); the owner's data confirms it on an overlapping period, so the forward test is the clean evidence. Together with SessionRange (row AY) at 0.75% and Overnight at 1.0%, brake off: +0.92% a month, every calendar year positive (2020 +0.3%, 2023 +3.9%), largest drawdown 6.4%, worst day −1.8%. With the 20/50 direction of row AY the brake lowered the return without lowering the drawdown (SessionRange alone at 1.0%: +0.69% a month and 5.7% with the brake, +0.84% and 5.6% without).

| Topic | Decision | Section |
|---|---|---|
| AZ. Overnight mode | A fourth `EntryMode`, `Overnight`, described in 3.10: a buy of gold after the daily reopening, held to the early morning, closed by a timed exit. Buys only. It runs as a **second XAUUSD instance** beside the SessionRange instance, with its own parameter file. `EntryModel` must be Fvg (the refusal of Choch with another mode stays) | 3.10, 7 |
| BA. Two instances on one symbol | The two instances never hold a position at the same time by their hours (Overnight 18:15 to 02:45 New York; SessionRange from the evaluation at 03:00 to its exit at 16:30). Each instance acts only on orders and positions whose signal id is of its own mode: it does not cancel, close, modify or time-exit the other's, and its one-position rule, recovery and replay are unchanged for its own. **Proposal:** if the bot's one-position-per-symbol check today counts every bot position of the symbol, it stays so (fail closed: an overlap skips an entry, it never doubles risk) | 3.3, 3.10, 5.3, 8.3 |
| BB. Risk of the Overnight instance | Its parameter file sets `RiskPercent` = 1.0 (owner's choice of the plan "Asian 0.75% + overnight 1.0%"). Every account limit applies to both instances together as today: daily budget 2% and kill switch 8% are account-wide | 4.1, 4.2 |
| BC. Brake off by default | The cBot default of `DrawdownBrakePercent` becomes **0** (off) and the five existing parameter files and the new one carry `DrawdownBrakePercent=0.0`. The brake stays available (RSK-019 unchanged); setting 3 switches it on again | 4.1, 7 |
| BD. Cost gate | Before the Overnight instance trades on the Challenge account, the owner's Free Trial weeks must show gold's spread at the Overnight entries; the entries are made only while the spread is within `MaxSpreadPips` (automatic: 0.40 USD), as for every mode (EXE-018), and the journal line of each skipped or taken Overnight entry shows the spread. If most entries are skipped for spread, or the taken ones pay more than about 0.40 USD, the mode is not started on the Challenge | 3.6, 3.10, 13.4 |
| BE. What does not change | SessionRange with the 20/50 direction stays the default `EntryMode` of the cBot; ZoneFvg, Choch and Breakout are unchanged; sizing plans, account limits, the FTMO guard and the news filter are unchanged and apply to the new mode | 3, 4, 6 |

**Changes in v0.19 (owner request of 27 November 2026, verbatim: "And add -2% monthly stop as you mentioned before")**

Evidence (the search's simulation, gold, SessionRange at 0.75% with the 20/50 direction and Overnight at 1.0%, May 2020 to November 2026): without a monthly limit +0.93% a month, worst month −3.1%, largest drawdown 6.0%; with no new entries once the month's closed result reaches −2% of initial capital, +0.91% a month, worst month −2.3%, largest drawdown 6.2%, worst calendar year +0.5%. The worst month can still go below −2%, because positions that are already open are not closed.

| Topic | Decision | Section |
|---|---|---|
| BF. Monthly loss limit | New account limit `MonthlyLossLimitPercent` (cBot default **2**; 0 = off). Let S be the account balance at 00:00 CE(S)T on the first day of the current calendar month (CE(S)T), rebuilt from the current balance and the trades closed since then as RSK-007 does for the day. When S − `Account.Balance` is at least `MonthlyLossLimitPercent` / 100 x `InitialCapital` (equal counts), no new entry is allowed until 00:00 CE(S)T on the first day of the next month, and pending entry orders are cancelled, as for the daily budget. Open positions keep their stop, target and timed exit; the limit never closes a trade. Account-wide: it counts every closed trade of the account, so both gold instances stop together. Nothing is remembered; a restart cannot reset it. The other limits of 4.2 are unchanged | 4.2, 7 |

**Changes in v0.20 (owner decision of 27 November 2026: "No i will buy it funded already", then "You can search for the rules in ftmo" and "Yup" to FTMO Instant 100,000 USD)**

FTMO Instant's rules as read on FTMO's Trading Objectives page on 27 November 2026 (section 15.8): Maximum Daily Loss = balance at 00:00 CE(S)T minus 3% of the initial capital, breached on equity; Maximum Loss = 10% of the initial capital below the highest closed-trade balance (or the initial capital if higher), recalculated in real time, never falling and not reset by a reward withdrawal; Consistency: the best day (closed trades) at most 30% of the total profit since the last reward, a condition for rewards, not a breach; one Instant account at a time, at most 100,000 USD. In the search's simulation the plan (SessionRange 0.75%, Overnight 1.0%, monthly limit 2%) had a worst day of −1.8% and a largest drawdown of 6.2% on closed balance; from a fresh start the 30% consistency condition was met after a median of about 150 days (90th percentile about 450 days).

| Topic | Decision | Section |
|---|---|---|
| BG. Account | FTMO Instant, 100,000 USD (replaces the 2-Step Swing 200,000 USD of v0.12 as the account the bot is set for). The cBot default `InitialCapital` becomes **100,000**. Every percent stays a percent of `InitialCapital` | 1, 7, 15 |
| BH. FTMO limits | cBot defaults `FtmoDailyLossPercent` **3** and `FtmoMaxLossPercent` **10**, and a new `FtmoMaxLossMode`: `Static` (the 2-Step rule as before) or `TrailingBalance` (cBot default, FTMO Instant). Core defaults stay 5, 10 and Static, so every existing decision is unchanged | 4.2, 7, 15.8 |
| BI. Emergency guard on a trailing floor | With `TrailingBalance` the guard's overall condition is equity at or below P − (`FtmoMaxLossPercent` − `FtmoGuardBufferPercent`) / 100 x `InitialCapital`, where P is the larger of `InitialCapital` and the highest end-of-trade balance since `RiskEpochDate` (the kill switch's history). The daily condition is unchanged in form (M − (3 − buffer)%). cBot default `FtmoGuardBufferPercent` becomes **0.5**, so the guard acts at −2.5% for the day and 9.5% below P overall, and does not fire on a day that the 2% daily budget allows. If P cannot be computed the overall condition falls back to the static form from `InitialCapital` (fail closed: it is never looser than the static floor) | 4.2, 15.4, 15.8 |
| BJ. Epoch and withdrawals on Instant | FTMO's floor never resets, so on this account `RiskEpochDate` stays the date the account started; it is not moved after a reward. A withdrawal lowers the balance but not the peak: the kill switch (8% below the peak) and the guard both count it as drawdown, as FTMO does. Runbook rule: withdraw only so much that the balance stays at least about 5% above the kill switch line (peak x 0.92) | 4.2, 15.8 |
| BK. Consistency readout | Information only, no trading effect: once per CE(S)T day and at start the bot writes a journal line with the total closed profit since `RewardPeriodStartDate` (new text parameter, `yyyy-MM-dd`, empty = `RiskEpochDate`; the owner sets it to the date of his last reward), the best CE(S)T day and its profit, their ratio, and whether the 30% condition is met (`ConsistencyMaxPercent`, cBot default 30; 0 switches the line off) | 11, 15.8 |
| BL. Daily budget and kill switch | Unchanged: daily budget 2% (inside FTMO's 3%), kill switch 8% below the peak (inside the 10% trailing floor while the peak is below 125,000), monthly limit 2% | 4.2, 15.4 |
| BM. Files and guides | The parameter files carry `InitialCapital=100000.0`, `FtmoDailyLossPercent=3.0`, `FtmoMaxLossPercent=10.0`, `FtmoMaxLossMode=TrailingBalance`, `FtmoGuardBufferPercent=0.5`, `ConsistencyMaxPercent=30.0` and `RewardPeriodStartDate=` (empty). The backtest guide's starting capital becomes 100,000 | 7, 10.2, 12.1 |
| BN. 2-Step Challenge files (owner request of 27 November 2026, "Yup") | Two more example files for the owner's FTMO 2-Step Challenge, 200,000 USD: `deploy/params/xauusd-challenge2step.cbotset.example` (SessionRange) and `deploy/params/xauusd-overnight-challenge2step.cbotset.example` (Overnight). They equal the corresponding Instant files except `InitialCapital=200000.0`, `FtmoDailyLossPercent=5.0`, `FtmoMaxLossMode=Static`, `FtmoGuardBufferPercent=1.0`, `RiskPercent=1.25` in both and `MonthlyLossLimitPercent=0.0` in both. Evidence (search's simulation, starts every two weeks June 2020 to June 2025): 1.25% on both strategies without the monthly limit passed both phases in every start, median about 11.5 months; 1.5% failed 4%, 2.0% failed 9%. After passing, the owner returns to the funded settings | 7, 10.2, 15 |

**Changes in v0.21 (owner request of 29 November 2026, verbatim: "عدل البوت ب الحاجات الجديده وخليها ب ااقل ريسك ووريلي ااقدر اخلص التحدي خطوتين في وقت قد ايه", in English: change the bot with the new things, make it with the lowest risk, and show me how long the two-step Challenge takes. It answers the orchestrating session's proposal of the same day: a third gold strategy, one trade for each instance, gold's smallest stop at 5 USD, and the gentler of two risk plans)**

Evidence (`research/gold-2026-11-29/REPORT-2026-11-29.md`; the owner's FTMO gold minute bars, 6 May 2020 to 22 November 2026, development years to October 2024; the bot's Friday rule for resting orders, the 16:30 exit and a smallest stop of 5 USD applied). A screen of 4,318 rule variants in 17 families: breaks of the high or low of several days were the family most often profitable in development (62% of 622 variants); 26 of 3,950 variants had a t-value of 2.5 or more, about what luck gives for so many tries. LevelBreak alone (3.11): without a news calendar, as a cTrader backtest runs today, 256 trades, 57% winners, +47.5R, largest drawdown 8.0R, +20.0R in development and +27.5R in the holdout; with the orders ended 30 minutes before the usual red USD releases (a stand-in calendar: the repository has no news history yet, 6.4), 211 trades, +40.4R, drawdown 8.7R, +12.5R in development (t-value 1.3) and +27.9R in the holdout, buys +36.1R and sells +4.3R, +37.5R with costs +50%; all 60 neighbouring settings were profitable in both periods. SessionRange with the same rules: +60.9R without a calendar and +47.0R with the stand-in calendar; with a smallest stop of 8 USD instead of 5 it loses 19 trades of 2021 to 2024 that made +8.5R. Plans with the daily budget of 2% and the monthly limit of 2%, stand-in calendar: SessionRange 0.75% + Overnight 1.0% (v0.20) +0.73% a month (+0.53% in development), largest drawdown 7.2%, worst day −1.8%, worst calendar year −0.1%; SessionRange 0.6% + LevelBreak 0.6% + Overnight 0.5%: +0.83% a month (+0.51% in development), largest drawdown 6.9%, worst day −1.4%, every calendar year positive (worst +2.2%), and +0.69% a month with 8.0% at costs +50%. Without a calendar the two plans make +0.86% and +0.99% a month. **The first figures given to the owner on 29 November (0.91% and 1.07% a month, drawdowns 6.1% and 5.3%) left out the Friday rule, the news rule and the 16:30 exit; the figures here replace them, and the owner was told the same day.** LevelBreak was picked from thousands of tries and its development evidence is weak; the Free Trial weeks of row AX are the clean test. The target of about 1% a month is not reached at this risk.

| Topic | Decision | Section |
|---|---|---|
| BO. LevelBreak mode | A fifth `EntryMode`, `LevelBreak`, described in 3.11: a stop order at the highest high (D1 uptrend) or the lowest low (D1 downtrend) of the last 20 closed D1 bars, placed after the daily reopening and alive to 12:00 New York, stop 2 x ATR(H4), target 2R, closed at 16:30 New York. It runs as a **third XAUUSD instance** beside the SessionRange and the Overnight instance, with its own parameter file. `EntryModel` must be Fvg (the refusal of Choch with another mode stays) | 3.11, 7 |
| BP. One trade slot for each instance | The check "no existing bot position or pending order on the symbol" (5.1) counts only the instance's own trades. The bot trades of a symbol fall into three families by the signal id in their label: LevelBreak ids (`LH-`, `LL-`), Overnight ids (`ON-`), and every other bot trade (a label that cannot be read counts as other). A LevelBreak instance owns the first family, an Overnight instance the second, an instance of any other mode the third. So the three gold instances can each hold one order or position at the same time, and two instances of the same mode still share one slot. This replaces the proposal of row BA that an overlap skips the later entry. Every action of an instance (cancel, close, modify, timed exit, recovery, replay) is limited to its own family, as row BA set for two families | 3.3, 5.1, 5.3, 8.3 |
| BQ. What stays account-wide | The daily risk budget, the monthly loss limit, the kill switch, the emergency guard and the breaker "entries per account per day" count every bot trade of the account as before, and the emergency close is not limited to a family. With the files of row BU the three instances can be at risk together with at most 1.7% of initial capital (0.6 + 0.6 + 0.5), inside the 2% daily budget, which is checked before every order with every open position and pending order of the account counted (RSK-006). By their hours the SessionRange and the Overnight instance are never in a trade together, so at most two positions are open at once | 4.2, 4.3 |
| BR. Entries per symbol per day | The breaker "entries per symbol per day" (2) counts the instance's own family (row BP); "entries per account per day" (6) is unchanged. Reason: three instances give up to three entries on gold in one CE(S)T day, and up to five in the weeks in which the United States and Europe are on different daylight-saving time, when the next trading day's orders are placed at 23:15 CE(S)T. One instance still stops after two entries of its own in a day | 4.3 |
| BS. Gold's smallest stop | The automatic `MinStopPips` of gold becomes **5.00 USD** of price (8.00 until v0.20); a value set by hand must lie from 0.50 to 50 USD. Reason: the SessionRange stop is 1 x ATR(H4) plus the spread, which was between 5.56 and 8 USD for 19 trades of 2021 to 2024 (evidence above); with 5 USD no trade of the research is skipped. The cost check of 3.6 (10% of the stop distance) is unchanged and still bounds a small stop. The parameter hash of a gold configuration with an automatic `MinStopPips` changes, because its text carries the profile's value; no other hash changes | 3.6, 7.1 |
| BT. Risk: the lowest of the two plans | `RiskPercent` 0.6 for SessionRange (the cBot default, 0.75 until v0.20), 0.6 for LevelBreak and 0.5 for Overnight (1.0 until v0.20), each in its parameter file. Sizing stays the fixed risk (`LadderEnabled` false, brake off). The daily budget (2%), the monthly limit (2%), the kill switch (8%) and the FTMO guard values are unchanged | 4.1, 7 |
| BU. Files | `deploy/params/xauusd.cbotset.example` (SessionRange, 0.6), `xauusd-overnight.cbotset.example` (0.5) and a new `xauusd-levelbreak.cbotset.example` (`EntryMode=LevelBreak`, 0.6); every file under `deploy/params/` gains the six Level lines, and the four currency-pair example files follow the cBot default (0.6). **The two 2-Step Challenge files of row BN keep every value (1.25% among them) and gain only the Level lines; no LevelBreak Challenge file is made in this version.** At the lowest risk the simulation needs a median of 23 months for both phases (7 to 43), and the owner answered on 29 November that the Challenge has to be finished in less than a year, so the Challenge plan is a separate owner decision with its own files | 7, 10.2, 15 |
| BV. News and Friday | A LevelBreak order follows the rules of every order: it ends before a news window (6.1) and, on a Friday, at `FridayNoEntryUtc`. An order that a news window ends is not placed again that day, in this mode as in SessionRange. **Proposal for a later version, not built:** placing the day's order again after the window when price has not reached its level. On the stand-in calendar that would have kept about 13R of the 14R the news rule costs SessionRange and changed nothing for LevelBreak; it needs real calendar history (6.4) before it is decided | 3.8, 3.11, 6.1 |
| BW. Gates | Unchanged: the three instances go to a funded or Challenge account only after the Free Trial weeks of row AX, the stop-order record of PLT-011 and the cost gate of row BD. The owner's backtests of 12.1 run one instance at a time; they have no news history, so they show the "without a calendar" figures | 12.1, 13.4 |

**Changes in v0.22 (owner request of 29 November 2026, verbatim: "يا ريت تحاول تلاقي استراتيجيه تداول او اداره راس مال او تحلل الصفقات الخسرانه وتشوف طريقه نتجنبها بيها علشان نقلل drawdown", in English: try to find a trading strategy or money management, or analyse the losing trades and find a way to avoid them, to reduce the drawdown. Owner decisions of 30 November 2026 on the result, verbatim: "ظبط التعديلين انا شايف النتايج كويسه جدا" (set up the two changes, the results look very good), "وخلينا زي ماحنا في الامان وااقل ريسك" (and let us stay as we are, on the safe side and the lowest risk), "هناخد اختبار ٢٠٠ الف دولار خطوتين وعايزين نعديه ب امان وااقل ريسك" (we will take the 200,000 USD two-step test and want to pass it safely with the lowest risk) and "بعد ما نعدي الاختبار محتاج حدود ١٪ ربح شهري" (after we pass the test I need about 1% profit a month). On the Challenge plan the owner had answered on 29 November: "خلينا في ٦٪" (let us stay at 6%))**

Evidence (`research/gold-2026-11-29/REPORT-2026-11-30-drawdown.md`; same data, costs, stand-in news calendar and bot rules as v0.21; about 100 ideas tried, chosen on the development years only). SessionRange: the 64 trades of 206 taken when the last D1 close was on the wrong side of EMA(20) made −5.2R with 24 full stops, the other 142 made +52.2R; with the confirmation the largest drawdown is 4.2R against 6.1R, development +23.8R (t-value 2.3) against +17.7R (1.4), holdout +28.4R against +29.3R. LevelBreak: 87 of 211 trades were on the losing side of their entry five hours after the fill and made −24.3R as built, −20.3R when closed there; with the exit the total is +44.5R against +40.5R, the largest drawdown 3.8R against 8.7R, full stops 11 against 36, winners 47% against 58%, development +19.9R (t-value 2.5) against +12.6R, holdout +24.6R against +28.0R. The plan 0.6% / 0.6% / 0.5% with both changes: +0.88% a month (+0.83% as built), +0.62% in development (+0.51%), +1.44% in the holdout (+1.54%), largest drawdown 4.05% (6.9%), worst month −1.7% (−2.1%), worst day −1.2% (−1.4%), and 4.9% (8.0%) with costs +50%. What did not help: every change of SessionRange's trade management, lower risk after losses (losses do not come in streaks), a volatility filter, and every diversifier of the 4,318-variant screen. **Both changes are insurance, not extra edge:** they were chosen on the years they improve, most of the benefit comes from 2021 and 2023, in the holdout the confirmation was neutral and the five-hour exit cost LevelBreak about 12% of its result, and in 2025 the plan made 21.8% with them against 24.9% without. The owner was shown these costs before deciding.

| Topic | Decision | Section |
|---|---|---|
| BX. SessionRange daily confirmation | New `RangeTrendConfirm` (cBot default true). With it a long setup also needs the last closed D1 close above D1 EMA(`RangeTrendFastEma`), a short setup below it; a close equal to the EMA gives no setup. It works with the two-EMA direction of row AY only: with `RangeTrendFastEma` 0 a true value is refused at start. Nothing else of 3.8 changes; LevelBreak and Overnight do not get it (the search found no effect or a worse result) | 3.8, 7 |
| BY. LevelBreak five-hour exit | New `LevelStaleHours` (cBot default 5; 0 = off). At the first closed M15 bar whose close time is at or after the position's entry time plus `LevelStaleHours`, an open LevelBreak position on the losing side of its entry (bid below the entry price for a buy, ask above it for a sell) is closed at market. It is checked at that one bar only: a position at or beyond its entry stays and is not checked again. The stop, the target, the timed exit and the Friday close are unchanged | 3.11, 7 |
| BZ. The account: FTMO 2-Step, 200,000 USD | The owner will take the 2-Step Challenge and keep the account after it. Two stages, each with three parameter files (15.9): the Challenge (both phases) and the funded account. **The cBot's own defaults and the Instant files stay as v0.20 and v0.21 set them**; they are the fall-back, not the plan. With defaults on a 200,000 USD 2-Step account every limit is tighter than FTMO's, never looser | 15.9 |
| CA. Challenge stage: the "6%" plan | Files `xauusd-challenge2step`, `xauusd-levelbreak-challenge2step` (new) and `xauusd-overnight-challenge2step` (`.cbotset.example`): `RiskPercent` 1.25 SessionRange, 0.5 LevelBreak, 1.0 Overnight (1.25 before); `DailyLossLimitPercent` 2.5; `MonthlyLossLimitPercent` 2.0; `DrawdownBrakePercent` 4.0 and `DrawdownBrakeFactor` 0.25 (a quarter of the risk while the balance is 4% or more below its peak); `InitialCapital` 200000, `FtmoDailyLossPercent` 5.0, `FtmoMaxLossMode` Static, `FtmoGuardBufferPercent` 1.0 as row BN. This replaces the risk values of row BN. Evidence (stand-in calendar, both changes, starts every two weeks June 2020 to June 2025): every start passed both phases, median 10.7 months, 57% within 12 months and 73% within 18, slowest 28, deepest dip −5.9% of the starting balance (half of the starts dipped no more than about 2%); with costs +50% 12.9 months, 44% within 12, deepest dip −5.8%. **Less than a year is not certain with any setting.** The faster plan of the research (1.75 / 0.75 / 1.0: 8.4 months, deepest dip −6.8%) was offered and not taken: the owner stays on the safer side | 7, 10.2, 15.9 |
| CB. Funded stage: about 1% a month | New files `xauusd-funded2step`, `xauusd-levelbreak-funded2step` and `xauusd-overnight-funded2step` (`.cbotset.example`): `RiskPercent` 0.7 SessionRange, 0.7 LevelBreak, 0.5 Overnight; daily budget 2%, monthly limit 2%, brake off, kill switch 8%; the account values of row CA. Evidence (stand-in calendar, both changes): +1.01% a month over 6.5 years, +0.71% in the development years and +1.66% in the holdout, largest drawdown 4.55%, worst month −1.9%, worst day −1.4%, no losing calendar year; with costs +50% +0.86% a month and 5.55%. **About 1% a month is the average of 6.5 years, not a promise for any month or year.** The values were proposed by the orchestrating session to meet the owner's target and can be changed by him at any time | 4.1, 7, 15.9 |
| CC. Gates | Unchanged (row BW): the Free Trial weeks with the three instances and the Challenge files come before the Challenge. After the second phase is passed the owner loads the three funded files and sets `RiskEpochDate` to the day the funded account starts | 12, 13.4 |

**Changes in v0.23 (decision of the orchestrating session of 30 November 2026, under the owner decision of 22 November 2026 in `AGENTS.md`, "Who merges". It answers the one blocking finding of the independent review of WP46, pull request 116, head `4b8bdeb`. No owner request stands behind it, no money decision is changed, and the owner can reverse it)**

The finding. The LevelBreak order of the Monday trading day is decided on Sunday evening at 18:15 New York, which is 22:15 UTC in US summer time and 23:15 UTC in winter time, and it would rest until 12:00 New York on Monday. The news calendar that the bot trusts on a Sunday evening ends at Monday 00:00 UTC: a download is accepted for the bot's news week, Monday 00:00 UTC to the next Monday 00:00 UTC, and the Forex Factory file of the new week is accepted on a Sunday only when it happens to hold an event before Monday 00:00 UTC, and even then covers only to that time (6.2). The rule of 6.1 shortens an order to the next window it knows. On a Sunday evening it knows no Monday window, so the order could rest through a red USD release on Monday morning, against 6.1 and row BV. Of the three gold instances only LevelBreak has an order alive across Monday 00:00 UTC, and it has one every week. The review confirmed SIG-044, RSK-022 and PLT-023 and found nothing else that blocks.

Evidence for the cost (`research/gold-2026-11-29/REPORT-2026-11-30-drawdown.md`, addendum; script `dd_monday_cap.py`; same data, costs and stand-in calendar as v0.22, both changes of v0.22 applied). LevelBreak alone: 176 trades instead of 211 and +39.6R instead of +44.5R (development +21.1R against +19.9R, holdout +18.5R against +24.6R). The 35 trades of the Monday trading day that fall away made +4.9R in 6.5 years. 12 Monday trades remain, filled in the first one or two hours after the Sunday reopening; they made +7.1R, too few trades to mean anything, and the research's fixed spread understates the cost at that hour. Without a calendar: 215 trades instead of 256, +46.0R instead of +51.6R.

| Topic | Decision | Section |
|---|---|---|
| CD. No order beyond the calendar's coverage | When an order is placed, its expiry is the earliest of three times: the normal expiry, the start of the next news window, and **the end of the coverage of the news calendar that is trusted at that moment**. Beyond that end the bot does not know the news windows, so no order may rest there (fail closed). With under 15 minutes of life the signal is skipped, as before. The rule holds for every order of every mode. With the news filter off (`NewsEnabled` false), and in a backtest without a news history, nothing is shortened. Nothing else of the news rules changes: what is downloaded, what a download must hold to be accepted, the news week, the cache, how long data is trusted, and when the calendar is unavailable | 6.1, 6.2 |
| CE. What it means for LevelBreak and for the plans | The order of the Monday trading day ends at Monday 00:00 UTC: 45 minutes after it is placed in US winter time, 1 hour 45 minutes in summer time. It is not placed again that day (row BV). The orders of the other four trading days, and every SessionRange and Overnight order, are untouched: their life ends inside the week the calendar covers. A cTrader backtest has no news history and shows the Monday order with its full life (row BW). **The figures of rows CA and CB assumed the full life. With the short life (stand-in calendar, both changes):** funded stage, 0.7 / 0.7 / 0.5: +0.97% a month over 6.5 years (+1.01% with the full life), +0.72% in the development years and +1.49% in the holdout, largest drawdown 4.24% (4.55%), worst month −1.9%, worst day −1.4%, no losing calendar year; with costs +50% +0.82% a month and 5.09%. Challenge stage, 1.25 / 0.5 / 1.0: every start passed both phases, median 11.2 months (10.7), 55% within 12 months (57%) and 73% within 18, slowest 25, deepest dip −5.8% of the starting balance; with costs +50% 13.4 months, 43% within 12, deepest dip −6.7% (−5.8% with the full life). cBot defaults, 0.6 / 0.6 / 0.5: +0.85% a month (+0.88%), largest drawdown 3.79% (4.05%). The risk values, the limits and the files of rows BT, CA and CB do not change | 3.11, 15.9 |
| CF. Known limits, accepted for now | Answers to the review's other questions; each is written into the runbook and the Free Trial record. (1) **A start or a reconnect on a Sunday (UTC).** The weekend rule of recovery (8.3; decision of 16 November 2026) still treats it as before the weekly reopening: it cancels the pending Monday order of the LevelBreak instance and closes a LevelBreak position that has already filled. Accepted: it lowers exposure and adds none. (2) **A D1 history that is one bar behind at the evaluation**, possible after a restart just before 18:15 New York: the levels are then those of the 20 bars before, and an order can stand at the older level, with the normal size and stop. Accepted for the Free Trial; the stale-data limit of 8.3 does not catch it at that hour. (3) **Overnight and LevelBreak decide at the same M15 bar** on Monday to Thursday evenings, in separate processes, so both can pass the daily budget check before either order is visible to the other. The excess is at most the two orders' risk, and the budget duty cancels pending entries at the next timer or bar. Accepted, as simultaneous entries of independent instances were accepted for the ladder on 16 November 2026: coordination between instances is not worth its complexity, and FTMO's own daily limit is far away. (4) **Proposal for a later work package, not built:** the week begins at the Sunday reopening: for recovery (1), with a freshness rule for the D1 bar of LevelBreak (2), and for the news week, so that the calendar of Sunday evening holds Monday's events and the Monday order gets its full life back (about +0.04 percentage points a month in the simulation). It is planned before the Challenge starts; when to start the Challenge stays the owner's decision (row CC) | 3.11, 4.2, 6.2, 8.3 |

**Changes in v0.24 (owner instruction of 30 November 2026, verbatim: "متستناش حاجه من free trial انت كده كده عندك داتا ل ٦ سنوات", in English: do not wait for anything from the Free Trial, you have data for six years anyway. It answers the orchestrating session's report of the same day that the full life of the Monday order would wait for a few Sundays of Free Trial data. The design below is the orchestrating session's, under the owner decision of 22 November 2026; no money decision is changed)**

What the Free Trial was to show, and why it is not needed. The open point was not prices. It was at what time Forex Factory replaces its weekly file with the file of the new week. The owner's six years of bars cannot show that, and his logs do not either: they are all backtests. A post in the Forex Factory forum says that the new files are put in place on Sunday at 00:00:01 New York time (references; a user's statement, and the page could not be opened from here, so it is not verified). The owner's sample file of 8 to 14 November 2026 runs from Sunday to Saturday with New York offsets, which fits it. **The rule of row CG does not depend on that time.** When the new file is there on Sunday evening the bot knows Monday's news windows. When it is not, row CD still ends the order at Monday 00:00 UTC. So the rule is safe either way and is built now.

Evidence for the effect. The simulation behind v0.22 already is the case "Monday's windows are known on Sunday evening": the stand-in calendar with the Monday order's full life. Its figures are those of rows CA and CB. The figures of row CE become the fallback for a Sunday on which the new file is not there.

| Topic | Decision | Section |
|---|---|---|
| CG. The new week's calendar on a Sunday | A Forex Factory download made on a Sunday (UTC) that holds at least one event of the next news week, the week that starts at the coming Monday 00:00 UTC, is accepted, with or without an event in the ending week. It covers from 00:00 UTC of that Sunday to the end of the next news week. Every other download is judged as before and covers the current news week only. The guard against an old or a wrong file stays: on a Sunday a file with no event in the ending week and none in the next week is rejected, on every other day a file with no event in the current week. Nothing else of 6.2 and 6.3 changes: the refresh times, the cache, the 48 hours of trust, the fail-safe | 6.2 |
| CH. The Monday order | With row CG the calendar trusted on Sunday evening reaches to the Monday after next. The LevelBreak order of the Monday trading day then keeps its own expiry, 12:00 New York on Monday, or ends at the start of Monday's first news window, as the order of every other day does. When the new file has not been accepted by Sunday evening (Forex Factory late or not reachable), row CD ends the order at Monday 00:00 UTC as in v0.23. With the new file there is also no time without a calendar after Monday 00:00 UTC any more. **Figures:** with the new file those of rows CA and CB hold (funded stage +1.01% a month, largest drawdown 4.55%; Challenge stage median 10.7 months, 57% within 12 months, deepest dip −5.9%, and −5.8% with costs +50%); without it those of row CE | 3.11, 6.1, 15.9 |
| CI. A start or a reconnect on a Sunday | The weekend close of recovery (8.3) closes and cancels what is left from before the weekend. On a Sunday (UTC) it now leaves alone a bot order that was created, and a bot position that was opened, at or after 00:00 UTC of that Sunday. Such a trade can only belong to the new week: nothing is placed while the market is closed, and no bot order rests at the broker over the weekend, because no entry is placed after `FridayNoEntryUtc` on a Friday and an order lives 24 hours at most. A trade whose time cannot be read counts as left over and is closed or cancelled. A weekend close that waits for the market to reopen follows the same rule. On a Friday after `FridayCloseUtc` and on a Saturday nothing changes. This ends the limit of row CF (1) | 8.3 |
| CJ. LevelBreak and a D1 series that is behind | (a) At the evaluation the levels are taken only from a D1 series that is up to date. Let c be the close time of the last closed D1 bar (its open time plus 24 hours) and count whole 24-hour periods from c. A period in which an M15 bar opened and which has ended when the evaluation bar opens must have a closed D1 bar; when it has none the D1 series is behind and the trading day gives no setup. In other words: the series is behind when a stored M15 bar opens at or after c and before q, where q is the latest of c, c + 24 hours, c + 48 hours and so on that is not after the open time of the evaluation bar. The rule needs no calendar, does not depend on the hour at which daily bars open, and is the same in the replay and live. **Checked on the owner's FTMO gold bars** (`research/gold-2026-11-29/d1_freshness.py`): on 1,676 trading days from May 2020 to November 2026 it never called the complete series behind and never missed a series that was one or two bars behind; the simpler rule of Breakout mode (row J: 24 hours after the first M15 bar that follows the close) would have missed 3 of those days, each time because the session before had started late. (b) In LevelBreak mode recovery treats the D1 series as stale after one bar length of open-market time since the close of its last bar, as in Breakout mode; that is the early alert. This ends the limit of row CF (2). Row CF (3) stays accepted | 3.11, 8.3 |
| CK. Work and gates | Built as WP48 and reviewed by the independent validator like every work package. Nothing in WP46, WP47 or WP48 waits for the Free Trial. The gates of rows AX, BW and CC, and when to start the Challenge, are the owner's and are not changed by this version | 13.4 |

**Changes in v0.25 (decision of the orchestrating session of 8 December 2026, under the owner decision of 22 November 2026 in `AGENTS.md`; no owner request and no money decision. It repairs a defect that the owner's Free Trial showed on its first evening, 7 December 2026)**

What happened. Gold has no quotes from 17:00 to 18:00 New York time on every trading day. The first M15 bar after that break opens at 18:00 and closes at 18:15 New York time. The gap check between live bars (8.4, REC-003) took the missing hour for missing data. On 7 December 2026 at 23:15:00 UTC each of the owner's three gold instances wrote `M15 bars missing between 2026-12-07 21:45 and 2026-12-07 23:00`, went to Blocked, and was Running again at its next timer event, 49 to 57 seconds later, after a recovery that accepted the gap. The bar that showed the gap is the bar on which Overnight (3.10) and LevelBreak (3.11) decide. The Overnight instance found its setup on that bar and skipped it with `BotNotRunning`; the recovery then found the same signal in its replay, where no signal is executable (REC-004). So on a Monday to Thursday evening neither mode could place an order, live or in a cTrader backtest. The backtest log of 24 November 2026 (1 March 2022 to 22 November 2026, another entry mode) holds 989 such blocks: 977 at the first bar after the break on a Monday to Thursday evening, and 12 at the first bar on a Sunday evening after Good Friday or an early Friday close. LevelBreak kept only the order of the Monday trading day, which is placed inside the weekend closure, and lost that one too on such a Sunday. SessionRange decides at 03:00 New York time and was not affected, which is why its backtest of 23 November 2026 matched the research.

Why the tests did not show it. The scenario bars of the Overnight and LevelBreak tests have no daily break, and the gold bars that have one (the tests of REC-016) have it at another hour. No cTrader backtest of the two modes had been run.

Why the session list is not the answer. Section 8.3 says that time outside the symbol's trading sessions is not a gap, and REC-016 built that into the core. The adapter never passed the sessions to the core, because cTrader does not state their time zone, and the logs have since shown that the list cannot be used as it is: a backtest that starts in US winter time reports gold's sessions as 23:05 to 21:50, one that starts in summer time as 22:02 to 20:59, each for the whole run (logs of 24 November 2026), and the reported market state was wrong by an hour for half of the year (decision of 23 November 2026, EXE-026). A fixed closed hour from 17:00 to 18:00 New York time would fit 1,266 of the 1,378 breaks on trading days in the owner's six and a half years of gold bars, but not the early closes before and on US holidays: on 86 evenings (seven or eight a year since 2021) a longer closure ends with the same 18:00 bar, and the bot would still be Blocked on the deciding bar. In the research those evenings hold 82 Overnight trades (+1.9R) and 5 LevelBreak trades (+2.1R). The count of the breaks is in `research/gold-2026-11-29/daily_break.py`.

| Topic | Decision | Section |
|---|---|---|
| CL. A live gap that the broker's series confirms | The gap check between two bars received while running asks what it was meant to ask: has the bot missed bars that the broker has? When a closed bar arrives and at least one bar length of open-market time lies between it and the bar the bot processed before it in that series (REC-003, unchanged; the weekend, the holidays and REC-016 count as closed time as before and are asked first), the bot reads the newest closed bars of that series from the broker. **(a)** When the broker's series holds the arriving bar and the bar the bot processed last, and no bar between the two, there are no bars in between at the broker: the market was closed or gave no quotes. The gap is accepted at once, as recovery accepts a gap that is still there after its reload (decision A of v0.9): one journal line, no alert, no change of state, and the arriving bar is processed like every other bar, with its signals. **(b)** In every other case the gap blocks entries as before, until the next recovery has reloaded and replayed the history: the broker's series holds a bar between the two, the arriving bar or the bar the bot processed last is not among the bars read, or the series cannot be read. The rule is the same for the D1, H4 and M15 series, live and in a backtest, and in every entry mode. It adds no schedule, no parameter and no trading rule. **What it means:** the first bar after gold's daily break, after an early close and after a holiday is traded as the first bar after the weekend always was. **What stays protected:** a bar that exists at the broker and did not reach the bot, the case REC-003 was written for, still blocks and is replayed. **What is given up:** between a gap and its acceptance the bot no longer waits for the next timer event (up to one minute live, no time at all in a backtest) and no longer rebuilds the signal layer; the rebuild read the same series and gave the same state (8.6) | 8.3, 8.4, 8.6, 3.10, 3.11 |
| CM. Work, evidence and what must be shown | Built as WP49 (REC-022, REC-023) and reviewed by the independent validator like every work package. Until the build of v0.25 is installed, Overnight and LevelBreak cannot trade with the settings of v0.24. As a stopgap for the Free Trial the owner was given two settings files that move `NightEntryNy` and `LevelStartNy` to 18:30, one bar later, when the bot is Running again. In the research that costs: Overnight +17.0R instead of +23.3R, LevelBreak +40.2R instead of +44.5R, over the six and a half years. It is not a rule of this specification; the defaults stay at 18:15 and the files of 15.9 are not changed. The figures of the plans (rows CA, CB and CH, section 15.9) do not change either: they come from the research's simulation, which trades the bar after the break. **To be shown before the Challenge, in the owner's hands like every gate:** one Free Trial evening whose log holds the line of row CL at the first bar after the break and an order of each of the two modes, and a cTrader backtest of each of the two modes with the build of v0.25 whose trade count is compared with the research's (record `docs/test-records/WP49-live-gap.md`). A cTrader backtest of these two modes made with an earlier build shows almost no trades and proves nothing | 12, 13.4 |
| CN. A repeated bar in the journal | In the same logs, at 23:45:00 UTC on 7 December 2026, two bars after that recovery, each of the three instances wrote `bar event=ignored timeframe=M15 open=2026-12-07 23:30 reason=already processed`: the platform's feed passed that bar to the core twice in the same instant. The core ignores a repeated bar (architecture section 10, "Live bar order"), so nothing followed from it. Why it was passed twice is not known. From v0.25 the line says whether the repeated bar is the same bar, with one more field at its end: `same=yes` when the bar processed last in that series has the same open time and the same four prices, `same=no` when it has the same open time and a price differs, `same=unknown` when it has another open time. Nothing else changes: the bar is ignored as before. A `same=no` in a log is to be reported to the orchestrating session: it would mean that the platform gave two different bars for one time | 8.4, 11 |

## 1. Purpose and scope

A cTrader cBot that trades four forex pairs and gold (XAUUSD) in the direction of the higher-timeframe trend, with one of three entry modes per instance (section 3). **Breakout** (the default from v0.10 to v0.13) enters with a stop order after an M15 bar closes beyond the previous day's range. **ZoneFvg** waits for price to return to a higher-timeframe supply or demand zone, then enters on a lower-timeframe fair value gap (FVG), or, with `EntryModel` = Choch (v0.11), on the retest of a lower-timeframe change of character (section 3.9). From v0.14 the default is ZoneFvg with the Choch model, all day, with the D1 trend filter (row AA).

**In scope (v1)**

- Fully mechanical detection of breakouts, zones and FVGs.
- One position per symbol; risk per trade from the sizing plan of section 4.1 (fixed 0.5% by default from v0.14, `LadderEnabled` = false; the ladder, at most 0.5%, with `LadderEnabled` = true; Recovery, at most 1.28%, from v0.12).
- Broker-side stop loss, take profit and order expiry on every order.
- News filter for high-impact events.
- Unattended recovery after power loss, reboot, crash or network loss.
- Backtestable on tick data with no look-ahead.

**Out of scope (v1)**

- Partial closes, trailing stops, scaling in.
- Machine learning or adaptive parameters.
- Trading the news itself.

**Reliability goals (each is tested in section 12)**

1. No position ever exists without a broker-side stop loss.
2. No zone is ever traded twice, and no order is ever duplicated.
3. After any outage the bot recognises its own open trades and pending orders without manual help.
4. No trade is opened from a signal older than one bar.
5. When the bot is unsure (missing data, no calendar, repeated errors) it stops opening trades. Open trades stay protected by their broker-side stops.

**What a spec can and cannot do**

Reliability can be engineered and tested, and this version does that. Profitability cannot be specified; it can only be measured. The 2% monthly figure (a net +4R per month at 0.5% risk) remains an outcome to test. What the spec adds is everything that protects an edge if one exists: realistic costs, honest validation, strict risk limits and early detection when results fade. This is a technical design, not financial advice.

## 2. Settings and assumptions

| Item | Setting | Status and reason |
|---|---|---|
| Symbols | EURUSD, GBPUSD, USDJPY, AUDUSD, XAUUSD | Decided. Liquid majors, low spread. XAUUSD (gold) added by the owner on 17 November 2026; one instance per symbol |
| Entry mode | `ZoneFvg` (default from v0.14), `Breakout` (the default until v0.13) or `SessionRange` (added on 23 November 2026), one per instance | Decided on 22 November 2026 (owner request); default changed by the owner's request of 24 November 2026 (row AA). Sections 3 and 3.7. Every mode uses the bias, the M15 chart and everything from section 4 on |
| Bias timeframe | D1 | Decided. Trend filter |
| Zone timeframe | H4 | Decided. Higher-timeframe zones |
| Entry timeframe | M15 (the chart the bot runs on) | Decided. Lower-timeframe FVG |
| Trading window | 00:00 to 24:00 (all day; default from v0.14, for the Choch entry model); 07:00 to 17:00 UTC for the Fvg model and Breakout | 07:00 to 17:00 assumed (London and New York sessions). All day for Choch: owner's answer of 23 November 2026 (3.9); the default from v0.14 (row AA) |
| Entry model in ZoneFvg mode | `Choch` (default from v0.14, with `ChochUseBias` = true) or `Fvg` (v0.11) | Owner's answers of 23 November 2026. Section 3.9. Choch is the default from the owner's request of 24 November 2026, after the backtests (row AA) |
| Account | FTMO 2-Step Challenge, Swing type, cTrader, 200,000 USD simulated capital, used only by this bot | Decided (section 15); 200,000 USD from the owner's decision of 24 November 2026 (was 100,000). Manual trades on the same symbols would confuse recovery |
| Language | C# in cTrader Algo | Widest documentation and examples |
| Hosting | Stage 1: your laptop on a demo account for a few days. Stage 2: rented Linux VPS, cTrader CLI in Docker | Decided. See section 10 |
| News source | Forex Factory weekly export alone (owner decision 2026-11-14). ShowMyTrades is deferred: the design keeps room for a second feed, added later only with a real sample | Decided. See section 6 |
| Alerts | Telegram | Decided. See section 11 |

## 3. Strategy rules

All rules are evaluated on **closed bars only**. Long rules are shown; short rules are the mirror image. ATR means ATR(14) on the timeframe named.

**Two entry modes (v0.10).** An instance runs in one mode, set by `EntryMode` and fixed while it runs. Sections 3.1 (bias), 3.3 (two layers) and 3.6 (skips), and everything from section 4 on, apply to both modes. Sections 3.2, 3.4 and 3.5 describe the ZoneFvg mode. Section 3.7 describes the Breakout mode, in which no zones are detected.

**Entry model of the ZoneFvg mode (v0.11, added on 23 November 2026).** Inside ZoneFvg mode, `EntryModel` chooses the trigger at a touched zone: `Fvg` (3.4 and 3.5, the default) or `Choch` (3.9). Zone detection (3.2), the two layers (3.3) and everything from section 4 on are shared; 3.9 lists what differs.

**SessionRange mode (added on 23 November 2026).** A third mode, described in 3.8. What the paragraph above says about both modes holds for it too; sections 3.2, 3.4, 3.5 and 3.7 do not describe it.

**Overnight (v0.18) and LevelBreak (v0.21).** A fourth and a fifth mode, described in 3.10 and 3.11, each run as a further XAUUSD instance. What the paragraph above says holds for them too, with the exceptions their sections name.

**Indicator definitions (v0.8).** Every indicator depends only on a fixed window of recent bars, so a restarted bot reproduces the same values exactly.

- ATR(14) is the plain average of the true range of the last 14 closed bars.
- EMA(n) is calculated over the last 4 x n closed bars, seeded with the simple average of the first n bars of that window.
- When bars of several timeframes close at the same moment they are processed in the order D1, H4, M15.

### 3.1 Trend bias (D1)

- Long bias: last closed D1 close is above the D1 EMA(50).
- Short bias: last closed D1 close is below it.
- Only demand zones are traded in a long bias, only supply zones in a short bias.
- Both zone types are always detected and stored, because opposing zones are needed for the room check in section 3.6.
- In Breakout mode (3.7) a long bias allows only buys and a short bias only sells.
- Breakout trend filter (added on 23 November 2026, owner request): with `TrendSlowEmaPeriod` greater than zero, Breakout mode also needs the D1 EMA(`BiasEmaPeriod`) above the D1 EMA(`TrendSlowEmaPeriod`) for a buy and below it for a sell, both on the last closed D1 bar; otherwise no breakout signal is made that day. `TrendSlowEmaPeriod` 0 switches the filter off (the rule before 23 November). ZoneFvg mode does not use it.

### 3.2 Demand zone detection (H4)

Checked at each H4 bar close.

1. **Impulse leg.** The last 1 to 3 bars are all bullish and their net move (close of last minus open of first) is at least `ImpulseAtrMult` (2.0) x ATR(H4).
2. **Break of structure.** The leg's final close is above the most recent confirmed swing high that formed before the leg began. A swing high is a bar whose high is above the highs of `SwingStrength` (3) bars on each side. Only swings within the last 100 H4 bars are considered; with none, there is no break of structure and no zone.
3. **Base.** The 1 to 3 bars immediately before the leg, collected backward while each bar's range is at most 1.0 x ATR(H4). At least one bar is always taken.
4. **Zone edges.**
   - Distal (far) line = lowest low of the base bars and the first impulse bar.
   - Proximal (near) line = highest candle body top of the base bars.
5. **Width check.** Zone height must be between 0.2 and 1.5 x ATR(H4); otherwise discard.
6. **Overlap.** A new zone replaces any older, still-untouched demand zone that it overlaps by more than 50% of the older zone's height. (Changed in v0.8: "keep the older one" made the result depend on arbitrarily old history, which would break exact rebuilding after a restart.)
7. **Activation.** The zone becomes active at the open of the next H4 bar.
8. **Zone id.** Built from type and the base's first bar time, for example `D-20261112-1600`. The same history always produces the same id, which is what lets a restarted bot match its trades to zones.

### 3.3 Two layers: signals and execution

This split is the basis of restart safety.

**Signal layer.** Depends only on closed price bars. Given the same history it always produces the same result, so it can be rebuilt at any time by replaying bars.

| Zone state | Meaning | Transition |
|---|---|---|
| Active | Fresh, never touched | First M15 bar with low at or below proximal: Touched |
| Touched | Confirmation window open | Valid FVG appears: Signalled. Window ends: Used |
| Signalled | A signal was produced | Immediately Used |
| Used | No further signals | Removed after expiry |
| Invalid | Broken | Any M15 close below distal |

- A zone expires after `MaxZoneAgeBars` (120 H4 bars, about 20 trading days).
- Each zone produces at most one signal. Whether that signal became a trade does not change the zone's state.

**Execution layer.** Decides whether a signal becomes an order (filters, news, risk limits), and tracks orders and positions. Its source of truth is always the broker's list of orders, positions and history, never the bot's memory.

| Setup state | Meaning |
|---|---|
| Skipped | Signal blocked; reason logged |
| Placed | Limit order working at the broker |
| Filled | Position open |
| Closed | Position closed; result journaled |

### 3.4 Entry trigger: bullish FVG (M15)

Naming the three most recently closed M15 bars c3, c2, c1 (c1 is the newest):

- **FVG exists** when Low(c1) > High(c3). The gap runs from High(c3) up to Low(c1).
- c2 must be bullish (close above open).
- Gap height is at least `MinFvgAtr` (0.25) x ATR(M15). The gap must also be at least 3 x the current spread; because spread is not bar data, that check is applied by the execution layer (section 3.6).
- The FVG completes within `ConfirmWindowBars` (16 bars, 4 hours) of the touch.
- The gap's lower edge is no higher than proximal + 0.5 x ATR(H4), so the entry stays close to the zone.
- Only the first valid FVG after the touch is used.

### 3.5 Order levels

- **Entry:** buy limit at the gap midpoint (`EntryLevelPct` = 50).
- **Stop:** the lower of the zone's distal line and the lowest low since the touch, minus a buffer of 0.1 x ATR(M15). For sells, add the current spread, because sell stops trigger on the ask price.
- **Target:** entry + `RewardRisk` (2.0) x stop distance.
- **Order expiry:** `EntryExpiryBars` (8 bars, 2 hours), shortened if a news window starts sooner (section 6).

### 3.6 Signal is skipped when

- It is not live: its confirmation bar closed more than one bar ago (for example, it was found during a restart replay).
- Stop distance is under `MinStopPips` (12 pips for the forex pairs, 5.00 USD of price for gold from v0.21, row BS, from the symbol profile of 7.1; 8.00 USD in v0.14 to v0.20; v0.13 wrote gold's value as 8 pips for a pip of 1 USD, and earlier versions as 800 for a pip of 0.01 USD) or over 2.0 x ATR(H4).
- **Cost check fails:** spread plus round-trip commission, in pips, is more than `CostToRiskMax` (10%) of the stop distance.
- An active supply zone sits between entry and 1.5R above entry (ZoneFvg mode).
- The news filter blocks it (section 6).
- Any filter in section 5 or any limit in section 4 blocks it.

Every skip is logged with its reason.

In Breakout mode the two zone checks (the gap of at least 3 x the spread from 3.4, and the room to an opposing zone) do not apply, and section 3.7 adds two of its own. The stop bounds and the cost check apply as written.

With the Choch entry model (3.9) the gap check and the room check do not apply either; the reward check of 3.9 takes the place of the room check, and the smallest stop is `ChochMinStopPips`.

In Overnight mode (3.10) and in LevelBreak mode (3.11) the two zone checks do not apply and the largest stop (2.0 x ATR(H4)) is not checked; the smallest stop and the cost check apply as written.

### 3.7 Breakout mode (v0.10)

Chosen with `EntryMode` = Breakout, the default. It follows the D1 trend into a break of the previous day's range. The reason for the mode is in the plan pull request of 22 November 2026: published evidence supports trend and momentum continuation better than gap-fill entries. For this bot it is unproven until section 12 says otherwise.

**Reference day.** Each time a D1 bar closes, that bar becomes the reference: its high, its low and its open time. It replaces the previous reference.

**Bars that are checked.** An M15 bar is checked against the reference only if

- it opened at or after the reference bar closed (so the M15 bar that closes together with the D1 bar is not checked), and
- it closes inside the trading window: the time of day of its close is at or after `SessionStartUtc` (07:00) and before `SessionEndUtc` (17:00), and
- its close is before `BreakoutLastConfirmUtc` (08:00 by default; a value equal to `SessionEndUtc` switches this off). A bar that closes later is checked for nothing and makes the reference finished for the day, so a later breakout is not traded (added on 23 November 2026, owner request: in the backtests of 2023–2026 breakouts confirmed in the first hour did better than later ones in both halves of the period), and
- it opened less than 24 hours after the first M15 bar that opened at or after the reference bar closed. A reference serves one day of M15 bars: when the D1 series is one bar behind, the bars of the following day are not checked against the range of the day before (added on 22 November 2026).

**Confirmation.** With a long bias (3.1), the first checked bar that closes above the reference high confirms a buy. With a short bias, the first checked bar that closes below the reference low confirms a sell. With a neutral bias nothing confirms. A close beyond the level on the side the bias does not trade changes nothing. A reference gives at most one signal; after its confirmation, or when the next D1 bar closes, it is finished. If price is already beyond the level when the window opens, the first checked bar that closes beyond it is the confirmation.

**Order levels (buy).** Naming the confirming bar c1:

- **Entry:** buy stop at High(c1) + `BreakoutEntryBufferAtr` (0.1) x ATR(M15). The order fills only if price goes on beyond the confirming bar.
- **Stop:** entry minus `BreakoutStopAtr` (1.0) x ATR(H4).
- **Target:** entry + `RewardRisk` (2.0) x stop distance.
- **Order expiry:** `EntryExpiryBars` (8 bars, 2 hours), shortened if a news window starts sooner (section 6), as for a limit order.
- **Spread.** Charts show bid prices. A buy stop triggers on the ask price, so the execution layer adds the current spread to a buy entry: the order then triggers when the bid reaches the level above. A sell stop triggers on the bid; for a sell the spread is added to the stop, as in 3.5. Stop and target of a buy, and entry and target of a sell, stay the signal's.

**Signal id.** `BH-yyyyMMdd-HHmm` for a break of the high (buy) and `BL-yyyyMMdd-HHmm` for a break of the low (sell), from the UTC open time of the reference D1 bar. It takes the place of the zone id in the label (5.2), in recovery (8.3), in the journal and in the trade log.

**Skipped when** (besides the checks of 3.6 that apply):

- The confirming bar overlaps a news window: a breakout made by news is not a signal (6.1).
- Price has already reached the entry when the order is about to be placed.

**What stays the same.** One position or pending order per symbol, sizing and the ladder, every account limit and circuit breaker, the session and Friday rules, the news windows, order expiry, idempotent placement, recovery, Friday close, alerts and the simulation tools.

**What the baseline does not have.** No trailing stop, no break-even move and no partial close: a trade ends at its stop, its target or the Friday close, as in ZoneFvg mode. Every exit therefore stays at the broker and works with the bot offline, and results come as clean wins and losses, which the ladder of 4.1 is built on. A trailing stop is the first variant to test (12.4).

### 3.8 SessionRange mode (added on 23 November 2026)

Chosen with `EntryMode` = SessionRange. It follows the D1 trend into a break of the range that price made in the Asian session. The reason for the mode is the strategy search of 23 November 2026 (`research/search/REPORT-2026-11-23.md`): of 1,358 rule variants this rule was the only one that still made money on the two years the search had not used, and it did so on gold only. For this bot it is unproven until section 12 says otherwise.

**New York time.** The times of this mode are New York wall-clock times, because the sessions they describe move with daylight saving time. The core computes New York time from UTC with the United States rule: UTC-4 from 07:00 UTC on the second Sunday of March until 06:00 UTC on the first Sunday of November, UTC-5 otherwise. No time zone database is used.

**Trading day.** A trading day starts at 17:00 New York and ends at 17:00 New York on the next calendar day. It is named by the date on which it ends. A trading day that ends on a Saturday or a Sunday gives no signal. The times of this mode are read in the order of the trading day: 19:00 comes two hours after its start, 03:00 ten hours, 12:00 nineteen hours and 16:30 twenty-three and a half hours after it.

**The range.** The range bars of a trading day are the closed M15 bars that opened at or after `RangeStartNy` (19:00) and before `RangeEndNy` (03:00). The range high is their highest high, the range low their lowest low.

**Evaluation.** The range is evaluated once per trading day: at the first closed M15 bar of that trading day whose close time is at or after `RangeEndNy`. A setup exists only if all of these hold; otherwise the trading day gives no signal:

- that close time is before `RangeLastEntryNy` (12:00);
- there are at least 16 range bars (half of the window);
- the bias of 3.1 is long or short (`TrendSlowEmaPeriod` is a Breakout setting and is not used here); with `RangeTrendFastEma` above 0 (v0.17, row AY) the direction is instead D1 EMA(`RangeTrendFastEma`) above (long) or below (short) D1 EMA(`BiasEmaPeriod`) on the last closed D1 bar, and equal gives no setup; with `RangeTrendConfirm` true (v0.22, row BX) the close of that D1 bar must also be above D1 EMA(`RangeTrendFastEma`) for long and below it for short, and a close on the other side or equal to it gives no setup;
- range high minus range low is at least `RangeMinWidthAtr` (0.5) x ATR(D1) of the last closed D1 bar;
- ATR(H4) of the last closed H4 bar exists.

**Order levels.** With a long bias: a buy stop at the range high. With a short bias: a sell stop at the range low. Only the side of the bias is traded.

- **Stop:** `RangeStopAtr` (1.0) x ATR(H4) from the entry.
- **Target:** `RewardRisk` (2.0) x stop distance.
- **Spread:** as in 3.7.
- **Order expiry:** `RangeLastEntryNy` of the trading day. On a Friday it is not later than `FridayNoEntryUtc`. A news window shortens it as for every order (section 6).

**Void.** While the day's order is pending, a closed M15 bar that opened at or after `RangeEndNy` and whose low is at or below the range low (buy setup), or whose high is at or above the range high (sell setup), makes the setup void: price went the other way first. The order is cancelled and the trading day gives no further signal.

**One signal per trading day.** After a setup, whatever becomes of its order, the trading day gives no further signal.

**Timed exit.** At the first closed M15 bar whose close time is at or after `RangeExitNy` (16:30) on the date in the position's signal id, an open position of this mode is closed at market. If the market is closed at that moment, the position is closed when the market reopens, as for the Friday close (5.5). The duty runs in every connected state, as the Friday close does.

**Reported trading hours (added on 23 November 2026, after the owner's first backtest of this mode).** The bar that makes the exit due is itself proof that the market trades. At that bar the close is sent whatever trading hours the platform reports. On FTMO's cTrader the reported hours of gold do not move with winter time: they end at 20:50 UTC all year, while in winter gold trades until 21:49 UTC, so a bot that trusts them waits from 21:30 UTC until 22:05 UTC and carries the position into the daily break. The wait for a reopening applies only when the exit becomes due without a bar, or when the broker refuses the close.

**Signal id.** `RH-yyyyMMdd` for a buy at the range high and `RL-yyyyMMdd` for a sell at the range low, from the date that names the trading day. It takes the place of the zone id in the label (5.2), in recovery (8.3), in the journal and in the trade log.

**Skipped when** (besides the checks of 3.6 that apply): price has already reached the entry when the order is about to be placed.

**What stays the same.** One position or pending order per symbol for the instance (row BP from v0.21), sizing and the ladder, every account limit and circuit breaker, the session and Friday rules, the news windows, idempotent placement, recovery, Friday close, alerts and the simulation tools.

**What the search measured.** Gold, 6 May 2020 to 22 November 2026, with the rules of this section, gold's smallest stop of 8 USD, an assumed spread of 0.30 USD and no news filter: 202 trades, 55% winners, +0.28R per trade, +56R, largest drawdown 9.4R; +12R in the development years (to October 2024) and +44R in the holdout. With cTrader's own way of filling orders in a backtest the total is +44R. The live bot will differ again: the news filter shortens orders on days with news, and spreads vary.

**Daily confirmation, measured for v0.22** (30 November 2026, stand-in calendar): 142 trades instead of 206, +52.2R against +47.0R, largest drawdown 4.2R against 6.1R; the 64 trades it removes made −5.2R. In four of seven calendar years the removed trades were winners on balance; the gain is from 2021, 2023 and 2026.

**Measured again for v0.21** (29 November 2026: the 20/50 direction of row AY, the Friday rule for the order, the 16:30 exit, a smallest stop of 5 USD): 230 trades, +60.9R, largest drawdown 7.1R, +19.9R in development and +41.0R in the holdout. With the order ended 30 minutes before the usual red USD releases (a stand-in calendar): 206 trades, +47.0R, largest drawdown 6.1R, +17.7R and +29.3R.

### 3.9 CHoCH entry model (v0.11, owner's answers of 23 November 2026)

Chosen with `EntryMode` = ZoneFvg and `EntryModel` = Choch. `EntryModel` = Choch with another `EntryMode` is refused at start, because a backtest must not run another rule than the one chosen (written when the default `EntryMode` was Breakout; kept from v0.14, when ZoneFvg with Choch is the default, row AA). The reason for the model: the backtests of the Fvg model showed no edge on EURUSD 2023–2026 (11 trades, +2.2R; with looser values 35 trades, +0.1R), and the owner traded supply and demand by hand with success. He sent 10 annotated TradingView charts and answered the developer's reading of them on 23 November 2026. This section is that method written as rules. For this bot it is unproven until section 12 says otherwise. Long rules are shown; short rules are the mirror image.

**What the owner confirmed.** He trades all pairs (the Dollar Index on one chart was an example, not a filter). Zones are H4 supply and demand; the trade direction comes from the zone: demand gives a buy, supply a sell. The trigger is the change of character ("CHoCH") seen on M15 at the zone; the entry is the retest of the broken level; the stop is beyond the extreme of the move; the target is "before the next supply/demand but at least taking 1:2"; trading all day, with the Friday and news rules kept; no trailing stop.

**Zones.** The zones of 3.2 with the same parameters (a base before an impulse that breaks structure), the same states, supersede rule, invalidation and age (3.3). Only the confirmation window differs: `ChochWindowBars` (32 M15 bars, 8 hours; **proposal**) from the touch bar, which is bar 0. Two more zone types from the owner's charts, a broken swing level that flipped (support becomes resistance and the reverse) and an H4 fair value gap, are **not** part of this version: they need new detection, new ids and their own supersede rules, and are planned as a second work package after the first backtest of this model shows whether the trigger works on the zones of 3.2.

**Bias.** With `ChochUseBias` = false (the default until v0.13; **proposal**, following "the direction comes from the zone") the D1 bias is not read. With true (the cBot's default from v0.14, row AA: the backtests were best with the trend filter), a zone whose type does not match the bias of 3.1 gives no signal, as in the Fvg model.

**M15 swings.** The swing rule of 3.2 step 2 applied to M15 bars: a swing high is an M15 bar whose high is above the highs of `SwingStrength` (3) bars on each side, confirmed when the third bar to its right has closed, kept while it is among the last 100 M15 bars. Swing lows mirror it.

**Change of character (the trigger).** At each M15 close inside the window of a touched demand zone, take the most recent confirmed M15 swing high: in the owner's charts, the lower high where the last leg down into the zone started. The bar confirms a change of character when it **closes** above that swing high and no bar since the swing high has closed above it. If the most recent swing high was already closed above, the bar confirms nothing (an older swing is not tried). The first such bar of the window is used; a window without one ends the zone (Used). Each zone gives at most one signal.

**Sweep.** In the owner's charts price often first takes out a recent M15 swing low (marked X) before the change of character, but not always. A sweep is a bar, from the touch bar to the confirming bar, whose low goes below the most recent confirmed M15 swing low. With `RequireSweep` = false (default) a sweep is not needed and the journal says whether there was one, so one backtest shows both groups; with true a change of character without a sweep does not count.

**Order levels (buy).**

- **Entry:** buy limit at the broken swing high (the CHoCH level, marked BRK in the owner's charts). The order fills on the retest.
- **Stop:** the lowest low from the touch bar to the confirming bar (normally the sweep low), minus `StopBufferAtr` (0.1) x ATR(M15). With `ChochStopAtDistal` = true (default false; **proposal**) the lower of that low and the zone's distal line is used, as in the Fvg model. The owner's examples had stops of 7 to 13 pips. For sells the spread is added as in 3.5.
- **Target:** just before the next opposing level: the nearest of the proximal lines of the active and touched supply zones and the confirmed H4 swing highs (3.2 step 2) that no later H4 bar has closed above (a broken high is no longer resistance; 23 November 2026) and that lie above the entry, minus `ChochTargetBufferAtr` (0.1; **proposal**) x ATR(H4). When there is none, entry + `RewardRisk` (2.0) x stop distance (**proposal**).
- **Order expiry:** `EntryExpiryBars` (8 bars, 2 hours; **proposal**: the same value as the Fvg model), shortened if a news window starts sooner (section 6).

**Skipped when** (besides the checks of 3.6 that apply):

- The reward is under `MinRewardRisk` (2.0, the owner's minimum of 1:2): target distance divided by stop distance, on the signal's own levels.
- The stop is under `ChochMinStopPips` (5 pips; **proposal**; gold 3.00 USD of price, from the symbol profile of 7.1) or over `MaxStopAtr` (2.0) x ATR(H4). The cost check (3.6) still applies and is in practice the stricter floor on small stops: at a spread plus commission of about 0.7 pips on EURUSD, a stop must be at least about 7 pips to pass `CostToRiskMax` (10%). The size cap is not changed either: at the ladder's usual 0.30% risk a EURUSD stop under about 6 pips needs more than `MaxVolumeUnits` (500,000 units) and is skipped with an alert (4.3); at 0.5% the limit is about 10 pips. Both caps are the owner's money decisions and stay as they are.
- The confirming bar overlaps a news window (section 6.1).
- Price is already back at the entry when the order is about to be placed.

**What stays the same.** One position or pending order per symbol, sizing and the ladder, every account limit, circuit breaker and sanity cap (including `MaxVolumeUnits`), the Friday rules, the news windows, idempotent placement, recovery, Friday close, alerts and the simulation tools. A trade ends at its stop, its target or the Friday close.

**Trading window.** The owner trades all day. `SessionStartUtc` = 00:00 and `SessionEndUtc` = 24:00 is accepted from v0.11 and is the setting for this model in the parameter files and the backtest guide. From v0.14 it is the cBot's default, because Choch is the default model (row AA); the Fvg model and Breakout were specified and backtested with 07:00 to 17:00, which has to be set by hand for them.

### 3.10 Overnight mode (v0.18, owner request of 27 November 2026)

Chosen with `EntryMode` = Overnight. Buys only. Meant for XAUUSD alone, as a second instance beside SessionRange (row BA).

**Trading day and New York time** as in 3.8. A trading day gives a signal only when it starts on a Monday, Tuesday, Wednesday or Thursday evening (New York date of its 17:00 start); Sunday and Friday evenings give none.

**Evaluation.** At the first closed M15 bar of the trading day whose close time is at or after `NightEntryNy` (18:15) and before `NightLatestNy` (19:00). If there is no such bar, the day gives no signal. On gold this is the first bar after the daily break (17:00 to 18:00 New York time); from v0.25 the bot is Running on it (row CL, 8.4). A setup exists only if ATR(D1) of the last closed D1 bar and ATR(M15) of the last closed M15 bar exist.

**Order levels.**

- **Entry:** a buy stop at that bar's close + the spread at placement + `NightEntryBufferAtr` (0.03) x ATR(M15). (The research used 0.10 USD; 0.03 x ATR(M15) is of that size on gold and scales with volatility.)
- **Stop:** `NightStopAtr` (1.0) x ATR(D1) below the entry.
- **Target:** `NightTargetR` (5.0) x stop distance above the entry, a safety value; the timed exit almost always comes first.
- **Spread:** as in 3.7; the journal line of the entry shows the spread at placement (row BD).
- **Order expiry:** `NightOrderMinutes` (60) after the close of the evaluation bar. A news window shortens it as for every order (section 6).

**One signal per trading day.** After a setup, whatever becomes of its order, the trading day gives no further signal.

**Timed exit.** At the first closed M15 bar whose close time is at or after `NightExitNy` (02:45 New York) of the trading day in the position's signal id, an open position of this mode is closed at market, with the rules of 3.8 "Timed exit" and "Reported trading hours". The Friday close of 5.5 applies too; on the days this mode trades it is never due before the timed exit.

**Signal id.** `ON-yyyyMMdd`, from the date that names the trading day. It takes the place of the zone id in the label (5.2), in recovery (8.3), in the journal and in the trade log.

**Skipped when** (besides the checks of 3.6 that apply): price has already reached the entry when the order is about to be placed; the spread check of 3.7. **Not checked for this mode (decision of 27 November 2026, WP43):** the largest-stop check of 3.6 (stop above 2 x ATR(H4)); the 1 x ATR(D1) stop is a safety stop that is sized into the risk, and the research had no such cap. The smallest stop (`MinStopPips`, automatic 5 USD on gold from v0.21, 8 USD before) still applies.

**What stays the same.** One position or pending order per symbol for the instance (rows BA and BP), sizing, every account limit and circuit breaker, the news windows, idempotent placement, recovery, alerts and the simulation tools.

### 3.11 LevelBreak mode (v0.21, owner request of 29 November 2026)

Chosen with `EntryMode` = LevelBreak. It follows the D1 trend into a break of the highest high or the lowest low of the last `LevelLookbackDays` (20) days. Meant for XAUUSD alone, as a third instance beside SessionRange and Overnight (rows BO and BP). The reason for the mode is the search of 29 November 2026 (`research/gold-2026-11-29/REPORT-2026-11-29.md`). For this bot it is unproven until section 12 says otherwise.

**Trading day and New York time** as in 3.8. A trading day that ends on a Saturday or a Sunday gives no signal. The times of this mode are read in the order of the trading day: 18:15 comes one and a quarter hours after its start, 12:00 nineteen hours and 16:30 twenty-three and a half hours after it.

**Evaluation.** Once per trading day: at the first closed M15 bar of that trading day whose close time is at or after `LevelStartNy` (18:15). On gold this is the first bar after the daily break (17:00 to 18:00 New York time); from v0.25 the bot is Running on it (row CL, 8.4). A setup exists only if all of these hold; otherwise the trading day gives no signal:

- that close time is before `LevelLastEntryNy` (12:00);
- the last `LevelLookbackDays` closed D1 bars exist;
- from v0.24 (row CJ) the D1 series is up to date. With c the close time of the last closed D1 bar (open time plus 24 hours) and q the latest of c, c + 24 hours, c + 48 hours and so on that is not after the open time of the evaluation bar: no stored M15 bar opens at or after c and before q. A period of 24 hours in which the market traded and which is over must have its closed D1 bar; when the D1 series is behind, the levels of an older day are not traded;
- the direction is long or short: long when D1 EMA(`LevelTrendFastEma`, 20) is above D1 EMA(`BiasEmaPeriod`, 50) on the last closed D1 bar, short when it is below; equal, or an EMA that is not yet available, gives no setup. The EMAs are the bot's own D1 EMAs, computed as for 3.1 (as in row AY). The bias of 3.1 is not used by this mode;
- ATR(H4) of the last closed H4 bar exists.

**The levels.** The level high is the highest high and the level low the lowest low of the last `LevelLookbackDays` closed D1 bars at the evaluation. The D1 bar of the trading day that has just begun is forming and is not read.

**Order levels.** With a long direction: a buy stop at the level high. With a short direction: a sell stop at the level low. Only the side of the direction is traded.

- **Stop:** `LevelStopAtr` (2.0) x ATR(H4) from the entry.
- **Target:** `RewardRisk` (2.0) x stop distance.
- **Spread:** as in 3.7.
- **Order expiry:** `LevelLastEntryNy` of the trading day. On a Friday it is not later than `FridayNoEntryUtc`. A news window shortens it as for every order (section 6); the order is not placed again after the window (row BV). From v0.23 (rows CD and CE) it is also not later than the end of the trusted calendar's coverage (6.1). The order of the Monday trading day is placed on Sunday evening. From v0.24 (rows CG and CH) the calendar of the new week is accepted on a Sunday and covers Monday, so this order lives like the order of every other day. Only when that calendar has not been accepted by Sunday evening does the coverage end at Monday 00:00 UTC and the order with it: 45 minutes after 18:15 New York in US winter time, 1 hour 45 minutes in summer time. With the news filter off, and in a backtest without a news history, it keeps its full life.

**One signal per trading day.** After the evaluation, whatever it gave and whatever becomes of its order, the trading day gives no further signal. There is no void rule: the other level is not watched.

**Timed exit.** At the first closed M15 bar whose close time is at or after `LevelExitNy` (16:30) on the date in the position's signal id, an open position of this mode is closed at market, with the rules of 3.8 "Timed exit" and "Reported trading hours". The Friday close of 5.5 applies too; on a Friday it comes first.

**Five-hour exit (v0.22, row BY).** With `LevelStaleHours` above 0: at the first closed M15 bar whose close time is at or after the position's entry time plus `LevelStaleHours` (5), the position is closed at market if it is on the losing side of its entry: the bid is below the entry price for a buy, the ask above it for a sell. The entry time and the entry price are the broker's. It is checked at that one bar only; a position that is at or beyond its entry then stays, with its stop, its target and its timed exit, and is not checked again. If that bar is not processed live (the bot was not running, or the bar is replayed after a restart), nothing is done. If the quote cannot be read, nothing is done and the journal says so. Measured (stand-in calendar): 87 of 211 trades are closed by this rule; the total is +44.5R against +40.5R, the largest drawdown 3.8R against 8.7R, the winners 47% against 58%; 43 of the 87 would have ended better if left alone.

**Signal id.** `LH-yyyyMMdd` for a buy at the level high and `LL-yyyyMMdd` for a sell at the level low, from the date that names the trading day. It takes the place of the zone id in the label (5.2), in recovery (8.3), in the journal and in the trade log.

**Skipped when** (besides the checks of 3.6 that apply): price has already reached the entry when the order is about to be placed. **Not checked for this mode:** the largest-stop check of 3.6. The stop is the mode's own `LevelStopAtr` x ATR(H4), and with the spread that the execution layer adds it would always be above 2.0 x ATR(H4). The smallest stop (`MinStopPips`) and the cost check apply.

**A resting order.** On most days the level is far from price and the order rests until its expiry without filling: in the research 1,638 orders gave 256 trades. While it rests it counts with its full risk in the daily risk budget (RSK-006), as every pending order does. The research counted it the same way.

**What stays the same.** One position or pending order per symbol for the instance (row BP), sizing, every account limit and circuit breaker, the session and Friday rules, the news windows, idempotent placement, recovery, Friday close, alerts and the simulation tools.

**What the search measured.** Gold, 6 May 2020 to 22 November 2026, with the rules of this section, an assumed spread of 0.30 USD and no news filter: 256 trades, 57% winners, +0.19R per trade, +47.5R, largest drawdown 8.0R; +20.0R in the development years (to October 2024) and +27.5R in the holdout; buys +41.4R, sells +6.1R; 208 trades ended at the timed exit, 39 at the stop and 9 at the target. With the order ended 30 minutes before the usual red USD releases (a stand-in calendar): 211 trades, +40.4R, largest drawdown 8.7R, +12.5R and +27.9R. The live bot will differ again: real news days and live spreads.

## 4. Risk and position sizing

### 4.1 Size per trade

**Drawdown brake (v0.16, owner request of 27 November 2026, row AU).** Only
with fixed sizing (`SizingPlan` = Ladder, `LadderEnabled` = false). For each
new trade the bot computes the peak exactly as the kill switch does (RSK-008):
the highest end-of-trade balance since `RiskEpochDate`, starting from the
balance at the epoch. When `DrawdownBrakePercent` is above 0 and
peak - `Account.Balance` is at least peak x `DrawdownBrakePercent` / 100
(equal counts, with `PriceMath`'s tolerance), the trade's risk percent is
`RiskPercent` x `DrawdownBrakeFactor`; otherwise `RiskPercent`. Nothing is
remembered: the next trade decides again from broker history, so the full
risk comes back as soon as the balance is less than the brake distance below
the peak. The ladder (RSK-013) and Recovery (4.1.1) do not use it.

**Sizing plan (owner decision of 24 November 2026).** The cBot parameter
`SizingPlan` chooses how the risk of each new trade is set: `Ladder` (the
default) or `Recovery` (4.1.1). With `Ladder` everything in this
paragraph and the next is exactly as in v0.11. Both plans feed the same
formula below, and every limit of 4.2 and 4.3 applies after them in both.

**Owner decision 2026-11-16: ladder sizing (the owner's 4-part plan).** The
risk percent of each new trade comes from the ladder rule of requirement
RSK-013 (deal risk 0.30%, split over 4 consecutive trades, never more than
0.5% per trade). Owner decision 2026-11-17: a win ends every open deal; the
growth step lives in four columns C, D, E, F for the 1st to 4th trade after
the last win, a win raises the column of its position (not past a column
that is still 0), steps stop rising once a trade would go over
0.5%, and all steps go back to 0 only when the owner sets a new
`RiskEpochDate` after a payout or for a new account (no monthly reset). The formula below then uses
that percent instead of a fixed 0.5%. With `LadderEnabled` = false the bot
uses the fixed `RiskPercent` as before. From v0.14 `LadderEnabled` = false is
the cBot's default (row AB): a default run risks a fixed 0.5% of balance per
trade, and the owner switches the ladder on with `LadderEnabled` = true.

```
riskAmount  = Account.Balance x riskPercent   (fixed RiskPercent 0.75% by default, 0.375% while the drawdown brake is on; ladder, at most 0.5%)
riskAmount  = R of 4.1.1                      (Recovery, step columns, at most 1.28% of Account.Balance)
volumeUnits = riskAmount / (stopPips x Symbol.PipValue)
volume      = round DOWN to the symbol's volume step
```

- If the result is below the symbol's minimum volume, skip the trade. Never round up.
- If the result is above `MaxVolumeUnits`, skip the trade (4.3). The volume is never cut down to the cap.
- Example: balance 10,000 USD, stop 20 pips on EURUSD. Risk is 50 USD; pip value per unit is 0.0001 USD; volume = 50 / (20 x 0.0001) = 25,000 units (0.25 lot).
- cTrader's `Symbol.VolumeForProportionalRisk` is logged beside the formula for comparison, because forum users have reported it disagreeing with manual calculation.
- **Margin check:** skip if free margin after the trade would fall below 50% of equity.

#### 4.1.1 The Recovery plan (owner decisions of 24 November 2026; step columns from v0.13)

The owner's rule of v0.13, which replaces the rule of v0.12 (a first
trade of 100 USD and 1.28% from the 9th loss on): a losing run has at most
eight trades; their base amounts recover the run and sum to exactly 1% of
initial capital ("1% start"); each of the eight positions has a step
column that wins raise, as in the ladder; after eight losses in a row the
pair starts again from 1%.

```
RR  = RewardRisk                          (the instance's parameter, default 2.0)
m1  = 1;  mk = (m1 + ... + m(k-1) + RR) / RR      for k = 2 .. 8
M   = m1 + ... + m8                       (49.2578125 at RR = 2)
F0  = InitialCapital x RecoveryRunLossPercent / 100 / M
                                          (RecoveryRunLossPercent default 1.0)
Bp  = mp x F0                             (base amount of position p)
raw = Bp x LadderGrowth ^ step(p)         (LadderGrowth default 1.5924)
R   = min( raw , Account.Balance x RecoveryMaxRiskPercent / 100 )
                                          (RecoveryMaxRiskPercent default 1.28)
```

- **Base amounts on 200,000 USD** (RR = 2, all steps 0): F0 = 2,000 /
  49.2578125 = 40.6027 and B1 to B8 = 40.60, 60.90, 91.36, 137.03, 205.55,
  308.33, 462.49, 693.74, together exactly 2,000 (1%). Each base amount is
  (the base amounts before it + 2 x F0) / 2, so a 2R win at position p
  recovers the run plus 2 x F0. The 1% holds only while every step is 0;
  a raised step makes its position larger. The owner gave the formula for
  RR = 2; for another `RewardRisk` the multipliers follow RR as written
  above, so the eight still sum to `RecoveryRunLossPercent` (**proposal**).
- **Position.** The position p of a new entry is 1 plus the number of the
  symbol's bot entries placed after the symbol's latest win or latest
  reset (whichever is later), counting only those that closed or are
  still open or pending before the new entry is placed (cancelled or
  expired orders are not entries, as in the ladder). p runs from 1 to 8.
  With one position or order per symbol a ninth position cannot normally
  occur; if it does (an entry placed while the eighth is still open), it
  uses position 8 (**proposal**).
- **Step columns.** Eight columns C, D, E, F, G, H, I, J hold the steps of
  positions 1 to 8, whole numbers, all 0 at `RiskEpochDate`. step(p) is
  the column of p when the entry is placed.
- **Raising (the ladder's rule, RSK-013 clause 4, confirmed by the owner).**
  When a win of the symbol closes, the column of the winning entry's
  position is raised by 1, but never past a column that is still 0: while
  the column before it is 0 the raise moves one column back (a win at
  position 3 with C = 1 and D = 0 raises D; with C = 0 it raises C). C can
  always be raised. A win also ends the run: the next entry is position 1.
- **Reset after eight losses.** When the symbol's eighth non-win in a row
  (since its latest win or latest reset) closes, all eight columns go back
  to 0 and the next entry is position 1 again. A break-even trade (net 0)
  is a non-win and counts towards the eight, as in the ladder.
- **Cap and freeze (proposal, kept from the earlier plan).** R is at most
  `RecoveryMaxRiskPercent` (1.28%) of the balance at placement. As in the
  ladder, once an entry's raw amount is above `RecoveryMaxRiskPercent` x
  `InitialCapital` (a fixed reference, so the freeze of one symbol never
  depends on another symbol's results; 24 November 2026), wins of the symbol
  that close after that entry was placed raise no step, until the next
  eight-loss reset or a new `RiskEpochDate`. A raw amount exactly at the
  cap is not above it.
- **What counts as a trade, and in which order** (the ladder's
  conventions, RSK-013 and RSK-017, restricted to the instance's symbol):
  one entry is everything with the same label (a partial fill, its
  remainder and partial closes belong together); it is closed when
  nothing of it is open or pending, and its result is the sum of its
  closed parts (profit, commission and swap). A win is a closed entry with
  a net result above zero (1e-9 tolerance). Entries placed before
  `RiskEpochDate` are not counted. Events are taken by time; at the same
  instant closes come before placements, closes in order of placement
  time then label, placements likewise.
- **Each pair on its own (owner decisions V of v0.12, confirmed for this
  rule).** Positions, columns, freeze and reset are kept per symbol from
  that symbol's bot entries only. The account-wide daily budget, kill
  switch and emergency guard (4.2) still apply to all symbols together.
- **Nothing is remembered.** The columns are rebuilt from the symbol's
  entries in broker data at every placement, so a restart gives the same
  amount. If the history cannot be read or is invalid, no order is placed.
- **What a losing run can cost.** With every step 0, eight losses in a row
  on one pair lose 1% plus costs. With raised steps a run costs more, at
  most 8 x 1.28% in theory, and then the pair starts again from 1%. Runs
  on several pairs add up in the account; the account-wide kill switch
  (8%) and daily budget (2%) are what stop them. Gaps and slippage make a
  loss larger than its risk.
- `SizingPlan` = `Recovery` uses `LadderGrowth` and not `LadderEnabled`,
  `RiskPercent`, `LadderDealRiskPercent`, `LadderFirstWeight` or
  `MaxRiskPercentPerTrade` (RSK-016). The ladder plan is unchanged and
  stays account-wide.

**At 200,000 USD (FTMO simulated capital, from v0.12)**

| Item | Amount |
|---|---|
| Risk per trade, Ladder (at most 0.5%) | at most 1,000 USD |
| Risk per trade, Recovery | 40.60 USD at position 1 with no step; the eight base amounts of a run sum to 2,000 (1%); at most 1.28% of balance (2,560 USD at 200,000) |
| Total open risk cap (1.5%) | 3,000 USD, only if `OpenRiskCapEnabled` (off by default from v0.12) |
| Daily risk budget (2%) | 4,000 USD |
| Drawdown kill switch (8%) | 16,000 USD |
| 2% monthly target | 4,000 USD |
| FTMO daily floor (2-Step) | Balance at 00:00 CE(S)T minus 10,000 USD |
| FTMO overall floor (2-Step) | 180,000 USD |

| Stop distance on EURUSD | Size at 1,000 USD risk (0.5%) | Margin at 1:30 (Swing) |
|---|---|---|
| 12 pips (smallest allowed) | 833,000 units (8.33 lots) | About 15% of the account |
| 20 pips | 500,000 units (5 lots) | About 9% |
| 50 pips | 200,000 units (2 lots) | About 4% |

- **The volume cap at 200,000 (owner decision X).** `MaxVolumeUnits` is
  3,000,000 units (30 lots) for the currency pairs and 1,000 ounces for
  gold. A forex trade can risk at most 3,000,000 x stop pips x 0.0001 USD:
  3,600 USD at the smallest stop of 12 pips, so a Recovery amount of
  2,560 USD fits at every allowed stop. The margin check binds first for
  large positions: 2,560 USD on a 12-pip EURUSD stop is 2,133,000 units,
  a margin of about 77,000 USD at 1:30 (about 38% of the account), which
  passes alone but not beside another large position. Gold: 1,000 ounces x
  the stop in USD, so 2,560 USD fits at stops of 2.56 USD and more.
- **Leverage.** The Swing account type has 1:30 leverage. The smallest allowed stop was raised from 8 to 12 pips so that three simultaneous trades still fit inside the margin check. This also narrows the range of position sizes, which suits FTMO's rule on consistent sizing. The Recovery plan sizes trades very differently by design.
- **Fills.** These sizes are normal for major pairs, but partial fills on limit orders and slippage on stops become more likely than with small sizes. Both are logged per trade and stress-tested in section 12.1.
- **Backtests** use a 200,000 USD starting balance (100,000 before v0.12) so sizes and commissions are realistic.

**Minimum practical account.** With a 1,000-unit minimum and a 30-pip stop, the smallest possible risk is about 3 USD, which is 0.5% of 600 USD. Below roughly that balance many trades will be skipped. This does not apply at 200,000 USD.

**What sizing cannot prevent.** A price gap through the stop (weekend, major news) can lose more than the planned risk. The news filter and Friday rules reduce this; they do not remove it. In the Recovery plan such a larger loss also raises the next trade's risk, because L is the money actually lost.

### 4.2 Account-level limits (all recalculated from broker data, nothing remembered)

| Limit | Default | How it is calculated | Effect |
|---|---|---|---|
| Total open risk | Off (`OpenRiskCapEnabled` = false from v0.12); `MaxOpenRiskPercent` 1.5% when on | Stop distance x volume of every bot position and pending order | When on: at most three trades at risk at 0.5% each |
| Same-direction exposure per currency | Off (`CurrencyCapEnabled` = false from v0.12); `MaxPositionsPerCurrency` 2 when on | Buying EURUSD counts as long EUR and short USD. For each currency, at most two bot positions or orders on the same side | When on: limits correlated exposure, for example long EURUSD, GBPUSD and AUDUSD together |
| Daily risk budget | 2% of initial capital (4,000 USD at 200,000; 1.5% before v0.12) | Measured the way FTMO measures its daily limit: from the balance at 00:00 CE(S)T. A new trade is allowed only if equity would still be within 4,000 USD of that balance even if every open stop, including the new one, were hit (commission included) | No new entries until the next CE(S)T day; pending orders cancelled |
| Monthly loss limit (v0.19, row BF) | 2% of initial capital (4,000 USD at 200,000); 0 = off | Closed result of the calendar month: the balance at 00:00 CE(S)T on the first day of the month (rebuilt from history) minus the current balance | No new entries until the next CE(S)T month; pending entry orders cancelled; open positions untouched |
| Drawdown kill switch | 8% | Highest closing balance since `RiskEpochDate` (from history) minus current equity | Halt (section 8.5). Resumes only when you set a new `RiskEpochDate` |
| FTMO emergency guard | Equity within 1% of initial capital (2,000 USD) of either FTMO floor | Daily: equity at or below the 00:00 CE(S)T balance minus 8,000 USD. Overall: equity at or below 182,000 USD | Close all positions, cancel orders, Halt. The only case where the bot closes trades for risk reasons |

Because these are computed from the account's own records, a restart cannot reset them. The balance at 00:00 CE(S)T is rebuilt from the current balance and the trades closed since then.

With the daily risk budget, a normal worst day loses about 4,000 USD against FTMO's 10,000 USD allowance (amounts at 200,000 USD). The emergency guard exists for abnormal events such as a gap through several stops; breaching an FTMO floor ends the account, so closing early is the lesser loss.

### 4.3 Circuit breakers and sanity caps

Protection against code errors rather than market risk.

| Check | Default | Action |
|---|---|---|
| Entries per symbol per day, counted over the instance's own family from v0.21 (row BR; over every bot trade of the symbol before) | 2 | Skip further signals |
| Entries per account per day | 6 | Skip further signals |
| Order requests per instance per hour | 20 | Halt |
| Order requests per instance per day | 100 | Halt. Five instances stay far below FTMO's 2,000-a-day limit |
| Unhandled errors per hour | 5 | Halt |
| Calculated risk above `SanityCapPercent` (0.55%) of balance | Off (`SanityCapEnabled` = false, owner decision of 24 November 2026) | When on: skip and alert |
| Volume above `MaxVolumeUnits` | Per symbol, from the profile of 7.1 (automatic from v0.14): 3,000,000 units for the forex pairs, 1,000 for gold (ounces); 500,000 and 200 before v0.12 | Skip and alert |
| Stop or target on the wrong side of entry | n/a | Skip and alert |

**What bounds a single trade (defaults of v0.12: sanity cap, open-risk cap
and currency cap off).** As the code stands (RSK-002, RSK-006,
PreTradeFilters), with the owner decisions S, W and X:

- **Live:** the account-wide **daily risk budget** (4.2): the new trade's
  risk at its stop plus its commission, plus today's realised loss and the
  worst case of every open bot position and pending order of all symbols,
  must not exceed 2% of initial capital (4,000 USD). For a trade on an
  empty day this is 4,000 USD; the budget also caps everything open
  together at 2% plus today's realised profit. Then **`MaxVolumeUnits`**
  (3,000,000 units; gold 1,000 ounces) and the broker's largest volume,
  and the **margin check** (free margin after the trade at least 50% of
  equity). The **sanity cap** only if `SanityCapEnabled` is on.
- **In backtests** the daily budget only writes "would block" (8.5,
  decision C) and bounds nothing, so a trade is bounded only by
  `MaxVolumeUnits`, the broker's largest volume and the margin check (and
  the sanity cap if on), and the five instances can be at risk together
  beyond 2% (up to 6.4% with Recovery at its cap). The simulation tools
  apply the daily budget afterwards.

`MaxVolumeUnits` and the broker's volume limit are the only bounds that do
not use the symbol's pip size and pip value. The sanity cap and the daily
budget compute money from the same stop price, pip size and pip value, so
bad price data or a wrong pip value from the broker would deceive both
alike. None of these limits covers a loss beyond the stop (a gap or
slippage); the kill switch and the emergency guard act afterwards. With
`SanityCapEnabled` = true and the Recovery plan, every Recovery amount
above `SanityCapPercent` of balance is skipped (1,100 USD at 200,000 with
0.55%), so the percent has to be at least `RecoveryMaxRiskPercent` for the
plan to work as the owner described.

## 5. Orders and execution

### 5.1 Filters checked before placing an order

- Time is inside `SessionStartUtc` to `SessionEndUtc` (00:00 to 24:00, all day, by default from v0.14; 07:00 to 17:00 UTC for the Fvg model and Breakout), and before `FridayNoEntryUtc` (12:00) on Fridays.
- Current spread is at most `MaxSpreadPips` (1.5 pips for the forex pairs, 0.40 USD of price for gold, from the symbol profile of 7.1).
- The symbol's market is open.
- No existing bot position or pending order of the instance's own family on the symbol (row BP, v0.21; until v0.20 every bot trade of the symbol counted).
- Not inside a news window; calendar data is valid (section 6).
- Bot state is Running (not Recovering or Halted).

### 5.2 Order format

- A pending order with stop loss, take profit and expiry attached at placement: a limit order in ZoneFvg mode (both entry models), a stop order in Breakout mode (v0.10). These live on the broker's server and keep working when the bot is offline. An order of the other type is never sent: a breakout signal is only ever placed as a stop order and a zone signal only ever as a limit order (fail closed).
- **Label:** `ZFVG|v1|<symbol>|<zoneId>`. Identifies the bot, its version, and the zone. In Breakout mode the breakout id of 3.7 takes the place of the zone id.
- **Comment:** planned entry, stop, target, risk amount and a short hash of the parameters. This is the trade's memory; it is stored at the broker and comes back in positions and history.

### 5.3 Idempotent placement

1. Immediately before sending, query the broker for any order or position with this zone's label. If one exists, do nothing.
2. Send the order with a synchronous call and read the result.
3. On success, verify the order now appears with the expected stop, target and expiry.
4. On failure with a clear rejection (bad volume, market closed, no money): log, mark Skipped, do not retry.
5. On an unclear outcome (timeout, disconnected, technical error): **do not resend.** At the next bar close, repeat step 1. Resend only if nothing exists at the broker, the signal is at most one bar old and price has not traded through the entry. For a stop order (v0.10) "traded through" means that a closed bar reached the signal's entry: its high for a buy, its low for a sell. "Nothing exists at the broker" includes the history (v0.10, added on 22 November 2026): if a trade with this label has closed since the signal's confirmation, the order was applied, filled and closed, and nothing is resent; if the history cannot be read (no list, or a list with a missing entry), nothing is resent either.

### 5.4 After a fill

- Confirm the position has a stop loss and take profit. If the stop is missing, set it from the comment data. If that fails twice, close the position and alert.
- Partial fills are kept as a normal position; the unfilled remainder dies at order expiry.

### 5.5 Open position management (v1 baseline)

- No break-even move and no trailing stop. The trade ends at stop, target or Friday close. In SessionRange mode it also ends at the timed exit of 3.8 (added on 23 November 2026).
- Friday 20:00 UTC: close positions and cancel pending orders. If the market is already closed then (an early close before a holiday), no request is sent; the positions are closed and the orders cancelled when the market reopens (v0.9).

## 6. News filter

### 6.1 Rule

For each symbol, the relevant currencies are its base and quote (EURUSD: EUR and USD). For gold (XAUUSD) they are XAU and USD; no calendar publishes XAU events, so gold is blocked by USD events only (and by "All" events and manual blackouts).

- **News window:** from `NewsBeforeMin` (30) minutes before to `NewsAfterMin` (30) minutes after every high-impact event for a relevant currency.
- **No new orders** inside a window.
- **FVG made by news is not a signal:** if any of the three FVG bars overlaps a window, the signal is skipped.
- **Breakout made by news is not a signal (v0.10):** in Breakout mode, if the confirming bar overlaps a window, the signal is skipped.
- **CHoCH made by news is not a signal (v0.11):** with the Choch entry model, if the confirming bar overlaps a window, the signal is skipped (**proposal**, the same rule as for a breakout).
- **Pending orders never sit through news:** when an order is placed, its expiry is set to the earliest of the normal expiry, the next window's start and, from v0.23 (row CD), the end of the coverage of the calendar that is trusted at that moment (6.2). Beyond that end the bot does not know the windows, so no order rests there. If that leaves under 15 minutes, the signal is skipped. Because expiry is enforced by the broker, this works even if the bot is offline.
- **Open positions** are left alone in the baseline; their stops are at the broker. Closing before news is a variant to test (section 12.4).

### 6.2 Calendar data

cTrader has no confirmed built-in calendar feed for bots, so the calendar comes from outside through a small provider interface with three sources.

| Source | Used when | Notes |
|---|---|---|
| Two live feeds over HTTP | Live and demo | Event time, currency and impact from each feed, combined as described below |
| Embedded history | Backtests | High-impact events for the traded symbols' currencies over the test period (gold adds none: its currency is USD), compiled into the bot. cTrader's HTTP calls during a backtest return today's data, not historical data, so the live feed must be off in backtests |
| Manual list | Any time | `ExtraBlackouts` parameter for unscheduled events and holidays |

**Live feed handling**

- Fetch at start and every `NewsRefreshHours` (4). Never more than once an hour, including across restarts, so a restart loop cannot trigger the provider's rate limit.
- Validate every download: it must parse, contain events, and cover the current week. A failed or invalid download never replaces good data.
- **Coverage (as built; written down in v0.23).** An accepted Forex Factory download covers the bot's news week that contains the time of the download: Monday 00:00 UTC up to, not including, the next Monday 00:00 UTC. The Forex Factory file itself runs from Sunday to Saturday. Until v0.23 the file of the new week was therefore accepted on a Sunday only when it held an event before Monday 00:00 UTC, and it then still covered only to that time. **From v0.24 (row CG):** a download made on a Sunday (UTC) that holds at least one event of the next news week is accepted and covers from 00:00 UTC of that Sunday to the end of the next news week; while no such download has been accepted, the data of the ending week stays in use, as long as it is trusted (6.3), until Monday 00:00 UTC. The embedded history of a backtest covers from the Monday of its first event's week to the Monday after its last event's week. The calendar is available while trusted data covers the current time (6.3), and the end of the coverage bounds the life of every order (6.1).
- Keep the last good copy in local storage.
- All times converted to UTC on load.
- HTTP calls must not delay bar processing; they run on a timer between bars.

**Live sources**

| | Forex Factory weekly export | ShowMyTrades calendar API |
|---|---|---|
| Cost and key | Free, no key | Free, no key |
| Looks ahead | Current week only | Up to 30 days |
| Impact rating | High, medium, low; the rating most retail traders follow | High, medium, low; assigned by the provider |
| Times | Need converting to UTC | Already UTC |
| Request limits | About two requests per five minutes; file refreshed hourly | 600 per minute; responses cached 15 minutes |
| Terms | No official API or agreement | States that automated and commercial use is allowed |
| Weakness | Unofficial; one week of data | Small provider; no promise of completeness or timing |

**Owner decision 2026-11-14:** run on Forex Factory alone. The ShowMyTrades column above is kept for reference; it is not built until the owner supplies a real sample. With one feed, "one feed down" means no feed, so the fail-safe (6.3) blocks entries.

**How the two are combined** (when a second feed is added)

- An event is treated as high impact if **either** feed rates it high.
- If one feed is down, the other is used alone and an alert is sent.
- Both downloads are cached. The cache is trusted for up to `NewsMaxCacheHours` (48) without a successful refresh.
- Each feed's events are logged, so their differences can be reviewed weekly and a weak feed replaced.

**Why two.** Neither free feed comes with a service guarantee, so each backs up the other. Forex Factory's ratings are also the ones in the backtest history (6.4); treating an event as high impact when either feed says so keeps the live filter at least as strict as the backtested one.

### 6.3 Fail-safe

If neither feed has refreshed within `NewsMaxCacheHours`, or the cached data does not cover the current time, `NewsFailMode` = Block applies: no new entries until a feed returns, and an alert is sent. Existing trades are unaffected.

### 6.4 Backtest parity

The same filter code runs in backtests using the embedded history. Results are reported with the filter on and off, so its effect is measured rather than assumed.

**Building the history file (phase 4)**

- **Main source:** a public archive of the Forex Factory calendar covering January 2007 to April 2025.
- **Top-up:** April 2025 to November 2026 from a second source (section 6.5), then kept current from the live feeds' own logs.
- **Keep only** high-impact events for USD, EUR, GBP, JPY and AUD.
- **Checks before use:** confirm the archive's time zone and convert to UTC; spot-check at least 30 known releases (payrolls, CPI, central bank decisions) against the official schedules; check daylight-saving weeks specifically.
- The archive was collected from a public website for research use. It is used here for personal backtesting only and is not redistributed.

### 6.5 Other options considered

| Option | Cost | Why not chosen |
|---|---|---|
| financecalendar.com | Free key: 100 responses a month. Paid from 9.99 USD a year | Free allowance is too small for refreshing several times a day; history is limited. A reasonable cheap third feed if one of the two proves weak |
| biquote.io | Free, no key | About 90 days of data each way; limits and terms not stated |
| JBlanked News API | Free key: one request per five minutes. Paid tier reported at 47 USD a month | Usable as a replacement feed; details could not be verified |
| Financial Modeling Prep | Free plan of 250 calls a day; paid plans from roughly 20 to 30 USD a month | Has an impact field and about ten years of history, so it is the first candidate for the history top-up. Whether the free plan includes the calendar needs a test call |
| EODHD | About 20 to 60 USD a month | Paid, with no clear advantage for this use |
| Trading Economics | Calendar access reported as enterprise-only, or from about 149 USD a month | Far more than this bot needs |
| Finnhub | Calendar only on a 3,500 USD a month plan | Not realistic |
| FXStreet, Benzinga | Licensed, price on request | Aimed at brokers and publishers |

If you later want a single paid provider with an account and support, Financial Modeling Prep is the one to test first.

## 7. Parameters

Only the four marked **Optimise** are searched. New in v0.2 are marked (new).

In Breakout mode (v0.10) the zone and gap parameters produce no signals (SwingStrength, ImpulseAtrMult, MaxImpulseBars, MaxBaseBars, RequireBos, MinZoneAtr, MaxZoneAtr, ConfirmWindowBars, MinFvgAtr, EntryLevelPct, StopBufferAtr, MinFvgSpreadMult, MinRoomR); they still set the amount of history the bot loads, which is the same in both modes. The searched parameters are three: BiasEmaPeriod, BreakoutStopAtr and RewardRisk.

| Parameter | Default | Role | Test range |
|---|---|---|---|
| EntryMode (new in 0.10) | SessionRange (ZoneFvg in v0.14 and v0.15, Breakout until v0.13; rows AA, AS) | Entry mode of the instance: Breakout, ZoneFvg, SessionRange, Overnight or LevelBreak (section 3; Overnight from v0.18, row AZ; LevelBreak from v0.21, row BO) | Both are backtested |
| EntryModel (new in 0.11) | Fvg (Choch in v0.14 and v0.15, Fvg until v0.13; rows AA, AS) | Trigger in ZoneFvg mode: Fvg or Choch (3.9). Choch with another EntryMode is refused, so Breakout and SessionRange need Fvg | Both are backtested |
| RequireSweep (new in 0.11) | false | Choch: a sweep of an M15 swing must come before the change of character | Test false and true |
| ChochWindowBars (new in 0.11) | 32 (proposal) | Choch: M15 bars after the touch in which the change of character must come | Fixed |
| ChochUseBias (new in 0.11) | true (false until v0.13; row AA) | Choch: also require the D1 bias of 3.1 | Test false and true |
| ChochStopAtDistal (new in 0.11) | false (proposal) | Choch: stop beyond the zone's distal line too, not only beyond the low since the touch | Test false and true |
| ChochTargetBufferAtr (new in 0.11) | 0.1 (proposal) | Choch: target this far (x ATR H4) before the next opposing level | Fixed |
| ChochMinStopPips (new in 0.11) | 0 = automatic (7.1): 5 pips for the forex pairs, 3.00 USD of price for gold (both proposals of 0.11); until v0.13 the default was 5 and the gold file set 3 | Choch: smallest allowed stop, in place of MinStopPips | Per symbol |
| MinRewardRisk (new in 0.11) | 2.0 | Choch: smallest target distance in R (owner: at least 1:2) | Fixed |
| BreakoutEntryBufferAtr (new in 0.10) | 0.1 | Breakout entry beyond the confirming bar (x ATR M15) | Fixed |
| BreakoutStopAtr (new in 0.10) | 1.0 | Breakout stop distance (x ATR H4) | **Optimise** (Breakout mode) 0.75 to 1.5, step 0.25 |
| BiasTimeFrame | D1 | Trend filter timeframe | Fixed |
| ZoneTimeFrame | H4 | Zone timeframe | Fixed |
| BiasEmaPeriod | 50 | Trend EMA | **Optimise** 50, 100, 200 |
| AtrPeriod | 14 | All ATR values | Fixed |
| SwingStrength | 3 | Bars each side of a swing | Fixed |
| ImpulseAtrMult | 2.0 | Minimum impulse size | **Optimise** 1.5 to 3.0, step 0.5 |
| MaxImpulseBars | 3 | Bars in an impulse leg | Fixed |
| MaxBaseBars | 3 | Bars in a base | Fixed |
| RequireBos | true | Impulse must break structure | Test on and off |
| MinZoneAtr / MaxZoneAtr | 0.2 / 1.5 | Zone height limits | Fixed |
| MaxZoneAgeBars | 120 | Zone expiry | Fixed |
| ConfirmWindowBars | 16 | Bars allowed for the FVG | Fixed |
| MinFvgAtr | 0.25 | Minimum gap height | **Optimise** 0.15 to 0.45, step 0.10 |
| MinFvgSpreadMult (new) | 3 | Gap height versus spread | Fixed |
| EntryLevelPct | 50 | Entry depth into the gap | Test 0, 50, 100 |
| EntryExpiryBars | 8 | Limit order life | Fixed |
| StopBufferAtr | 0.1 | Stop buffer | Fixed |
| MinStopPips | 0 = automatic (7.1): 12 pips for the forex pairs (was 8), 5.00 USD of price for gold (row BS; 8.00 USD in v0.14 to v0.20; v0.13 wrote 8 for a pip of 1 USD, earlier versions 800 for a pip of 0.01 USD) | Smallest allowed stop | Per symbol |
| MaxStopAtr | 2.0 | Largest allowed stop (x ATR H4) | Fixed |
| RewardRisk | 2.0 | Target in R | **Optimise** 1.5 to 3.0, step 0.5 |
| MinRoomR | 1.5 | Clear space to opposing zone | Fixed |
| CostToRiskMax (new) | 0.10 | Costs as a share of stop distance | Fixed |
| RiskPercent | 0.6 (row BT; 0.75 in v0.16 to v0.20, 0.5 until v0.15) | Risk per trade; with `LadderEnabled` = false (the default from v0.14) every trade uses it, halved by the drawdown brake (4.1) | Fixed |
| DrawdownBrakePercent (new in 0.16) | 0 (3 in v0.16 and v0.17; row BC) | Drawdown brake of 4.1: distance below the peak balance, in percent of the peak, from which fixed sizing uses `RiskPercent` x `DrawdownBrakeFactor`; 0 = off. At least 0 and below `MaxDrawdownPercent` | Fixed |
| DrawdownBrakeFactor (new in 0.16) | 0.5 | Drawdown brake: multiplier of `RiskPercent` while braked; greater than 0 and at most 1 | Fixed |
| LadderEnabled | false (true until v0.13; row AB) | The ladder of RSK-013 on (true) or the fixed `RiskPercent` (false), with `SizingPlan` = Ladder. The one value the owner switches by hand | Both are backtested |
| SizingPlan (new in 0.12) | Ladder | How the risk of a new trade is set: `Ladder` (RSK-013, unchanged) or `Recovery` (4.1.1) | Both are backtested |
| RecoveryRunLossPercent (new in 0.13; replaces RecoveryFirstRiskUsd of 0.12) | 1.0 | Recovery: the eight base amounts of a losing run together, in percent of initial capital (4.1.1) | Fixed |
| RecoveryMaxRiskPercent (new in 0.12) | 1.28 | Recovery: largest risk of one trade, in percent of balance; a raw amount above it freezes the symbol's steps until the eight-loss reset (proposal) | Fixed |
| MaxOpenRiskPercent | 1.5 | Total open risk, when `OpenRiskCapEnabled` | Fixed |
| OpenRiskCapEnabled (new in 0.12) | false | Total open-risk cap on or off (4.2) | Fixed |
| MaxPositionsPerCurrency | 2 | Correlation cap, when `CurrencyCapEnabled` | Fixed |
| CurrencyCapEnabled (new in 0.12) | false | Same-direction currency cap on or off (4.2) | Fixed |
| DailyLossLimitPercent | 2 (1.5 before v0.12) | Daily stop | Fixed |
| MaxDrawdownPercent | 8 | Kill switch | Fixed |
| MonthlyLossLimitPercent (new in 0.19) | 2 | Monthly loss limit of 4.2 (row BF); 0 = off; at least 0 and below `MaxDrawdownPercent` | Fixed |
| InitialCapital (new in 0.6) | 100,000 (FTMO Instant, row BG; 200,000 in v0.12 to v0.19, 100,000 before v0.12) | Base for FTMO percentages; in a backtest it must equal the starting capital | Fixed |
| DayResetZone (new in 0.6) | Europe/Prague | Day boundary at 00:00 CE(S)T, as FTMO uses | Fixed |
| FtmoDailyLossPercent / FtmoMaxLossPercent (new in 0.6) | 3 / 10 (5 / 10 until v0.19; row BH) | FTMO's own limits; FTMO Instant from v0.20 | Per product |
| FtmoMaxLossMode (new in 0.20) | TrailingBalance | `Static` (2-Step) or `TrailingBalance` (Instant): how the guard's overall floor is placed (row BI) | Per product |
| FtmoGuardBufferPercent (new in 0.6) | 0.5 (1 until v0.19; row BI) | Distance from an FTMO floor at which the emergency guard acts | Fixed |
| ConsistencyMaxPercent (new in 0.20) | 30 | Consistency readout of row BK; 0 = no readout | Fixed |
| RewardPeriodStartDate (new in 0.20) | empty (= `RiskEpochDate`) | Start of the consistency count, the date of the last reward (row BK) | Set by hand after a reward |
| MaxRequestsPerDay (new in 0.6) | 100 | Order requests per instance per day | Fixed |
| RiskEpochDate (new) | First live day; empty in a backtest means the backtest's first day (added 23 November 2026) | Start date for drawdown measurement | Set manually live |
| MaxEntriesPerSymbolPerDay (new) | 2 | Circuit breaker; counts the instance's own family from v0.21 (row BR) | Fixed |
| MaxEntriesPerDay (new) | 6 | Circuit breaker | Fixed |
| MaxVolumeUnits (new) | 0 = automatic (7.1): 3,000,000 units (30 lots) for the forex pairs, 1,000 ounces for gold; until v0.13 the default was 3,000,000 and the gold file set 1,000; 500,000 and 200 before v0.12 | Size sanity cap; always on | Per symbol |
| SanityCapEnabled (new in 0.12) | false | The check "calculated risk above SanityCapPercent of balance" (4.3) on or off | Fixed |
| SanityCapPercent (new in 0.12) | 0.55 | Its limit when it is on | Fixed |
| SessionStartUtc / SessionEndUtc | 00:00 / 24:00 (from v0.14, row AA; 07:00 / 17:00 until v0.13, still the setting for the Fvg model and Breakout; 24:00 is accepted as the end from v0.11, not in Breakout mode) | Trading window | Fixed |
| FridayNoEntryUtc (new) | 12:00 | Last entry time on Friday | Fixed |
| FridayCloseUtc | 20:00 | Weekend flat time | Fixed |
| MaxSpreadPips | 0 = automatic (7.1): 1.5 pips for the forex pairs, 0.40 USD of price for gold (v0.13 wrote 0.4 for a pip of 1 USD, earlier versions 40 for a pip of 0.01 USD) | Spread filter | Per symbol |
| NewsEnabled (new) | true; in a backtest whose embedded news history has no events the filter is off for that run and the start log says so (added 23 November 2026) | News filter on or off | Test on and off |
| TrendSlowEmaPeriod (new in v0.10) | 200 (0 = off) | Breakout trend filter (3.1) | Test 0 and 200 |
| BreakoutLastConfirmUtc (new in v0.10) | 08:00 (17:00 = off) | Latest close time of a confirming bar (3.7) | Test 08:00 and 17:00 |
| RangeStartNy / RangeEndNy (added 23 November 2026) | 19:00 / 03:00 | SessionRange: the range window, New York time (3.8) | Fixed |
| RangeLastEntryNy (added 23 November 2026) | 12:00 | SessionRange: the day's order ends, New York time | Fixed |
| RangeExitNy (added 23 November 2026) | 16:30 | SessionRange: an open position is closed, New York time | Fixed |
| RangeMinWidthAtr (added 23 November 2026) | 0.5 | SessionRange: smallest range, in ATR(D1) | Test 0 and 0.5 |
| RangeStopAtr (added 23 November 2026) | 1.0 | SessionRange: stop distance, in ATR(H4) | Fixed |
| RangeTrendFastEma (new in 0.17) | 20 | SessionRange: direction from D1 EMA(this) against D1 EMA(`BiasEmaPeriod`); 0 = close against EMA(`BiasEmaPeriod`) as in 3.1 (row AY) | Fixed |
| RangeTrendConfirm (new in 0.22) | true | SessionRange: the last closed D1 close must also be above (long) or below (short) D1 EMA(`RangeTrendFastEma`) (row BX); false = off; true is refused when `RangeTrendFastEma` is 0 | Fixed |
| NightEntryNy / NightLatestNy (new in 0.18) | 18:15 / 19:00 | Overnight: the evaluation bar closes at or after the first and before the second, New York time (3.10) | Fixed |
| NightExitNy (new in 0.18) | 02:45 | Overnight: an open position is closed, New York time | Fixed |
| NightEntryBufferAtr (new in 0.18) | 0.03 | Overnight: buy stop above close + spread, x ATR(M15) | Fixed |
| NightStopAtr (new in 0.18) | 1.0 | Overnight: stop distance, x ATR(D1) | Fixed |
| NightTargetR (new in 0.18) | 5.0 | Overnight: safety target, in R | Fixed |
| NightOrderMinutes (new in 0.18) | 60 | Overnight: life of the buy stop after the evaluation bar | Fixed |
| LevelLookbackDays (new in 0.21) | 20 | LevelBreak: number of closed D1 bars whose highest high and lowest low are the levels (3.11); from 2 to 100 | Fixed |
| LevelTrendFastEma (new in 0.21) | 20 | LevelBreak: direction from D1 EMA(this) against D1 EMA(`BiasEmaPeriod`); from 2 to `BiasEmaPeriod` − 1 | Fixed |
| LevelStartNy (new in 0.21) | 18:15 | LevelBreak: the evaluation bar is the first that closes at or after it, New York time | Fixed |
| LevelLastEntryNy (new in 0.21) | 12:00 | LevelBreak: the day's order ends, New York time | Fixed |
| LevelExitNy (new in 0.21) | 16:30 | LevelBreak: an open position is closed, New York time | Fixed |
| LevelStopAtr (new in 0.21) | 2.0 | LevelBreak: stop distance, x ATR(H4); greater than 0 and at most 10 | Fixed |
| LevelStaleHours (new in 0.22) | 5 | LevelBreak: hours after the entry at which a position on the losing side of its entry is closed (row BY); 0 = off; from 0 to 24 | Fixed |
| NewsBeforeMin / NewsAfterMin (new) | 30 / 30 | Window around events | Fixed |
| NewsFailMode (new) | Block | Behaviour without calendar | Fixed |
| NewsSources (new in 0.3) | ForexFactory | ForexFactory only until a second feed is added (owner decision 2026-11-14) | n/a |
| NewsMaxCacheHours (new in 0.3) | 48 | Longest time without a successful refresh | Fixed |
| NewsRefreshHours (new) | 4 | Feed refresh interval | n/a |
| ExtraBlackouts (new) | empty | Manual blackout list | n/a |
| HeartbeatUrl (new) | empty | External monitor address | n/a |
| TelegramBotToken / TelegramChatId (new in 0.3) | empty | Telegram alerts. Kept in the parameter file, never in code | n/a |

### 7.1 Automatic symbol profile (v0.14, owner request of 24 November 2026)

Four values differ between the currency pairs and gold: `MaxSpreadPips`, `MinStopPips`, `ChochMinStopPips` and `MaxVolumeUnits`. Each defaults to 0, which means automatic. No other parameter is in pips or in units (decision D). The rules below run once at start, in every entry mode, before the core is built; the core then works with the effective values as before.

**Which profile.** From the symbol's base and quote asset names as the broker reports them (cTrader `Symbol.BaseAsset` and `Symbol.QuoteAsset`), compared without regard to case:

- **Gold:** base XAU and quote USD.
- **Currency pair:** base and quote both one of USD, EUR, GBP, JPY, AUD, NZD, CAD, CHF, SEK, NOK, DKK, SGD, HKD, MXN, ZAR, PLN, HUF, CZK, TRY, CNH. The pip size must be the standard one, 0.0001, or 0.01 when the quote is JPY (relative tolerance 1e-9); any other pip size is refused, because every currency-pair value is written in standard pips.
- **None:** anything else (other metals such as XAG, indices, crypto, gold quoted in another currency).

**The profile's values.**

| Value | Currency pair | Gold |
|---|---|---|
| MaxSpreadPips | 1.5 pips | 0.40 USD of price |
| MinStopPips | 12 pips | 5.00 USD of price (8.00 until v0.20, row BS) |
| ChochMinStopPips | 5 pips | 3.00 USD of price |
| MaxVolumeUnits | 3,000,000 units | 1,000 units (ounces) |

**Automatic value (0).** A currency pair uses its value as written. Gold's price values are converted to pips with the symbol's pip size, `Symbol.PipSize` at start: pips = USD / PipSize, rounded to 9 decimals (midpoint away from zero). Pip 1: 0.4, 5 and 3. Pip 0.1: 4, 50 and 30. Pip 0.01: 40, 500 and 300. Profile None with any value at 0: the bot refuses to start and says that the symbol has no automatic profile and the value must be set.

**Value set by hand (not 0).** Used as given, in pips (units for `MaxVolumeUnits`), after a check against the profile, in price for gold (value x PipSize) and in pips for a currency pair. The bot refuses to start (fail closed) when the value is outside one tenth to ten times the profile's value, both ends accepted:

| Value | Currency pair, accepted | Gold, accepted |
|---|---|---|
| MaxSpreadPips | 0.15 to 15 pips | 0.04 to 4.00 USD of price |
| MinStopPips | 1.2 to 120 pips | 0.50 to 50 USD |
| ChochMinStopPips | 0.5 to 50 pips | 0.30 to 30 USD |
| MaxVolumeUnits | 300,000 to 30,000,000 units | 100 to 10,000 ounces |

So gold's old file value `MaxSpreadPips` 0.4 is accepted at a pip of 1 (0.40 USD) and refused at a pip of 0.01 (0.004 USD), and the forex default 1.5 typed on gold at a pip of 0.01 (0.015 USD) is refused. Profile None: a value set by hand is used without this check. Negative values and values that are not finite numbers are refused as before. The refusal names the parameter, the value, the symbol, its pip size, the value in price for gold, the accepted range and the automatic value.

**Spread at start.** When the spread at start is above the effective `MaxSpreadPips` (both in price), one Log line says so and that entries are skipped while it lasts. It is not a refusal: the spread at a backtest's first tick or at the daily roll-over says little about the trading hours.

**Start line.** The core's start line ends with `profile=<Fx|Gold|None> pipSize=<value>` and the four effective values, followed by the list of those that were automatic (format in requirement EXE-032).

**Parameter hash.** An automatic `MaxSpreadPips`, `MinStopPips` or `ChochMinStopPips` is written into the hash text as the profile's value in the profile's own unit (for example `MaxSpreadPips=auto:0.4USD;` for gold, `MaxSpreadPips=auto:1.5pips;` for a currency pair), not as pips. The same settings then give the same hash whatever pip size the broker reports, and a later change of a profile value changes the hash. A value set by hand is written as before, so every hash of earlier settings stays what it was. `MaxVolumeUnits` is a risk value and, as before, not in the hash.

## 8. Reliability and recovery

### 8.1 Principles

1. **The broker holds the truth.** Orders, positions and history at the broker are the only record of what the bot did. Local memory and local files are a convenience and are never required.
2. **Protection lives at the broker.** Stop loss, take profit and order expiry are attached when the order is created, so they work with the bot offline.
3. **Start, restart and reconnect are one procedure.** The bot always assumes it may have been away.
4. **Never act on the past.** Signals found while catching up are recorded and discarded.
5. **Fail closed.** Doubt means no new trades.

### 8.2 What happens during an outage

| Item | While the bot is offline |
|---|---|
| Open position | Stays open; closes at its stop or target at the broker |
| Pending limit order | Stays at the broker; may fill (with stop and target attached) or expire on schedule |
| News protection for pending orders | Still works, because expiry was set before the window |
| New signals | Missed. They are not taken late |
| Friday close | **Not performed.** A position can stay open over the weekend with its stop and target. This is the main residual risk; see 8.6 |
| Risk limits | Not enforced while offline, but no new trades can open either |

### 8.3 Recovery procedure

Runs at every start and after every reconnect. The bot is in state **Recovering** and cannot trade until it finishes.

1. **Wait for connection and data.** Confirm the server is connected and the latest closed M15 bar is recent. Load at least 300 D1 bars, 500 H4 bars and 3,000 M15 bars, loading more history if needed. If there are too few bars or the data is stale, stay in Recovering and alert. A gap that is still there after reloading the history is the broker's data (an early close, a broker outage): it is accepted and reported, not a reason to stay in Recovering (v0.9, decision A). Time outside the symbol's trading sessions, such as gold's daily break, is not a gap where the broker's session list is in use. As built it is not in use (row CL of v0.25), so recovery accepts gold's daily breaks like every other gap in the broker's data and counts them in its report. In Breakout mode the D1 series is stale after one bar length of open-market time since the close of its last bar, not two, because the last closed D1 bar is the reference (v0.10, added on 22 November 2026). The same holds in LevelBreak mode, whose levels come from the D1 bars (v0.24, row CJ). Closed time in between delays this check: a missing Friday bar is seen only from Monday 02:00 UTC on. It is the early alert; the guard against trading on such a reference is the one-day life of a reference (3.7).
2. **Rebuild the signal layer.** Replay the stored bars through the same detection code with trading switched off. This restores every zone and its state exactly as if the bot had never stopped.
3. **Read the broker.** List positions, pending orders and recent history carrying the bot's label for this symbol.
4. **Adopt positions.** For each position: match it to its zone by id, read its plan from the comment, and check it has a stop loss and take profit. Missing stop: set it from the comment. Cannot set: close the position and alert.
5. **Check pending orders.** Keep an order only if it has a stop, a target and an expiry and its zone is still valid. Otherwise cancel it.
6. **Handle strangers.** A labelled position whose zone cannot be found (for example after a parameter change) is kept with its existing stop and target, included in risk totals and Friday close, and reported.
7. **Backfill the journal** with trades that opened or closed while the bot was away.
8. **Recalculate limits** from history (daily loss, drawdown, open risk, daily entry counts).
9. **Catch up on duties.** If it is past Friday close, close positions now. If a limit is breached, cancel pending orders. On a Sunday (UTC) the weekend close leaves alone an order created, and a position opened, at or after 00:00 UTC of that Sunday: it belongs to the new week (v0.24, row CI).
10. **Report and resume.** Write a recovery report (positions adopted, orders kept or cancelled, zones active, downtime length), send it as an alert, and switch to Running.

### 8.4 Connection handling

- Subscribe to the server's connected and disconnected events. On disconnect: mark the state, stop sending requests. On reconnect: run the recovery procedure.
- Under cTrader CLI a user reported that reconnection restarts the bot's start routine instead of raising the connected event. Running the same recovery from both places covers either behaviour.
- Do not rely on a connection flag before trading. Send the request, read the result, and follow section 5.3.
- After reconnect, check the bar series for gaps and reload history before resuming. A gap still there after the reload is accepted (8.3 step 1).
- **A gap between two bars received while running (v0.25, row CL).** A bar that exists at the broker and did not reach the bot blocks entries (state Blocked, 8.5) until recovery has reloaded and replayed the history. Bars that do not exist at the broker are not missing: when the broker's series holds the arriving bar and the bar the bot processed last and no bar between the two, the gap is accepted at once, with one journal line and no alert, and the arriving bar is processed and traded like every bar. This is how the bot passes gold's daily break from 17:00 to 18:00 New York time, an early close and a holiday, as it always passed the weekend. Until v0.24 every such gap blocked until the next timer event, and the signal of the bar after the break was lost.
- **A bar passed twice (v0.25, row CN).** A bar that the core has already processed is ignored, and the journal line says whether it was the same bar (`same=yes`, `same=no` or `same=unknown`).
- Use server time only, never the machine's clock.

### 8.5 Bot states

| State | New orders | Open trades | Leaves the state when |
|---|---|---|---|
| Recovering | No | Protected at broker; Friday close and the emergency guard still run (v0.9) | Recovery completes |
| Running | Yes | Managed | n/a |
| Blocked | No | Managed | Cause clears (calendar back, daily limit resets, data restored) |
| Halted | No; pending orders cancelled | Managed; Friday close still runs | Kill switch or emergency guard: new `RiskEpochDate` after review. Error storm: next CE(S)T day or manual restart |

**Backtests (v0.9, decision C).** In a backtest the bot does not halt: a halt, and the daily budget's block, are only written to the Log as "would halt" or "would block", and the bot keeps trading. The simulation tools (12.1 steps 7 to 9) apply the account limits and FTMO's rules to the complete trade list. This is automatic in backtests and never applies live.

The bot never stops its own process when halted. It keeps running in a non-trading state, which avoids restart loops and keeps Friday close and alerts working.

Every event handler is wrapped so that one error is logged and counted but cannot crash the bot.

### 8.6 Known residual risks

| Risk | Mitigation | What remains |
|---|---|---|
| Offline across Friday close | No entries after Friday 12:00 UTC; heartbeat alert so you can close from the phone app | Weekend gap on an open trade |
| Price gaps through the stop | News filter, Friday rules | Loss above 0.5% on rare events |
| Unscheduled news | `ExtraBlackouts`; stops at broker | Cannot be predicted |
| Calendar provider wrong or late | Validation, cache, fail-closed | A missed or mistimed event |
| Broker-side outage | None possible from the bot | Depends on broker |
| Bars that the platform adds later inside a gap that was accepted (8.3 step 1, 8.4) | The next recovery (a start, a reconnect, or a later gap that the broker's series does not confirm) rebuilds the signal layer from the series as it then is | Until then the signal layer works without those bars. Recovery reads the series once more and then accepts the gap too, so this limit is as old as decision A of v0.9 |
| Platform bugs | Defensive checks, pinned CLI version, demo testing before each upgrade | Small |

## 9. Architecture

### 9.1 Modules

| Module | Responsibility |
|---|---|
| MarketData | D1, H4 and M15 series, ATRs, EMA, gap checks |
| BiasFilter | Long, short or neutral from D1 |
| SwingDetector | Confirmed swing highs and lows on H4 |
| ZoneDetector | Section 3.2; creates zones with deterministic ids |
| ZoneBook | Signal-layer state (section 3.3) |
| FvgDetector | Section 3.4 |
| BreakoutTracker | Section 3.7: reference day, confirmation and levels (v0.10) |
| SignalEngine | Produces signals in the instance's entry mode; identical in live, replay and backtest |
| NewsProvider | Live feed, embedded history, manual list; validation and cache |
| RiskManager | Sizing, limits and circuit breakers, all from broker data |
| OrderManager | Idempotent placement, verification, cancellation |
| TradeManager | Post-fill checks, Friday close |
| Recovery | Section 8.3 |
| Health | Bot state, error counting, heartbeat, alerts |
| Journal | Logs, recovery reports, chart drawings on desktop |

The signal-side modules (detectors, ZoneBook, SignalEngine, sizing maths) are plain C# with no cTrader calls, so they can be unit-tested outside the platform.

### 9.2 Data structures

- **Zone:** id, type, proximal, distal, created time, ATR at creation, touch time, lowest low since touch, state.
- **Fvg:** type, upper, lower, time, height.
- **Signal:** zone id, FVG, entry, stop, target, stop pips, bar time. A breakout signal (v0.10) has the breakout id, no FVG, and the level that was broken.
- **Setup:** signal, volume, order id, state, skip reason.
- **NewsEvent:** time (UTC), currency, impact, title.

### 9.3 Event flow

| Event | Work done |
|---|---|
| Start | Validate parameters; run recovery (8.3) |
| Server disconnected | Mark state; stop requests |
| Server connected | Run recovery (8.3) |
| D1 bar closed | Recompute bias. Breakout mode: new reference day |
| H4 bar closed | Update swings; detect zones; expire zones (ZoneFvg mode) |
| M15 bar closed | ZoneFvg mode: update zone states; detect FVG. Breakout mode: check the confirmation. Both: produce signal; filters; place order; resolve unclear orders (5.3); check limits |
| Timer, every minute | Heartbeat; calendar refresh when due; Friday close; news-window state |
| Position or order event | Verify stops (5.4); update setup; journal |
| Error or exception | Log, count, alert; halt at threshold |

### 9.4 Rules the code must respect

- **No look-ahead.** For D1 and H4 series read from the M15 chart, the newest bar is still forming. Use only closed bars.
- **Deterministic.** Same data and parameters always give the same signals.
- **Replay equals live.** Rebuilding from history must give the same zone states as running continuously (tested in 12.2).
- **Stateless risk.** No limit depends on a stored value.
- **No reliance on the stop handler.** Users report it not firing in some environments.
- **Chart calls are optional.** Drawings run only on desktop; headless runs skip them.

## 10. Platform and hosting

### 10.1 Why not cTrader cloud

| Need | cTrader cloud | VPS with cTrader CLI |
|---|---|---|
| HTTP for news feed, heartbeat, alerts | No HTTP requests are sent | Available |
| Stored files and local storage | Deleted when the instance restarts | Kept on a mounted volume |
| Demo instances | 1, stopped after 7 days | No limit |
| Survives your home power or internet failing | Yes | Yes, if the VPS is in a data centre |
| Cost | Free | VPS fee |

The cloud remains a fallback. One of the news feeds offers a WebSocket route that works there, but Telegram alerts and the heartbeat would not.

### 10.2 Stage 2: VPS setup (for live trading)

- **Host:** a small Linux VPS in a commercial data centre, located outside the United States (FTMO does not accept access from a US location). Your home or office power and internet then have no effect on the bot. If you prefer your own machine, add a UPS, set the BIOS to power on when electricity returns, and consider a mobile-data backup link.
- **Runtime:** the official cTrader CLI Docker image. cTrader CLI runs cBots without the desktop application.
- **One container per symbol** (five containers: four forex pairs and gold), each started with `ctrader-cli run` for its symbol on M15, with a parameter file.
- **Automatic restart:** Docker's restart policy restarts each container after a crash or reboot, and Docker itself starts at boot. No login is needed.
- **Persistence:** a mounted volume for the bot's local storage and logs.
- **Credentials:** the cTrader ID password sits in a file readable only by the service user. Secure the VPS (key-only SSH, firewall, automatic security updates).
- **Version control:** pin the CLI image version. Upgrade only after the fault-injection tests pass on demo with the new version.
- **Deployments:** deploy a new bot version only when flat, or after confirming on demo that the new version adopts the old version's trades. Flat means no open position and no pending order of the bot. The same holds for a change of parameters: a position opened under the old values becomes a stranger, and a pending order placed under the old values is kept across the restart with its old levels and size (v0.10, added on 22 November 2026).

cTrader's documentation does not describe what the CLI does after a crash, reboot or disconnect, so the restart behaviour must be proven on a demo account (section 12.3).

### 10.3 Development

- cTrader desktop (Windows or Mac) for coding, visual checks and backtests.
- C#, access rights `None`, no external DLLs, robot time zone UTC.
- Compiled for the .NET version the CLI requires.
- Confirm in phase 3 that HTTP calls and local storage behave under the CLI image as they do on desktop.

### 10.4 Broker conditions to record

Commission per lot, typical spread per symbol, minimum volume and step, minimum stop distance, swap rates, depth of tick history, and whether the account is hedging or netting.

### 10.5 Stage 1: your laptop (demo account, a few days)

**Purpose.** A first end-to-end check of detection, orders, news feeds, Telegram alerts and recovery, before paying for a server.

**Setup**

- An FTMO Free Trial account, which has the same trading conditions as the Challenge and costs nothing.
- Run the five instances from cTrader desktop on Windows. Starting each as an external process keeps it running if the cTrader window is closed.
- Laptop settings: never sleep or hibernate, on battery or on power; closing the lid does nothing; keep it plugged in; pause automatic update restarts for the test period.

**What this stage can prove**

- Fault tests 1 and 3 to 14 from section 12.3, using Wi-Fi off, sleep and manual restarts. Test 10 needs the stage to include a Friday evening.
- Recovery after real outages. The battery carries the laptop through a power cut, but the router usually goes down, which exercises the reconnect path.

**What it cannot prove**

- Unattended restart after a full power loss or reboot (test 2), because a laptop needs someone to log in and start cTrader.
- Round-the-clock uptime over weeks.

**Move to the VPS when** every applicable fault test has passed and there have been no positions without a stop loss, no duplicate orders and no recovery that needed manual help. All 14 tests are then repeated on the VPS.

## 11. Logging, monitoring and alerts

**Per signal (taken or skipped):** time, symbol, bias, zone id and edges, FVG edges, entry, stop, target, stop pips, volume, spread, cost-to-risk, news status, skip reason.

**Per trade:** requested and filled price, slippage, exit reason, result in R and in money, commission, swap, duration, maximum adverse and favourable move in R.

**Daily summary:** trades, net R, balance, equity, drawdown, distance to FTMO's daily and overall floors, progress to the profit target, skips by reason, calendar status, uptime, restarts.

**Inactivity warning:** an alert after 21 days without a trade, including while halted, because FTMO is reported to close accounts after 30 days without one. Without any trade the count starts no earlier than `RiskEpochDate`, and a restart does not repeat a recent warning (v0.9).

**Zone counts (v0.9):** once a day, how many zones were created and why each zone ended (signalled, no FVG, bias, invalid, expired, superseded; with the Choch entry model of 3.9 "no CHoCH" in place of "no FVG"), so that the number of signals can be explained.

**Repeated lines (v0.9):** a condition that lasts (recovery waiting for data, the same error again and again, risk data unavailable) is written to the Log at most once per hour, or once per day for a waiting recovery, with a count of the repeats. The cTrader Log holds a limited number of lines, and the backtest trade list is read from it.

**Recovery report:** after every start or reconnect (section 8.3, step 10).

**Heartbeat (dead-man's switch).** Every five minutes each instance calls an external heartbeat-monitoring address. If the calls stop (power, internet, crash, frozen process), the monitoring service alerts your phone. This is the only way to learn about an outage from outside the server.

**Phone alerts by Telegram.** You create a Telegram bot once and give its token and your chat id to the cBot as parameters. The cBot sends each alert with one HTTP call.

- Alerts sent: bot started or recovered, state change, trade opened or closed, order rejected, stop loss missing or repaired, kill switch, daily limit, a news feed down, calendar unavailable, circuit breaker, error storm.
- A daily summary message.
- Alerts are best-effort. A failed send is retried later and never delays or blocks trading logic.
- The heartbeat monitor should also notify the same Telegram chat, so an outage of the bot itself still reaches you.

**Log files:** written to the mounted volume with rotation, so they survive restarts and cannot fill the disk.

## 12. Testing and validation

### 12.1 Strategy backtest

**Data and settings**

- Tick data from the broker's server. Bar-data backtests misjudge stop, target and limit fills. (The lab of 12.5 uses one-minute bid and ask candles from another feed with conservative fill rules; it is for exploring and choosing, and its limits are listed there.)
- Longest history available, target 5 to 10 years, each symbol separately.
- Start each backtest at least 10 months before the period that is judged: cTrader cannot load older history during a backtest, and the bot needs about 9.5 months of D1 bars before it can trade.
- Halts are only logged in backtests (8.5); the simulation tools apply the limits afterwards.
- Real commission; starting balance equal to planned live capital.
- News filter on, using embedded history; repeat with it off.

**Data split**

| Segment | Period | Use |
|---|---|---|
| Development | Start of data to November 2024 | Baseline, rule changes, optimisation |
| Holdout | November 2024 to November 2026 | Run once, at the end, with final settings |

**Sequence**

1. Baseline run with default parameters on all five symbols, no optimisation (gold with its own spread, stop and volume values, section 7; automatic from v0.14, 7.1). From v0.10: one series per entry mode, with the same period, data and costs. Steps 2 to 9 are then done for each mode that is still in the running.
2. If the baseline is unprofitable across symbols, revisit the rules. Do not optimise a losing baseline into a winner.
3. Coarse optimisation of the four **Optimise** parameters. Prefer broad plateaus of good results.
4. Re-run chosen settings as a single backtest; optimisation passes and single runs sometimes disagree.
5. Sensitivity: move each key parameter 20% either way.
6. Stress costs: repeat with spread and commission increased by 50% and with 0.5 pip extra slippage on stops (gold: 0.15 USD of price, proposed in v0.9 as 15 pips of 0.01 USD; row AF).
7. Combine the five symbols' trade lists by time for portfolio drawdown and exposure caps.
8. Monte Carlo: reshuffle the trade order 1,000 times to estimate the range of drawdowns and of 30-trade results (used in 13.3).
9. Challenge simulation: replay the backtest's trades through FTMO's exact rules several thousand times to estimate the chance of passing each phase and the time it takes, at 0.5%, 0.75% and 1.0% risk per trade (section 15.5). With a sizing plan (`--sizing ladder` or, from v0.12, `--sizing recovery`) the plan sets the risk of each trade and only the two phases are run. The tools' defaults follow the account: initial capital 200,000 and daily budget 2% (v0.12).
10. Benchmark: a simple D1 trend-following bot on the same data and costs. From v0.10 the Breakout mode is that bot for the ZoneFvg mode: the Breakout baseline trade logs are the benchmark input of the ZoneFvg acceptance report. The Breakout mode itself has no benchmark yet.
11. Holdout run, once, for the mode chosen in 13.1.

### 12.2 Code tests

| Test | Pass condition |
|---|---|
| Unit tests on zone, FVG, breakout and sizing logic | Hand-built bar sequences give the expected zones, breakout references, signals and volumes |
| Visual check | 50 or more drawn zones and FVGs match the written definitions |
| Determinism | Two identical backtests produce identical trade lists |
| Replay equals live | Backtests started on different dates show identical zone states from the point where their histories overlap |
| No look-ahead | Signals never use a bar that had not closed at signal time |
| News parity | Embedded calendar blocks the same events in backtest that the live feed would block |

### 12.3 Fault-injection tests (demo account, on the real VPS)

| # | Fault | Expected result |
|---|---|---|
| 1 | Kill the container while a position is open | Restarts alone; position adopted; no new order |
| 2 | Reboot the VPS while a limit order is pending | Order still at broker; kept if valid |
| 3 | Order fills while the bot is stopped | Position adopted; stop and target confirmed |
| 4 | Trade hits target while the bot is stopped | Found in history; journal backfilled; zone not traded again |
| 5 | Network cut for 1, 10 and 60 minutes | Recovery runs; signals from the gap discarded |
| 6 | Network cut at the moment an order is sent | No duplicate order after reconnect |
| 7 | Remove the stop loss by hand | Stop restored within one event; alert sent |
| 8 | Start a second instance of the same entry mode on the same symbol | No second order of that mode for the symbol (instances of different families each have their own slot, row BP) |
| 9 | Calendar feed returns an error or garbage | Cache used; if stale, entries blocked and alert sent |
| 10 | Stop the bot across Friday close with a position open | On restart the position is closed at once; alert sent |
| 11 | Change a parameter while a trade is open | Trade kept as a stranger with its stop and target |
| 12 | Stop all heartbeats | Monitoring service alerts the phone |
| 13 | Force repeated exceptions | Bot halts; does not crash or loop |
| 14 | Restart ten times in ten minutes | Calendar fetched at most once; no orders duplicated |

In Breakout mode "limit order" in tests 2 and 3 reads "stop order" (v0.10). The tests are run in the mode that goes live. The automated scenarios of tests 5, 6, 8 and 14 also exist in Breakout mode (v0.10, added on 22 November 2026).

**Soak test.** Four weeks of continuous demo running on the VPS with at least ten forced restarts at random times.

### 12.4 Strategy variants

Ideas that may strengthen results are tested one at a time against the baseline, on development data only. A variant is adopted only if it improves the development result, holds up under the sensitivity and cost-stress tests, and adds no more than one parameter.

Candidates, in order:

1. Break-even at +1R.
2. Close open positions before high-impact news.
3. Liquidity sweep: the touch must first take out a prior M15 swing low.
4. Trend from H4 market structure instead of the D1 EMA.
5. Discount filter: demand zones only in the lower half of the recent D1 range.
6. Volatility filter: skip when H4 ATR is unusually low or high.
7. London-only or New York-only entries.
8. Time stop after 96 bars.

The CHoCH entry model (3.9) is not a variant of this list: it is a second trigger, backtested beside the Fvg model on the same data and costs. Candidate 3 (liquidity sweep) is built into it as `RequireSweep`.

Breakout mode candidates (v0.10), in order:

1. Trailing stop moved at H4 closes, in place of the fixed target.
2. The opening range of the London or New York session in place of the previous day's range.
3. Range filter: skip when the reference day's range is under 0.5 or over 2.0 x ATR(D1).
4. Extension cap: skip when the confirming bar closes more than 1.0 x ATR(H4) beyond the level.
5. Break-even at +1R.
6. Close open positions before high-impact news.

The number of variants tried is recorded, because every extra attempt raises the chance of a result that is only luck.

### 12.5 Offline backtest lab (v0.15, owner request of 26 November 2026)

**Purpose.** Replace the owner's manual cTrader backtests for exploration: run the bot's own core over about six years of history in GitHub Actions, try a limited set of entry settings, choose on the development years by a rule fixed in advance, judge the choice once on the holdout, and compare sizing plans against the owner's target of about 1% a month. Rows AH to AR. The requirements are LAB-001 to LAB-014, SIM-008, SIM-009 and PLT-019 (work package WP40).

**Data (LAB-001 to LAB-003).**

- Source: Dukascopy's public datafeed, one-minute bid and ask candles per day, for EURUSD, GBPUSD, USDJPY, AUDUSD and XAUUSD. No account, no key.
- Period: 1 March 2019 (warm-up only, **proposal**) to the end of the last complete month. Judged: development 1 January 2020 to 31 October 2024; holdout 1 November 2024 to the last complete month (the split of 12.1).
- A minute is kept when both its bid and its ask candle exist and the bid candle has ticks (Dukascopy fills empty minutes with flat candles of zero volume; **proposal**). Minutes outside the weekly market (Friday 17:00 to Sunday 17:00 New York) are dropped and counted (**proposal**).
- Bars are built from the bid candles: M15 on UTC quarter hours; H4 at 17:00, 21:00, 01:00, 05:00, 09:00 and 13:00 New York; D1 from 17:00 New York to 17:00 New York, dated by `NewYorkClock`. A bar's open time is the start of its period (**proposal**; to be compared with the platform's bars when the owner's exported files are available). A period without any kept minute has no bar; an incomplete last period has no bar.
- Every downloaded file and every converted month has a SHA-256 checksum in a manifest; the manifest's own checksum is the data id printed in every report.
- **Differences from FTMO's feed.** Dukascopy is another liquidity provider: prices differ by a fraction of a pip, spreads differ, and quiet-hour candles differ more. Zones and signals near a threshold can therefore differ from a cTrader backtest on FTMO's data. FTMO's costs are modelled (row AJ), not read from the data.
- The data is not committed and not uploaded as an artifact (row AI); it lives in the Actions cache, and a run that finds no cache downloads again.

**Engine (LAB-004 to LAB-008).**

- A simulated broker implements the core's `IBroker` from the one-minute candles: account, positions, pending limit and stop orders with expiry, history with commission, net profit and balance after close, exit reasons, symbol facts (pip size, digits, tick size, volumes, sessions, spread, commission per unit) from a committed file, and a margin estimate (**proposal:** notional / 30 for the currency pairs, / 9 for gold, the Swing leverage).
- The event loop runs a minute clock from the start to the end of the run, also while the market is closed, as the cBot's one-minute timer does: at each minute it (1) moves the broker's time and expires orders, (2) delivers every M15, H4 and D1 bar whose nominal close time has been reached, in the core's order, (3) calls the core's timer, (4) resolves the minute's candle against orders and positions with the fill rules of row AJ and AK, calling the core's trade event after each fill or close. Prices the core reads during steps 2 and 3 are the open of the minute's candle.
- The core starts with the history of every bar closed at the start time, as the cBot's `OnStart` does, and is run as a backtest. At the end of a run every open position is closed at the last price with the reason `EndOfRun`, and the pending orders are cancelled.
- Output per symbol: the trade log of SIM-001, a run record (data id, parameter file checksum, the parameter hash of the core's start line, counts of signals, skips by reason, orders, fills, data-gap blocks and dropped minutes) and, on request, the journal.
- Determinism: the same data, parameters, cost file and build give byte-identical trade logs and run records.

**Search and selection (LAB-009 to LAB-012).**

- A grid file names the symbols, the base parameter files and one or more blocks of settings; each block is the full product of its lists. At most 48 combinations per grid file; more are refused. The first grid (**proposal**) has 42: a Choch block (`ChochUseBias` true / false, window 00:00–24:00 / 07:00–17:00, `ChochWindowBars` 16 / 32, `MinRewardRisk` 2.0 / 3.0, `EntryExpiryBars` 8 / 16), two Choch variants with `StopBufferAtr` 0.05 and 0.2, and an Fvg block (window, `EntryExpiryBars` 8 / 16, `StopBufferAtr` 0.1 / 0.2).
- The sweep runs every combination on every symbol over the development period only (runs end on 31 October 2024), in parallel jobs.
- Measures, per symbol and pooled: trades per month, win rate, average R, profit factor, maximum drawdown in R, worst losing run, R per calendar month and the share of positive months.
- Selection rule LAB-SEL-1 (**proposal**), on development trades only: a symbol counts for a combination when it has at least 30 trades and a profit factor of at least 1.10; a combination is eligible with at least 2 counting symbols, at least 150 pooled trades, a pooled profit factor of at least 1.20, a pooled average of at least +0.10R and a positive pooled result in at least 3 of the 5 development years; its score is pooled R per month divided by the larger of its maximum drawdown in R and 1; it must be on a plateau: the median score of its neighbours (the combinations of the same block that differ in one setting by one step) is at least half its own; the highest-scoring eligible combination on a plateau is chosen, ties by the lower combination number. If none is eligible the report says "No combination passes on the development data" and no holdout is run.
- The selection (combination, its parameter texts and hash, the data id, the grid file's checksum, the rule) is committed to `lab/selection/` before the holdout run. The holdout run replays from the warm-up start with the chosen settings and counts only trades opened on or after 1 November 2024; a selection file that already records a holdout run is refused.

**Money management (LAB-013, SIM-008, SIM-009).** For the chosen combination, development and holdout separately: one continuous replay per sizing plan for monthly returns, and the FTMO 2-Step simulation (SIM-004) for pass and breach rates, at fixed 0.25, 0.5, 0.75 and 1.0%, the Ladder (RSK-013), Recovery (RSK-016), and the drawdown brake on fixed 0.5% and 1.0%. The daily risk budget stays 2% of initial capital in every cell, as the bot is set (row R). The two phases are simulated separately; their product is shown as an estimate of passing both.

**Report (LAB-014).** Markdown, with the data id, the code commit, the grid, the number of combinations tried in this and in earlier grids, the costs, the limits listed above, the measures of every combination on development, the selection and the reasons, the holdout result of the chosen combination only, the acceptance report of 13.1 for it, the money-management table, the risk per trade that the development R per month would need for 1% a month and its drawdown, and the plain answer to the target (row AP). The report is uploaded with the chosen combination's trade logs, printed in the job log and, when asked, posted as an issue comment.

## 13. Acceptance criteria and build phases

### 13.1 Performance thresholds (proposed)

| Measure | Development | Holdout |
|---|---|---|
| Trades, all symbols | 300 or more | 60 or more |
| Profit factor after costs | 1.30 or higher | 1.15 or higher |
| Average result per trade | +0.15R or higher | At least half the development figure |
| Maximum drawdown at 0.5% risk | 6% or less (FTMO's floor is 10%) | 6% or less |
| Challenge simulation: chance of passing the Challenge phase | 70% or higher | n/a |
| Challenge simulation: chance of breaching an FTMO floor | 10% or lower | n/a |
| Profitable symbols | 4 of 5 (3 of 4 without gold; proposed in v0.9) | 4 of 5 (3 of 4 without gold) |
| Share of profit from one symbol | 60% or less | n/a |
| Profit factor under cost stress | Above 1.10 | n/a |
| Versus benchmark | Better return-to-drawdown ratio | Same |

If the holdout fails, the strategy is rejected or redesigned; the holdout is not reused for tuning.

**Two entry modes (v0.10).** The development column is applied to each mode separately. A mode may go live only if it passes by itself. For the ZoneFvg mode the benchmark is the Breakout mode (12.1 step 10). For the Breakout mode the row "Versus benchmark" is not applied until a simpler benchmark exists; every other row applies. If both pass, the mode with the better return-to-drawdown ratio on development data is chosen. The holdout is then run once, for the chosen mode only: running both modes on the holdout and keeping the better one would turn the holdout into a tuning step. If the chosen mode is ZoneFvg, its holdout row "Versus benchmark" needs Breakout trade logs of the holdout period: the Breakout mode is then run once on the holdout, after the choice, with the same data and costs and its accepted settings, as the benchmark input of that row only. Its result changes nothing about the choice and is not used for tuning (added on 23 November 2026).

**Two entry models (v0.11).** In ZoneFvg mode the Fvg and the Choch model are judged like two modes: each by itself on the development data, with the Breakout mode as the benchmark of both; the holdout is run once, for the chosen one only.

**A mode on one symbol (added on 23 November 2026).** SessionRange is meant for gold alone at first. The rows "Profitable symbols" and "Share of profit from one symbol" cannot be applied to one symbol, and the trade counts were written for five. Which marks such a mode must pass is the owner's decision before go / no-go 1 and is open (section 14, question 4). Until it is made, the mode is not accepted.

**What goes live (added on 23 November 2026).** The parameter files of the instances that go live carry the chosen mode in `EntryMode` and the accepted settings, that is the values of the run the acceptance report judged; every other value stays at its default. The laptop stage, the fault tests (12.3) and the soak test are run with these files. The parameter hash that the bot prints at start must equal, symbol by symbol, the hash of the accepted backtest run (the hash covers the signal, execution and breakout values; the risk and news values are not part of it and are set as sections 4 and 6 say). From v0.14 an automatic value is hashed as its profile's value, not in pips (7.1), so a broker that reports another pip size for gold than the accepted run's gives the same hash. A mode that did not pass, or was not chosen, is never the `EntryMode` of an instance on the Challenge account.

### 13.2 Reliability thresholds

| Measure | Required |
|---|---|
| Code tests (12.2) | All pass |
| Fault-injection tests (12.3) | All 14 pass |
| Soak test: positions without a stop loss | 0 |
| Soak test: duplicate orders or zones traded twice | 0 |
| Soak test: restarts needing manual help | 0 |
| Soak test: unexplained differences between journal and broker history | 0 |

### 13.3 Live edge monitoring

Calculated from account history after every closed trade.

| Condition (last 30 trades versus the backtest's Monte Carlo range) | Action |
|---|---|
| Average result below the 5th percentile | Cut risk to 0.25%; alert |
| Average result below the 1st percentile | Block new entries; review |
| Average slippage above 0.5 pip over 20 trades (gold: 0.15 USD of price, proposed in v0.9 as 15 pips of 0.01 USD) | Alert; review broker conditions |

Every quarter, re-run the backtest including the latest data and compare live results with it.

### 13.4 Phases

1. **Agree the spec.** Resolve section 14.
2. **Signal layer.** Detection code as a tested library, with chart drawings. Code tests in 12.2.
3. **Execution, recovery and safety.** Sections 4, 5, 8 and 11. Confirm platform behaviour under the CLI.
4. **News module** and the historical event file.
5. **Baseline backtest**, one series per entry mode (v0.10). Go / no-go 1.
6. **Robustness, benchmark and variants.**
7. **Holdout.** Go / no-go 2.
8. **Laptop stage on an FTMO Free Trial (10.5), then VPS deployment (10.2).** Fault-injection tests at each stage. Go / no-go 3.
9. **Soak and forward test on Free Trial accounts.** At least four weeks and 30 trades, with results and slippage close to the backtest.
10. **Start the purchased FTMO Challenge** only after go / no-go 1 to 3 have passed (see 15.7 for keeping it valid until then). Run the Challenge and Verification at the risk level chosen from the challenge simulation (0.5% unless the simulation supports another).
11. **FTMO Account.** Same bot and settings; live edge monitoring (13.3) active.

## 14. Open questions

1. On what date did you buy the Challenge? It decides which option in section 15.7 is open to you.
2. Will this account be used only by the bot?
3. Index CFDs (for example US500 and US100) for the Breakout mode (v0.10). They are not part of v0.10: the bot accepts only symbols that start with six letters, and an index needs its own news currency, exposure cap, stop and spread values. To add them, the developer needs the symbol line the cBot prints at start on your FTMO cTrader account for each index (name, digits, tick size, lot size, volume steps, commission, sessions).
4. **Answered 27 November 2026 (row AX): the owner chose SessionRange on gold for use; it goes live through the gates of row AX.** Which acceptance marks does a mode pass that runs on one symbol (SessionRange on gold, 13.1)? The search measured it once on the holdout already, so the holdout of 12.1 is no longer unused for this rule: the remaining clean evidence is a forward test on the Free Trial or a demo account.
5. Is the lab of 12.5 enough for go / no-go 1, or are the chosen settings confirmed first by one cTrader backtest per symbol on FTMO's data (row AR proposes the second)? The same question holds for the holdout: the lab's holdout is not unused (row AN), so the clean evidence after it is again a forward test.


**Resolved:** the defaults of v0.14 and the automatic symbol profile (owner request of 24 November 2026, rows AA to AG), the CHoCH entry model's proposal values of 3.9 and 7 (accepted by the owner on 23 November 2026), account (FTMO 2-Step, Swing, cTrader, 200,000 USD from 24 November 2026, before that 100,000 USD bought and not started), sizing plan, daily budget, per-trade sanity cap, each pair on its own, open-risk and currency caps off, `MaxVolumeUnits` 3,000,000 and gold 1,000, and the Recovery divisor `RewardRisk` (owner decisions of 24 November 2026, v0.12), symbols (four majors, plus gold from v0.9), timeframes (D1 / H4 / M15), stop placement (beyond the whole zone), account limits (1.5% daily, 8% kill switch), news (two free feeds), hosting (laptop first, then a rented VPS), alerts (Telegram).

## 15. FTMO account

Rules below were checked on 13 November 2026 against FTMO's own pages and recent third-party summaries. FTMO changes its terms from time to time, so confirm each one in your FTMO client area before buying.

### 15.1 What the account is

- FTMO accounts use **simulated capital** at every stage. The 200,000 USD (the owner's account from 24 November 2026; 100,000 before) is not your money. The cash you can lose is the challenge fee.
- 2-Step path: FTMO Challenge, then Verification, then the FTMO Account, where you are paid a share of the simulated profit (reported as 80%, rising to 90%).
- The 2-Step fee is reported as refunded with the first reward.

### 15.2 Rules that matter for this bot

| Rule | 2-Step | 1-Step |
|---|---|---|
| Profit target | 10%, then 5% | 10% |
| Maximum daily loss | 5% of initial capital | 3% |
| Maximum loss | 10%, fixed | 10%, trailing at end of day |
| Minimum trading days | 4 per phase | None stated |
| Consistency rule | None | Best day at most 50% of profit |
| Swing account type | Available | Not available |
| Time limit | None | None |

**How FTMO measures the limits (2-Step, 200,000 USD)**

- **Daily:** equity, including open trades, commissions and swaps, must stay above the balance at 00:00 CE(S)T minus 10,000 USD (5%).
- **Overall:** equity must never fall below 180,000 USD (10%).

**Standard or Swing (the difference applies once funded)**

| | Standard | Swing |
|---|---|---|
| Forex leverage | 1:100 | 1:30 |
| Restricted news | No order may execute from 2 minutes before to 2 minutes after, on the affected symbols. This includes stop loss, take profit and pending orders | No restriction |
| Weekend or a market break over 2 hours | All positions must be closed beforehand | No restriction |
| Changing later | Cannot be changed to Swing | Can be changed to Standard on an account with no trades |

During the Challenge and Verification neither type has news or weekend restrictions.

**Other rules**

- Bots are allowed, with no approval step. The strategy must be your own; widely shared third-party bots risk refusal.
- Server limits: 200 orders at a time, 2,000 positions a day, and more than 2,000 server requests a day counts as forbidden hyperactivity.
- At most 50 lots per forex order.
- Gap trading is forbidden. FTMO's page, read again on 22 November 2026, names two situations joined by "or": opening trades when major news, macroeconomic events or earnings that can affect the market are scheduled, or opening trades two hours or less before a market closes for two hours or more. The page names no exception for the Swing type. The bot opens nothing inside its news windows, lets no pending order sit through one (6.1), and opens nothing after Friday 12:00 UTC. From Monday to Thursday the daily breaks of the five symbols are shorter than two hours (gold: about one hour).
- Position sizes and risk per trade should stay consistent.
- The account is for your personal use only. A VPS is allowed, but not from a United States location.
- Reported: an account with no trade for 30 days can be closed.

### 15.3 Configuration: 2-Step, Swing, cTrader (bought, not started)

This is the account you hold, and it is the right fit for this bot:

1. **2-Step** has the wider daily limit, a fixed overall floor and no best-day rule.
2. **Swing, because of how the bot protects trades.** Every trade has its stop and target at the broker. On a funded Standard account, a stop or target filling inside a restricted news window is a breach, and the bot cannot prevent a broker-side stop from filling. Avoiding it would mean closing every position before each restricted release, and an outage at the wrong moment could still cause a breach.
3. **Swing, because of weekends.** Standard requires being flat before the weekend. If the server is offline at Friday close, that is a rule breach on Standard and only a market risk on Swing.
4. **It must be chosen at purchase.** A Standard account cannot become Swing later.

**The cost of Swing** is 1:30 leverage. The bot is adjusted for it: smallest stop 12 pips and a size cap, 5 lots until v0.12 and 30 lots from it (section 4.1).

The bot still closes positions on Friday evening and avoids entries around news. On Swing these are trading choices, not rules whose failure ends the account.

### 15.4 The bot's limits inside FTMO's

| | FTMO limit | Bot limit | Room left |
|---|---|---|---|
| Daily | Equity above the 00:00 CE(S)T balance minus 10,000 | Daily risk budget of 4,000 (2%), measured the same way | 6,000 |
| Overall | Equity above 180,000 | Kill switch 8% below the highest closing balance: 184,000 at the start | 4,000 at the start, more as the balance grows |
| Last resort | n/a | Emergency guard closes everything 2,000 (1%) before either FTMO floor | n/a |

Amounts for the 200,000 USD account (v0.12). Every amount is a percent of initial capital, so they follow `InitialCapital`.

### 15.5 What the targets mean

| Phase | Target | At 0.5% risk | At the hoped-for +4R a month |
|---|---|---|---|
| Challenge | +20,000 USD | +20R net | About 5 months |
| Verification | +10,000 USD | +10R net | About 2.5 months |

- There is no time limit, so a slow pass is allowed. The +4R a month is a hope, not a measurement.
- Raising risk shortens the wait and raises the chance of hitting a floor. The challenge simulation (12.1, step 9) puts numbers on that trade-off before any fee is paid.
- If risk per trade changes, the daily risk budget (and the open-risk cap, when it is switched on) scale with it and must still sit well inside FTMO's 5% (10,000 USD). In the Recovery plan the risk per trade changes with every loss by design; the targets in R above do not apply to it, and the challenge simulation with `--sizing recovery` (12.1, step 9) gives its pass and fail rates.

### 15.6 Staging with FTMO

1. **Backtests** on FTMO's own cTrader price history and commission (reported as about 5 USD per lot; confirm on the trial account).
2. **Laptop stage and soak test** on FTMO Free Trial accounts, which are free, repeatable and have the Challenge's trading conditions. Each trial is reported to last 14 days, to end early if no trade is placed in its first 7 days, and to be limited to one at a time, so the four-week soak test spans several trials in a row.
3. **Challenge and Verification** on the VPS.
4. **FTMO Account.**

**To confirm on the first Free Trial**

- That a Free Trial can be opened on cTrader. One source says trials are issued on MetaTrader 5. If so, the laptop stage needs another cTrader demo account, and FTMO-specific checks wait for the Challenge account.
- cBots run on an FTMO cTrader account from cTrader desktop and from cTrader CLI.
- Symbol names, minimum volume and step, minimum stop distance, typical spreads, commission.
- How much tick history FTMO's cTrader provides for backtests.
- Leverage shown on the account.

FTMO accounts are simulated accounts, so cTrader cloud's demo limits (one instance, seven days) may apply to them. This is one more reason to use the VPS.

### 15.7 Your purchased Challenge: do not place a trade yet

The bot is not built or tested, and the first trade on the Challenge account has consequences. From FTMO's Challenge terms (dated 12 October 2026, as quoted in search results; read the full terms in your client area and confirm with FTMO support):

| Event | What the terms say |
|---|---|
| First trade | Activates the Challenge phase |
| Right to withdraw from the purchase | 14 calendar days, and only before the first trade |
| No activation within 30 calendar days of the account being made available | Access is suspended |
| After suspension | Renewal can be requested within 6 months; after that the agreement ends with no refund |
| After activation | Prolonged inactivity can end the Challenge. Third-party summaries put this at 30 days without a trade, with a freeze available on request |

**Realistic timing.** Building the bot, backtesting, and a four-week soak test will take roughly two to three months before the Challenge should start.

**Options**

1. **Within 14 days of purchase and no trade placed:** withdraw from the purchase and buy again when the bot has passed its tests. This removes all deadlines.
2. **Past 14 days:** leave the account untouched, let access suspend at 30 days, and request renewal when the bot is ready. The latest date is 6 months after suspension; put it in your calendar with a margin.
3. **Not advised:** activating now, either by hand or with an untested bot. Manual trades would also break the assumption that the account is used only by the bot.

Before choosing option 2, ask FTMO support to confirm in writing that a never-activated Challenge can be renewed and whether renewal carries any cost or condition.

### 15.8 FTMO Instant (v0.20, owner decision of 27 November 2026)

| | FTMO Instant rule | Bot limit (100,000 USD) | Room left |
|---|---|---|---|
| Daily | Equity above the 00:00 CE(S)T balance minus 3,000 | Daily risk budget 2,000 (2%); emergency guard closes everything at minus 2,500 | 1,000 after the budget |
| Overall | Equity above P − 10,000, P = highest closed-trade balance (at least 100,000), rising in real time, never falling, not reset by a reward | Kill switch 8% below P; emergency guard at P − 9,500 | 2,000 at the start |
| Monthly | none | Monthly loss limit 2,000 (2%) | n/a |
| Consistency | Best day at most 30% of total profit since the last reward, for rewards only | Journal readout (row BK) | n/a |

Withdrawals: a reward lowers the balance and not P, so it uses up room under both the kill switch and FTMO's floor. Keep the balance at least about 5% above P x 0.92 after a withdrawal (row BJ). `RiskEpochDate` stays the account's start date.

### 15.9 FTMO 2-Step, 200,000 USD: the two stages (v0.22, owner decision of 30 November 2026)

FTMO's rules for this account, in the Challenge, in the Verification and funded: equity never below the 00:00 CE(S)T balance minus 5% of the initial balance (10,000 USD), and never below 90% of the initial balance (180,000 USD, static). Targets: 10% in the first phase, 5% in the second, no time limit, at least four trading days each.

| | Challenge stage (both phases) | Funded stage |
|---|---|---|
| Files (`deploy/params/*.cbotset.example`) | `xauusd-challenge2step`, `xauusd-levelbreak-challenge2step`, `xauusd-overnight-challenge2step` | `xauusd-funded2step`, `xauusd-levelbreak-funded2step`, `xauusd-overnight-funded2step` |
| `RiskPercent` SessionRange / LevelBreak / Overnight | 1.25 / 0.5 / 1.0 | 0.7 / 0.7 / 0.5 |
| Daily risk budget | 2.5% (5,000 USD) | 2% (4,000 USD) |
| Monthly loss limit | 2% | 2% |
| Drawdown brake | a quarter of the risk while the balance is 4% or more below its peak | off |
| Kill switch | 8% below the peak balance | the same |
| Emergency guard | closes everything at −4% for the day (8,000 USD) or at 91% of the initial balance (182,000 USD) | the same |

Each stage is a new account for the bot: `RiskEpochDate` is the day that stage's account starts (the first phase, the second phase, the funded account), so that the peak, the brake and the kill switch start from its balance. `InitialCapital` stays 200,000.

**The Monday order (v0.23, rows CD and CE).** The simulations behind the two stages (rows CA and CB) let the LevelBreak order of the Monday trading day rest until 12:00 New York. The bot ends it at Monday 00:00 UTC, because the calendar it trusts on Sunday evening ends there. With that the simulation gives: Challenge stage, every start passed, median 11.2 months instead of 10.7, 55% within 12 months instead of 57%, deepest dip −5.8% (with costs +50%: 13.4 months, deepest dip −6.7% instead of −5.8%); funded stage, +0.97% a month instead of +1.01%, largest drawdown 4.24% instead of 4.55%. The values in the table above do not change.

**From v0.24 (rows CG and CH)** the bot accepts the calendar of the new week on a Sunday, so the Monday order has its full life whenever that calendar has been downloaded by Sunday evening, and the first figures hold again (10.7 months and −5.9%; +1.01% a month and 4.55%). The figures of the paragraph above are the fallback for a Sunday without the new calendar.

## References

- cTrader Algo: requirements for cBots in the cloud — https://help.ctrader.com/ctrader-algo/documentation/cbots/cloud-requirements/
- cTrader Algo: cloud features and limits — https://help.ctrader.com/ctrader-algo/documentation/cloud-features/
- cTrader CLI: cBot operations and Docker — https://help.ctrader.com/ctrader-cli/cbots/
- cTrader CLI: run a cBot around the clock — https://help.ctrader.com/ctrader-cli/use-cases/run-a-cbot-around-the-clock/
- cTrader Algo: network access — https://help.ctrader.com/ctrader-algo/guides/network-access/
- cTrader Algo: local storage — https://help.ctrader.com/ctrader-algo/guides/local-storage/
- cTrader Algo: server connection events — https://help.ctrader.com/ctrader-algo/references/Application/IServer/
- cTrader Algo: bar events — https://help.ctrader.com/ctrader-algo/how-tos/cbots/handle-bar-events/
- cTrader Algo: multi-timeframe strategies — https://help.ctrader.com/ctrader-algo/how-tos/cbots/code-multitimeframe-strategies/
- cTrader Algo: trading operations — https://help.ctrader.com/ctrader-algo/how-tos/cbots/cbot-trading-operations/
- cTrader Algo: backtesting and optimisation — https://help.ctrader.com/ctrader-algo/backtesting-and-optimizing-cbots/
- cTrader forum: CLI reconnect behaviour — https://community.ctrader.com/forum/ctrader-algo/41399/
- cTrader forum: pending orders after a disconnect — https://communityuat.ctrader.com/forum/cbot-support/3843
- cTrader forum: VolumeForProportionalRisk formula — https://community.ctrader.com/forum/ctrader-algo/40686
- cTrader forum: economic calendar access for cBots — https://community.ctrader.com/forum/ctrader-support/23225/
- Forex Factory forum: calendar export limits — https://www.forexfactory.com/thread/post/15166506
- Forex Factory forum: a user's statement that the weekly files are replaced on Sunday at 00:00:01 New York time (read on 30 November 2026 from a search result; the page itself could not be opened) — https://www.forexfactory.com/thread/1311021-mql45-programmers-this-weekly-news-download-code-solves
- ShowMyTrades: calendar API reference — https://showmytrades.com/docs/api/economic-calendar
- Forex Factory calendar archive 2007 to 2025 — https://huggingface.co/datasets/Tropstan/Forex_Factory_Calendar/blob/main/README.md
- financecalendar.com: API and plans — https://www.financecalendar.com/api/
- biquote.io: calendar API — https://biquote.io/guides/economic-calendar-api.html
- Financial Modeling Prep: economic calendar — https://site.financialmodelingprep.com/developer/docs/economic-calendar-api
- FXMacroData: calendar API price comparison (vendor-written) — https://fxmacrodata.com/articles/best-macroeconomic-data-apis-2026
- cTrader CLI: overview and external process — https://help.ctrader.com/ctrader-algo/documentation/ctrader-cli/
- FTMO: Swing account type — https://ftmo.com/faq/what-is-the-swing-account-type-and-how-does-it-work/
- FTMO: holding positions overnight and over the weekend — https://ftmo.oanda.com/faq/do-i-have-to-close-my-positions-overnight-or-before-weekend
- FTMO: instruments, strategies and server limits — https://ftmo.com/au/faq/which-instruments-can-i-trade-and-what-strategies-am-i-allowed-to-use/
- FTMO: forbidden trading practices — https://ftmo.oanda.com/forbidden-trading-practices/
- FTMO: forbidden trading practices, global site, read on 22 November 2026 — https://ftmo.com/en/forbidden-trading-practices/
- FTMO: trading objectives, read on 22 November 2026 — https://ftmo.com/en/trading-objectives
- Research behind the Breakout mode (v0.10): Hurst, Ooi and Pedersen, "A Century of Evidence on Trend-Following Investing" — https://www.aqr.com/Insights/Research/Journal-Article/A-Century-of-Evidence-on-Trend-Following-Investing ; Zarattini, Aziz and Barbon, "Beat the Market: An Effective Intraday Momentum Strategy for S&P500 ETF (SPY)" — https://papers.ssrn.com/sol3/papers.cfm?abstract_id=4824172 ; a fair value gap test on futures that found no edge after costs — https://mpmmarkets.com/research/does-the-fair-value-gap-strategy-work
- FTMO rules summary with sources (third party) — https://proea.app/en/blog/ftmo-rules
- FTMO news rule explained (third party) — https://proea.app/en/blog/ftmo-news-trading
