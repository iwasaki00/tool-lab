using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using ImageMagick;
static class ExtraCodecs {
    public static string Sniff(byte[] b){
        string h=Encoding.ASCII.GetString(b);
        if(h.StartsWith("GIF87a")||h.StartsWith("GIF89a"))return "GIF";
        if(b[0]==0&&b[1]==0&&b[2]==1&&b[3]==0)return "ICO";
        if(h.StartsWith("RIFF")&&h.Substring(8,4)=="WEBP")return "WebP";
        if(h.Substring(4,4)!="ftyp")return null;
        if(h.Contains("avif")||h.Contains("avis"))return "AVIF";
        if(h.Contains("heic")||h.Contains("heix")||h.Contains("hevc")||h.Contains("hevx"))return "HEIC";
        if(h.Contains("mif1")||h.Contains("msf1"))return "HEIF";
        return null;
    }
    static void Check(long w,long h){
        if(w<1||h<1||w>32000||h>32000||w*h>80000000)throw new InvalidDataException("画像サイズ超過");
    }
    public static Image Open(Stream s,Photo p,string type){
        p.Format=type;p.Orientation=1;
        if(type=="GIF"||type=="HEIC"||type=="HEIF"){
            try{
                var f=BitmapDecoder.Create(s,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand).Frames[0];
                Check(f.PixelWidth,f.PixelHeight);p.Width=f.PixelWidth;p.Height=f.PixelHeight;
                var bgra=new FormatConvertedBitmap(f,System.Windows.Media.PixelFormats.Bgra32,null,0);
                var result=new Bitmap(p.Width,p.Height,PixelFormat.Format32bppArgb);
                try{
                    var bits=result.LockBits(new Rectangle(0,0,p.Width,p.Height),ImageLockMode.WriteOnly,result.PixelFormat);
                    try{bgra.CopyPixels(System.Windows.Int32Rect.Empty,bits.Scan0,bits.Stride*p.Height,bits.Stride);}
                    finally{result.UnlockBits(bits);}
                    return result;
                }catch{result.Dispose();throw;}
             }catch(InvalidDataException){throw;}
            catch(Exception){
                s.Position=0;
                try{return Magick(s,p,type);}
                catch(Exception ex){throw new InvalidDataException(type+" 拡張または画像を確認してください。"+ex.GetBaseException().Message);}
            }
        }
        return Magick(s,p,type);
    }
    internal static Image Magick(Stream s,Photo p,string type){
        ResourceLimits.Memory=512UL*1024*1024;ResourceLimits.Disk=0;ResourceLimits.Width=32000;ResourceLimits.Height=32000;ResourceLimits.Thread=2;
        var options=new MagickReadSettings{Format=type=="GIF"?MagickFormat.Gif:type=="ICO"?MagickFormat.Ico:type=="AVIF"?MagickFormat.Avif:type=="WebP"?MagickFormat.WebP:MagickFormat.Heic,FrameCount=1};
        using(var im=new MagickImage()){
            var types=new[]{typeof(Stream),typeof(MagickReadSettings)};
            typeof(MagickImage).GetMethod("Ping",types).Invoke(im,new object[]{s,options});Check(im.Width,im.Height);s.Position=0;
            typeof(MagickImage).GetMethod("Read",types).Invoke(im,new object[]{s,options});Check(im.Width,im.Height);
            p.Width=(int)im.Width;p.Height=(int)im.Height;p.Orientation=Math.Max(1,(int)im.Orientation);
            im.AutoOrient();im.ColorSpace=ColorSpace.sRGB;
            using(var ms=new MemoryStream(im.ToByteArray(MagickFormat.Png32)))
            using(var tmp=new Bitmap(ms))return new Bitmap(tmp);
        }
    }
}
