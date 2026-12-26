using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NetBar
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool trial=Array.IndexOf(args,"--trial")>=0;
            string name=@"Local\NetBar.SpeedMonitor"+(trial?".Trial":"");
            bool first;
            using(var mutex=new Mutex(true,name,out first))
            using(var open=new EventWaitHandle(false,EventResetMode.AutoReset,name+".Open"))
            using(var close=new EventWaitHandle(false,EventResetMode.AutoReset,name+".Close"))
            using(var hide=new EventWaitHandle(false,EventResetMode.AutoReset,name+".Hide"))
            {
                if(!first)
                {
                    if(Array.IndexOf(args,"--quit")>=0)close.Set();
                    else if(Array.IndexOf(args,"--hide")>=0)hide.Set();
                    else if(Array.IndexOf(args,"--startup")<0)open.Set();
                    return;
                }
                if(Array.IndexOf(args,"--quit")>=0 || Array.IndexOf(args,"--hide")>=0)return;
                Shell.SetProcessDpiAwarenessContext(new IntPtr(-4));
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                string dir=trial?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"trial"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NetBar");
                Directory.CreateDirectory(dir);
                Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){Error(dir,e.Exception);};
                try
                {
                    using(var app=new MonitorApp(dir,open,hide,close,trial,Array.IndexOf(args,"--startup")<0))
                        Application.Run(app);
                }
                catch(Exception ex){Error(dir,ex);}
            }
        }
        internal static void Error(string dir,Exception ex)
        {
            try{File.WriteAllText(Path.Combine(dir,"error.txt"),DateTime.Now.ToString("s")+" "+ex.GetType().Name+"\n"+ex.StackTrace);}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    internal sealed class MonitorApp : ApplicationContext
    {
        private readonly Control dispatcher=new Control();
        private readonly NotifyIcon icon;
        private readonly Icon image;
        private readonly ContextMenuStrip menu;
        private readonly Engine engine;
        private readonly Dashboard panel;
        private readonly Taskbar bar;
        private readonly ButtonWatcher buttons=new ButtonWatcher();
        private readonly System.Windows.Forms.Timer events=new System.Windows.Forms.Timer{Interval=180};
        private Settings settings;
        private bool quitting;
        private int pending, ticks;
        private static Icon TrayImage()
        {
            using(var bmp=new Bitmap(32,32))
            using(var g=Graphics.FromImage(bmp))
            using(var a=new Pen(Color.FromArgb(92,231,184),3))
            using(var b=new Pen(Color.FromArgb(132,187,255),3))
            {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.MidnightBlue,0,0,31,31);
                g.DrawLine(a,10,7,10,23);g.DrawLines(a,new[]{new Point(5,17),new Point(10,23),new Point(15,17)});
                g.DrawLine(b,22,9,22,25);g.DrawLines(b,new[]{new Point(17,15),new Point(22,9),new Point(27,15)});
                var ptr=bmp.GetHicon();
                try{using(var temp=Icon.FromHandle(ptr))return (Icon)temp.Clone();}finally{Shell.DestroyIcon(ptr);}
            }
        }
        internal MonitorApp(string dir,EventWaitHandle open,EventWaitHandle hide,EventWaitHandle close,bool trial,bool show)
        {
            Palette.Read();
            var data=new Store(dir);
            settings=data.Load<Settings>("settings.json",s=>s.Gap>=0&&s.Gap<=480);
            settings.Normalize();
            var handle=dispatcher.Handle;
            menu=new ContextMenuStrip();
            menu.Items.Add("Open NetBar",null,delegate{ShowPanel("home");});
            menu.Items.Add("Appearance and position",null,delegate{ShowPanel("settings");});
            menu.Items.Add("Speed test history",null,delegate{ShowPanel("history");});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit NetBar",null,delegate{ExitThread();});
            bar=new Taskbar(menu,Toggle);
            image=TrayImage();
            icon=new NotifyIcon{Text="NetBar",Icon=image,ContextMenuStrip=menu,Visible=true};
            icon.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Toggle();};
            engine=new Engine(data,Signal);
            panel=new Dashboard(engine,data,settings,delegate(Settings s){settings=s;bar.Arrange(s,engine.Latest);});
            panel.WidgetVisible=delegate{return bar.Attached;};
            bar.Arrange(settings,engine.Latest);
            if(show)open.Set();
            events.Tick+=delegate{
                if(close.WaitOne(0)){ExitThread();return;}
                var next=buttons.Latest;
                if(next!=bar.Buttons)
                {
                    bar.Buttons=next;
                    bar.Arrange(settings,engine.Latest);
                }
                if(open.WaitOne(0))ShowPanel("home");
                if(hide.WaitOne(0)&&panel.Visible)panel.HidePanel();
            };
            events.Start();
            if(trial) Application.ApplicationExit+=delegate{File.WriteAllText(Path.Combine(dir,"exit.txt"),"Closed");};
        }
        private void Toggle(){if(panel.Visible)panel.HidePanel();else ShowPanel("home");}
        private void ShowPanel(string view){panel.Open(bar.Anchor,bar.Scale,view);}
        private void Signal()
        {
            if(quitting||Interlocked.Exchange(ref pending,1)!=0)return;
            try{dispatcher.BeginInvoke(new Action(Update));}catch(InvalidOperationException){}
        }
        private void Update()
        {
            Interlocked.Exchange(ref pending,0);
            if(quitting)return;
            var r=engine.Latest;
            if(ticks%10==0)Palette.Read();
            if(ticks++%3==0)bar.Arrange(settings,r);else bar.Update(r);
            var tip="NetBar | Down "+Format.Rate(r.Down)+" | Up "+Format.Rate(r.Up);
            if(icon.Text!=tip)icon.Text=tip;
            if(panel.Visible)panel.RefreshView();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && !quitting)
            {
                quitting=true;events.Dispose();buttons.Dispose();engine.Dispose();bar.Dispose();panel.Dispose();
                icon.Visible=false;icon.Dispose();image.Dispose();menu.Dispose();dispatcher.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
