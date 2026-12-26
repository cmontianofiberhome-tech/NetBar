using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace NetBar
{
    // Only retrieve geometry and control types from Explorer, never titles or app data.
    internal sealed class ButtonMap
    {
        private readonly IntPtr taskbar;
        private readonly Rectangle bounds;
        private readonly Stopwatch age=Stopwatch.StartNew();
        internal readonly List<Rectangle> Buttons=new List<Rectangle>();
        private ButtonMap(IntPtr w,Rectangle rect){taskbar=w;bounds=rect;}
        internal bool Matches(IntPtr w,Rectangle rect)
        {
            return taskbar==w && bounds==rect && age.ElapsedMilliseconds<3200 && Buttons.Count>0;
        }
        private static IntPtr InputSite(IntPtr bar)
        {
            IntPtr result=IntPtr.Zero;
            Shell.EnumChildWindows(bar,delegate(IntPtr w,IntPtr unused)
            {
                var cls=new StringBuilder(128);
                Shell.GetClassName(w,cls,cls.Capacity);
                if(cls.ToString()!="Windows.UI.Input.InputSite.WindowClass" || !Shell.IsWindowVisible(w))return true;
                result=w;return false;
            },IntPtr.Zero);
            return result;
        }
        internal static ButtonMap Read()
        {
            var bar=Shell.FindWindow("Shell_TrayWnd",null);
            if(bar==IntPtr.Zero)return null;
            var result=new ButtonMap(bar,Shell.Bounds(bar));
            var site=InputSite(bar);
            if(site==IntPtr.Zero || result.bounds.IsEmpty)return null;
            var root=AutomationElement.FromHandle(site);
            var request=new CacheRequest {AutomationElementMode=AutomationElementMode.None,TreeScope=TreeScope.Element};
            request.Add(AutomationElement.BoundingRectangleProperty);
            request.Add(AutomationElement.IsOffscreenProperty);
            request.Add(AutomationElement.ClassNameProperty);
            bool foundShell=false;
            using(request.Activate())
            {
                var controls=root.FindAll(TreeScope.Descendants,new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
                foreach(AutomationElement item in controls)
                {
                    var c=item.Cached;
                    if(c.IsOffscreen)continue;
                    var rect=c.BoundingRectangle;
                    if(rect.IsEmpty || rect.Width<=0 || rect.Height<=0)continue;
                    var button=Rectangle.FromLTRB((int)Math.Floor(rect.Left),(int)Math.Floor(rect.Top),
                        (int)Math.Ceiling(rect.Right),(int)Math.Ceiling(rect.Bottom));
                    if(!button.IntersectsWith(result.bounds))continue;
                    if(c.ClassName.StartsWith("Taskbar.TaskList",StringComparison.Ordinal))foundShell=true;
                    result.Buttons.Add(button);
                }
            }
            // Never treat an incomplete accessibility tree as an empty taskbar.
            return foundShell ? result : null;
        }
    }

    internal sealed class ButtonWatcher : IDisposable
    {
        private readonly Timer timer;
        private int running;
        private volatile bool stopped;
        private ButtonMap latest;
        internal ButtonMap Latest {get{return Volatile.Read(ref latest);}}
        internal ButtonWatcher(){timer=new Timer(Scan,null,0,650);}
        private void Scan(object state)
        {
            if(stopped || Interlocked.Exchange(ref running,1)!=0)return;
            try { Volatile.Write(ref latest,ButtonMap.Read()); }
            catch(Exception) { Volatile.Write(ref latest,null); }
            finally {Interlocked.Exchange(ref running,0);}
        }
        public void Dispose(){stopped=true;timer.Dispose();}
    }
}
