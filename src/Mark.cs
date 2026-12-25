using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

namespace CspRussian {
internal static class Mark {
    internal static readonly Color Jade=Color.FromArgb(0,116,102), Mint=Color.FromArgb(100,233,196),
        Navy=Color.FromArgb(20,41,57), Ink=Color.FromArgb(25,43,59), Grey=Color.FromArgb(77,98,115);
    internal static GraphicsPath Curve(RectangleF r,float k){
        var b=new GraphicsPath(); float d=2*k;
        b.AddArc(r.X,r.Y,d,d,180,90);b.AddArc(r.Right-d,r.Top,d,d,270,90);
        b.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);b.AddArc(r.Left,r.Bottom-d,d,d,90,90);b.CloseFigure();return b;
    }
    internal static void Paint(Graphics g,float x,float y,float side,bool tile) {
        var old=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(x,y);g.ScaleTransform(side/100f,side/100f);
        using(var path=Curve(new RectangleF(1,1,98,98),23))using(var b=new SolidBrush(tile?Navy:Mint))g.FillPath(b,path);
        using(var pen=new Pen(tile?Mint:Navy,10)){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            g.DrawBezier(pen,72,76,15,109,4,50,48,38);
            g.DrawBezier(pen,47,38,53,35,58,35,63,38);
        }
        using(var b=new SolidBrush(tile?Color.White:Navy))using(var nib=new GraphicsPath()){
            nib.AddPolygon(new PointF[]{new PointF(35,67),new PointF(46,39),new PointF(68,17),new PointF(85,34),new PointF(62,56)});
            g.FillPath(b,nib);
        }
        using(var pen=new Pen(tile?Navy:Mint,4.6f)) {
            g.DrawLine(pen,34,68,54,48);g.DrawLine(pen,55,26,76,47);
            g.DrawEllipse(pen,51,45,6,6);
        }
        g.Restore(old);
    }
    internal static Bitmap Portrait(){
        using(var input=typeof(Mark).Assembly.GetManifestResourceStream("CSP.KaVer"))
        using(var image=new Bitmap(input))return new Bitmap(image);
    }
    internal static void DrawPortrait(Graphics g,Bitmap photo,Rectangle target){
        var state=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        using(var attrs=new ImageAttributes()){
            attrs.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(photo,target,0,0,photo.Width,photo.Height,GraphicsUnit.Pixel,attrs);
        }
        g.Restore(state);
    }
#if ART
    public static void Main(string[] args){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};var imgs=new List<byte[]>();
        using(var photo=Portrait())
        foreach(int s in sizes)using(var b=new Bitmap(s,s))using(var g=Graphics.FromImage(b))using(var m=new MemoryStream()){
            g.Clear(Color.Transparent);DrawPortrait(g,photo,new Rectangle(0,0,s,s));b.Save(m,ImageFormat.Png);imgs.Add(m.ToArray());
        }
        using(var w=new BinaryWriter(File.Create(args[0]))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);int off=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(imgs[i].Length);w.Write(off);off+=imgs[i].Length;}
            foreach(var bytes in imgs)w.Write(bytes);
        }
    }
#endif
}
}