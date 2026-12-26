using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace NetBar
{
    internal static class Hardware
    {
        // x64 MIB_IF_TABLE2 has an aligned 8-byte header. Only these MIB_IF_ROW2 fields are needed.
        [StructLayout(LayoutKind.Explicit, Size=1352)]
        internal struct Row
        {
            [FieldOffset(8)] public uint Index;
            [FieldOffset(12)] public Guid Id;
            [FieldOffset(1128)] public uint Type;
            [FieldOffset(1152)] public byte Flags;
            [FieldOffset(1156)] public int Status;
            [FieldOffset(1208)] public long Received;
            [FieldOffset(1280)] public long Sent;
            internal bool Active { get { return Status == 1 && (Flags & 3) == 1 && (Type == 6 || Type == 71); } }
        }
        [DllImport("iphlpapi.dll")] private static extern uint GetIfTable2(out IntPtr table);
        [DllImport("iphlpapi.dll")] private static extern void FreeMibTable(IntPtr table);
        [DllImport("iphlpapi.dll")] private static extern uint GetBestInterface(uint destination, out uint index);
        internal static List<Counter> Read()
        {
            IntPtr table;
            if (GetIfTable2(out table) != 0) throw new NetworkInformationException();
            try
            {
                int count = Marshal.ReadInt32(table);
                var rows = new List<Counter>();
                for (int i=0;i<count;i++)
                {
                    IntPtr ptr = IntPtr.Add(table, 8 + 1352*i);
                    if ((Marshal.ReadByte(ptr,1152) & 3) != 1) continue;
                    Row r = (Row)Marshal.PtrToStructure(ptr,typeof(Row));
                    if (r.Active) rows.Add(new Counter { Id=r.Id, Index=r.Index, Wifi=r.Type==71, Rx=r.Received, Tx=r.Sent });
                }
                return rows;
            }
            finally { FreeMibTable(table); }
        }
        internal static IPAddress Gateway(List<Counter> active)
        {
            uint preferred;
            if (GetBestInterface(0x01010101,out preferred) != 0) preferred = 0;
            IPAddress fallback = null;
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                Guid id;
                if (!Guid.TryParse(n.Id,out id) || !active.Any(a => a.Id==id)) continue;
                var ip = n.GetIPProperties().GatewayAddresses.Select(a=>a.Address)
                    .FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                if (ip == null) continue;
                if (active.Any(a=>a.Id==id && a.Index==preferred)) return ip;
                if (fallback == null) fallback = ip;
            }
            return fallback;
        }
    }
    internal sealed class Quality
    {
        private readonly Queue<Tuple<double,long>> points = new Queue<Tuple<double,long>>();
        internal string PingText="--", Jitter="--", Loss="--";
        internal int Count { get { return points.Count; } }
        internal Quality Copy()
        {
            var copy=new Quality { PingText=PingText, Jitter=Jitter, Loss=Loss };
            foreach(var point in points) copy.points.Enqueue(point);
            return copy;
        }
        internal void Add(double stamp, long? value)
        {
            while (points.Count>0 && stamp - points.Peek().Item1 >= 60) points.Dequeue();
            if (value.HasValue) points.Enqueue(Tuple.Create(stamp,value.Value));
            while (points.Count>12) points.Dequeue();
            long delta=0, previous=-1;
            int missing=0, pairs=0;
            foreach (var p in points)
            {
                if (p.Item2<0) missing++;
                else if (previous>=0) { delta+=Math.Abs(p.Item2-previous); pairs++; }
                previous=p.Item2;
            }
            PingText=!value.HasValue ? "--" : value.Value<0 ? "No reply" : value+" ms";
            Jitter=pairs==0 ? "--" : ((double)delta/pairs).ToString("0.#")+" ms";
            Loss=Count==0 ? "--" : (100.0*missing/Count).ToString("0.#")+"%";
        }
    }
    internal sealed class Engine : IDisposable
    {
        internal const string UsageFile = "usage.json";
        private readonly Store store;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly object gate = new object();
        private readonly Timer timer;
        private readonly Action changed;
        private Sampler sampler=new Sampler();
        private int running, reset;
        private volatile bool stopped;
        private string route="";
        private IPAddress gateway;
        private double lastCheck=-10, lastSave, lastTick;
        private int generation;
        private DateTime day=DateTime.Today;
        private readonly Records records;
        private readonly List<Rate> graph=new List<Rate>();
        private Quality router=new Quality(), cloud=new Quality();
        private Rate current=new Rate();
        internal Engine(Store data, Action onChange)
        {
            store=data; changed=onChange;
            records=data.Load<Records>(UsageFile,r=>r.Hours!=null && r.Hours.Count<=1000 &&
                r.Hours.All(x=>x.Key.Length==10 && x.Key.All(char.IsDigit) && x.Value!=null &&
                    x.Value.Seconds>=0 && x.Value.Down>=0 && x.Value.Up>=0));
            records.Trim(day);
            NetworkChange.NetworkAddressChanged+=AddressChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
            timer=new Timer(Tick,null,0,1000);
        }
        private void AddressChanged(object sender,EventArgs e) { Interlocked.Exchange(ref reset,1); }
        private void PowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode==Microsoft.Win32.PowerModes.Resume) Interlocked.Exchange(ref reset,1);
        }
        internal Rate Latest { get { lock(gate) return current; } }
        internal Snapshot View(int days)
        {
            lock(gate)
            {
                var v=new Snapshot { Now=current, Graph=graph.ToArray(), Router=(Quality)router.Copy(), Cloud=(Quality)cloud.Copy(),
                    Bins=records.Series(DateTime.Now,days), Days=days };
                foreach(var bin in v.Bins) v.Total.Merge(bin);
                return v;
            }
        }
        private static async Task<long?> Probe(IPAddress destination)
        {
            if (destination==null) return null;
            try
            {
                using(var ping=new Ping())
                {
                    var result=await ping.SendPingAsync(destination,2000).ConfigureAwait(false);
                    if(result.Status==IPStatus.Success) return result.RoundtripTime;
                    return result.Status==IPStatus.TimedOut ? (long?)-1 : null;
                }
            }
            catch (Exception) { return null; }
        }
        private async Task Measure(IPAddress local,int version,double stamp)
        {
            var times=await Task.WhenAll(Probe(local),Probe(IPAddress.Parse("1.1.1.1"))).ConfigureAwait(false);
            lock(gate)
            {
                if (stopped || generation!=version || reset!=0) return;
                router.Add(stamp,times[0]); cloud.Add(stamp,times[1]);
            }
        }
        private Task probes;
        private void Tick(object state)
        {
            if (stopped || Interlocked.Exchange(ref running,1)!=0) return;
            try
            {
                var rows=Hardware.Read();
                var stamp=clock.Elapsed.TotalSeconds;
                var wall=DateTime.Now;
                string key=string.Join(";",rows.Select(x=>x.Id.ToString()+":"+x.Index).OrderBy(x=>x));
                bool resetNow=Interlocked.Exchange(ref reset,0)!=0 || key!=route || stamp-lastTick>5;
                if (resetNow || stamp-lastCheck>=5)
                {
                    IPAddress next=null;
                    try { if(rows.Count>0) next=Hardware.Gateway(rows); } catch(NetworkInformationException) { }
                    resetNow|=!object.Equals(next,gateway);
                    gateway=next;
                }
                route=key; lastTick=stamp;
                lock(gate)
                {
                    if (stopped) return;
                    if(resetNow)
                    {
                        sampler=new Sampler(); router=new Quality(); cloud=new Quality(); generation++; lastCheck=-10;
                        graph.Clear();
                    }
                    current=sampler.Next(rows,stamp,wall,records);
                    graph.Add(current);
                    graph.RemoveAll(v=>(wall-v.End).TotalSeconds>60 || v.End>wall);
                    if (graph.Count>61) graph.RemoveAt(0);
                    if (day!=wall.Date || stamp-lastSave>=30)
                    {
                        day=wall.Date; records.Trim(day);
                        store.Save(UsageFile,records); lastSave=stamp;
                    }
                    if (rows.Count>0 && stamp-lastCheck>=4.95 && (probes==null || probes.IsCompleted))
                    {
                        lastCheck=stamp; probes=Measure(gateway,generation,stamp);
                    }
                }
            }
            catch (Exception)
            {
                lock(gate) { current=new Rate { Link="Unavailable", End=DateTime.Now }; reset=1; }
            }
            finally { Interlocked.Exchange(ref running,0); }
            if(!stopped) changed();
        }
        public void Dispose()
        {
            stopped=true;
            timer.Dispose();
            NetworkChange.NetworkAddressChanged-=AddressChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
            lock(gate) store.Save(UsageFile,records);
        }
    }
    internal class Snapshot
    {
        internal Rate Now;
        internal Rate[] Graph;
        internal Quality Router, Cloud;
        internal Totals[] Bins;
        internal int Days;
        internal Totals Total=new Totals();
    }
}
