# WP48: the bot's week begins at the Sunday reopening

## Start condition

Builds on WP46 (LevelBreak, EXE-036) and WP47. Start only from a `main` that contains the merges of both. If `PreTradeFilters` does not bound an order's expiry by the calendar's coverage (EXE-036), or `LevelStaleHours` does not exist, stop and say so.

## Read first

`AGENTS.md`; `docs/spec.md` 0 (rows CD to CK of v0.23 and v0.24; row J for the Breakout rule this one follows), 3.7 (the one-day rule of a reference), 3.11, 6.1 to 6.3, 8.3; NWS-016, REC-021, SIG-046 and what they refer to (NWS-005 to NWS-008, EXE-036, REC-003, REC-009); `docs/architecture.md` section 10, rows of 2026-11-30; `research/gold-2026-11-29/d1_freshness.py` (the rule of SIG-046 checked on six years of the owner's bars).

## Requirements

NWS-016, REC-021, SIG-046. One pull request, branch `wp/48-week-start`.

## Allowed paths

- `src/ZoneFvg.Core/News/ForexFactoryParser.cs` and what it needs in `News/` for the acceptance and coverage of a Sunday download. Nothing about refresh, cache, trust, status or windows.
- `src/ZoneFvg.Core/Recovery/**` and the weekend duty in `src/ZoneFvg.Core/App/BotCore.cs`.
- `src/ZoneFvg.Core/Signals/**` for the D1 freshness of LevelBreak; recovery's staleness rule for LevelBreak mode.
- `docs/runbook.md`, `deploy/README.md`, `docs/backtest-howto.md`, `docs/test-records/` (a new record or a new section of the WP46 record).
- New test files under `tests/ZoneFvg.Core.Tests/`; helpers under `TestSupport/` only by adding.
- `docs/requirements.yml`: the status lines of NWS-016, REC-021, SIG-046.

Not allowed: `tools/`, `docs/spec.md`, `.github/`, `prompts/`, `research/`; any trading rule beyond the three requirements; sizing and limits; parameters, defaults and files (no new parameter is needed).

## Authorisation to change existing tests

- Tests that pin the rejection of a Sunday download holding only next-week events, or a coverage that ends at Monday 00:00 UTC for such a download, take the new acceptance and coverage of NWS-016.
- The test of WP46 that pins the weekend behaviour of a Sunday restart (`Exe034LevelBreakScenarios`) takes the behaviour of REC-021 (architecture section 10, row of 2026-11-30, item 8).
- Scenarios of EXE-036 whose Sunday calendar holds next-week events may change their expected expiry from Monday 00:00 UTC to the order's own expiry; the scenarios whose Sunday calendar holds no next-week event stay as they are and must still pass.

Each changed test is listed in the pull request with its old and its new expectation. No assertion is removed or loosened. If any other existing test fails, stop and ask.

## Build

1. **NWS-016.** In the parser's acceptance: the download time's UTC day of week decides. On a Sunday, accept when the file holds an event of the next news week (or, as before, of the ending week); the coverage of an accepted Sunday download runs from Sunday 00:00 UTC to the Monday after the next one. Keep the old path for every other day.
2. **REC-021.** In the weekend close of recovery and in the weekend duty: on a Sunday (UTC), skip a bot order whose creation time, and a bot position whose open time, is at or after 00:00 UTC of that Sunday. If the broker port's records do not carry those times, stop and ask: do not add a broker call without an answer.
3. **SIG-046.** In the LevelBreak evaluation, the freshness test exactly as the requirement words it (use the stored M15 bars; no calendar, no clock). In recovery, LevelBreak mode takes the Breakout staleness of one bar length for D1.

## Tests required

Those listed in each requirement, with exact instants worked out by hand in the remarks, the boundaries at the threshold and one second either side, and FakeBroker scenarios where the requirement says scenario.

## Done

All checks of `AGENTS.md` green on CI; the pull request lists every changed test; a plain summary for the owner: the Monday order gets its full life back when the new calendar is there on Sunday evening; a restart on a Sunday no longer closes the new week's trades; LevelBreak no longer trades old levels after a restart.
