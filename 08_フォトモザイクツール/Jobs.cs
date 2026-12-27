using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Diagnostics;

partial class MainWindow {
    async void Job(string title,Func<CancellationToken,Action<int>,Task> task){
        if(cancel!=null)return;
        var source=cancel=new CancellationTokenSource();header.Enabled=sidebar.Enabled=false;stop.Enabled=true;
        state.Text=title;bar.Value=0;
        IProgress<int> progress=new Progress<int>(v=>{if(cancel==source){bar.Value=v;state.Text=title+"   "+v+" %";}});
        try{await task(source.Token,progress.Report);bar.Value=100;}
        catch(OperationCanceledException){state.Text="キャンセルしました。";bar.Value=0;}
        catch(Exception ex){state.Text="処理できませんでした。";MessageBox.Show(this,ex.Message,title);}
        finally{source.Dispose();cancel=null;header.Enabled=sidebar.Enabled=true;stop.Enabled=false;}
    }
    const string Filter="画像|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.ico;*.heic;*.heif;*.webp;*.avif;*.img|すべて|*.*";
    void PickTarget(){using(var d=new OpenFileDialog{Filter=Filter})if(d.ShowDialog()==DialogResult.OK)Import(new string[0],d.FileName,false);}
    void PickFiles(){using(var d=new OpenFileDialog{Filter=Filter,Multiselect=true})if(d.ShowDialog()==DialogResult.OK)Import(d.FileNames,null,false);}
    void PickFolder(){using(var d=new FolderBrowserDialog{Description="素材フォルダ（サブフォルダを含む）"})if(d.ShowDialog()==DialogResult.OK)Import(new[]{d.SelectedPath},null,false);}
    void ClearPhotos(){photos.Clear();Changed(false);state.Text="素材登録を解除しました。";}
    Project Current(){return new Project{Options=Options(),Target=target==null?null:target.Path,Files=photos.Select(a=>a.Path).ToArray(),WorkId=work};}
    void OpenProject(){
        using(var d=new OpenFileDialog{Filter="PHOTO MOSAIC LAB|*.pml"})if(d.ShowDialog()==DialogResult.OK){
            string file=d.FileName;
            Job("プロジェクト復元",async (ct,progress)=>{
                var p=await Task.Run(()=>Disk.Read<Project>(file));
                if(p.Version!="0.1.0"||p.Files==null||!ValidId(p.WorkId))throw new Exception("プロジェクト形式が不正です。");
                p.Options.Validate();
                await ReadBatch(p,true,ct,progress);
            });
        }
    }
    static bool ValidId(string id){Guid g;return Guid.TryParseExact(id,"N",out g);}
    void Import(string[] files,string goal,bool replace){
        var p=Current();p.Files=files;
        if(goal!=null){p.Target=goal;p.WorkId=Guid.NewGuid().ToString("N");}
        Job("画像分析",async (ct,progress)=>await ReadBatch(p,replace,ct,progress));
    }
    static List<string> Expand(string[] roots,List<string> bad,CancellationToken ct){
        var paths=new List<string>();var todo=new Stack<string>(roots.Reverse());
        while(todo.Count>0){
            ct.ThrowIfCancellationRequested();string path=todo.Pop();
            try{
                if(!Directory.Exists(path)){paths.Add(Path.GetFullPath(path));continue;}
                foreach(string f in Directory.GetFileSystemEntries(path).OrderByDescending(a=>a,StringComparer.OrdinalIgnoreCase)){
                    ct.ThrowIfCancellationRequested();
                    try{if((File.GetAttributes(f)&FileAttributes.ReparsePoint)==0)todo.Push(f);}
                    catch(Exception ex){bad.Add(f+"  "+ex.Message);}
                }
            }catch(OperationCanceledException){throw;}catch(Exception e){bad.Add(path+"  "+e.Message);}
        }
        return paths;
    }
    async Task ReadBatch(Project p,bool replace,CancellationToken ct,Action<int> progress){
        var bad=new List<string>();var list=replace||dirty?new List<Photo>():new List<Photo>(photos);
        var paths=new HashSet<string>(list.Select(a=>a.Path),StringComparer.OrdinalIgnoreCase);
        var ids=new HashSet<string>(list.Select(a=>a.Id));
        var sw=Stopwatch.StartNew();int hits=0,ok=0,dups=0;Photo goal=null;
        Bitmap preview=await Task.Run(()=>{
            var input=Expand(p.Files,bad,ct);
            if(dirty&&!replace)input.InsertRange(0,photos.Select(a=>a.Path));
            int index=0,last=-1;
            foreach(string f in input){
                ct.ThrowIfCancellationRequested();
                int v=++index*99/input.Count;if(v!=last){progress(v);last=v;}
                if(!paths.Add(f)){dups++;continue;}
                try{
                    bool hit;var a=Images.Analyze(f,p.Options,ct,out hit);
                    if(!ids.Add(a.Id)){dups++;continue;}
                    if(hit)hits++;list.Add(a);ok++;
                }catch(OperationCanceledException){throw;}catch(Exception ex){bad.Add(f+"   "+ex.Message);}
            }
            ct.ThrowIfCancellationRequested();
            if(p.Target==null)return null;
            try{
                bool hit;goal=Images.Analyze(p.Target,p.Options,ct,out hit);
                Size d=goal.Oriented();double k=Math.Min(1,2048d/Math.Max(d.Width,d.Height));
                return Images.Load(goal,Math.Max(1,(int)(d.Width*k)),Math.Max(1,(int)(d.Height*k)),p.Options,true,ct);
            }catch(OperationCanceledException){throw;}catch(Exception ex){bad.Add(p.Target+"   "+ex.Message);goal=null;return null;}
        });
        if(ct.IsCancellationRequested){if(preview!=null)preview.Dispose();ct.ThrowIfCancellationRequested();}
        if(!replace&&goal==null&&p.Target!=null&&p.Files.Length==0){
            errors=bad;throw new Exception("目標画像を開けません。エラー一覧を確認してください。");
        }
        photos=list;target=goal;errors=bad;work=p.WorkId;
        if(view.Target!=null)view.Target.Dispose();view.Target=preview;
        SetOptions(p.Options);dirty=false;Changed(false);Display(0);
        analysis=string.Format("素材成功 {0}   失敗 {1}   重複 {2}   キャッシュ {3}   分析 {4:N0} ms",ok,bad.Count,dups,hits,sw.ElapsedMilliseconds);
        state.Text=analysis;selection.Text=goal==null?"目標画像を選択してください":Path.GetFileName(goal.Path)+"    "+goal.Width+" × "+goal.Height+" px";
    }
    void Generate(bool compare){
        var p=Current();var o=p.Options;
        string warning=Engine.Warning(o,photos.Count);
        if(target==null||warning!=null){MessageBox.Show(target==null?"目標画像を選択してください。":warning);return;}
        if(o.Memory>1024L*1048576&&MessageBox.Show("推定 "+o.Memory/1048576+" MiB 使用します。続行しますか？","大きな出力",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        Job(compare?"方式比較":"生成",async (ct,progress)=>{
            if(dirty)await ReadBatch(p,true,ct,progress);
            if(target==null)throw new Exception("目標を再読み込みできません。");
            var lines=new List<string>();
            var res=await Task.Run(()=>{
                int[] methods=compare?new[]{1,2,4}.OrderBy(m=>m==o.Mode?1:0).ToArray():new[]{o.Mode};
                Result current=null;
                try{
                    for(int i=0;i<methods.Length;i++){
                        o.Mode=methods[i];
                        if(current!=null)current.Dispose();
                        current=Engine.Make(target,photos,o,work,ct,v=>progress((100*i+v)/methods.Length));
                        lines.Add(current.Report());
                    }
                    ct.ThrowIfCancellationRequested();return current;
                }catch{if(current!=null)current.Dispose();throw;}
            });
            if(view.Output!=null)view.Output.Dispose();view.Output=res;
            comparison=string.Join("\r\n",lines);output="未出力";Display(1);view.ResetView();
            state.Text=res.Report();selection.Text="ホイールで拡大縮小   /   ドラッグで移動   /   タイルをクリックして詳細を表示";
            if(compare)ShowText("DEBUG LAB   /   方式比較",Metrics());
        });
    }
    void Save(string ext){
        if(ext!="pml"&&view.Output==null){MessageBox.Show("先に生成してください。");return;}
        using(var d=new SaveFileDialog{Filter=ext+"|*."+ext,DefaultExt=ext,FileName="Mosaic-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"."+ext,OverwritePrompt=false}){
            if(d.ShowDialog()!=DialogResult.OK)return;
            string path=d.FileName;
            if(File.Exists(path)){MessageBox.Show("既存ファイルは上書きできません。別名を指定してください。");return;}
            Project p=Current();var result=view.Output;
            Job("保存",async (ct,progress)=>{
                if(ext=="pml")await Task.Run(()=>Disk.Save(path,p,ct));
                else if(ext=="json")await Task.Run(()=>Disk.Save(path,result.Map,ct));
                else{
                    using(var snapshot=(Bitmap)result.Canvas.Clone())
                        await Task.Run(()=>Disk.Write(path,s=>snapshot.Save(s,ext=="png"?ImageFormat.Png:ImageFormat.Jpeg),ct));
                    output=ext.ToUpper()+"   "+new FileInfo(path).Length.ToString("N0")+" bytes";
                }
                state.Text="保存完了   "+path;
            });
        }
    }
}
