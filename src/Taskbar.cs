using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NetBar
{
    internal static class Shell
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int L,T,R,B; }
        internal delegate bool Visitor(IntPtr w,IntPtr unused);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string name,string caption);
        [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr w,Visitor v,IntPtr p);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr w);
        [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr w);
        [DllImport("user32.dll")] internal static extern IntPtr SetParent(IntPtr w,IntPtr parent);
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(IntPtr w,out int id);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr w);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr w,StringBuilder b,int count);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr w,out Rect r);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] internal static extern IntPtr Style(IntPtr w,int field);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] internal static extern IntPtr SetStyle(IntPtr w,int field,IntPtr style);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr w,IntPtr order,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr w,int attr,ref int value,int size);
        internal static Rectangle Bounds(IntPtr w)
        {
            Rect r;
            return GetWindowRect(w,out r) ? Rectangle.FromLTRB(r.L,r.T,r.R,r.B) : Rectangle.Empty;
        }
        internal static int Px(double value,float scale) { return (int)Math.Round(value*scale); }
        internal static Rectangle Place(Rectangle taskbar,int left,int right,float scale,Settings pref)
        {
            int width=Px(pref.LogicalWidth,scale), height=Math.Min(taskbar.Height-2,Px(pref.LogicalHeight,scale));
            if (right-left<width+Px(4,scale) || height<Px(26,scale) || taskbar.Width<taskbar.Height) return Rectangle.Empty;
            int gap=Math.Max(2,Px(pref.Gap,scale));
            int x=pref.Left ? left+gap : right-width-gap;
            x=Math.Max(left+2,Math.Min(right-width-2,x));
            return new Rectangle(x,taskbar.Top+(taskbar.Height-height)/2,width,height);
        }
        internal static Rectangle Available(IntPtr bar,IntPtr own,float scale,Settings pref,ButtonMap map)
        {
            Rectangle bounds=Bounds(bar);
            int last=bounds.Right;
            int explorer;
            GetWindowThreadProcessId(bar,out explorer);
            var occupied=new List<Rectangle>();
            bool tray=false;
            EnumChildWindows(bar,delegate(IntPtr w,IntPtr unused)
            {
                if (w==own || !IsWindowVisible(w)) return true;
                var r=Bounds(w);
                if(!r.IntersectsWith(bounds) || r.Width<2) return true;
                var sb=new StringBuilder(160);
                GetClassName(w,sb,sb.Capacity);
                string name=sb.ToString();
                if(name=="TrayNotifyWnd") { last=r.Left; tray=true; }
                // Explorer's legacy task list can be much shorter than the visible buttons.
                else if(name=="MSTaskSwWClass" || name=="MSTaskListWClass") return true;
                else if(GetParent(w)==bar)
                {
                    int id;
                    GetWindowThreadProcessId(w,out id);
                    if(id!=explorer && r.Width<bounds.Width/2) occupied.Add(r);
                }
                return true;
            },IntPtr.Zero);
            if (!tray || bounds.Width<1 || map==null || !map.Matches(bar,bounds)) return Rectangle.Empty;
            occupied.AddRange(map.Buttons);
            return FreeSpace(bounds,bounds.Left,last,occupied,scale,pref);
        }
        internal static Rectangle FreeSpace(Rectangle bounds,int first,int last,List<Rectangle> occupied,float scale,Settings pref)
        {
            occupied.Sort((a,b)=>a.Left.CompareTo(b.Left));
            Rectangle choice=Rectangle.Empty;
            foreach(var area in occupied)
            {
                if(area.Right<=first || area.Left>=last)continue;
                var gap=Place(bounds,first,Math.Min(last,area.Left),scale,pref);
                if(!gap.IsEmpty) { if(pref.Left) return gap; choice=gap; }
                first=Math.Max(first,area.Right);
            }
            var remaining=Place(bounds,first,last,scale,pref);
            return remaining.IsEmpty ? choice : remaining;
        }
    }

    internal sealed class SpeedLabel : Form
    {
        private Rate value=new Rate();
        private float scale=1;
        private Settings look=new Settings();
        private bool layered, high, light;
        private IntPtr taskbar;
        private Size paintedSize;
        private readonly ToolTip tip=new ToolTip { ShowAlways=true };
        internal SpeedLabel(Action open, ContextMenuStrip menu)
        {
            AutoScaleMode=AutoScaleMode.None;
            Text="NetBar";
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false; DoubleBuffered=true;
            AccessibleRole=AccessibleRole.PushButton;
            Cursor=Cursors.Hand;
            ContextMenuStrip=menu;
            MouseUp+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)open();};
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)open();};
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp=base.CreateParams;
                cp.ExStyle|=0x08000080;
                // WinForms can recalculate styles when showing or retitling a form.
                // Keep the native taskbar parent and child style across those changes.
                if(taskbar!=IntPtr.Zero)
                {
                    cp.Parent=taskbar;
                    cp.Style=(cp.Style&0x7fffffff)|0x40000000;
                    cp.ExStyle|=0x80000;
                }
                return cp;
            }
        }
        internal bool AttachTo(IntPtr bar)
        {
            var hwnd=Handle;
            taskbar=bar;
            Shell.SetStyle(hwnd,-16,new IntPtr((Shell.Style(hwnd,-16).ToInt64() & ~0x80000000L)|0x40000000L));
            Shell.SetParent(hwnd,bar);
            return Shell.GetParent(hwnd)==bar;
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            layered=false;
            paintedSize=Size.Empty;
        }
        internal void Render(Rate r,float factor,Settings style=null)
        {
            string a=Format.Rate(r.Down), b=Format.Rate(r.Up);
            var next=style??look;
            string title="NetBar | "+r.Link+" | Download "+a+" | Upload "+b;
            bool hasLayer=taskbar!=IntPtr.Zero && IsHandleCreated && Layer.Enabled(Handle);
            if(Text==title && factor==scale && next==look && high==Palette.High && light==Palette.Light &&
                paintedSize==ClientSize && layered && hasLayer) return;
            high=Palette.High;light=Palette.Light;scale=factor;value=r;look=next;
            if(Text!=title)
            {
                AccessibleName=Text=title;
                tip.SetToolTip(this,Text+"\nClick for usage and connection quality");
            }
            BackColor=look.Background;
            // Explorer's composition surface can cover ordinary child-window paint
            // even when hit testing succeeds. Keep opaque widgets layered too.
            if(IsHandleCreated && taskbar!=IntPtr.Zero)
            {
                if(!layered || !Layer.Enabled(Handle))
                {
                    // A prior opaque fallback must be cleared before per-pixel updates.
                    Layer.Set(Handle,false);
                    Layer.Set(Handle,true);
                }
                layered=Layer.Paint(Handle,ClientSize,look,value,scale);
                if(layered){paintedSize=ClientSize;return;}
                Layer.Opaque(Handle);
            }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(!layered) WidgetPaint.Draw(e.Graphics,ClientSize,scale,look,value);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){ ContextMenuStrip=null; tip.Dispose(); }
            base.Dispose(disposing);
        }
    }

    internal sealed class Taskbar : IDisposable
    {
        private readonly ContextMenuStrip menu;
        private readonly Action open;
        private SpeedLabel label;
        private IntPtr parent;
        private Rectangle position;
        private Settings appearance=new Settings();
        internal ButtonMap Buttons;
        internal float Scale=1;
        internal bool Attached { get { return label!=null && !label.IsDisposed && label.IsHandleCreated && Shell.IsWindowVisible(label.Handle); } }
        internal Rectangle Anchor
        {
            get
            {
                if(Attached) return Shell.Bounds(label.Handle);
                var a=Screen.PrimaryScreen.WorkingArea; return new Rectangle(a.Right-60,a.Bottom,48,1);
            }
        }
        internal Taskbar(ContextMenuStrip menu,Action open) { this.menu=menu;this.open=open; }
        internal void Arrange(Settings pref,Rate value)
        {
            appearance=pref;
            var bar=Shell.FindWindow("Shell_TrayWnd",null);
            if(bar==IntPtr.Zero){Dispose();return;}
            if(label!=null && (bar!=parent || label.IsDisposed || !label.IsHandleCreated ||
                !Shell.IsWindow(label.Handle) || Shell.GetParent(label.Handle)!=bar)) Dispose();
            Scale=Math.Max(1f,Shell.GetDpiForWindow(bar)/96f);
            var target=Shell.Available(bar,label==null ? IntPtr.Zero : label.Handle,Scale,pref,Buttons);
            if(target.IsEmpty){Dispose();return;}
            if(label==null)
            {
                parent=bar;
                label=new SpeedLabel(open,menu);
                if(!label.AttachTo(parent)){Dispose();return;}
            }
            if(target!=position || Shell.Bounds(label.Handle)!=target || !Attached)
            {
                var r=Shell.Bounds(bar);
                if(Shell.SetWindowPos(label.Handle,IntPtr.Zero,target.Left-r.Left,target.Top-r.Top,target.Width,target.Height,0x50))
                    position=target;
                if(!label.Visible)label.Show();
            }
            Update(value);
        }
        internal void Update(Rate value) { if(label!=null && !label.IsDisposed)label.Render(value,Scale,appearance); }
        public void Dispose()
        {
            if(label!=null) label.Dispose();
            label=null; position=Rectangle.Empty;
        }
    }
}
