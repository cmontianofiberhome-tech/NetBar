using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace NetBar
{
    internal static class Format
    {
        public static string Rate(double bits)
        {
            if (bits < 0) return "--";
            double n = bits >= 1e9 ? bits / 1e9 : bits >= 1e6 ? bits / 1e6 : bits / 1000;
            string unit = bits >= 1e9 ? " Gbps" : bits >= 1e6 ? " Mbps" : " Kbps";
            return (n > 0 && n < .1 ? "<0.1" : n.ToString(n >= 1000 ? "0" : "0.#")) + unit;
        }
        public static string Size(double bytes)
        {
            string[] suffix = { " B", " KB", " MB", " GB", " TB", " PB" };
            int i = 0;
            while (bytes >= 1000 && i < suffix.Length - 1) { bytes /= 1000; i++; }
            return bytes.ToString(i == 0 ? "0" : "0.##") + suffix[i];
        }
    }

    public sealed partial class Settings
    {
        public bool Left { get; set; }
        public int Gap { get; set; }
        public Settings() { Gap = 8; ResetAppearance(); }
    }

    public sealed class TestEntry
    {
        public string When { get; set; }
        public decimal Down { get; set; }
        public decimal Up { get; set; }
        public decimal? Ping { get; set; }
        public override string ToString()
        {
            DateTime date;
            string time = DateTime.TryParseExact(When, "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date.ToString("MMM d, yyyy HH:mm") : "Unknown date";
            return time + "   |   " + Down + " / " + Up + " Mbps   |   " + (Ping.HasValue ? Ping + " ms" : "--");
        }
    }

    public sealed class Totals
    {
        public double Down { get; set; }
        public double Up { get; set; }
        public double Seconds { get; set; }
        public double PeakDown { get; set; }
        public double PeakUp { get; set; }
        public void Add(double down, double up, double seconds, double peakDown, double peakUp)
        {
            Down += down; Up += up; Seconds += seconds;
            PeakDown = Math.Max(PeakDown, peakDown);
            PeakUp = Math.Max(PeakUp, peakUp);
        }
        public void Merge(Totals t) { Add(t.Down, t.Up, t.Seconds, t.PeakDown, t.PeakUp); }
    }

    public sealed class Records
    {
        public Dictionary<string, Totals> Hours { get; set; }
        public Records() { Hours = new Dictionary<string, Totals>(); }
        private static string Key(DateTime at) { return at.ToString("yyyyMMddHH", CultureInfo.InvariantCulture); }
        public void Trim(DateTime now)
        {
            string min = Key(now.Date.AddDays(-29));
            foreach (var k in Hours.Keys.Where(k => String.CompareOrdinal(k, min) < 0).ToList()) Hours.Remove(k);
        }
        public void Add(DateTime end, double seconds, double received, double sent)
        {
            if (seconds <= 0 || seconds > 5) return;
            var start = end.AddTicks(-(long)Math.Round(seconds * TimeSpan.TicksPerSecond));
            double duration = (end - start).TotalSeconds;
            for (DateTime at = start; at < end; )
            {
                var boundary = at.Date.AddHours(at.Hour + 1);
                var until = boundary < end ? boundary : end;
                string key = Key(at);
                Totals t;
                if (!Hours.TryGetValue(key, out t)) Hours.Add(key, t = new Totals());
                double part = (until - at).TotalSeconds / duration;
                t.Add(received * part, sent * part, seconds * part, received * 8 / seconds, sent * 8 / seconds);
                at = until;
            }
        }
        public Totals[] Series(DateTime now, int days)
        {
            var bins = new Totals[days == 1 ? 24 : days];
            DateTime start = now.Date.AddDays(1 - days);
            for (int i = 0; i < bins.Length; i++)
            {
                bins[i] = new Totals();
                for (int h = 0; h < (days == 1 ? 1 : 24); h++)
                {
                    DateTime at = days == 1 ? start.AddHours(i) : start.AddDays(i).AddHours(h);
                    Totals t;
                    if (at <= now && Hours.TryGetValue(Key(at), out t)) bins[i].Merge(t);
                }
            }
            return bins;
        }
    }

    internal class Store
    {
        private readonly string folder;
        private readonly HashSet<string> damaged = new HashSet<string>();
        internal string Warning = "";
        public Store(string directory) { folder = directory; Directory.CreateDirectory(directory); }
        private static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 16777216 }; }
        public T Load<T>(string file, Func<T,bool> ok) where T : class, new()
        {
            var path = Path.Combine(folder,file);
            foreach (var name in new[] {path, path + ".bak"})
            {
                try
                {
                    if (!File.Exists(name)) continue;
                    if (new FileInfo(name).Length > 16777216) throw new InvalidDataException();
                    var saved = Json().Deserialize<T>(File.ReadAllText(name));
                    if (saved == null || !ok(saved)) throw new InvalidDataException();
                    return saved;
                }
                catch { damaged.Add(file); Warning = "Check local data: " + file; }
            }
            return new T();
        }
        public bool Save(string file, object value)
        {
            string path = Path.Combine(folder,file), temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp,Json().Serialize(value));
                if (File.Exists(path))
                    File.Replace(temp,path,damaged.Contains(file) ? path + ".invalid-" + Guid.NewGuid().ToString("N") : path + ".bak");
                else File.Move(temp,path);
                damaged.Remove(file);
                if (Warning == "Could not save " + file) Warning = "";
                return true;
            }
            catch { Warning = "Could not save " + file; return false; }
        }
    }
    internal struct Counter
    {
        internal Guid Id;
        internal uint Index;
        internal bool Wifi;
        internal long Rx, Tx;
    }
    internal class Rate
    {
        internal DateTime End;
        internal double Down = -1, Up = -1;
        internal string Link = "Waiting";
        internal bool Valid { get { return Down >= 0 && Up >= 0; } }
    }
    internal class Sampler
    {
        private Dictionary<Guid,Counter> previous = new Dictionary<Guid,Counter>();
        private double last;
        private DateTime lastWall;
        internal Rate Next(IEnumerable<Counter> rows, double time, DateTime end, Records records)
        {
            var now = new Dictionary<Guid,Counter>();
            double span = time - last;
            bool valid = span >= .1 && span <= 5 && Math.Abs((end - lastWall).TotalSeconds - span) < 1;
            double down = 0, up = 0;
            bool wifi = false, cable = false;
            foreach (var row in rows)
            {
                if (now.ContainsKey(row.Id)) continue;
                now.Add(row.Id, row);
                wifi |= row.Wifi; cable |= !row.Wifi;
                Counter old;
                if (!previous.TryGetValue(row.Id, out old) || old.Index != row.Index || old.Rx > row.Rx || old.Tx > row.Tx)
                { valid = false; continue; }
                down += row.Rx - old.Rx; up += row.Tx - old.Tx;
            }
            valid &= now.Count == previous.Count && now.Count > 0;
            last = time; lastWall = end; previous = now;
            var result = new Rate { End = end, Link = wifi ? (cable ? "Wi-Fi + Ethernet" : "Wi-Fi") : cable ? "Ethernet" : "No link" };
            if (valid)
            {
                result.Down = down * 8 / span; result.Up = up * 8 / span;
                records.Add(end, span, down, up);
            }
            return result;
        }
    }
}
