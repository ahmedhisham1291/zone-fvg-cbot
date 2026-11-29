# WP47: SessionRange daily confirmation, LevelBreak five-hour exit, and the files of the 2-Step account

## Start condition

This work package builds on WP46 (LevelBreak mode, families, pull request #116). Start only from a `main` that contains the merge of WP46. If `src/ZoneFvg.Core/Signals/LevelBreakTracker.cs` does not exist on your base, stop and say so.

## Read first

`AGENTS.md`; `docs/spec.md` 0 (rows BX to CC of v0.22; rows AY, BO to BW for what they build on), 3.8 (the direction bullet with `RangeTrendConfirm`), 3.11 ("Timed exit" and "Five-hour exit"), 4.1 (drawdown brake), 5.5, 7 (`RangeTrendConfirm`, `LevelStaleHours`, the risk and limit rows), 15.9; SIG-045, EXE-035, PLT-024 in `docs/requirements.yml`, and for what they refer to SIG-030 to SIG-034, SIG-042, SIG-044, EXE-024 to EXE-026, EXE-034, RSK-006, RSK-019, RSK-020, PLT-020 to PLT-023; `docs/architecture.md` section 10, the rows of 2026-11-27 on WP42 (the EMA direction of SessionRange and its journal field) and the rows on WP46.

Code to reuse, not to copy: the direction of SIG-042 in `SignalEngine.cs` and `SessionRangeParameters`; the timed exit of LevelBreak in `TradeManager.cs` (its selection of the instance's own family, its close path, its journal and alert on a failed close); `ParameterHash` (how a field appears only when it is set, as `RangeTrendFastEma` does); the cBot's SessionRange and LevelBreak groups; the file tests of PLT-022 and PLT-023.

## Requirements

SIG-045, EXE-035, PLT-024. One pull request, branch `wp/47-drawdown-rules`.

## Allowed paths

- `src/ZoneFvg.Core/Signals/**` (SessionRange parameters, the direction, LevelBreak parameters), `src/ZoneFvg.Core/App/**` (BotParameters, validation that needs both values, text helpers), `src/ZoneFvg.Core/Execution/**` (the five-hour exit, the hash), `src/ZoneFvg.Core/Ops/**` only if the journal line of the new duty needs it.
- `src/ZoneFvg.Bot/ZoneFvgBot.cs` (and `ParameterText.cs` only if a reader is missing).
- `deploy/**`, `deploy/README.md`, `docs/runbook.md`, `docs/backtest-howto.md`, `docs/test-records/` (a new record).
- New test files under `tests/ZoneFvg.Core.Tests/`; helpers under `TestSupport/` only by adding; existing tests only as listed below.
- `docs/requirements.yml`: the status lines of SIG-045, EXE-035, PLT-024.

Not allowed: `tools/`, `docs/spec.md`, `.github/`, `prompts/`, `research/`; any rule of Overnight, Breakout or ZoneFvg; sizing, the brake, the daily budget, the monthly limit, the kill switch, the guard (their code; the files set their values); the news rules; any core default of an existing parameter.

## Owner authorisation to change existing tests

Each changed test is listed in the pull request with its old and its new expectation and the row that changes it. No assertion is removed or loosened. If any other existing test fails, stop and ask.

- **cBot defaults and files (rows BX, BY).** Tests that pin the exact list or order of the cBot's parameter declarations or of file lines gain the two new entries. Pinned hashes of the cBot-default SessionRange and LevelBreak configurations and of the parameter files change, because `RangeTrendConfirm=true` and `LevelStaleHours=5` are now part of them; hashes of core configurations with the core defaults (false, 0) stay. Compute every new hash independently with Python `hashlib` after reproducing at least three existing pins with the same script, and show the script and its output.
- **Challenge files (row CA).** The tests of PLT-022 and PLT-023 that compare the two Challenge files with the Instant files line by line take the new list of differences of PLT-024 (the daily budget 2.5, the monthly limit 2.0, the brake 4.0 and 0.25, `RiskPercent` 1.0 in the Overnight Challenge file), and a test that says no LevelBreak Challenge file exists is replaced by the test of the new file.
- **Guides.** A test that pins a sentence of a guide which this work package has to change may take the new sentence.

## Build

1. **SessionRange confirmation (SIG-045).** `RangeTrendConfirm` in `SessionRangeParameters` (core default false). In the engine's direction for SessionRange: with it true, long needs the close of the last closed D1 bar above the fast EMA, short below it; equal within tolerance, or a missing value, is no direction. Reuse the values SIG-042 already has; add no second EMA computation. Validation: true with `RangeTrendFastEma` 0 is refused naming `RangeTrendConfirm`. Hash: the field only when true.
2. **LevelBreak five-hour exit (EXE-035).** `LevelStaleHours` in `LevelBreakParameters` (core default 0). In the trade manager, beside the LevelBreak timed exit and with the same family selection: the one-bar window of the requirement (`c − 15 minutes < e + LevelStaleHours <= c`, computed in UTC from the broker's entry time; no state between events), live bars only, the quote from the broker port at that moment. Close through the timed exit's close path for this one event. Journal duty `level-stale`. Say in the pull request how a replayed bar is told from a live one in the code you reuse.
3. **cBot (PLT-024).** The two parameters with their defaults and groups, checked at start, passed in their modes.
4. **Files (PLT-024).** The two lines in every file; the three Challenge files and the three funded files as the requirement lists them, each differing from its Instant file only by the listed lines (test this line by line, in both directions: no other difference, and every listed difference present). `deploy/docker-compose.yml` gets no new service: the stages share the three services, only the mounted file differs; say in `deploy/README.md` which file each service takes in each stage.
5. **Guides and record (PLT-024).** Plain words for the owner: what each rule does and what it costs (spec rows BX, BY and the report `research/gold-2026-11-29/REPORT-2026-11-30-drawdown.md`), the two stages and their files (spec 15.9), `RiskEpochDate` per stage. The record `docs/test-records/WP47-drawdown-rules.md` asks, on the Free Trial with the Challenge files, for at least ten trading days: per day whether SessionRange placed an order and, when not, what the journal gave as the reason; for each LevelBreak position its entry time, whether it was closed by the five-hour rule and the journal line; pass when no position was closed by the rule while it was in profit at that bar, and no SessionRange order was placed on a day whose D1 close was on the wrong side of the fast EMA.

## Tests required (tagged)

**SIG-045**

- With `RangeTrendConfirm` true and exact numbers: fast EMA 2,650, slow EMA 2,600, D1 close 2,660: long; close 2,640: no setup; close exactly 2,650: no setup. Mirror for short (fast 2,600, slow 2,650; close 2,590 short; 2,610 none; 2,600 none).
- With false: the setups are exactly those of SIG-042 for the same bars (a close on the wrong side still trades).
- True with `RangeTrendFastEma` 0: refused naming `RangeTrendConfirm`.
- The confirmation uses the last closed D1 bar: a forming D1 bar on the right side does not rescue a closed one on the wrong side.
- One evaluation per trading day stays: a refused day gives no later setup that day.
- Hash: text and hash pinned with true; with false every existing SessionRange pin unchanged.
- Engine: determinism, replay equal to live, mirror symmetry with the confirmation on.

**EXE-035**

- Through `FakeBroker`, a LevelBreak buy filled at 01:10 UTC with `LevelStaleHours` 5: at the M15 bar closing 06:15 UTC with the bid below the entry price it is closed at market and the journal has `level-stale`; with the bid equal to or above the entry price it stays, and a later bar with the bid below the entry does not close it.
- The window: an entry at exactly 01:15:00 UTC is examined at the bar closing 06:15, not 06:30; an entry at 01:15:01 at the bar closing 06:30.
- A sell mirrors it with the ask.
- A gap: for the entry at 01:10, with the bars closing 06:15 and 06:30 missing, the bar closing 06:45 examines nothing.
- A replayed bar examines nothing; after a restart the position keeps stop, target and timed exit.
- Quote missing or not positive: nothing closed, journal line.
- A failed close: journalled and alerted as a failed timed exit, not tried again by this rule at the next bar; the timed exit at `LevelExitNy` still closes the position.
- `LevelStaleHours` 0: nothing is examined (the existing LevelBreak scenarios unchanged).
- Other families: an open SessionRange and an open Overnight position on the symbol are never closed by this rule; a LevelBreak instance does not examine them.
- Validation: −1, 24.5, NaN refused naming it; 0, 5 and 24 accepted. Hash: the field only above 0.

**PLT-024**

- The cBot source declares each new parameter once with its default and group and assigns it into the core's parameters in its mode.
- Defaults run in SessionRange mode and in LevelBreak mode for XAUUSD: accepted; `RangeTrendConfirm` true with `RangeTrendFastEma` 0 refused naming it.
- Files: each new line once in every file, in order; each of the six stage files against its Instant file, line by line as said above; each of the nine gold files and the cBot defaults accepted by the core's validation at pip 1 and 0.01; pinned hashes.

## Owner decisions already taken (do not reopen them in code)

- Rows BX to CC of v0.22: the confirmation on the fast EMA and only for SessionRange; five hours, one bar, losing side by bid and ask, no retry; the values of the six stage files; the cBot defaults and the Instant files otherwise unchanged.
- Anything the spec does not settle: write it under "Decisions for the human" and leave the related id `planned`.

## Done

Tests first, CI green, changed lines covered, all commands of `AGENTS.md` run and pasted (dotnet from CI), the Python checks, status lines to `implemented` only if no decision is open, and a plain summary for the owner: that the Asian-range strategy now trades only when yesterday's daily close is on the trend side of the 20-day average; that a 20-day-break trade still below its entry five hours after the fill is closed; and which three files to load in the Challenge and which three after it.
