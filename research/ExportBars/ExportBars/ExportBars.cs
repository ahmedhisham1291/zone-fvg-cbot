// Research helper for the strategy search (owner's go of 2026-11-23). NOT part of the trading bot.
// It only reads bars and quotes and writes them out. It places no order, changes no order and
// reads no account data. See research/README.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using cAlgo.API;

namespace ZoneFvg.Research
{
    /// <summary>
    /// Writes the closed bars of the chart's symbol to files in the folder cTrader gives every
    /// cBot (no elevated access rights), or to the log when files cannot be written.
    /// One row per closed bar: bar open time in UTC, open, high, low, close, tick volume.
    /// Series written: the chart's time frame, and m15, h4 and D1 as the platform reports them.
    /// A bar that is still forming is never written.
    /// In spread mode (the default) it writes no bars. It writes one row per minute with the
    /// spread between bid and ask. On a live chart it records the live quotes until it is stopped,
    /// and loads the recorded quotes of the last days from the server in the background. In a backtest it
    /// records the quotes of the backtest, which are the recorded ones only on tick data.
    /// Every spread run writes files of its own (the name holds the mode and the start time), so
    /// that two runs can never write the same file.
    /// </summary>
    [Robot(AccessRights = AccessRights.None, TimeZone = TimeZones.UTC)]
    public class ExportBars : Robot
    {
        private const string FilePrefix = "ExportBars_";
        private const string Header = "time_utc,open,high,low,close,tick_volume";
        private const string SpreadHeader = "time_utc,ticks,spread_min,spread_mean,spread_max,spread_last,bid_last";
        private const int LogBarsPerLine = 12;
        private const int FlushEveryRows = 20000;
        private const int SpreadFlushEveryRows = 5000;
        private const int BarsCheckRows = 600;
        private const int MaxHistoryQuotes = 6000000;
        private const int HistoryWatchSeconds = 15;
        private const int HistoryTimeoutSeconds = 180;
        private const int HistoryProgressEvery = 5;
        private const int MaxHistoryRequests = 5000;

        private readonly List<BarOutput> _series = new List<BarOutput>();
        private readonly StringBuilder _row = new StringBuilder(96);
        private bool _toLog;
        private string _priceFormat = "F5";
        private string _meanFormat = "F7";
        private string _folder = string.Empty;

        // Spread mode: the quotes of this run, and the loading of past quotes on a live chart.
        private SpreadSink? _spread;
        private bool _spreadFailed;
        private bool _stopRequested;
        private string _stamp = string.Empty;
        private Ticks? _historyTicks;
        private DateTime _liveStart = DateTime.MinValue;
        private DateTime _historyFrom = DateTime.MinValue;
        private DateTime _historyAskedAt = DateTime.MinValue;
        private string _historyStem = string.Empty;
        private bool _historyDone = true;
        private bool _historyRequested;
        private bool _progressFailed;
        private DateTime _historyEarliestAtAsk = DateTime.MaxValue;
        private int _historyStalls;
        private long _historyLoads;

        /// <summary>
        /// Ticked (the default): one row per minute with the spread between bid and ask, and no
        /// bar file. Unticked: the bar files.
        /// </summary>
        [Parameter("Record the spread (bid and ask) instead of the bars", DefaultValue = true)]
        public bool RecordSpread { get; set; }

        /// <summary>Live chart, spread mode: how many days of recorded quotes are loaded at the start. 0: none.</summary>
        [Parameter("Days of past quotes to load on a live chart", DefaultValue = 20, MinValue = 0, MaxValue = 60)]
        public int HistoryDays { get; set; }

        /// <summary>Tick only if the file export fails: the bars are then printed to the log.</summary>
        [Parameter("Print bars to the log instead of files", DefaultValue = false)]
        public bool UseLog { get; set; }

        /// <summary>Opens the outputs and, in bar mode, writes the bars that are already closed.</summary>
        protected override void OnStart()
        {
            _priceFormat = "F" + Symbol.Digits.ToString(CultureInfo.InvariantCulture);
            _meanFormat = "F" + (Symbol.Digits + 2).ToString(CultureInfo.InvariantCulture);

            string info;
            try
            {
                info = InfoLine();
            }
            catch (Exception e)
            {
                info = "XI symbol=" + SymbolName + " infoError=" + e.GetType().Name;
            }

            Say(info);

            if (RecordSpread)
            {
                StartSpread(info);
                return;
            }

            var chartName = this.TimeFrame.ToString();
            _series.Add(new BarOutput(Bars, SymbolName, chartName, true));
            AddExtra(TimeFrame.Minute15, chartName);
            AddExtra(TimeFrame.Hour4, chartName);
            AddExtra(TimeFrame.Daily, chartName);

            _toLog = UseLog;
            if (!_toLog && !TryOpenFiles(info, true) && !TryOpenFiles(info, false))
            {
                _toLog = true;
            }

            if (_toLog)
            {
                PrepareLogMode();
            }
            else
            {
                Say("XF files are written to " + _folder + " - let the backtest run to its end");
            }

            WriteClosedBars();
        }

        /// <summary>Called when a new chart bar opens: writes every bar that has closed since.</summary>
        protected override void OnBar()
        {
            WriteClosedBars();
        }

        /// <summary>Called on every quote. Spread mode only: adds the quote to the minute being collected.</summary>
        protected override void OnTick()
        {
            var sink = _spread;
            if (!RecordSpread || sink == null || _spreadFailed)
            {
                return;
            }

            try
            {
                sink.Add(Server.TimeInUtc, Symbol.Bid, Symbol.Ask);
            }
            catch (Exception e)
            {
                // Said once. The run goes on without the spread instead of failing on every quote.
                _spreadFailed = true;
                Say("XE the spread can no longer be recorded: " + e.GetType().Name + ": " + e.Message);
                return;
            }

            // A backtest on m1 bars gives one quote per minute with the fixed spread of the settings.
            // It is stopped early, so that it does not write years of rows that say nothing.
            if (IsBacktesting && !_stopRequested && sink.Rows >= BarsCheckRows && LooksLikeBars(sink))
            {
                _stopRequested = true;
                Say("XW this backtest runs on m1 bars, so it has no recorded spread. It is stopped. "
                    + "Start the bot on a live chart instead, or choose the data \"Tick data from server\"");
                Stop();
            }
        }

        /// <summary>
        /// Live chart, spread mode: starts the loading of past quotes a few seconds after the start,
        /// and afterwards watches that the server still answers. It never waits for the server itself.
        /// </summary>
        protected override void OnTimer()
        {
            if (_historyDone)
            {
                return;
            }

            try
            {
                var ticks = _historyTicks;
                if (ticks == null)
                {
                    ticks = MarketData.GetTicks();
                    _historyTicks = ticks;
                    ticks.HistoryLoaded += OnHistoryLoaded;
                    RequestHistory(ticks);
                    Progress("asked");
                    return;
                }

                if (_historyRequested && (DateTime.UtcNow - _historyAskedAt).TotalSeconds > HistoryTimeoutSeconds)
                {
                    FinishHistory("the server did not answer a request within "
                        + HistoryTimeoutSeconds.ToString(CultureInfo.InvariantCulture) + " seconds");
                }
            }
            catch (Exception e)
            {
                FinishHistory("error: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Writes the last closed bars, closes the files and prints one summary line per series.</summary>
        protected override void OnStop()
        {
            if (RecordSpread)
            {
                StopSpread();
                return;
            }

            WriteClosedBars();
            var c = CultureInfo.InvariantCulture;
            foreach (var s in _series)
            {
                if (_toLog)
                {
                    PrintLine(s);
                }

                var target = _toLog ? (s.Enabled ? "log" : "skipped") : s.FileName;
                Say("XS " + s.Name
                    + " rows=" + s.Rows.ToString(c)
                    + " first=" + (s.Rows > 0 ? s.FirstTime.ToString("yyyy-MM-dd HH:mm", c) : "none")
                    + " last=" + (s.Rows > 0 ? s.LastTime.ToString("yyyy-MM-dd HH:mm", c) : "none")
                    + " to=" + target);
            }

            CloseWriters();
            Say(_toLog
                ? "XDONE " + SymbolName + " - save this log and send it"
                : "XDONE " + SymbolName + " - files are in " + _folder);
        }

        private static StreamWriter OpenWriter(string fileName, bool compress, string header)
        {
            var file = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.Read);
            try
            {
                Stream stream = compress ? new GZipStream(file, CompressionLevel.Optimal) : file;
                var writer = new StreamWriter(stream, new UTF8Encoding(false), 1 << 16);
                writer.WriteLine(header);
                writer.Flush();
                return writer;
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        private static string Clean(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (var ch in text)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    result.Append(ch);
                }
            }

            return result.ToString();
        }

        // Time frames whose bar count is small enough to print to the log.
        private static bool FitsLog(string timeFrameName)
        {
            switch (timeFrameName)
            {
                case "Minute15":
                case "Minute20":
                case "Minute30":
                case "Minute45":
                case "Hour":
                case "Hour2":
                case "Hour3":
                case "Hour4":
                case "Hour6":
                case "Hour8":
                case "Hour12":
                case "Daily":
                case "Day2":
                case "Day3":
                case "Weekly":
                case "Monthly":
                    return true;
                default:
                    return false;
            }
        }

        private void AddExtra(TimeFrame timeFrame, string chartName)
        {
            var name = timeFrame.ToString();
            if (name == chartName)
            {
                return;
            }

            try
            {
                var bars = MarketData.GetBars(timeFrame);
                if (bars == null)
                {
                    Say("XE " + name + " bars are not available");
                    return;
                }

                _series.Add(new BarOutput(bars, SymbolName, name, false));
            }
            catch (Exception e)
            {
                Say("XE " + name + " bars are not available: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private string InfoLine()
        {
            var c = CultureInfo.InvariantCulture;
            return "XI symbol=" + SymbolName
                + " chart=" + this.TimeFrame
                + " backtest=" + (IsBacktesting ? "yes" : "no")
                + " time=" + Server.TimeInUtc.ToString("yyyy-MM-dd HH:mm:ss", c)
                + " pipSize=" + Symbol.PipSize.ToString("R", c)
                + " tickSize=" + Symbol.TickSize.ToString("R", c)
                + " digits=" + Symbol.Digits.ToString(c)
                + " lotSize=" + Symbol.LotSize.ToString(c)
                + " bid=" + Symbol.Bid.ToString("R", c)
                + " ask=" + Symbol.Ask.ToString("R", c)
                + " commission=" + Symbol.Commission.ToString("R", c)
                + " commissionType=" + Symbol.CommissionType
                + " swapLong=" + Symbol.SwapLong.ToString("R", c)
                + " swapShort=" + Symbol.SwapShort.ToString("R", c)
                + " swapType=" + Symbol.SwapCalculationType;
        }

        // Relative file names: cTrader resolves them to the folder every cBot may write to
        // without elevated access rights.
        private bool TryOpenFiles(string info, bool compress)
        {
            try
            {
                _folder = Path.GetFullPath(".");
                // System.IO.File by its full name: cAlgo.API has a File type too.
                System.IO.File.WriteAllText(FilePrefix + SymbolName + "_info.txt", info + Environment.NewLine);
                foreach (var s in _series)
                {
                    s.FileName = FilePrefix + s.Name + (compress ? ".csv.gz" : ".csv");
                    s.Writer = OpenWriter(s.FileName, compress, Header);
                }

                return true;
            }
            catch (Exception e)
            {
                Say("XE files cannot be written (" + (compress ? "gzip" : "plain") + "): "
                    + e.GetType().Name + ": " + e.Message);
                CloseWriters();
                return false;
            }
        }

        private void PrepareLogMode()
        {
            foreach (var s in _series)
            {
                if (s.IsChart && !FitsLog(s.TimeFrameName))
                {
                    s.Enabled = false;
                    Say("XE the chart time frame " + s.TimeFrameName
                        + " has too many bars for the log and is skipped; m15, h4 and D1 are printed");
                }
            }

            Say("XL bars are printed to this log - when the backtest ends, save the log and send it");
        }

        private void WriteClosedBars()
        {
            foreach (var s in _series)
            {
                if (!s.Enabled)
                {
                    continue;
                }

                var bars = s.Bars;

                // The last bar of a series is still forming and is never written.
                var closed = bars.Count - 1;
                while (s.Next < closed)
                {
                    var i = s.Next;
                    s.Next = i + 1;
                    var time = bars.OpenTimes[i];
                    if (time <= s.LastTime)
                    {
                        continue;
                    }

                    WriteBar(
                        s,
                        time,
                        bars.OpenPrices[i],
                        bars.HighPrices[i],
                        bars.LowPrices[i],
                        bars.ClosePrices[i],
                        bars.TickVolumes[i]);
                }
            }
        }

        private void WriteBar(BarOutput s, DateTime time, double open, double high, double low, double close, double volume)
        {
            var c = CultureInfo.InvariantCulture;
            _row.Clear();
            _row.Append(time.ToString(_toLog ? "yyMMddHHmm" : "yyyy-MM-dd HH:mm", c)).Append(',')
                .Append(open.ToString(_priceFormat, c)).Append(',')
                .Append(high.ToString(_priceFormat, c)).Append(',')
                .Append(low.ToString(_priceFormat, c)).Append(',')
                .Append(close.ToString(_priceFormat, c)).Append(',')
                .Append(double.IsNaN(volume) ? "0" : ((long)Math.Round(volume)).ToString(c));

            if (s.Rows == 0)
            {
                s.FirstTime = time;
            }

            s.LastTime = time;
            s.Rows++;

            if (_toLog)
            {
                if (s.LineBars > 0)
                {
                    s.Line.Append(';');
                }

                s.Line.Append(_row);
                s.LineBars++;
                if (s.LineBars >= LogBarsPerLine)
                {
                    PrintLine(s);
                }

                return;
            }

            var writer = s.Writer;
            if (writer == null)
            {
                return;
            }

            writer.WriteLine(_row.ToString());

            // A flush now and then, so that a run that is cut off still leaves most rows on disk.
            if (s.Rows % FlushEveryRows == 0)
            {
                writer.Flush();
            }
        }

        private void PrintLine(BarOutput s)
        {
            if (s.LineBars == 0)
            {
                return;
            }

            Say("XB " + s.Name + " " + s.Line);
            s.Line.Clear();
            s.LineBars = 0;
        }

        private void CloseWriters()
        {
            foreach (var s in _series)
            {
                var writer = s.Writer;
                s.Writer = null;
                if (writer == null)
                {
                    continue;
                }

                try
                {
                    writer.Dispose();
                }
                catch (Exception e)
                {
                    Say("XE closing " + s.FileName + ": " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        private void StartSpread(string info)
        {
            var c = CultureInfo.InvariantCulture;
            _stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", c);
            _liveStart = Server.TimeInUtc;
            _toLog = UseLog;

            // A live run writes plain text and flushes every row, so that its file can be read while
            // the bot is running. A backtest writes gzip.
            var sink = new SpreadSink(_priceFormat, _meanFormat, IsBacktesting ? SpreadFlushEveryRows : 1);
            _spread = sink;
            if (!_toLog)
            {
                var stem = FilePrefix + Clean(SymbolName) + "_Spread_" + (IsBacktesting ? "backtest" : "live") + "_" + _stamp;
                var opened = IsBacktesting
                    ? TryOpenSink(sink, stem, info, true) || TryOpenSink(sink, stem, info, false)
                    : TryOpenSink(sink, stem, info, false);
                if (!opened)
                {
                    _toLog = true;
                }
            }

            Say(_toLog
                ? "XL the spread is not written to a file - only the summary by hour is printed"
                : "XF the spread is written to " + _folder + " as " + sink.FileName);
            if (IsBacktesting)
            {
                Say("XF backtest: the spread is the recorded one only with the data setting \"Tick data from server\"");
                return;
            }

            Say("XF live chart: every quote is recorded until the bot is stopped - leave it running");
            StartHistory();
        }

        // The past quotes are asked for in the background (LoadMoreHistoryAsync), one request after the
        // other, so that the recording of live quotes is never held up. The first version asked with the
        // waiting call from the timer; on the owner's Mac the bot then wrote no live row for 20 minutes.
        private void StartHistory()
        {
            if (HistoryDays <= 0)
            {
                return;
            }

            try
            {
                _historyFrom = _liveStart.AddDays(-HistoryDays);
                _historyStem = FilePrefix + Clean(SymbolName) + "_Spread_history_" + _stamp;
                _historyDone = false;
                Say("XH the recorded quotes of the last " + HistoryDays.ToString(CultureInfo.InvariantCulture)
                    + " days are loaded in the background; the live recording goes on meanwhile");
                Timer.Start(HistoryWatchSeconds);
            }
            catch (Exception e)
            {
                _historyDone = true;
                Say("XE the past quotes cannot be loaded: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private void RequestHistory(Ticks ticks)
        {
            _historyEarliestAtAsk = ticks.Count > 0 ? ticks[0].Time : DateTime.MaxValue;
            _historyAskedAt = DateTime.UtcNow;
            _historyRequested = true;
            _historyLoads++;
            ticks.LoadMoreHistoryAsync();
        }

        // The server has answered one request: either enough is loaded, or the next request goes out.
        private void OnHistoryLoaded(TicksHistoryLoadedEventArgs args)
        {
            if (_historyDone)
            {
                return;
            }

            _historyRequested = false;
            try
            {
                var ticks = _historyTicks;
                if (ticks == null)
                {
                    FinishHistory("the quotes are not available");
                    return;
                }

                // Live quotes also make the list longer, so progress is judged by its oldest quote.
                var older = ticks.Count > 0 && ticks[0].Time < _historyEarliestAtAsk;
                _historyStalls = older ? 0 : _historyStalls + 1;
                if (ticks.Count > 0 && ticks[0].Time <= _historyFrom)
                {
                    FinishHistory("the wanted day is reached");
                }
                else if (ticks.Count >= MaxHistoryQuotes || _historyLoads >= MaxHistoryRequests)
                {
                    FinishHistory("the largest number of quotes or of requests is reached");
                }
                else if (_historyStalls >= 3)
                {
                    FinishHistory("the server has no older quotes");
                }
                else
                {
                    if (_historyLoads % HistoryProgressEvery == 0)
                    {
                        Progress("loading");
                    }

                    RequestHistory(ticks);
                }
            }
            catch (Exception e)
            {
                FinishHistory("error: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Ends the loading once, writes what has arrived and says why it ended.
        private void FinishHistory(string why)
        {
            if (_historyDone)
            {
                return;
            }

            _historyDone = true;
            _historyRequested = false;
            Timer.Stop();
            Say("XH the loading of past quotes ended: " + why);
            var ticks = _historyTicks;
            if (ticks != null)
            {
                ticks.HistoryLoaded -= OnHistoryLoaded;
                if (ticks.Count > 0)
                {
                    WriteHistory(ticks);
                }
            }

            Progress("ended: " + why);
        }

        // One line in a small file beside the history file, so that the state of the loading can be
        // read from outside while the bot runs.
        private void Progress(string state)
        {
            var c = CultureInfo.InvariantCulture;
            var ticks = _historyTicks;
            var has = ticks != null && ticks.Count > 0;
            var line = "at=" + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", c)
                + " state=" + state
                + " requests=" + _historyLoads.ToString(c)
                + " quotes=" + (ticks != null ? ticks.Count.ToString(c) : "0")
                + " back_to=" + (has ? ticks![0].Time.ToString("yyyy-MM-dd HH:mm", c) : "none")
                + " wanted=" + _historyFrom.ToString("yyyy-MM-dd HH:mm", c);
            Say("XH " + line);
            if (_toLog || _progressFailed)
            {
                return;
            }

            try
            {
                System.IO.File.WriteAllText(_historyStem + "_progress.txt", line + Environment.NewLine);
            }
            catch (Exception e)
            {
                _progressFailed = true;
                Say("XE the progress file cannot be written: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // The loaded quotes that are older than the start of this run, one row per minute.
        private void WriteHistory(Ticks ticks)
        {
            var sink = new SpreadSink(_priceFormat, _meanFormat, SpreadFlushEveryRows);
            if (!_toLog && !TryOpenSink(sink, _historyStem, null, true))
            {
                TryOpenSink(sink, _historyStem, null, false);
            }

            try
            {
                for (var i = 0; i < ticks.Count; i++)
                {
                    var tick = ticks[i];
                    if (tick.Time >= _liveStart)
                    {
                        break;
                    }

                    sink.Add(tick.Time, tick.Bid, tick.Ask);
                }

                sink.CloseMinute();
            }
            catch (Exception e)
            {
                Say("XE the past quotes could not be written completely: " + e.GetType().Name + ": " + e.Message);
            }

            PrintSummary(sink, "history");
            CloseSink(sink);
        }

        // Each spread output has two files of its own: the rows and, for the run's own quotes, the symbol facts.
        private bool TryOpenSink(SpreadSink sink, string stem, string? info, bool compress)
        {
            try
            {
                _folder = Path.GetFullPath(".");
                if (info != null)
                {
                    System.IO.File.WriteAllText(stem + "_info.txt", info + Environment.NewLine);
                }

                sink.FileName = stem + (compress ? ".csv.gz" : ".csv");
                sink.Writer = OpenWriter(sink.FileName, compress, SpreadHeader);
                return true;
            }
            catch (Exception e)
            {
                Say("XE the file " + stem + " cannot be written (" + (compress ? "gzip" : "plain") + "): "
                    + e.GetType().Name + ": " + e.Message);
                CloseSink(sink);
                return false;
            }
        }

        private bool LooksLikeBars(SpreadSink sink)
        {
            return sink.MaxQuotesPerMinute <= 4 && sink.Max - sink.Min < Symbol.TickSize / 2.0;
        }

        private void PrintSummary(SpreadSink sink, string label)
        {
            var c = CultureInfo.InvariantCulture;
            for (var hour = 0; hour < 24; hour++)
            {
                if (sink.HourQuotes(hour) == 0)
                {
                    continue;
                }

                Say("XP " + label + " hour_utc=" + hour.ToString("00", c)
                    + " quotes=" + sink.HourQuotes(hour).ToString(c)
                    + " mean=" + sink.HourMean(hour).ToString(_meanFormat, c)
                    + " max=" + sink.HourMax(hour).ToString(_priceFormat, c));
            }

            var has = sink.Quotes > 0;
            Say("XS " + Clean(SymbolName) + "_Spread_" + label
                + " rows=" + sink.Rows.ToString(c)
                + " quotes=" + sink.Quotes.ToString(c)
                + " skipped=" + sink.Skipped.ToString(c)
                + " first=" + (has ? sink.First.ToString("yyyy-MM-dd HH:mm", c) : "none")
                + " last=" + (has ? sink.Last.ToString("yyyy-MM-dd HH:mm", c) : "none")
                + " min=" + (has ? sink.Min.ToString(_priceFormat, c) : "none")
                + " max=" + (has ? sink.Max.ToString(_priceFormat, c) : "none")
                + " to=" + (sink.Writer != null ? sink.FileName : "log"));
        }

        private void StopSpread()
        {
            // Stopped while the past quotes were still loading: what has arrived is written.
            FinishHistory("the bot was stopped before all past quotes were loaded");

            var sink = _spread;
            if (sink == null)
            {
                Say("XDONE " + SymbolName + " - nothing was recorded");
                return;
            }

            try
            {
                sink.CloseMinute();
            }
            catch (Exception e)
            {
                Say("XE the last spread row could not be written: " + e.GetType().Name + ": " + e.Message);
            }

            PrintSummary(sink, IsBacktesting ? "backtest" : "live");
            var toFile = sink.Writer != null;
            if (sink.Quotes == 0)
            {
                Say("XW no quote arrived, so nothing was recorded");
            }
            else if (IsBacktesting && LooksLikeBars(sink))
            {
                Say("XW this backtest ran on m1 bars: the file holds the fixed spread of the backtest settings, "
                    + "not the recorded one");
            }

            CloseSink(sink);
            Say(toFile
                ? "XDONE " + SymbolName + " - the spread file is in " + _folder
                : "XDONE " + SymbolName + " - save this log and send it");
        }

        private void CloseSink(SpreadSink sink)
        {
            var writer = sink.Writer;
            sink.Writer = null;
            if (writer == null)
            {
                return;
            }

            try
            {
                writer.Dispose();
            }
            catch (Exception e)
            {
                Say("XE closing " + sink.FileName + ": " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Print with a format string, so that braces in a message cannot break the call.
        private void Say(string text)
        {
            Print("{0}", text);
        }

        // Collects quotes into one row per minute, and keeps the totals by hour of the day.
        private sealed class SpreadSink
        {
            private readonly long[] _hourQuotes = new long[24];
            private readonly double[] _hourSum = new double[24];
            private readonly double[] _hourMax = new double[24];
            private readonly StringBuilder _row = new StringBuilder(96);
            private readonly string _priceFormat;
            private readonly string _meanFormat;
            private readonly int _flushEveryRows;
            private DateTime _minuteTime = DateTime.MinValue;
            private long _minuteQuotes;
            private double _minuteMin;
            private double _minuteMax;
            private double _minuteSum;
            private double _minuteLast;
            private double _minuteBid;

            public SpreadSink(string priceFormat, string meanFormat, int flushEveryRows)
            {
                _priceFormat = priceFormat;
                _meanFormat = meanFormat;
                _flushEveryRows = flushEveryRows < 1 ? 1 : flushEveryRows;
            }

            public StreamWriter? Writer { get; set; }

            public string FileName { get; set; } = string.Empty;

            public long Rows { get; private set; }

            public long Quotes { get; private set; }

            public long Skipped { get; private set; }

            public long MaxQuotesPerMinute { get; private set; }

            public double Min { get; private set; }

            public double Max { get; private set; }

            public DateTime First { get; private set; } = DateTime.MinValue;

            public DateTime Last { get; private set; } = DateTime.MinValue;

            public long HourQuotes(int hour)
            {
                return _hourQuotes[hour];
            }

            public double HourMean(int hour)
            {
                return _hourQuotes[hour] == 0 ? 0.0 : _hourSum[hour] / _hourQuotes[hour];
            }

            public double HourMax(int hour)
            {
                return _hourMax[hour];
            }

            public void Add(DateTime time, double bid, double ask)
            {
                // A quote without both prices says nothing about the spread. NaN fails both comparisons.
                if (!(bid > 0.0) || !(ask > 0.0) || double.IsInfinity(bid) || double.IsInfinity(ask))
                {
                    Skipped++;
                    return;
                }

                var minute = new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, 0, DateTimeKind.Utc);
                if (minute != _minuteTime)
                {
                    CloseMinute();
                    _minuteTime = minute;
                }

                var spread = ask - bid;
                if (_minuteQuotes == 0 || spread < _minuteMin)
                {
                    _minuteMin = spread;
                }

                if (_minuteQuotes == 0 || spread > _minuteMax)
                {
                    _minuteMax = spread;
                }

                _minuteSum += spread;
                _minuteLast = spread;
                _minuteBid = bid;
                _minuteQuotes++;

                var hour = time.Hour;
                if (_hourQuotes[hour] == 0 || spread > _hourMax[hour])
                {
                    _hourMax[hour] = spread;
                }

                _hourSum[hour] += spread;
                _hourQuotes[hour]++;

                if (Quotes == 0)
                {
                    Min = spread;
                    Max = spread;
                    First = time;
                }
                else if (spread < Min)
                {
                    Min = spread;
                }
                else if (spread > Max)
                {
                    Max = spread;
                }

                Last = time;
                Quotes++;
            }

            // Writes the row of the minute being collected. A minute without a quote has no row.
            public void CloseMinute()
            {
                var quotes = _minuteQuotes;
                if (quotes == 0)
                {
                    return;
                }

                var mean = _minuteSum / quotes;
                _minuteQuotes = 0;
                _minuteSum = 0.0;
                Rows++;
                if (quotes > MaxQuotesPerMinute)
                {
                    MaxQuotesPerMinute = quotes;
                }

                var writer = Writer;
                if (writer == null)
                {
                    return;
                }

                var c = CultureInfo.InvariantCulture;
                _row.Clear();
                _row.Append(_minuteTime.ToString("yyyy-MM-dd HH:mm", c)).Append(',')
                    .Append(quotes.ToString(c)).Append(',')
                    .Append(_minuteMin.ToString(_priceFormat, c)).Append(',')
                    .Append(mean.ToString(_meanFormat, c)).Append(',')
                    .Append(_minuteMax.ToString(_priceFormat, c)).Append(',')
                    .Append(_minuteLast.ToString(_priceFormat, c)).Append(',')
                    .Append(_minuteBid.ToString(_priceFormat, c));
                writer.WriteLine(_row.ToString());
                if (Rows % _flushEveryRows == 0)
                {
                    writer.Flush();
                }
            }
        }


        private sealed class BarOutput
        {
            public BarOutput(Bars bars, string symbolName, string timeFrameName, bool isChart)
            {
                Bars = bars;
                TimeFrameName = timeFrameName;
                Name = Clean(symbolName) + "_" + Clean(timeFrameName);
                IsChart = isChart;
            }

            public Bars Bars { get; }

            public string TimeFrameName { get; }

            public string Name { get; }

            public bool IsChart { get; }

            public bool Enabled { get; set; } = true;

            public int Next { get; set; }

            public long Rows { get; set; }

            public DateTime FirstTime { get; set; }

            public DateTime LastTime { get; set; } = DateTime.MinValue;

            public string FileName { get; set; } = string.Empty;

            public StreamWriter? Writer { get; set; }

            public StringBuilder Line { get; } = new StringBuilder(1024);

            public int LineBars { get; set; }
        }
    }
}
