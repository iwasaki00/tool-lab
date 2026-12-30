using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    sealed partial class BankWindow {
        public static int CaptureBank(string name){
            int code=0;
            try{
                using(var b=new PhotoBank(Path.GetFullPath("lab/v5/"+name)))
                using(var w=new BankWindow(b)){
                    w.Shown+=async (sender,e)=>{
                        try{
                            await Task.Delay(1400);
                            Action<string> shot=file=>{
                                using(var bm=new Bitmap(w.Width,w.Height)){
                                    w.DrawToBitmap(bm,new Rectangle(0,0,w.Width,w.Height));
                                    bm.Save(Path.Combine("evidence/v0.5",file+".png"),System.Drawing.Imaging.ImageFormat.Png);
                                }
                            };
                            if(w.rows.Count==0)throw new Exception("empty list");
                            w.grid.CurrentCell=w.grid.Rows[0].Cells[1];w.grid.Rows[0].Selected=true;w.Describe();w.Warm();await Task.Delay(450);
                            shot("bank-"+name);
                            var times=new double[12];
                            for(int j=0;j<12;j++){
                                var timer=Stopwatch.StartNew();
                                w.grid.FirstDisplayedScrollingRowIndex=(j+1)*(w.rows.Count-15)/12;
                                w.Warm();w.grid.Update();await Task.Yield();
                                times[j]=timer.Elapsed.TotalMilliseconds;
                                await Task.Delay(110);
                            }
                            var sw=Stopwatch.StartNew();w.state.SelectedIndex=1;
                            double filter=sw.Elapsed.TotalMilliseconds;
                            w.state.SelectedIndex=0;
                            w.tabs.SelectedTab=w.world;
                            if(w.worlds.Items.Count>0)w.worlds.SelectedIndex=0;
                            await Task.Delay(450);shot("world-"+name);
                            w.tabs.SelectedTab=w.lab;await Task.Delay(400);shot("lab-"+name);
                            File.WriteAllText("evidence/v0.5/response-"+name+".txt",string.Format("N {0}  virtual scroll mean/max ms {1:F2} / {2:F2}  filter ms {3:F2}  thumbnails {4}  peak MiB {5:F1}",b.Rows.Count,times.Average(),times.Max(),filter,w.thumbnails.Count,Process.GetCurrentProcess().PeakWorkingSet64/1048576d));
                        }catch(Exception ex){File.WriteAllText("evidence/v0.5/ui-error.txt",ex.ToString());code=1;}
                        finally{w.Close();}
                    };
                    Application.Run(w);
                }
            }catch(Exception ex){File.WriteAllText("evidence/v0.5/ui-error.txt",ex.ToString());code=1;}
            return code;
        }
    }
}
