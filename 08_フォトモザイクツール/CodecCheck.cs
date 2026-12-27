using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
static partial class BankTrial {
    class LengthTest:MemoryStream {public override long Length{get{return 512L*1024*1024+1;}}}
    static void CodecCheck(){
        var lines=new List<string>();string root=Path.Combine(lab,"formats");
        var cache=Path.Combine(lab,"codec-cache");
        var files=Directory.GetFiles(root);
        bool hit;var source=Images.Analyze(Path.Combine(root,"sample.png"),new Settings(),ct,out hit,cache);
        foreach(var file in files){
            try{
                var p=Images.Analyze(file,new Settings(),ct,out hit,cache);
                var timer=Stopwatch.StartNew();
                for(int i=0;i<5;i++)using(var f=File.OpenRead(file))using(var frame=Images.Decode(f,new Photo()))
                using(var b=Images.Scale(frame,128,128,new Settings(),false)){}
                lines.Add(Path.GetFileName(file)+" "+p.Format+" "+p.Width+"x"+p.Height+" warm decode+128 mean ms "+(timer.Elapsed.TotalMilliseconds/5).ToString("F2")+" RGB mean difference "+Math.Sqrt(Engine.Difference(p.Average,source.Average)/3d).ToString("F2"));
                if(p.Format=="TIFF")Require(p.PixelHash==source.PixelHash,"TIFF first page");
                if(p.Format=="GIF")Require(p.PixelHash==source.PixelHash,"GIF first frame");
                if(file.EndsWith("wrong.img"))Require(p.Format=="WebP","mismatched extension");
                Require(!file.EndsWith("broken.jpg")&&!file.EndsWith("unknown"),"bad file incorrectly accepted");
            }catch(Exception e){
                if(!file.EndsWith("broken.jpg")&&!file.EndsWith("unknown"))throw;
                if(e.Message=="bad file incorrectly accepted")throw;
                lines.Add(Path.GetFileName(file)+" skipped");
            }
        }
        try{
            using(var f=File.OpenRead(Path.Combine(root,"sample.heic")))
            using(var im=ExtraCodecs.Magick(f,new Photo(),"HEIC"))lines.Add("direct HEIC via Magick "+im.Width+"x"+im.Height);
        }catch(Exception e){lines.Add("Magick HEIC unavailable "+e.GetBaseException().Message);}
        using(var ms=new LengthTest()){

            try{Images.Decode(ms,new Photo());throw new Exception("oversize");}catch(InvalidDataException){lines.Add("size guard OK");}
        }
        lines.Add("Peak before exit (including synthetic length test) "+Process.GetCurrentProcess().PeakWorkingSet64/1048576d+" MiB");
        File.WriteAllLines(Path.Combine(outdir,"codecs.txt"),lines);
    }
}
