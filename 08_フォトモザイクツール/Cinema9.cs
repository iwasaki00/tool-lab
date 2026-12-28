using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;

partial class MainWindow {
 internal sealed partial class Cinema {
    static string ToolsFile{get{return Path.Combine(Home,"tools9.txt");}}
    static string Encoder9(){
        try{if(File.Exists(ToolsFile)){string f=File.ReadAllText(ToolsFile);if(File.Exists(f))return f;}}catch(IOException){}
        return FilmJob.Find();
    }
    internal static string Diagnose9(string exe){
        if(string.IsNullOrWhiteSpace(exe)||!File.Exists(exe))throw new IOException("FFmpeg 未検出。信頼できる ffmpeg.exe と ffprobe.exe を同じ場所に用意し「FFmpeg」で指定してください。動画出力以外は利用できます。");
        if(!Path.GetFileName(exe).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("ffmpeg.exe を選択してください。");
        var pair=new FilmJob(Home,exe);
        using(var cancel=new CancellationTokenSource(18000)){
            var ct=cancel.Token;
            string v=FilmJob.Exec(exe,"-version",ct).Split('\n')[0];
            string p=FilmJob.Exec(pair.Probe,"-version",ct).Split('\n')[0];
            string list=FilmJob.Exec(exe,"-encoders",ct);
            string found=string.Join(" / ",new[]{"libx264","aac","h264_nvenc","h264_qsv","h264_amf"}.Where(x=>list.Contains(" "+x+" ")));
            FilmJob.Exec(exe,"-f lavfi -i color=s=128x128:r=24 -f lavfi -i anullsrc -t 0.25 -c:v libx264 -c:a aac -f null -",ct);
            return v+"\r\n"+p+"\r\n一覧に存在（GPU 動作は別確認）　"+found+"\r\nCPU H.264 + AAC　動作確認済み";
        }
    }
    async void Inspect9(){
        try{
            string path=ff.Text;status.Text="FFmpeg と ffprobe を確認中…";
            var result=await Task.Run(()=>Diagnose9(path));
            File.WriteAllText(ToolsFile,Path.GetFullPath(path));
            status.Text="FFmpeg 設定を保存しました";MessageBox.Show(this,result,"動画環境");
        }catch(Exception ex){status.Text=ex.Message;MessageBox.Show(this,ex.Message,"動画環境");}
    }
    void Backup9(){
        Ready();Pull();world.Check(film);film.Validate();
        using(var d=new FolderBrowserDialog{Description="個人用バックアップ先（ローカルパスを含む設定と経路のみ）"}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            var path=Path.Combine(d.SelectedPath,"Cinema-"+Guid.NewGuid().ToString("N")+".movie.json");
            using(var stream=new FileStream(path,FileMode.CreateNew))using(var sw=new StreamWriter(stream))sw.Write(Disk.Json().Serialize(film));
            status.Text="履歴から復旧できます　"+path;
        }
    }
    internal static string FindPyramid9(string root,FilmWorld w){
        if(w.Local==null)throw new IOException("バンクの世界を選択してください。");
        long best=0;string file=null;
        foreach(string dir in new[]{root}.Concat(Directory.EnumerateDirectories(root))){
            var f=Path.Combine(dir,"pyramid.json");if(!File.Exists(f))continue;
            var a=Disk.Read<Pyramid7>(f);
            if(!w.Local.ContainsKey(a.work)||w.Local[a.work].Revision!=a.revision||a.levels.Count==0)continue;
            long size=a.levels.Max(l=>(long)l.width*l.height);
            if(size>best){best=size;file=f;}
        }
        if(file==null)throw new IOException("一致する作品・版がありません。");
        return file;
    }
    async void Pyramid9(){
        try{
            Ready();var source=world;
            using(var d=new FolderBrowserDialog{Description="ピラミッドの親フォルダを選択（一致する最大の1作品）"}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;string dir=d.SelectedPath;
                string f=await Task.Run(()=>FindPyramid9(dir,source));
                if(source==world){pyramid.Text=f;RefreshView();status.Text=f;}
            }
        }catch(Exception ex){status.Text=ex.Message;}
    }
 }
}
