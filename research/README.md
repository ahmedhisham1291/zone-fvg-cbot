# Research

Tools for the strategy search (owner's go of 2026-11-23, `docs/architecture.md` section 10).

Nothing in this folder is part of the trading bot. Nothing here places an order, changes an
order or reads the account. The trading bot is `src/`; its rules are `docs/spec.md`.

## Why this folder exists

Two entry rules were specified, built and then backtested by hand, and neither made money. From
now on an entry rule is tested on exported price history first, many rules at once and with
costs. It is chosen on older years and judged once on recent years that the choice never saw.
Only a rule that passes becomes a spec change and a work package. The owner's acceptance
backtests in cTrader (spec section 13) are unchanged and still decide go or no-go.

## ExportBars

`ExportBars/ExportBars/` is a cBot with two uses, chosen by its first parameter: it writes the
closed bars of the chart's symbol to files (bar export), or it writes the spread between bid and
ask, one row per minute (spread mode, the default since 2026-12-07). It has no trading call. The
workflow `research-tools` builds `ExportBars.algo` (artifact `ExportBars-algo`).

### How to run the bar export

1. Open `ExportBars.algo`. cTrader adds it to the list of cBots.
2. Backtest it the same way as `ZoneFvgBot`, once per symbol: EURUSD, GBPUSD, USDJPY, AUDUSD,
   XAUUSD. Time frame `m1`. Start date as early as the date picker allows, end date today. The
   data and spread settings are the ones of the earlier backtests. Untick "Record the spread
   (bid and ask) instead of the bars" and leave the other parameter unticked.
3. Let each run reach its end. The last log line starts with `XDONE` and names the folder.

### What it writes

In the folder cTrader gives every cBot (on the Mac under `~/cAlgo/Data`), per symbol:

| File | Content |
|---|---|
| `ExportBars_<SYMBOL>_Minute.csv.gz` | The chart's time frame (`m1`) |
| `ExportBars_<SYMBOL>_Minute15.csv.gz` | m15 bars as the platform reports them |
| `ExportBars_<SYMBOL>_Hour4.csv.gz` | h4 bars as the platform reports them |
| `ExportBars_<SYMBOL>_Daily.csv.gz` | D1 bars as the platform reports them |
| `ExportBars_<SYMBOL>_info.txt` | Pip size, tick size, lot size, commission and swap as reported |

Columns: `time_utc` (bar open, UTC), `open`, `high`, `low`, `close`, `tick_volume`. A bar that
is still forming is never written.

### Spread mode

The bar files hold bid prices only, so they say nothing about the spread. In spread mode the
bot records, for every minute, the spread of the quotes it is given. It writes no bar file and
replaces none: every spread run writes files of its own, with the mode and the start time of
the run in the name.

**On a live chart (the usual way).** Add the bot to a chart of the symbol, leave "Record the
spread (bid and ask) instead of the bars" ticked and press Start. One instance per symbol.

- It records every live quote until it is stopped. The file is plain text and is flushed every
  minute, so it can be read while the bot runs.
- It also loads the recorded quotes of the last days from the server (parameter "Days of past
  quotes to load on a live chart", default 20, 0 turns it off) and writes them to a second file.
  The loading runs in the background, one request after the other, and never holds up the live
  recording. Lines starting with `XH` and a small progress file show how far it is. If the
  server does not answer for 180 seconds, the loading ends and what has arrived is written.

**In a backtest.** Only on the data "Tick data from server" are the quotes the recorded ones of
the broker. On m1 bars the platform applies the fixed or random spread of the backtest settings,
with one quote per minute; the bot notices this after 600 rows, says so (a line starting with
`XW`) and stops.

| File | Content |
|---|---|
| `ExportBars_<SYMBOL>_Spread_live_<start>.csv` | Live quotes of one run, one row per minute |
| `ExportBars_<SYMBOL>_Spread_history_<start>.csv.gz` | The past quotes loaded during that run |
| `ExportBars_<SYMBOL>_Spread_history_<start>_progress.txt` | One line: the state of that loading |
| `ExportBars_<SYMBOL>_Spread_backtest_<start>.csv.gz` | The quotes of one backtest |
| `ExportBars_<SYMBOL>_Spread_<mode>_<start>_info.txt` | The symbol facts of the run |

`<start>` is the UTC clock time at which the run was started, `yyyyMMdd-HHmmss`. `<SYMBOL>` is
the symbol name without punctuation, as in the bar files.

Columns: `time_utc` (start of the minute, UTC), `ticks` (quotes in the minute), `spread_min`,
`spread_mean`, `spread_max`, `spread_last` (ask minus bid, in price units) and `bid_last` (the
bid of the minute's last quote, to line the rows up with the bar files). A minute without a
quote has no row.

If a file cannot be written, the summary by hour (lines starting with `XP`) is still printed
to the log.

Why every run has its own files: on macOS a second program that opens a file for writing is
not refused. On 2026-12-07 a live run and a backtest of the same symbol wrote one file at the
same time and damaged it.

Why the past quotes are loaded in the background: the second version asked for them with the
waiting call (`LoadMoreHistory`) from the timer. On the owner's Mac both live runs then wrote no
row for more than 20 minutes.

### If files cannot be written

The bot says so in the log (a line starting with `XE`) and prints the m15, h4 and D1 bars to
the log instead, twelve bars per line (lines starting with `XB`). Save the log and send it. The
parameter "Print bars to the log instead of files" forces this mode.

### Log lines

| Prefix | Meaning |
|---|---|
| `XI` | Symbol facts at start |
| `XF` | Files are being written, with the folder |
| `XL` | Bars are being printed to the log |
| `XB` | Bars (log mode): `XB <SYMBOL>_<TimeFrame> yyMMddHHmm,open,high,low,close,volume;...` |
| `XE` | Something could not be done; the text says what |
| `XS` | Summary per series at the end: rows, first and last bar. Spread mode: rows, quotes, first and last quote, smallest and largest spread |
| `XP` | Spread mode: the spread by hour of the day (UTC): quotes, mean and largest spread |
| `XH` | Spread mode on a live chart: progress of the loading of past quotes |
| `XW` | Spread mode: a warning, for example that the backtest runs on m1 bars and is stopped |
| `XDONE` | The run is complete |

## search

`search/` is the test harness for entry rules and its reports: a loader for the exported files, a trade
simulator on one-minute bars (checked trade for trade against a cTrader backtest of the bot), the rule
families, the screening runs and the report script. Python 3 with numpy and pandas; nothing is built or
run by CI. The first report is `search/REPORT-2026-11-23.md`.
