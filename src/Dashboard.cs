using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NetBar
{
    internal static class Palette
    {
        internal static bool Light, High;
        internal static void Read()
        {
            High=SystemInformation.HighContrast;
            try { Light=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))!=0; }
            catch { Light=false; }
        }
        internal static Color Base { get { return High?SystemColors.Window:Light?Color.FromArgb(244,248,251):Color.FromArgb(19,26,34); } }
        internal static Color Card { get { return High?SystemColors.Window:Light?Color.White:Color.FromArgb(30,40,51); } }
        internal static Color Line { get { return High?SystemColors.WindowText:Light?Color.FromArgb(210,221,229):Color.FromArgb(53,69,85); } }
        internal static Color Text { get { return High?SystemColors.WindowText:Light?Color.FromArgb(19,37,52):Color.FromArgb(241,247,250); } }
        internal static Color Muted { get { return High?SystemColors.WindowText:Light?Color.FromArgb(70,92,109):Color.FromArgb(173,191,206); } }
        internal static Color Down { get { return High?Text:Light?Color.FromArgb(0,106,82):Color.FromArgb(106,233,190); } }
        internal static Color Up { get { return High?Text:Light?Color.FromArgb(23,83,162):Color.FromArgb(134,190,255); } }
    }
    internal sealed class Plot : Control
    {
        internal Snapshot View;
        internal float Factor=1;
        private int hover=-1;
        public Plot()
        {
            DoubleBuffered=true;
            AccessibleRole=AccessibleRole.Chart;
            AccessibleName="Live rates, traffic totals and connection quality";
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int y=(int)(e.Y/Factor); int v=y>=65 && y<=153 ? e.X : -1;
            if(v!=hover){hover=v;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        private int S(double n){return Shell.Px(n,Factor);}
        private void Label(Graphics g,string s,int x,int y,int width,int height,float size,Color c,bool bold=false,bool right=false)
        {
            using(var f=new Font("Segoe UI",Math.Max(7,size*Factor),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,s,f,new Rectangle(S(x),S(y),S(width),S(height)),c,
                    TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|
                    (right?TextFormatFlags.Right:TextFormatFlags.Left));
        }
        private void Card(Graphics g,int top,int height)
        {
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(Palette.Card))
            using(var border=new Pen(Palette.Line))
            {
                int y=S(top),w=S(357),h=S(height),d=S(22);
                path.AddArc(1,y,d,d,180,90); path.AddArc(w-d,y,d,d,270,90);
                path.AddArc(w-d,y+h-d,d,d,0,90);path.AddArc(1,y+h-d,d,d,90,90);path.CloseFigure();
                g.FillPath(brush,path);g.DrawPath(border,path);
            }
        }
        private void Metric(Graphics g,string name,int y,string down,string up,Color c)
        {
            Label(g,name,14,y,84,20,12,Palette.Muted);
            Label(g,down,99,y,116,20,12,c,true,true);
            Label(g,up,221,y,121,20,12,c,true,true);
        }
        private void QualityLine(Graphics g,string target,Quality quality,int y)
        {
            Label(g,target,14,y,102,21,12,Palette.Text,true);
            Label(g,quality.PingText,117,y,84,21,12,Palette.Text,false,true);
            Label(g,quality.Jitter,204,y,70,21,12,Palette.Text,false,true);
            Label(g,quality.Loss,277,y,65,21,12,Palette.Text,false,true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;
            g.Clear(Palette.Base);g.SmoothingMode=SmoothingMode.AntiAlias;
            var v=View;
            if(v==null) return;
            Card(g,1,155);
            Label(g,"\u2193  DOWNLOAD",14,10,158,18,11,Palette.Down,true);
            Label(g,"\u2191  UPLOAD",188,10,153,18,11,Palette.Up,true);
            Label(g,Format.Rate(v.Now.Down),14,27,168,34,22,Palette.Text,true);
            Label(g,Format.Rate(v.Now.Up),188,27,159,34,22,Palette.Text,true);
            using(var line=new Pen(Palette.Line))
                for(int i=0;i<3;i++)g.DrawLine(line,S(14),S(69+28*i),S(342),S(69+28*i));
            var points=v.Graph;
            double max=Math.Max(1000,points.Select(r=>Math.Max(r.Down,r.Up)).DefaultIfEmpty(0).Max()*1.08);
            string detail=v.Now.Valid?"Last 60 seconds":"Waiting for a traffic sample";
            double nearest=double.MaxValue;
            float mark=-1;
            using(var dp=new Pen(Palette.Down,Math.Max(1,1.8f*Factor)))
            using(var up=new Pen(Palette.Up,Math.Max(1,1.8f*Factor)))
            {
                if(Palette.High) up.DashStyle=DashStyle.Dash;
                float px=-1, py=0, pu=0;
                foreach(var r in points)
                {
                    if(!r.Valid){px=-1;continue;}
                    float x=S(342-328*(v.Now.End-r.End).TotalSeconds/60);
                    float y=S(125-56*r.Down/max),u=S(125-56*r.Up/max);
                    if(px>=0){g.DrawLine(dp,px,py,x,y);g.DrawLine(up,px,pu,x,u);}
                    if(hover>=0 && Math.Abs(hover-x)<nearest)
                    {
                        nearest=Math.Abs(hover-x);mark=x;
                        detail=r.End.ToString("HH:mm:ss")+"    \u2193 "+Format.Rate(r.Down)+"    \u2191 "+Format.Rate(r.Up);
                    }
                    px=x;py=y;pu=u;
                }
            }
            if(mark>=0 && nearest<S(10)) { using(var pen=new Pen(Palette.Muted))g.DrawLine(pen,mark,S(65),mark,S(126)); }
            else if(hover>=0) detail="No sample at this time";
            Label(g,detail,14,130,328,20,11,Palette.Muted);
            Card(g,206,205);
            var t=v.Total;
            bool any=t.Seconds>0;
            Label(g,v.Days==1?"Today's usage":"Last "+v.Days+" days",14,216,171,22,15,Palette.Text,true);
            Label(g,any?Format.Size(t.Down+t.Up):"--",178,216,164,22,15,Palette.Text,true,true);
            double high=Math.Max(1,v.Bins.Max(bin=>bin.Down+bin.Up));
            float spacing=S(328)/(float)v.Bins.Length;
            using(var d=new SolidBrush(Palette.Down))
            using(var u=new SolidBrush(Palette.Up))
            using(var idle=new SolidBrush(Palette.Muted))
            {
                for(int i=0;i<v.Bins.Length;i++)
                {
                    var bin=v.Bins[i];
                    if(bin.Seconds<=0)continue;
                    float x=S(14)+i*spacing, w=Math.Max(2,spacing-Factor*3);
                    float h=(float)(S(35)*bin.Down/high), k=(float)(S(35)*bin.Up/high);
                    if(h+k<1)g.FillRectangle(idle,x,S(282)-1,w,1);
                    else {g.FillRectangle(d,x,S(282)-h,w,h);g.FillRectangle(u,x,S(282)-h-k,w,k);}
                }
            }
            Label(g,v.Days==1?"Midnight":DateTime.Today.AddDays(1-v.Days).ToString("MMM d"),14,283,140,18,10,Palette.Muted);
            Label(g,v.Days==1?"11 PM":"Today",222,283,120,18,10,Palette.Muted,false,true);
            Label(g,"Download",99,301,116,18,11,Palette.Down,true,true);
            Label(g,"Upload",221,301,121,18,11,Palette.Up,true,true);
            Metric(g,"Total",321,any?Format.Size(t.Down):"--",any?Format.Size(t.Up):"--",Palette.Text);
            Metric(g,"Peak",342,any?Format.Rate(t.PeakDown):"--",any?Format.Rate(t.PeakUp):"--",Palette.Text);
            Metric(g,"Average",363,any?Format.Rate(t.Down*8/t.Seconds):"--",any?Format.Rate(t.Up*8/t.Seconds):"--",Palette.Text);
            var span=TimeSpan.FromSeconds(t.Seconds);
            string coverage=any?"Observed "+(int)span.TotalHours+"h "+span.Minutes+"m "+span.Seconds+"s":"No data yet";
            double possible=(DateTime.Now-DateTime.Today.AddDays(1-v.Days)).TotalSeconds;
            Label(g,coverage+(t.Seconds+5<possible?"   /   Partial coverage":""),14,385,328,18,11,Palette.Muted);
            Card(g,421,115);
            Label(g,"Connection quality",14,431,177,20,14,Palette.Text,true);
            Label(g,"Last minute",204,431,138,20,11,Palette.Muted,false,true);
            Label(g,"Target (probes)",14,454,115,19,11,Palette.Muted);
            Label(g,"Ping",117,454,84,19,11,Palette.Muted,false,true);
            Label(g,"Jitter",204,454,70,19,11,Palette.Muted,false,true);
            Label(g,"Loss",277,454,65,19,11,Palette.Muted,false,true);
            QualityLine(g,"Router ("+v.Router.Count+")",v.Router,475);
            QualityLine(g,"Cloudflare ("+v.Cloud.Count+")",v.Cloud,499);
        }
    }
    internal partial class Dashboard : Form
    {
        private readonly Engine engine;
        private readonly Store store;
        private readonly Action<Settings> preview;
        private Settings saved;
        private readonly List<TestEntry> tests;
        private readonly Panel canvas=new Panel();
        private Plot plot;
        private Label connection, feedback;
        private ListBox history;
        private TextBox download,upload,latency;
        private DateTimePicker date;
        private readonly List<Button> periods=new List<Button>();
        private int days=1, editing=-1;
        private float scale;
        private string mode="", draftDown="",draftUp="",draftPing="";
        private DateTime? draftDate;
        private bool building;
        private Rectangle anchor;
        private int S(int n){return Shell.Px(n,scale);}
        internal Dashboard(Engine monitor,Store local,Settings settings,Action<Settings> configure)
        {
            engine=monitor;store=local;saved=settings;preview=configure;
            tests=store.Load<List<TestEntry>>("tests.json",t=>t.All(x=>x!=null && x.Down>=0 && x.Up>=0 && !(x.Ping<0)));
            Text="NetBar"; AccessibleName="NetBar dashboard"; KeyPreview=true;AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            AutoScroll=true;Controls.Add(canvas);DoubleBuffered=true;
            Deactivate+=delegate { if(!building && !choosingColor && Visible && (date==null || !pickerOpen)) HidePanel(); };
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.Handled=true; HidePanel();}};
            FormClosing+=delegate(object s,FormClosingEventArgs e){ if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true; HidePanel();} };
        }
        private bool pickerOpen;
        private void Remember()
        {
            if(mode=="edit" && download!=null && !download.IsDisposed)
            {
                draftDown=download.Text;draftUp=upload.Text;draftPing=latency.Text;draftDate=date.Value;
            }
            if(mode=="settings")preview(saved);
        }
        internal void HidePanel() { Remember();Hide(); }
        internal void Open(Rectangle at,float dpi,string view)
        {
            anchor=at;scale=dpi;
            Build(view);
            Show();Activate();Shell.SetForegroundWindow(Handle);
        }
        private T Put<T>(T control,int x,int y,int w,int h,int size) where T:Control
        {
            control.Bounds=new Rectangle(S(x),S(y),S(w),S(h));
            control.Font=new Font("Segoe UI",Math.Max(8,S(size)),FontStyle.Regular,GraphicsUnit.Pixel);
            control.ForeColor=Palette.Text;control.BackColor=Palette.Base;
            canvas.Controls.Add(control);return control;
        }
        private Label Caption(string text,int x,int y,int w,int h=22,int size=12)
        {
            return Put(new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h,size);
        }
        private Button Btn(string text,int x,int y,int w,Action click,bool primary=false)
        {
            var b=Put(new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,w,34,12);
            b.FlatAppearance.BorderSize=0;
            b.BackColor=primary?Palette.Down:Palette.Card;
            b.ForeColor=primary?Palette.Base:Palette.Text;
            b.Click+=delegate{click();};return b;
        }
        private void Build(string view)
        {
            building=true;SuspendLayout();canvas.SuspendLayout();
            try
            {
                Remember();mode=view;pickerOpen=false;
                while(canvas.Controls.Count>0)canvas.Controls[0].Dispose();
                periods.Clear();date=null;plot=null;
                var work=Screen.FromRectangle(anchor).WorkingArea;
                scale=Math.Max(.5f,Math.Min(scale,(work.Width-40)/390f));
                int height=mode=="home"?670:mode=="settings"?666:mode=="edit"?405:425;
                AutoScrollPosition=Point.Empty;
                int clientH=Math.Min(S(height),work.Height-S(18));
                ClientSize=new Size(S(390)+(clientH<S(height)?SystemInformation.VerticalScrollBarWidth:0),clientH);
                Location=new Point(Math.Max(work.Left,Math.Min(work.Right-Width,anchor.Right-Width)),
                    Math.Max(work.Top, Math.Min(work.Bottom-Height-S(6),anchor.Top-Height-S(6))));
                canvas.Bounds=new Rectangle(0,0,S(390),S(height));
                canvas.BackColor=BackColor=Palette.Base;
                var title=Caption(mode=="home"?"NetBar":mode=="settings"?"Widget settings":mode=="edit"?"Speed test result":"Test history",16,10,211,34,20);
                title.Font=new Font(title.Font,FontStyle.Bold);
                if(mode!="home")Btn("Back",294,10,80,delegate{Build("home");});
                if(mode=="home")Home();
                else if(mode=="settings")AppearanceEditor();
                else if(mode=="edit")Edit();
                else History();
                int round=Palette.High?1:2;
                Shell.DwmSetWindowAttribute(Handle,33,ref round,4);
            }
            finally {canvas.ResumeLayout();ResumeLayout();building=false;}
        }
        private void Home()
        {
            connection=Caption("",147,12,135,30);
            connection.ForeColor=Palette.Muted;
            Btn("Settings",290,10,84,delegate{Build("settings");});
            plot=Put(new Plot{Factor=scale},16,53,358,538,12);
            foreach(int n in new[]{1,7,30})
            {
                int range=n;
                var b=Btn(n==1?"Today":n+" Days",16+periods.Count*121,219,116,delegate{days=range;RefreshView();});
                b.BringToFront();periods.Add(b);
            }
            Btn("Run Speed Test",16,601,134,delegate{
                try{Process.Start(new ProcessStartInfo("https://speed.cloudflare.com/"){UseShellExecute=true});}
                catch{feedback.Text="Could not open the browser.";}
            },true);
            Btn("Save result",158,601,111,delegate{Build("edit");});
            Btn("History",277,601,97,delegate{Build("history");});
            feedback=Caption("Cloudflare opens in your browser. Tests can use 200 MB.",16,641,358,18,11);
            feedback.ForeColor=Palette.Muted;
            RefreshView();
        }
        internal void RefreshView()
        {
            if(mode!="home" || plot==null)return;
            var view=engine.View(days);
            connection.Text=view.Now.Link;
            plot.View=view;
            plot.AccessibleDescription="Download "+Format.Rate(view.Now.Down)+". Upload "+Format.Rate(view.Now.Up)+
                ". Downloaded "+Format.Size(view.Total.Down)+". Uploaded "+Format.Size(view.Total.Up)+
                ". Router ping "+view.Router.PingText+". Cloudflare ping "+view.Cloud.PingText;
            plot.Invalidate();
            for(int i=0;i<periods.Count;i++)
            {
                bool active=days==(i==0?1:i==1?7:30);
                periods[i].BackColor=active?Palette.Line:Palette.Card;
                periods[i].ForeColor=active?(Palette.High?Palette.Base:Palette.Down):Palette.Muted;
            }
            if(store.Warning!="")feedback.Text=store.Warning;
        }
        private void History()
        {
            Caption("Saved results   /   Download, upload and ping",16,56,357);
            history=Put(new ListBox{BorderStyle=BorderStyle.None,HorizontalScrollbar=true,AccessibleName="Saved speed tests"},16,90,358,231,12);
            history.BackColor=Palette.Card;
            foreach(var test in tests)history.Items.Add(test);
            if(tests.Count==0)history.Items.Add("No results saved yet.");
            else history.SelectedIndex=0;
            Action edit=delegate{
                if(history.SelectedIndex<0||tests.Count==0)return;
                editing=history.SelectedIndex;
                var entry=tests[editing];
                draftDown=entry.Down.ToString();draftUp=entry.Up.ToString();draftPing=entry.Ping.ToString();
                DateTime parsed;
                draftDate=DateTime.TryParseExact(entry.When,"s",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed)?parsed:DateTime.Now;
                Build("edit");
            };
            history.DoubleClick+=delegate{edit();};
            Btn("Edit selected",16,371,170,edit).Enabled=tests.Count>0;
            Btn("New result",196,371,178,delegate{ClearDraft();Build("edit");},true);
        }
        private void ClearDraft(){editing=-1;draftDown=draftUp=draftPing="";draftDate=null;}
        private TextBox Field(string name,int top,string value)
        {
            Caption(name,16,top,168,30,13);
            var box=Put(new TextBox{Text=value,MaxLength=14,AccessibleName=name},188,top+2,185,30,15);
            box.BackColor=Palette.Card;return box;
        }
        internal static bool Number(string raw,out decimal value)
        {
            return decimal.TryParse(raw.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out value) && value>=0;
        }
        private void Edit()
        {
            Caption("Enter the values shown in your browser.",16,52,358);
            download=Field("Download (Mbps)",89,draftDown);upload=Field("Upload (Mbps)",136,draftUp);
            latency=Field("Ping (ms, optional)",183,draftPing);
            Caption("Tested at",16,229,145,30);
            date=Put(new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="MMM d, yyyy  HH:mm",
                Value=draftDate??DateTime.Now,AccessibleName="Test date and time"},156,231,217,32,13);
            date.DropDown+=delegate{pickerOpen=true;};date.CloseUp+=delegate{pickerOpen=false;};
            feedback=Caption("Results are stored on this PC.",16,276,358,46);
            Btn("Discard",16,347,170,delegate{mode="";ClearDraft();Build("home");});
            Btn("Save",196,347,178,delegate{
                decimal a,b,c=0;
                bool hasPing=latency.Text.Trim().Length!=0;
                if(!Number(download.Text,out a)||!Number(upload.Text,out b)||(hasPing&&!Number(latency.Text,out c)))
                {feedback.Text="Enter nonnegative speeds and a valid ping, or leave ping blank.";return;}
                var item=new TestEntry{Down=a,Up=b,Ping=hasPing?(decimal?)c:null,When=date.Value.ToString("s",CultureInfo.InvariantCulture)};
                var next=new List<TestEntry>(tests);
                if(editing>=0)next.RemoveAt(editing);
                next.Add(item);next.Sort((a1,b1)=>String.CompareOrdinal(b1.When,a1.When));
                if(!store.Save("tests.json",next)){feedback.Text=store.Warning;return;}
                tests.Clear();tests.AddRange(next);mode="";ClearDraft();Build("history");
            },true);
        }
    }
}
