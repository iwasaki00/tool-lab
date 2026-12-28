using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;


class FilmStats {
    public int Completed,Expected,Reused,Cache,High,Reads,Decodes;
    public long Peak,ChildPeak,Temp,Bytes,RenderTicks,PipeTicks,AudioTicks;
    public double RenderMs,EncoderMs,AudioMs,Elapsed,RenderFPS,ReadMs,DecodeMs;
    public string Probe,Codec,State;
    public int LastFrame{get{return Completed-1;}}
    public int Remaining{get{return Expected-Completed;}}
    public int Segments;
    public long WorkMs;
}
class FilmJob {
    public string Folder,FF,Probe,Final;
    public volatile bool Pause;
    public FilmStats Stats=new FilmStats();
    public FilmJob(string dir,string ff){
        FF=Path.GetFullPath(ff);Folder=Path.GetFullPath(dir);
        Probe=Path.Combine(Path.GetDirectoryName(FF),"ffprobe.exe");Final=Path.Combine(Folder,"movie.mp4");
        if(!File.Exists(FF)||!File.Exists(Probe))throw new IOException("ffmpeg.exe と同じ場所に ffprobe.exe が必要です。");
    }
    public static string Find(){
        foreach(var d in Environment.GetEnvironmentVariable("PATH").Split(';')){
            try{if(!Path.IsPathRooted(d))continue;var f=Path.Combine(d,"ffmpeg.exe");if(File.Exists(f))return f;}catch(ArgumentException){}
        }
        return "";
    }
    public static string Q(string path){
        if(path.IndexOfAny(new[]{'"','\r','\n'})>=0)throw new ArgumentException();return "\""+path+"\"";
    }
    static string N(double n){return n.ToString("0.######",CultureInfo.InvariantCulture);}
    static double Ms(long ticks){return ticks*1000d/Stopwatch.Frequency;}
    static long Now(){return Stopwatch.GetTimestamp();}
    public static void Atomic(string file,object obj){
        string tmp=file+"."+Guid.NewGuid().ToString("N");Disk.Save(tmp,obj,CancellationToken.None);
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    public static string Exec(string exe,string args,CancellationToken ct,Action<Process> input=null){
        var info=new ProcessStartInfo(exe,"-hide_banner -v error "+args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,RedirectStandardInput=input!=null};
        using(var proc=Process.Start(info)){
            var err=proc.StandardError.ReadToEndAsync();var output=proc.StandardOutput.ReadToEndAsync();
            using(ct.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}})){
                try{
                    if(input!=null){input(proc);proc.StandardInput.Close();}
                    proc.WaitForExit();ct.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0||!string.IsNullOrWhiteSpace(err.Result))throw new IOException(Path.GetFileName(exe)+" "+err.Result);
                    return output.Result.Trim();
                }catch{
                    try{if(!proc.HasExited)proc.Kill();}catch{}
                    proc.WaitForExit();ct.ThrowIfCancellationRequested();if(err.Result.Length>0)throw new IOException(err.Result);throw;
                }
            }
        }
    }
    public string Verify(string file,Movie p,int expected,CancellationToken ct,bool audio){
        string meta=Exec(Probe,"-show_entries stream=codec_name,width,height,pix_fmt,avg_frame_rate,nb_frames,duration,codec_type -of json "+Q(file),ct);
        var data=Disk.Json().Deserialize<Dictionary<string,Dictionary<string,string>[]>>(meta)["streams"];
        var v=data.Single(s=>s["codec_type"]=="video");
        if(v["codec_name"]!="h264"||v["pix_fmt"]!="yuv420p"||v["width"]!=p.Width.ToString()||v["height"]!=p.Height.ToString()||v["avg_frame_rate"]!=p.Fps+"/1"||int.Parse(v["nb_frames"])!=expected)throw new IOException("映像形式またはフレーム数不一致 "+meta);
        var a=data.SingleOrDefault(s=>s["codec_type"]=="audio");
        if(audio!=(a!=null)||audio&&(a["codec_name"]!="aac"||Math.Abs(double.Parse(a["duration"],CultureInfo.InvariantCulture)-p.Seconds)>.05))throw new IOException("音声時間不一致");
        var times=Exec(Probe,"-select_streams v:0 -show_entries packet=pts_time -of csv=p=0 "+Q(file),ct).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>double.Parse(x.Split(',')[0],CultureInfo.InvariantCulture)).OrderBy(x=>x).ToArray();
        if(times.Length!=expected||times.Where((x,i)=>Math.Abs(x-i/(double)p.Fps)>.0001).Any())throw new IOException("フレーム時刻の欠落または重複");
        return meta;
    }
    public void Run(FilmWorld world,Movie p,CancellationToken ct,Action<string,int> update){
        p.Validate();string credits=world.Rights(p);
        if(p.Audio!=""&&(!File.Exists(p.Audio)||!new[]{".wav",".mp3",".aac",".m4a"}.Contains(Path.GetExtension(p.Audio).ToLowerInvariant())))throw new IOException("音声ファイルを確認してください。");
        Directory.CreateDirectory(Folder);
        if(File.Exists(Final))throw new IOException("完成済みです。再出力は新規ジョブで行ってください。");
        foreach(var parent in Parents(Folder))if(File.Exists(Path.Combine(parent,"manifest.json")))throw new IOException("Web 公開フォルダへの出力はできません。");
        using(var l=new FileStream(Path.Combine(Folder,"job.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            var timer=Stopwatch.StartNew();string enc="libx264";
            if(p.Hardware){
                try{Exec(FF,"-f lavfi -i color=s="+p.Width+"x"+p.Height+" -frames:v 1 -c:v h264_nvenc -f null -",ct);enc="h264_nvenc";}
                catch(IOException){update("NVENCを使用できないためCPUで続行",0);}
            }
            string signature=FilmWorld.Digest("8.0.3"+Disk.Json().Serialize(p)+enc+Pyramid7.Hash(FF)+(p.Audio==""?"":Pyramid7.Hash(p.Audio))+(p.Pyramid==""?"":Pyramid7.Hash(p.Pyramid)));
            string id=Path.Combine(Folder,"signature.json");
            if(File.Exists(id)&&Disk.Read<string>(id)!=signature)throw new IOException("世界・映像・音源・エンコーダーが変更されています。新規ジョブを作成してください。");
            if(!File.Exists(id)){Atomic(Path.Combine(Folder,"project.json"),p);Atomic(id,signature);}
            int total=p.Frames(),span=p.Segment*p.Fps;var parts=new List<string>();string ff="-nostdin -n -loglevel error ";
            Stats=new FilmStats{Expected=total,Codec=enc,State="処理中"};
            var list=Path.Combine(Folder,"progress.json");int rendered=0;
            string suffix=Guid.NewGuid().ToString("N");Mega.Space(Folder,2*p.EstimateBytes()+p.Seconds*192000L);
            using(var render=new FilmRenderer(world,p,p.Width,p.Height)){
                for(int from=0;from<total;from+=span){
                    int end=Math.Min(from+span,total);
                    string name="part"+from.ToString("D7")+".mp4";string dest=Path.Combine(Folder,name),hash=dest+".json";parts.Add("file '"+name+"'");
                    ct.ThrowIfCancellationRequested();
                    if(File.Exists(dest)&&File.Exists(hash)&&Disk.Read<string>(hash)==Pyramid7.Hash(dest)){
                        Verify(dest,p,end-from,ct,false);Stats.Reused+=end-from;
                    }else{
                        string temp=dest+"."+suffix+".partial.mp4";
                        string quality=p.Kbps>0?"-b:v "+p.Kbps+"k":enc=="libx264"?"-crf "+p.Crf:"-cq "+p.Crf;
                        string format="-f rawvideo -pix_fmt bgr0 -s "+p.Width+"x"+p.Height+" -framerate "+p.Fps+" -i pipe:0 -an -c:v "+enc+" "+(enc=="libx264"?"-preset "+p.Preset+" -threads 6 ":"")+quality+" -pix_fmt yuv420p -bf 0 -g "+p.Fps*2+" -video_track_timescale "+p.Fps*1000+" -map_metadata -1 ";
                        long clock=Now(),before=Stats.RenderTicks;
                        Exec(FF,ff+format+Q(temp),ct,proc=>{
                            var pipe=proc.StandardInput.BaseStream;
                            for(int n=from;n<end;n++){
                                ct.ThrowIfCancellationRequested();
                                while(Pause){ct.ThrowIfCancellationRequested();Thread.Sleep(70);}
                                long t=Now();var data=render.Draw(n);Stats.RenderTicks+=Now()-t;pipe.Write(data,0,data.Length);rendered++;
                                if(n%10==0||n+1==end){
                                    try{proc.Refresh();Stats.ChildPeak=Math.Max(Stats.ChildPeak,proc.PeakWorkingSet64);}catch(InvalidOperationException){}
                                    using(var self=Process.GetCurrentProcess())Stats.Peak=Math.Max(Stats.Peak,self.PeakWorkingSet64);
                                    double speed=rendered/Math.Max(.01,timer.Elapsed.TotalSeconds);
                                    update(string.Format("{0} / {1}   {2:F1} fps   経過 {3:F1} 秒   残り約 {4:F0} 秒   最大 {5:F0} MiB",n+1,total,speed,timer.Elapsed.TotalSeconds,(total-n-1)/speed,Stats.Peak/1048576d),(n+1)*98/total);
                                }
                            }
                        });
                        Stats.PipeTicks+=Now()-clock-(Stats.RenderTicks-before);
                        Verify(temp,p,end-from,ct,false);
                        if(File.Exists(dest))File.Move(dest,dest+"."+suffix+".invalid");
                        File.Move(temp,dest);Atomic(hash,Pyramid7.Hash(dest));
                    }
                    Stats.Completed=end;Stats.Segments++;Stats.Cache=render.PeakCache;Stats.High=render.High;Stats.Reads=render.Reads;Stats.Decodes=render.Decodes;
                    Stats.RenderMs=Ms(Stats.RenderTicks);Stats.EncoderMs=Ms(Stats.PipeTicks);Stats.ReadMs=Ms(render.ReadTicks);Stats.DecodeMs=Ms(render.DecodeTicks);
                    Stats.RenderFPS=1000*rendered/Math.Max(.001,Stats.RenderMs);Stats.Elapsed=timer.Elapsed.TotalSeconds;
                    Stats.Temp+=new FileInfo(dest).Length;Atomic(list,Stats);Mega.Space(Folder,Stats.Temp+(p.Audio==""?0:p.Seconds*192000L));
                }
            }
            ct.ThrowIfCancellationRequested();update("区間を結合・時刻を検証",99);
            string file=Path.Combine(Folder,"join-"+suffix+".txt");File.WriteAllLines(file,parts,Encoding.ASCII);
            string result=Path.Combine(Folder,"final-"+suffix+".partial.mp4");
            string audio="-an";long audioStart=Now();
            if(p.Audio!=""){
                string wav=Path.Combine(Folder,"audio-"+suffix+".wav");
                Exec(FF,ff+"-protocol_whitelist file,pipe -ss "+N(p.In)+" -i "+Q(p.Audio)+" -t "+N(p.Out>0?Math.Min(p.Out-p.In,p.Seconds):p.Seconds)+" -map 0:a:0 -vn -ac 2 -ar 48000 -c:a pcm_s16le -map_metadata -1 "+Q(wav),ct);
                long size=new FileInfo(wav).Length;if(size<200)throw new IOException("指定区間に音声がありません。");Stats.Temp+=size;
                audio=(p.Repeat?"-stream_loop -1 ":"")+"-i "+Q(wav)+" -map 0:v -map 1:a -af \"apad,atrim=duration="+p.Seconds+",volume="+N(p.Volume/100)+",afade=t=in:d="+N(Math.Min(p.FadeIn,p.Seconds))+",afade=t=out:st="+N(Math.Max(0,p.Seconds-p.FadeOut))+":d="+N(Math.Min(p.Seconds,p.FadeOut))+"\" -c:a aac -b:a 192k";
            }
            Exec(FF,ff+"-f concat -safe 1 -i "+Q(file)+" "+audio+" -c:v copy -map_metadata -1 -movflags +faststart -video_track_timescale "+p.Fps*1000+" "+Q(result),ct);
            Stats.AudioMs=Ms(Now()-audioStart);Stats.Probe=Verify(result,p,total,ct,p.Audio!="");
            Stats.WorkMs=timer.ElapsedMilliseconds;Stats.Bytes=new FileInfo(result).Length;Stats.Elapsed=timer.Elapsed.TotalSeconds;
            ct.ThrowIfCancellationRequested();world.Rights(p);
            if(credits!="")using(var stream=new FileStream(Path.Combine(Folder,"credits-"+suffix+".txt"),FileMode.CreateNew))using(var sw=new StreamWriter(stream,Encoding.UTF8))sw.Write(credits);
            File.Move(result,Final);Stats.State="完了";Atomic(list,Stats);update("完成 "+Final,100);
        }
    }
    static IEnumerable<string> Parents(string path){for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)yield return p.FullName;}
}
