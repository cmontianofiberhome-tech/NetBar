using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NetBar
{
    // Per-pixel alpha lets the background fade independently of the speed labels.
    internal static class Layer
    {
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        private struct Blend { public byte Operation,Flags,Opacity,AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int HeaderSize,Width,Height;
            public ushort Planes,Depth;
            public int Compression,ImageBytes,X,Y,Used,Important;
        }
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dest,IntPtr origin,
            ref Size size,IntPtr source,ref Point at,int key,ref Blend blend,int flags);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr source);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,int usage,out IntPtr bits,IntPtr section,int offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window,int key,byte alpha,uint flags);

        internal static bool Enabled(IntPtr w){return (Shell.Style(w,-20).ToInt64() & 0x80000)!=0;}
        internal static void Opaque(IntPtr w)
        {
            Set(w,true);
            SetLayeredWindowAttributes(w,0,255,2);
        }

        internal static void Set(IntPtr handle,bool enable)
        {
            const int exStyle=-20;
            const long layered=0x80000;
            long flags=Shell.Style(handle,exStyle).ToInt64();
            Shell.SetStyle(handle,exStyle,new IntPtr(enable?flags|layered:flags&~layered));
        }

        internal static bool Paint(IntPtr handle,Size size,Settings settings,Rate rate,float scale)
        {
            if(size.Width<=0 || size.Height<=0)return false;
            IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)return false;
            IntPtr dib=IntPtr.Zero,old=IntPtr.Zero;
            try
            {
                var info=new BitmapInfo{HeaderSize=40,Width=size.Width,Height=-size.Height,Planes=1,Depth=32};
                IntPtr pixels;
                dib=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
                if(dib==IntPtr.Zero || pixels==IntPtr.Zero)return false;
                using(var surface=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,pixels))
                using(var g=Graphics.FromImage(surface))
                {
                    g.Clear(Color.FromArgb(settings.Alpha,settings.Background));
                    WidgetPaint.Draw(g,size,scale,settings,rate);
                }
                old=SelectObject(dc,dib);
                var blend=new Blend{Opacity=255,AlphaFormat=1};
                var origin=Point.Empty;
                return UpdateLayeredWindow(handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref origin,0,ref blend,2);
            }
            finally
            {
                if(old!=IntPtr.Zero)SelectObject(dc,old);
                if(dib!=IntPtr.Zero)DeleteObject(dib);
                DeleteDC(dc);
            }
        }
    }
}
