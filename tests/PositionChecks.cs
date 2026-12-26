using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace NetBar
{
    internal static class PositionChecks
    {
        internal static void Run(Action<bool,string> check)
        {
            var task=new Rectangle(0,1032,1920,48);
            var prefs=new Settings {Left=true,Gap=8,FontPixels=11};
            var occupied=new List<Rectangle> {new Rectangle(0,1032,55,48),new Rectangle(57,1040,220,32),
                new Rectangle(1509,1040,112,32)};
            for(int i=0;i<13;i++)occupied.Add(new Rectangle(279+44*i,1032,44,48));
            Func<Rectangle> find=()=>Shell.FreeSpace(task,0,1629,occupied,1,prefs);
            check(find().Left==859,"Visible task list ends at 851, not 587");
            occupied.Add(new Rectangle(851,1032,44,48));
            check(find().Left==903,"Another app shifts widget");
            prefs.Left=false;
            check(find().Right==1501,"Keep Codex Quota clear");
            prefs.Left=true;
            foreach(string layout in Settings.Layouts)
            foreach(int font in new[]{9,11,16})
            foreach(int gap in new[]{0,8,480})
            {
                prefs.Layout=layout;prefs.FontPixels=font;prefs.Gap=gap;
                var slot=find();
                check(!slot.IsEmpty && occupied.All(x=>!x.IntersectsWith(slot)),"Avoid occupied buttons "+layout);
            }
            occupied.Add(new Rectangle(895,1032,603,48));
            check(find().IsEmpty,"Crowded taskbar uses tray");
            prefs.ResetAppearance();prefs.Gap=8;
            var center=new List<Rectangle>{new Rectangle(0,1032,60,48),new Rectangle(600,1032,735,48)};
            check(Shell.FreeSpace(task,0,1629,center,1,prefs).Left==68,"Centered icons leave leading space");
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            var layoutPrefs=json.Deserialize<Settings>("{\"Left\":false,\"Gap\":8,\"FontPixels\":11}");
            check(layoutPrefs.TextSpacing==0 && layoutPrefs.LogicalHeight==38,"Existing layout keeps its spacing");
            float normal=WidgetPaint.RowDistance(layoutPrefs,1,38,11);
            check(normal==16 && WidgetPaint.RowTop(38,19,normal,0)==1 && WidgetPaint.RowTop(38,19,normal,1)==17,
                "Align both default NetBar rows with Codex Quota on the 48 px taskbar");
            foreach(float scale in new[]{1.25f,1.5f,2f})
                check(WidgetPaint.RowDistance(layoutPrefs,scale,Shell.Px(38,scale),11*scale)==16*scale,
                    "Scale the quota row pitch with DPI");
            foreach(string style in Settings.Layouts)
            foreach(float factor in new[]{1f,1.25f,1.5f,2f})
            foreach(int pixels in new[]{9,11,16})
            {
                layoutPrefs.Layout=style;layoutPrefs.FontPixels=pixels;
                float previous=-1;
                foreach(int adjustment in new[]{-8,0,8})
                {
                    layoutPrefs.TextSpacing=adjustment;
                    var bounds=Shell.Place(new Rectangle(0,0,1920,Shell.Px(48,factor)),851,1509,factor,layoutPrefs);
                    float extent=style=="Inline"?bounds.Width:WidgetPaint.RowDistance(layoutPrefs,factor,bounds.Height,pixels*factor);
                    check(extent>previous && bounds.Right==1509-Shell.Px(8,factor) &&
                        (style=="Inline" || (extent>=pixels*factor && extent+pixels*factor<=bounds.Height)),
                        "Spacing keeps rows visible and pinned-app offset stable: "+style);
                    previous=extent;
                }
            }
            check(json.Deserialize<Settings>(json.Serialize(layoutPrefs)).TextSpacing==8,"Text spacing persists");
            layoutPrefs.ResetAppearance();
            check(layoutPrefs.TextSpacing==0 && layoutPrefs.Gap==8,"Appearance reset does not move the widget");
        }
    }
}
