using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace NetBar
{
    static class Tests
    {
        static int count;
        static void Check(bool condition,string test)
        {
            if(!condition)throw new Exception(test);
            count++;
        }
        [STAThread]
        public static int Main()
        {
            try {Run();Console.WriteLine("PASS: "+count+" checks");return 0;}
            catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
        static void Run()
        {
            Shell.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();Palette.Read();
            PositionChecks.Run(Check);
            var now=DateTime.Today.AddHours(1);
            var s=new Sampler();
            var log=new Records();
            var nic=new Counter{Id=Guid.NewGuid(),Index=7,Rx=120000,Tx=100,Wifi=true};
            Check(!s.Next(new[]{nic},0,now,log).Valid,"baseline");
            nic.Rx+=12500000;nic.Tx+=125000;
            var speed=s.Next(new[]{nic,nic},1,now.AddSeconds(1),log);
            Check(speed.Down==100000000 && speed.Up==1000000,"directions and duplicates");
            Check(Format.Rate(speed.Down)=="100 Mbps","units");
            Check(log.Hours.Values.Single().Down==12500000,"totals");
            Check(s.Next(new[]{nic},2,now.AddSeconds(2),log).Down==0,"idle");
            Check(!s.Next(new[]{nic},10,now.AddSeconds(10),log).Valid,"sleep");
            nic.Rx=3;
            Check(!s.Next(new[]{nic},11,now.AddSeconds(11),log).Valid,"counter decrease");
            var other=new Counter {Id=Guid.NewGuid(),Index=9};
            Check(!s.Next(new[]{nic,other},12,now.AddSeconds(12),log).Valid,"new hardware");
            nic.Rx+=500;other.Rx+=500;
            Check(s.Next(new[]{nic,other},14,now.AddSeconds(14),log).Down==4000,"multiple links");
            Check(!s.Next(new Counter[0],15,now.AddSeconds(15),log).Valid,"offline");
            Check(!s.Next(new[]{nic},16,now.AddSeconds(16),log).Valid,"reconnect");
            Check(!s.Next(new[]{nic},17,now.AddHours(4),log).Valid,"clock changed");
            Check(!(new Hardware.Row{Type=71,Status=1,Flags=2}).Active,"ignore virtual");
            Check((new Hardware.Row{Type=71,Status=1,Flags=5}).Active,"physical");
            var split=new Records();
            split.Add(now.Date.AddMilliseconds(500),1,200,100);
            Check(split.Hours.Count==2 && split.Series(now,1)[0].Down==100,"midnight");
            Check(split.Series(now,7).Sum(x=>x.Up)==100,"week");
            split.Add(now.AddDays(-30),1,1,5);split.Trim(now);
            Check(split.Hours.Count==2 && split.Series(now,30).Length==30,"retention");
            var q=new Quality();
            q.Add(0,10);q.Add(5,14);q.Add(10,9);q.Add(15,-1);q.Add(20,null);
            Check(q.Count==4 && q.Loss=="25%" && q.Jitter==4.5.ToString("0.#")+" ms","quality");
            q.Add(80,null);Check(q.Count==0 && q.Loss=="--","expired");
            decimal n;
            Check(!Dashboard.Number("-5",out n)&&!Dashboard.Number("NaN",out n)&&!Dashboard.Number("",out n)&&Dashboard.Number("0",out n),"validation");
            var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            var db=new Store(folder);
            Check(db.Save("sample.json",split)&&db.Save("sample.json",log),"save and replace");
            Check(db.Load<Records>("sample.json",r=>true).Hours.Count==log.Hours.Count,"restore");
            File.WriteAllText(Path.Combine(folder,"sample.json"),"{");
            Check(db.Load<Records>("sample.json",r=>true).Hours.Count==2,"backup");
            var results=new List<TestEntry>{new TestEntry{When=now.ToString("s"),Down=100,Up=55,Ping=15}};
            Check(db.Save("results.json",results),"manual save");
            results[0].Down=120;
            Check(db.Save("results.json",results)&&db.Load<List<TestEntry>>("results.json",entries=>entries.Count==1)[0].Down==120,"manual edit");
            var rect=new Rectangle(0,1032,1920,48);
            Check(Shell.Place(rect,675,1509,1,new Settings()).Right==1501,"next to quota");
            Check(Shell.Place(rect,675,1509,1,new Settings{Left=true}).Left==683,"left");
            Check(Shell.Place(rect,1450,1509,1,new Settings()).IsEmpty,"no room");
            var v=new Snapshot{Now=speed,Graph=Enumerable.Range(0,61).Select(i=>new Rate{Down=(.5+.4*Math.Cos(i*.29))*1e8,Up=1e7,End=speed.End.AddSeconds(i-60)}).ToArray(),
                Router=q,Cloud=new Quality(),Bins=log.Series(now,1),Days=1};
            foreach(var t in v.Bins)v.Total.Merge(t);
            v.Cloud.Add(0,12);v.Cloud.Add(5,14);
            foreach(float scale in new[]{1f,1.25f,1.5f,2f})
            using(var plot=new Plot{View=v,Factor=scale,Size=new Size(Shell.Px(358,scale),Shell.Px(538,scale))})
            using(var label=new SpeedLabel(delegate{},null))
            {
                label.ClientSize=new Size(Shell.Px(112,scale),Shell.Px(38,scale));label.Render(speed,scale);
                foreach(Control widget in new Control[]{plot,label})
                using(var image=new Bitmap(widget.Width,widget.Height))
                {
                    widget.DrawToBitmap(image,widget.ClientRectangle);
                    image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,widget.GetType().Name+((int)(100*scale))+".png"));
                    Check(image.Width>0,"render");
                }
            }
        }
    }
}
