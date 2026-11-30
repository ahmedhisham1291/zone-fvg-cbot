# WP46: LevelBreak mode (third gold instance), one trade slot for each instance, gold's smallest stop 5 USD, risk 0.6 / 0.6 / 0.5

## Read first

`AGENTS.md`; `docs/spec.md` 0 (rows BO to BW of v0.21; rows AY, AZ to BE, BF and BG to BN for what they build on), **3.11**, 3.8 (trading day, New York time, order expiry with the Friday rule, timed exit, reported trading hours), 3.10, 3.6, 3.7 (spread), 4.2, 4.3, 5.1 to 5.5, 6.1, 7 (the Level rows, RiskPercent, MinStopPips, MaxEntriesPerSymbolPerDay, EntryMode), 7.1, 8.3; SIG-044, EXE-034, RSK-022, PLT-023 in `docs/requirements.yml`, and for what they refer to SIG-030 to SIG-034, SIG-042, SIG-043, EXE-002, EXE-015, EXE-018 to EXE-026, EXE-030 to EXE-033, RSK-006, RSK-010, RSK-020, PLT-015, PLT-020 to PLT-022; `docs/architecture.md` section 10, the rows of 2026-11-23 on SessionRange (WP33, WP34, WP36) and of 2026-11-27 (WP42, WP43, WP44, WP45).

Code to reuse, not to copy:

- The Overnight path is the model of a mode with one evaluation bar per trading day: `Signals/OvernightTracker.cs`, `OvernightParameters.cs`, `OvernightId.cs`, `OvernightSetup.cs`, and how `SignalEngine.cs`, `BotParameters`, the mode refusals, `ParameterHash`, the cBot and the files carry it.
- The SessionRange path is the model of the order: a buy stop or a sell stop with the signal's own expiry and the Friday rule (SIG-032), the news check without a bar (EXE-024), the timed exit (EXE-024 to EXE-026), and the direction from two D1 EMAs (SIG-042, `SignalEngine`).
- `Execution/InstanceScope.cs` and every caller (`TradeManager`, `RecoveryService`, `SafetyActions`), `Execution/PreTradeFilters.cs` (the count behind SymbolBusy, the stop bounds, the kind helpers), `Risk/RiskEngine.cs` (the entry counts), `App/SymbolProfile.cs` and `Execution/SymbolProfileResult.cs` (the Gold profile), `src/ZoneFvg.Bot/ZoneFvgBot.cs`.
- Tests: the Overnight and SessionRange unit tests, `Exe033OvernightScenarios`, `Exe033TwoInstanceScenarios`, `Exe024SessionRangeOrderScenarios`, the PLT-015, PLT-020, PLT-021 and PLT-022 tests, `ParameterHashProfileTests`, `TestSupport/BotHarness`, `OvernightBotData`, `FakeBroker`, `BarBuilder`.

## Requirements

SIG-044, EXE-034, RSK-022, PLT-023. One pull request, branch `wp/46-level-break`. If it goes over about 2,400 changed lines (tests included), say so in the pull request; do not split it.

## Allowed paths

- `src/ZoneFvg.Core/Signals/**` (new `LevelBreak*` files; `SignalEngine.cs`; the warm-up and the bar store only for the D1 bars the levels need).
- `src/ZoneFvg.Core/Domain/**` only to add the signal kind.
- `src/ZoneFvg.Core/App/**` (the `EntryMode` enum, `BotParameters`, mode refusals, start line, the text helper of the mode, `SymbolProfile`), `src/ZoneFvg.Core/Execution/**` (families, the SymbolBusy count, the stop bounds, placement, the timed exit, the hash, `SymbolProfileResult`), `src/ZoneFvg.Core/Recovery/**` (families), `src/ZoneFvg.Core/Risk/**` only for the family of RSK-022, `src/ZoneFvg.Core/Ops/**` only if the journal line of the new kind needs it.
- `src/ZoneFvg.Bot/ZoneFvgBot.cs`, and `ParameterText.cs` only if the time reader lives there.
- `deploy/**` (a new file `deploy/params/xauusd-levelbreak.cbotset.example`), `deploy/README.md`, `docs/runbook.md`, `docs/backtest-howto.md`, `docs/test-records/` (a new record).
- New test files under `tests/ZoneFvg.Core.Tests/`; helpers under `TestSupport/` only by adding; existing tests only as listed below.
- `docs/requirements.yml`: the status lines of SIG-044, EXE-034, RSK-022, PLT-023.

Not allowed: `tools/`, `docs/spec.md`, `.github/`, `prompts/`, `research/`; any signal rule of the other modes; sizing plans; the daily budget, the monthly limit, the kill switch, the guard; the news rules; any core record default of an existing record (the Gold profile's `MinStopPips` value is the one exception, row BS).

## Owner authorisation to change existing tests

Each changed test is listed in the pull request with its old and its new expectation and the row that changes it. No assertion is removed or loosened. If any other existing test fails, stop and ask.

- **Gold's smallest stop (row BS).** Tests that assert the Gold profile's automatic `MinStopPips` (8 USD; 8, 80 and 800 pips; the accepted range 0.80 to 80 USD; `auto:8USD` in a hash text; `minStopPips=` in a start line) take the new values (5; 5, 50, 500; 0.50 to 50; `auto:5USD`). A scenario that relies on a gold stop between 5 and 8 USD being refused keeps its assertion by using numbers that test the same boundary at 5 USD (exactly at, one tick either side).
- **Hashes.** Pinned hashes of gold configurations with an automatic `MinStopPips`, of the parameter files, and tests that pin the exact list or order of file lines or of cBot parameter declarations, may change for row BS, the Level lines and the new file. Compute every new hash independently with Python `hashlib` after reproducing at least three existing pins with the same script, and show the script and its output in the pull request. Hash pins that do not contain gold's automatic `MinStopPips` stay.
- **Risk defaults (row BT).** Tests that assert the cBot default `RiskPercent` 0.75, the line `RiskPercent=0.75` of `xauusd.cbotset.example` or of a currency-pair example file, or `RiskPercent=1.0` of `xauusd-overnight.cbotset.example`, take 0.6, 0.6 and 0.5. The Challenge files keep `RiskPercent=1.25`. Core tests that build their own parameters keep theirs.
- **Modes and kinds.** Tests that enumerate every `EntryMode` or `SignalKind` value, or a refusal message that lists the modes, may gain `LevelBreak` at the end; existing members keep names and values.
- **Families (rows BP, BR).** Tests that call `InstanceScope.Owns` or pass the Overnight flag may be adapted to the new shape with the same expectations for the two existing families. In `Exe033TwoInstanceScenarios` the expectation that `ON-20260311` is skipped as SymbolBusy, because a SessionRange position is still open, changes to what row BP gives; work the script out by hand again in the test's remarks (the daily budget of that scenario is 1.5% and still counts the open SessionRange position). Every other assertion of that scenario stays unless the hand-worked script shows that it must change; list each such change with its reason. Any other test that asserts that a trade of another family blocks an instance (SymbolBusy, or the symbol entry count) changes to the new rule; tests inside one family stay.

## Build

1. **Parameters, id and tracker (SIG-044).** `LevelBreakParameters` record with the six values and `Validate` (XML documentation naming SIG-044). `LevelBreakId` with `LH-` and `LL-` and a `TryTradingDate` like the other ids. `LevelBreakTracker` modelled on `OvernightTracker`: same trading day and New York clock (no time zone database), same rule for out-of-order bars, one evaluation bar per trading day, no setup for a trading day that ends on a Saturday or Sunday. It is given the direction, the two levels and ATR(H4) with the bar; it reads no clock and knows nothing of spread, news or orders. Expiry as SIG-032 (the Friday rule needs `FridayNoEntryUtc`, as the SessionRange tracker gets it).
2. **Engine and mode (SIG-044).** `EntryMode.LevelBreak`; `BotParameters.LevelBreak` selects the mode and is refused together with Breakout, SessionRange, Overnight or Choch; `SignalEngine` feeds the tracker in this mode only, with the direction from the two D1 EMAs (reuse the code of SIG-042; do not copy it) and the levels from the last `LevelLookbackDays` closed D1 bars. Signal kind `LevelBreak`, appended to the enum. Warm-up: D1 covers `LevelLookbackDays` bars besides the EMAs; say in the pull request what the three warm-up numbers are with the defaults.
3. **Execution (EXE-034 (a), (b)).** Placement through the existing path as a stop order with the signal's expiry; the spread, the entry-already-reached check and the news check as for SessionRange; the largest-stop check not applied to this kind (as the Overnight kind is exempt today), `MinStopPips` and the cost check applied. Timed exit at `LevelExitNy`: generalise the existing timed-exit duty to the three kinds, do not copy it; the rules of EXE-024 to EXE-026 are unchanged for SessionRange and Overnight. The duty name in the journal: `level-exit`. The signal journal line of this kind: as the SessionRange line; say in the pull request what it looks like.
4. **Families (EXE-034 (c), (d)).** Replace the Overnight flag of `InstanceScope` by the three families. Every place that selects orders or positions to cancel, close, modify, time-exit, adopt or recover uses the family; the emergency close stays unlimited. The count behind SymbolBusy in `PreTradeFilters` counts the instance's own family only. Report in the pull request every call site you changed and what it selected before.
5. **Entry count (RSK-022).** The symbol count of `RiskEngine.CheckEntryCounts` by family; the account count unchanged; the core default (no family) unchanged. `BotCore` passes its family.
6. **Hash (SIG-044).** The canonical text of this mode: the existing common fields plus the six Level fields in the order of the requirement, in the style of the Overnight part. Pin text and hash, computed independently.
7. **Gold profile (PLT-023, row BS).** 5.00 USD in the one place the profile's value lives; the range check and the hash text follow from it.
8. **cBot (PLT-023).** `EntryMode` accepts "LevelBreak"; the six Level parameters in a new group "LevelBreak" with the defaults, after the Overnight group; times parsed with the existing `HH:mm` reader; checked at start in every mode (core `Validate`; a refusal names the cTrader parameter); passed to the core in LevelBreak mode only. `RiskPercent` default 0.6. The start line names `mode=LevelBreak`.
9. **Files and guides (PLT-023).** As the requirement lists them. The new record `docs/test-records/WP46-three-instances.md` asks the owner, on the Free Trial, for at least ten trading days with the three instances running: per day and instance, whether an order was placed, the journal's skip reason when not, and whether any instance touched another's order or position; pass when no instance touched another's trade, no entry was refused as SymbolBusy because of another family, and the daily budget line never showed more than 2% at risk.

## Tests required (tagged)

**SIG-044**

- Validation of each parameter: in range accepted, out of range refused naming it (lookback 1 and 101 refused, 2 and 100 accepted; fast EMA 1 and `BiasEmaPeriod` refused, 2 and `BiasEmaPeriod` − 1 accepted; times outside 00:00 to 23:59; start not before last entry, last entry not before exit, in trading-day order; stop 0, negative, NaN, infinite and above 10 refused, 10 accepted).
- Evaluation bar: the bar closing exactly at 18:15 New York is used; if it is missing, the next bar; a first bar closing at or after 12:00 gives no setup; after the evaluation bar no later bar of the trading day gives a setup, also when the evaluation gave none; a trading day that ends on a Saturday or Sunday gives none; across the US daylight-saving changes of March and November the bar is the one closing at 18:15 New York.
- Direction: fast EMA above slow is a buy at the level high, below a sell at the level low, equal within tolerance none, an EMA missing none.
- Levels with exact numbers, both sides: 20 D1 bars with a highest high of 2,700.00 and a lowest low of 2,580.00, ATR(H4) 9.00, `RewardRisk` 2.0: buy entry 2,700.00, stop 2,682.00, target 2,736.00; sell entry 2,580.00, stop 2,598.00, target 2,544.00. The highest high is taken from exactly the last 20 closed D1 bars: a higher high 21 bars back does not count, the forming D1 bar does not count. With 19 D1 bars: no setup.
- ATR(H4) missing, zero, negative, NaN: no setup.
- Expiry: 12:00 New York of the trading day as a UTC instant in winter and in summer time; on a Friday not later than `FridayNoEntryUtc`.
- Ids `LH-yyyyMMdd` and `LL-yyyyMMdd` from the date that names the trading day; `TryTradingDate` accepts them and refuses the other modes' ids.
- Engine: determinism, replay equal to live, mirror symmetry of buy and sell, and nothing from this tracker in any other mode.
- Hash: pinned text and hash; every other mode's pinned hash unchanged except for row BS as listed in the pull request.

**EXE-034**

- Through `FakeBroker`: a buy stop and a sell stop placed with the levels, the label and the expiry; the spread on a buy's entry and on a sell's stop; entry already reached skipped; inside a news window skipped; the expiry shortened to the next window's start, and under 15 minutes skipped.
- Stop bounds: a stop of 2.0 x ATR(H4) plus the spread is placed (no StopTooLarge for this kind); a stop distance one tick under `MinStopPips` is skipped as StopTooSmall, exactly at it is placed; a SessionRange signal above 2.0 x ATR(H4) is still skipped as StopTooLarge.
- Timed exit: a filled position is closed at the first M15 bar closing at or after 16:30 New York of its trading day; with the market reported closed at that bar the close is still sent; a failed close is retried as for SessionRange; a LevelBreak position is not closed by the SessionRange or the Overnight exit, nor theirs by the LevelBreak exit; on a Friday the Friday close comes first.
- Idempotency and unclear outcomes for this kind: the cases of EXE-020, EXE-021 and EXE-023 as the SessionRange tests have them.
- Families: `LH-` and `LL-` labels belong to the LevelBreak family, `ON-` to Overnight, `RH-`, `RL-`, `BH-`, `BL-`, zone ids and an unreadable label to the third.
- One slot each: with an open Overnight position, a LevelBreak instance and a SessionRange instance each place their order; with a LevelBreak order pending, a second LevelBreak instance on the symbol is skipped as SymbolBusy; an unresolved placement blocks its own instance only.
- The three-instance scenario of EXE-034 (e), worked out by hand in the test's remarks, daylight-saving week included or not as you choose; say which.
- Recovery of a LevelBreak order and of a LevelBreak position after a restart between placement and 16:30: kept with stop and target, the position closed at the timed exit.

**RSK-022**

- With an Overnight and a SessionRange entry today on the symbol: a LevelBreak instance's first entry is allowed; with two LevelBreak entries today its third is refused as SymbolEntryLimitReached; the count is by position id (a partial close counts once) and includes a pending order created today.
- The account count refuses the seventh entry of the day whatever the families.
- Without a family the result is as before, for the cases the existing tests have.

**PLT-023**

- The cBot source declares the six Level parameters once each with their defaults and group, `RiskPercent` default 0.6, and `EntryMode` accepts "LevelBreak"; the Level values are assigned into the core's LevelBreak parameters.
- Defaults run with `EntryMode` LevelBreak (and otherwise the defaults) for XAUUSD at pip 1 and 0.01: accepted; with `EntryModel` Choch refused naming EntryModel; a bad Level value refused naming it, in every mode.
- Gold profile: automatic `MinStopPips` 5, 50 and 500 at pip 1, 0.1 and 0.01; a hand-set value accepted at 0.50 and 50 USD and refused just outside; the hash text `auto:5USD`.
- Files: every file carries each Level line once, in order; the risk lines as the requirement says; the new file differs from `xauusd.cbotset.example` only in `EntryMode` and its heartbeat line; the two Challenge files differ from their state before only by the Level lines; pinned hashes.

## Owner decisions already taken (do not reopen them in code)

- Rows BO to BW of v0.21: the level from 20 closed D1 bars, the 20/50 direction, 18:15 to 12:00 New York, stop 2 x ATR(H4), target `RewardRisk`, exit 16:30, no void rule, one order per trading day and none placed again after a news window, families and one slot each, the symbol entry count by family, gold's smallest stop 5 USD, risk 0.6 / 0.6 / 0.5, the Challenge files' values kept.
- Anything the spec does not settle: write it under "Decisions for the human" and leave the related id `planned`.

## Done

Tests first, CI green, changed lines covered, all commands of `AGENTS.md` run and pasted (dotnet from CI), the Python checks, status lines to `implemented` only if no decision is open, and a plain summary for the owner: what a third gold instance with `EntryMode` LevelBreak does (a stop order at the 20-day high in an uptrend or the 20-day low in a downtrend from 18:15 to 12:00 New York, stop two H4 ATRs away, target 2R, closed at 16:30 New York), that each of the three gold instances now holds its own one trade while the daily budget, the monthly limit and the kill switch count them together, that gold's smallest stop is 5 USD, and that the files risk 0.6%, 0.6% and 0.5%.

## Round 2 (30 November 2026): EXE-036 and the findings of the review

The validator's verdict on head `4b8bdeb` is FAIL with one blocking finding: the order of the Monday trading day can rest through Monday's news. The decision is spec v0.23, rows CD to CF, and requirement EXE-036. This section adds to everything above; where it says something different, it wins. Same branch and pull request (116). Merge `origin/main` into the branch first; no rebase and no force-push.

### Read first

`docs/spec.md` 0 ("Changes in v0.23", rows CD to CF), 3.11 "Order expiry", 6.1, 6.2 "Coverage", 6.3; EXE-036, EXE-015, NWS-005 to NWS-008; `docs/architecture.md` section 10, the rows of 2026-11-29 and 2026-11-30; the validator's findings as the orchestrating session passes them on.

### Requirement

EXE-036, added to SIG-044, EXE-034, RSK-022 and PLT-023.

### Allowed paths, besides those above

- `src/ZoneFvg.Core/News/NewsService.cs`: one public read-only member that gives the coverage end at an instant. Nothing else under `News/`.
- `src/ZoneFvg.Core/Execution/PreTradeFilters.cs`: the expiry check and the text of its skip record.
- `docs/requirements.yml`: the status line of EXE-036.
- The guides and the record named in step 4.

Still not allowed: the parser, the news week, the cache, the trust rule, the status, the windows and the refresh policy; any signal rule; the weekend rule of recovery; the staleness limits of the bar series.

### Build

1. **Coverage end (EXE-036 (a), (d)).** In `NewsService`, a member such as `CoverageEndAt(DateTime nowUtc)` that returns an instant of kind UTC or no value. Live: the latest `CoverageEndUtc` among the sources for which the existing trust check holds at `nowUtc`; with no trusted source, no value. Backtest mode, which is also how `NewsEnabled` false runs: the history's coverage end when the history covers `nowUtc`, otherwise no value. A `nowUtc` that is not UTC throws as in the other members. It reads state only: no fetch, no write, no new calendar.
2. **Expiry (EXE-036 (a) to (c)).** `PreTradeFilters.CheckExpiry` takes the earliest of the normal expiry, the next window's start and the coverage end at the candidate's time. `MinOrderLifeMinutes` and the life check stay. A missing coverage end cannot reach this check through the filters: the news check runs first, at the same server time, and skips the signal as NewsCalendarUnavailable. So add no branch for it that no test can reach; read the value so that a missing one can only shorten the order's life to nothing (the way the check already reads the signal's own expiry), which the life check then refuses. The ExpiryTooShort text names the end of the news calendar's coverage when the coverage end alone is the earliest of the three; in every other case, also when it equals the window's start or the normal expiry, the text is as it is today.
3. **Nothing else moves.** The news check of each kind and every other filter are as they are. The resend of an unclear placement is not changed; where it computes an expiry again, it goes through the same method.
4. **Guides and record.** `docs/runbook.md`, `deploy/README.md` and `docs/backtest-howto.md`: the LevelBreak order of the Monday trading day ends at Monday 00:00 UTC, 45 minutes after it is placed in US winter time and 1 hour 45 minutes in summer time, and why (row CD); a backtest without a news history shows it with its full life. `docs/runbook.md` and `docs/test-records/WP46-three-instances.md`, where they describe the weekend rule: a start or a reconnect of the LevelBreak instance on a Sunday (UTC) cancels the pending Monday order **and closes a LevelBreak position that has already filled** (row CF (1)). The record's list of duty names gains `protection`, `halt`, `emergency` and `range-void`. The record also asks, for each Sunday evening of the Free Trial: whether the LevelBreak order was placed, its expiry (expected: Monday 00:00 UTC) or the journal's skip reason, and the news lines of that evening (a rejected download says "The document has no event in the current week"). The pass conditions of the record do not change.

### Tests required (tagged EXE-036)

- **Coverage end, live.** One trusted source gives its coverage end. No data, data fetched after the instant, data older than `NewsMaxCacheHours`, and data whose coverage does not contain the instant give no value. One second before the coverage end the value, exactly at it no value. Two trusted sources give the later end; one trusted of two gives that one's.
- **Coverage end, history.** A history that covers the instant gives its end; before its start, at its end and after it no value; a rejected history no value.
- **Expiry in the filters, with exact instants.** Coverage end after the normal expiry and no window: the normal expiry. Coverage end equal to the normal expiry: that instant. One second before it: the coverage end. A window that starts before the coverage end: the window's start. A window that starts after the coverage end (a manual blackout on Monday, and a Monday event in a file accepted on Sunday): the coverage end. A life of exactly 15 minutes to the coverage end is placed; one second less is skipped as ExpiryTooShort and the record names the calendar's coverage; a life under 15 minutes to a window or to the normal expiry has the record of today. With no trusted calendar the signal is skipped by the news check as NewsCalendarUnavailable, as before, and no order is placed. One case for each kind of signal: ZoneFvg with Fvg, ZoneFvg with Choch, Breakout, SessionRange, Overnight, LevelBreak.
- **The scenario of EXE-036 (e)** through `FakeBroker` with the news filter on, worked out by hand in the test's remarks, on a Sunday in US winter time (for example 15 November 2026: the bar closing 23:15 UTC, order `LH-20261116` or `LL-20261116`, expiry 16 November 00:00:00 UTC) and on a Sunday in US summer time (for example 14 June 2026: the bar closing 22:15 UTC, expiry 15 June 00:00:00 UTC). The calendar is one of the ending week: coverage end Monday 00:00 UTC, no Monday event in it. Drive it through the harness's live feed with a fake transport, or, if the harness has none, through an embedded history whose last event lies in the ending week; say which in the pull request (the live path of the coverage end is covered by the unit tests in either case). The parts may be separate tests, each with the calendar it needs. Shown: the expiry at the broker; the broker ends the order at that time when price has not reached the level; no order for that trading day at any later bar, also once the calendar of the new week is trusted; a fill before Monday 00:00 UTC opens the position as usual, with its stop, its target and the timed exit at 16:30 New York on Monday; the order of the Tuesday trading day, decided on Monday evening under the calendar of the new week, has the signal's own expiry, and with a red USD event on Tuesday at 13:30 UTC it ends at 13:00 UTC.
- Through the core with `NewsEnabled` false: the Sunday order keeps the signal's own expiry (12:00 New York on Monday), so the stand-in calendar shortens nothing.

### Authorisation to change existing tests in this round

An existing test that, with the news filter on, pins an expiry later than the coverage end of the calendar it uses takes the earlier instant; list the test with its old and its new expiry. Where the expiry is not what that test is about, give its calendar a later event instead, so that the coverage reaches past the order's life, and list that too. No assertion is removed or loosened. If any other existing test fails, stop and ask.

### Also in this round (findings of the review, no new requirement)

- **EXE-034 (d), two cores on one `FakeBroker`:** one core has an unresolved placement and places nothing more until it is resolved; the other core, of another family, still places its order.
- **SIG-044, the form of SIG-019:** a LevelBreak engine started later, with its warm-up satisfied, gives the same signals from its first live evaluation bar as an engine that has run through.

### Decisions already taken (do not reopen them in code)

Rows CD to CF: the bound holds for every order of every mode; the Monday order is not placed again; the weekend rule on a Sunday, a D1 history that is one bar behind, and the daily budget of two instances that decide at the same bar stay as they are in this work package.

### Done, for this round

The pull request gains a section "Round 2": what changed and where, every changed existing test with its old and new expectation, how the scenario's calendar is driven, and the checks for the new head (dotnet from CI). EXE-036 goes to `implemented` only if no decision is open. One sentence more in the plain summary for the owner: the Monday order of the third instance lives only until midnight UTC, because the news calendar of the new week is not known before then.
