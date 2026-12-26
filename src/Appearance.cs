using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace NetBar
{
    public sealed partial class Settings
    {
        public int FontPixels { get; set; }
        public int TextSpacing { get; set; }
        public int Transparency { get; set; }
        public string Layout { get; set; }
        public int? DownloadRgb { get; set; }
        public int? UploadRgb { get; set; }
        public int? BackgroundRgb { get; set; }
        internal static readonly string[] Layouts={"Stacked","Inline","Compact","Bars"};
        internal Settings Copy(){return (Settings)MemberwiseClone();}
        internal void ResetAppearance()
        {
            FontPixels=12; TextSpacing=0; Transparency=0; Layout="Stacked";
            DownloadRgb=UploadRgb=BackgroundRgb=null;
        }
        private static int? Valid(int? c){return c>=0 && c<=0xffffff?c:null;}
        internal void Normalize()
        {
            if(FontPixels<9 || FontPixels>16)FontPixels=12;
            if(TextSpacing < -8 || TextSpacing > 8)TextSpacing=0;
            if(Transparency<0 || Transparency>100)Transparency=0;
            if(Array.IndexOf(Layouts,Layout)<0)Layout="Stacked";
            DownloadRgb=Valid(DownloadRgb);UploadRgb=Valid(UploadRgb);BackgroundRgb=Valid(BackgroundRgb);
        }
        private static Color Pick(int? rgb,Color fallback)
        {
            return Palette.High || !rgb.HasValue ? fallback : Color.FromArgb(rgb.Value|unchecked((int)0xff000000));
        }
        internal Color Down { get {return Pick(DownloadRgb,Palette.Down);} }
        internal Color Up { get {return Pick(UploadRgb,Palette.Up);} }
        internal Color Background { get {return Pick(BackgroundRgb,Palette.High?SystemColors.Window:
            Palette.Light?Color.FromArgb(232,240,247):Color.FromArgb(27,35,44));} }
        // Keep a hit-testable surface even when the background is visually transparent.
        internal int Alpha { get {return Palette.High?255:Math.Max(1,255-(int)Math.Round(Transparency*2.55));} }
        // Spacing is an adjustment to the original layout, independent of the taskbar offset.
        internal int DefaultRowHeight {get{return Math.Max(19,FontPixels+6);}}
        internal int LogicalHeight
        {
            get
            {
                if(Layout=="Inline")return 38;
                int required=DefaultRowHeight+TextSpacing+(int)Math.Ceiling(FontPixels*1.3);
                return Math.Max(2*DefaultRowHeight,required);
            }
        }
        internal int LogicalWidth
        {
            get
            {
                int line=16+FontPixels*8;
                if(Layout=="Inline")return 2*line+4+TextSpacing;
                if(Layout=="Compact")return 12+FontPixels*6;
                return Layout=="Bars"?line+42:line;
            }
        }
    }

    internal static class WidgetPaint
    {
        internal static float RowDistance(Settings s,float dpi,float height,float pixels)
        {
            // Center both rows as a pair. Limit the adjustment before glyphs touch or clip.
            float minimum=Math.Min(height/2f,(float)Math.Ceiling(pixels*1.15f));
            float maximum=height-Math.Min(height/2f,pixels*1.3f);
            // Codex Quota uses two 16-DIP rows. Leave extra room for larger fonts.
            float original=Math.Min(height/2f,Math.Max(16,s.FontPixels+4)*dpi);
            return Math.Max(minimum,Math.Min(maximum,original+s.TextSpacing*dpi));
        }
        internal static float RowTop(float height,float h,float distance,int row)
        {
            // Snap both origins the same way so GDI+ does not round the pair down-screen.
            return (float)Math.Floor((height-h+(row==0?-distance:distance))/2f);
        }
        internal static void Draw(Graphics g,Size size,float dpi,Settings s,Rate r)
        {
            if(size.Height<10 || size.Width<24)return;
            bool inline=s.Layout=="Inline", compact=s.Layout=="Compact",bars=s.Layout=="Bars";
            float between=(4+s.TextSpacing)*dpi;
            float w=inline?(size.Width-between)/2f:size.Width;
            float h=inline?size.Height:Math.Min(size.Height/2f,s.DefaultRowHeight*dpi);
            float pixels=Math.Max(5,Math.Min(s.FontPixels*dpi,h*.77f));
            float distance=inline?0:RowDistance(s,dpi,size.Height,pixels);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var font=new Font("Segoe UI",pixels,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var format=new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags|=StringFormatFlags.NoWrap;
                format.LineAlignment=StringAlignment.Center;
                format.Alignment=StringAlignment.Far;
                for(int i=0;i<2;i++)
                {
                    double bits=i==0?r.Down:r.Up;
                    var c=!r.Valid?Palette.Muted:i==0?s.Down:s.Up;
                    float x=inline?i*(w+between):0;
                    float y=RowTop(size.Height,h,distance,i), margin=(compact?4:7)*dpi;
                    float center=y+h/2f;
                    float arrowX=x+margin+pixels*.36f;
                    float tip=center+(i==0?1:-1)*pixels*.37f;
                    float tail=center-(tip-center);
                    float wing=tip+(tail-tip)*.43f;
                    using(var pen=new Pen(c,Math.Max(1,pixels*.13f)))
                    using(var ink=new SolidBrush(c))
                    {
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        g.DrawLine(pen,arrowX,tail,arrowX,tip);
                        g.DrawLines(pen,new[]{new PointF(arrowX-pixels*.3f,wing),new PointF(arrowX,tip),new PointF(arrowX+pixels*.3f,wing)});
                        string text=Format.Rate(bits);
                        if(compact)text=text.Replace(" Kbps","K").Replace(" Mbps","M").Replace(" Gbps","G");
                        float left=x+margin+pixels*1.06f, right=x+w-margin-(bars?42*dpi:0);
                        var rect=new RectangleF(left,y,Math.Max(1,right-left),h);
                        float needed=g.MeasureString(text,font,1000,format).Width;
                        if(needed>rect.Width)
                        {
                            using(var fit=new Font(font.FontFamily,Math.Max(5,pixels*rect.Width/needed),font.Style,GraphicsUnit.Pixel))
                                g.DrawString(text,fit,ink,rect,format);
                        }
                        else g.DrawString(text,font,ink,rect,format);
                        if(bars)
                        {
                            float start=right+8*dpi, length=34*dpi;
                            pen.Width=3*dpi;
                            pen.Color=Color.FromArgb(85,c);
                            g.DrawLine(pen,start,center,start+length,center);
                            // One decade per quarter: 1, 10, 100, 1000 Mbps.
                            float fill=(float)Math.Min(1,Math.Log10(1+Math.Max(0,bits)/100000)/4);
                            pen.Color=c;
                            if(fill>0)g.DrawLine(pen,start,center,start+length*fill,center);
                        }
                    }
                }
            }
        }
    }

    internal partial class Dashboard
    {
        private bool choosingColor;
        internal Func<bool> WidgetVisible;
        private TrackBar Slider(string name,int y,int min,int max,int value)
        {
            return Put(new TrackBar{Minimum=min,Maximum=max,Value=value,AccessibleName=name,TickStyle=TickStyle.None,
                AutoSize=false,SmallChange=1,LargeChange=max<=16?1:5},9,y,372,31,12);
        }
        private void AppearanceEditor()
        {
            var draft=saved.Copy();
            var sample=Put(new Panel{AccessibleName="Example speeds: 125.4 Mbps down, 12.8 Mbps up"},16,54,358,66,12);
            sample.Paint+=delegate(object sender,PaintEventArgs e)
            {
                var g=e.Graphics;
                using(var grad=new LinearGradientBrush(sample.ClientRectangle,Palette.Light?Color.FromArgb(219,226,240):Color.FromArgb(43,49,69),
                    Palette.Light?Color.FromArgb(203,232,227):Color.FromArgb(22,48,51),20f))
                    g.FillRectangle(grad,sample.ClientRectangle);
                Size sz=new Size(S(draft.LogicalWidth),S(draft.LogicalHeight));
                g.TranslateTransform((sample.Width-sz.Width)/2,(sample.Height-sz.Height)/2);
                using(var bg=new SolidBrush(Color.FromArgb(draft.Alpha,draft.Background)))g.FillRectangle(bg,0,0,sz.Width,sz.Height);
                WidgetPaint.Draw(g,sz,scale,draft,new Rate{Down=125400000,Up=12800000});
            };
            Caption("Display style",16,130,220);
            var styles=new Button[4];
            var colors=new Button[3];
            var sizeLabel=Caption("",16,204,164);
            var fontSize=Slider("Font size",229,9,16,draft.FontPixels);
            fontSize.Width=S(184);
            var spacingLabel=Caption("",202,204,172);
            var spacing=Slider("Upload and download text spacing",229,-8,8,draft.TextSpacing);
            spacing.Left=S(195);spacing.Width=S(186);
            var alphaLabel=Caption("",16,263,355);
            var transparency=Slider("Background transparency",287,0,100,draft.Transparency);
            Caption("Colors",16,325,116);
            var left=Put(new RadioButton{Text="Left",Checked=draft.Left},16,443,151,29,13);
            var right=Put(new RadioButton{Text="Right",Checked=!draft.Left},190,443,161,29,13);
            Caption("Taskbar side",16,419,300);
            var gapLabel=Caption("",16,477,340);
            var gap=Slider("Horizontal spacing",501,0,480,draft.Gap);
            feedback=Caption("",16,535,358,39,12);
            feedback.ForeColor=Palette.Muted;
            Action update=delegate
            {
                draft.FontPixels=fontSize.Value;draft.Transparency=transparency.Value;
                draft.TextSpacing=spacing.Value;
                draft.Gap=gap.Value;draft.Left=left.Checked;
                sizeLabel.Text="Font size    "+draft.FontPixels+" px";
                spacingLabel.Text="Text spacing    "+draft.TextSpacing.ToString("+0;-0;0")+" px";
                spacing.AccessibleDescription=draft.Layout=="Inline"?"Space between columns":"Space between rows";
                alphaLabel.Text="Background transparency    "+draft.Transparency+"%";
                gapLabel.Text="Taskbar spacing    "+draft.Gap+" px";
                for(int i=0;i<styles.Length;i++)
                {
                    bool active=draft.Layout==Settings.Layouts[i];
                    styles[i].BackColor=active?Palette.Down:Palette.Card;
                    styles[i].ForeColor=active?Palette.Base:Palette.Text;
                    styles[i].AccessibleDescription=active?"Selected":"";
                }
                var swatches=new[]{draft.Down,draft.Up,draft.Background};
                for(int i=0;i<colors.Length;i++)
                {
                    Color c=swatches[i];
                    colors[i].BackColor=c;
                    colors[i].ForeColor=c.R*.299+c.G*.587+c.B*.114>145?Color.Black:Color.White;
                    colors[i].AccessibleDescription=ColorTranslator.ToHtml(c);
                }
                sample.Invalidate();
                preview(draft.Copy());
                feedback.Text=Palette.High?"High contrast uses Windows colors and an opaque background.":
                    WidgetVisible!=null && !WidgetVisible()?"No room on the taskbar. Try Compact or a smaller font.":
                    draft.Layout=="Compact"?"K, M and G mean Kbps, Mbps and Gbps.":
                    draft.Layout=="Bars"?"Activity bars use a logarithmic scale up to 1 Gbps.":
                    "Preview changes on your taskbar. Apply to keep them.";
            };
            for(int i=0;i<4;i++)
            {
                int index=i;
                styles[i]=Btn(Settings.Layouts[i],16+91*i,157,85,delegate{draft.Layout=Settings.Layouts[index];update();});
            }
            for(int i=0;i<3;i++)
            {
                int index=i;
                colors[i]=Btn(new[]{"Download","Upload","Background"}[i],16+121*i,358,116,delegate{
                    using(var dialog=new ColorDialog{FullOpen=true,Color=colors[index].BackColor})
                    {
                        choosingColor=true;
                        try
                        {
                            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                            int rgb=dialog.Color.ToArgb()&0xffffff;
                            if(index==0)draft.DownloadRgb=rgb;
                            else if(index==1)draft.UploadRgb=rgb;
                            else draft.BackgroundRgb=rgb;
                            update();
                        }
                        finally {choosingColor=false;}
                    }
                });
                colors[i].FlatAppearance.BorderSize=1;colors[i].FlatAppearance.BorderColor=Palette.Line;
                colors[i].Enabled=!Palette.High;
            }
            transparency.Enabled=!Palette.High;
            Btn("System colors",240,318,134,delegate{
                draft.DownloadRgb=draft.UploadRgb=draft.BackgroundRgb=null;update();
            });
            Btn("Reset appearance",16,576,358,delegate{
                draft.ResetAppearance();fontSize.Value=12;spacing.Value=0;transparency.Value=0;update();
            });
            Btn("Cancel",16,618,171,delegate{Build("home");});
            Btn("Apply",197,618,177,delegate{
                if(!store.Save("settings.json",draft)){feedback.Text=store.Warning;return;}
                saved=draft.Copy();Build("home");
            },true);
            fontSize.ValueChanged+=delegate{update();};
            spacing.ValueChanged+=delegate{update();};
            transparency.ValueChanged+=delegate{update();};
            gap.ValueChanged+=delegate{update();};
            left.CheckedChanged+=delegate{update();};
            right.CheckedChanged+=delegate{update();};
            update();
        }
    }
}
