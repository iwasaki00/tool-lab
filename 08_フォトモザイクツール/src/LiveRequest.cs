using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class StudioLog {
    static readonly object gate=new object();
    public static void Write(string operation,Exception ex,string status="viewer=inactive"){
        if(ex is OperationCanceledException||ex.Data.Contains("StudioLogged"))return;
        try{
            lock(gate){
                Directory.CreateDirectory(LiveEngine.Home);
                string path=Path.Combine(LiveEngine.Home,"viewer-errors.log");
                string entry=DateTimeOffset.Now.ToString("o")+" v"+typeof(StudioHome).Assembly.GetName().Version+
                    " "+operation+" "+status+Environment.NewLine+ex+Environment.NewLine;
                File.AppendAllText(path,entry);
                ex.Data["StudioLogged"]=true;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

// One request owns all unpublished results. Workers never post to a closing form.
sealed class LiveRequest:IDisposable {
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    readonly object gate=new object();
    bool discarded,done;
    Bitmap photo;
    LiveFrame result;
    Exception error;
    public readonly int Index;
    public LiveRequest(int index,Func<CancellationToken,Action<Bitmap>,LiveFrame> work){
        Index=index;
        var token=cancel.Token;
        Task.Run(()=>{
            LiveFrame produced=null;
            Exception failure=null;
            try{token.ThrowIfCancellationRequested();produced=work(token,PublishPhoto);}
            catch(Exception e){failure=e;}
            lock(gate){
                done=true;
                if(discarded){
                    if(produced!=null)produced.Dispose();
                    cancel.Dispose();
                }else{result=produced;error=failure;}
            }
        });
    }
    void PublishPhoto(Bitmap b){
        lock(gate){if(discarded)b.Dispose();else photo=b;}
    }
    public bool Read(out Bitmap b,out LiveFrame frame,out Exception failure){
        lock(gate){
            b=photo;photo=null;frame=result;result=null;failure=error;
            return done;
        }
    }
    public void Dispose(){
        lock(gate){
            if(discarded)return;
            discarded=true;
            if(done)cancel.Dispose();else cancel.Cancel();
            if(photo!=null)photo.Dispose();
            if(result!=null)result.Dispose();
        }
    }
}