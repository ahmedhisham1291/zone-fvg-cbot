# WP49: a live gap that the broker's series confirms is accepted at once; a repeated bar says whether it is the same

## Why

The owner's Free Trial showed on its first evening (7 December 2026) that Overnight and LevelBreak cannot trade. Gold has no bars from 17:00 to 18:00 New York time. The first M15 bar after that break is the bar on which both modes decide, and on exactly that bar the live gap check put the bot into Blocked for one timer period. Read `docs/spec.md` section 0, "Changes in v0.25", before anything else: it holds the log lines, the counts and the reasons why neither the broker's session list nor a fixed closed hour is the answer.

## Start condition

Builds on WP48. Start only from a `main` that contains the merge of the plan of WP49 (spec v0.25, REC-022). If `BotCore.CheckLiveGap` does not exist, or the core does not keep the bar history port of the last start (`_history`), stop and say so.

## Read first

`AGENTS.md`; `docs/spec.md` 0 (rows CL to CN of v0.25; decision A of v0.9), 3.10 and 3.11 (the evaluation bar), 8.3 to 8.6; REC-022, REC-023 and what they refer to (REC-003, REC-004, REC-011, REC-016, EXE-035); `docs/architecture.md` section 10, the row of 2026-12-08 and the rows "Live bar order" and of 2026-11-17 (decisions A and D); `research/gold-2026-11-29/daily_break.py` (the breaks in six and a half years of the owner's gold bars).

## Requirements

REC-022 and REC-023. One pull request, branch `wp/49-live-gap`.

## Allowed paths

- `src/ZoneFvg.Core/App/BotCore.cs`: the live gap check and what it needs (REC-022), and the journal line of an ignored bar (REC-023). `src/ZoneFvg.Core/Recovery/**`: only a pure helper for the comparison with the broker's series, if you want one. Recovery itself (`RecoveryService`, the replay, the accepted gaps of a recovery run) does not change.
- New test files under `tests/ZoneFvg.Core.Tests/`; helpers under `TestSupport/` only by adding (for example a counter of history reads, a history that fails, gold bars with the daily break).
- The existing tests named under "Authorisation to change existing tests".
- `docs/runbook.md`, `docs/backtest-howto.md`, `deploy/README.md`: what the log shows at the daily break from now on, and that a cTrader backtest of Overnight or LevelBreak needs this build. `docs/test-records/WP49-live-gap.md`: a new record for the owner (see "Done").
- `docs/requirements.yml`: the status lines of REC-022 and REC-023.

Not allowed: `src/ZoneFvg.Bot/**` (the adapter needs no change: the core already holds the history port), `tools/`, `docs/spec.md`, `.github/`, `prompts/`, `research/`; any entry, exit or sizing rule; any parameter, default, settings file or the parameter hash; the session model of REC-016; the gap rules of a recovery run.

## Authorisation to change existing tests

Until v0.24 every live gap blocked. Some existing tests build such a gap from bars that are absent from the history fake too, and pin the block. Under REC-022 the broker confirms those gaps, so their expectation changes. You may change exactly these, and each keeps proving what it was written for:

- `Rec003AcceptedGapScenarios.LiveGap_BarMissingLiveAndInTheHistory_BlocksThenTheNextRecoveryAcceptsItAndALaterSignalIsPlaced`: the gap is accepted at the arriving bar (no block, no DataGap alert, no recovery run, the line of REC-022); the later signal is still placed.
- `Rec016GoldSessionScenarios`: the tests in which no session is reported, or the session read fails, and a break that is absent from the history is expected as a data gap. They still prove their point of REC-016 (the check ran on the model without sessions, and a failed read is journaled): the gap is found by that model and then accepted with the line of REC-022, where a reported session would have given no line at all.
- `Exe035LevelStaleScenarios.Gap_TheBarsClosing0615And0630Missing_TheBarClosing0645ExaminesNothing`: the two bars do not exist at the broker, so the gap is accepted (no `event=gap` line, one `bar event=no-bars-at-broker` line, Running). EXE-035 is not changed: the bar that closes at 06:45 still examines nothing, because its window does not hold the fifth hour. Twin: the same two bars exist at the broker and do not reach the bot; then the bot is Blocked with `broker=has-bars` and nothing is examined (answer of the orchestrating session of 2026-12-08).
- Any other existing test that fails only because a live gap whose bars are absent from the history fake no longer blocks: the same treatment, and a twin with the bars present at the broker wherever the old expectation still describes a real case.

Each changed test is listed in the pull request with its old and its new expectation and, where there is one, its twin. No assertion is removed without its twin or a stated reason. The scenario `RecoveryScenarios.LiveGap_BlocksEntriesUntilRecoveryReloadsTheHistory` must pass unchanged. If any other existing test fails, stop and ask.

## Build

1. Tests first, on bars that look like the owner's: gold M15 bars with no bar from 17:00 to 18:00 New York time (22:00 to 22:45 UTC in US winter time, 21:00 to 21:45 UTC in summer time). The existing Overnight and LevelBreak test bars have a bar every 15 minutes, which is why they never showed the defect; do not change them, add new ones.
2. In `BotCore.CheckLiveGap`, after the two existing checks (the model without sessions, then with the sessions of REC-016) have found a gap: read the 8 newest closed bars of that series from the history port and decide as REC-022 says, from open times alone (three questions: is the arriving bar there, is the bar processed last there, is any bar strictly between them). Accepted: write the one line and return, so that `BarClosed` goes on exactly as for a bar without a gap. Not accepted: the existing gap line with the field `broker=` at its end, then everything as today.
3. The read is one call of `IBarHistory.ClosedBars`. No call of `RequestMore`, no second read, no stored copy of the result, no new state in the core.
4. A failure of the read never leaves the handler: journal it as an error of source `gap-check` (the path of `symbol-sessions` shows how), treat the gap as not confirmed, and go on feeding the bar as today.
5. Keep the order of the journal lines of a blocked gap as it is; only the gap line grows by its last field.
6. **REC-023.** In the branch of `BarClosed` that ignores a bar already processed: add the field `same=` at the end of the line, from the bar kept for that series (`_lastBars`). No other change in that branch. The four prices are compared as they are; this is an identity test, not a price comparison after arithmetic, so say so in a comment.

## Tests required

Every test named in REC-022 and REC-023, each with the instants worked out by hand in its remarks. The boundaries: a gap of exactly one bar length; the arriving bar seventh newest, eighth newest and older than the list of 8. Each value of `broker=` once, and the list that holds the arriving bar twice. Scenario tests through `BotHarness` and `FakeBroker` for the two modes, in winter and in summer time, and for the early close of 26 November 2026. One test that reads no history when the weekend, a holiday or a reported session explains the gap.

## Done

All checks of `AGENTS.md` green on CI. The pull request lists every changed test with old and new expectation. `docs/test-records/WP49-live-gap.md` tells the owner, in plain steps, what to look for: (1) on a Free Trial evening, in each gold instance's log at the first bar after the daily break (23:15 UTC in winter, 22:15 UTC in summer), the line `bar event=no-bars-at-broker`, no `DataGap`, and in the Overnight and LevelBreak instances a signal line with `skip=none` and an order; (2) a cTrader backtest of each of the two modes with this build, with the number of trades to expect from the research (Overnight about 200 trades a year; LevelBreak about 250 resting orders and 30 to 40 trades a year), to be filled in by the owner. A plain summary for the owner: what was wrong, what the bot does now at the daily break, and that nothing about entries, exits, risk or settings files changed. If you find out, while reading the code, how the feed could pass one bar to the core twice in the same instant (spec row CN; the adapter is `src/ZoneFvg.Bot/CTraderBars.cs`, read only), write it under "Decisions for the human"; do not change the adapter.
