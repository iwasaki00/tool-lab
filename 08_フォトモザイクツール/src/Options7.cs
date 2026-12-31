using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;


class Option7 {
    public Studio.Run Run;
    public double[] Values;
    public double Concentration;
    public string Name;
    public Bitmap Render(Studio doc,bool measure){
        var cells=doc.M.Cells;
        try{
            doc.M.Cells=cells.ToList();foreach(var e in Run.Delta)doc.M.Cells[e.Key]=e.Value;
            if(!doc.Valid())throw new Exception("配置制約に違反しています。");
            doc.Check();
            var bitmap=doc.Render();
            if(measure){
                Values=doc.Metrics(bitmap);
                Concentration=doc.M.Cells.GroupBy(c=>c.MaterialId).Sum(g=>Math.Pow(g.Count()/(double)cells.Count,2));
            }
            return bitmap;
        }finally{doc.M.Cells=cells;}
    }
    public override string ToString(){
        return string.Format("{0}　RMSE {1:F2}　SSIM {2:F3}　{3} 種　最大 {4} 回　集中度 {5:F4}　変更 {6} 枠",Name,Values[0],Values[1],Values[2],Values[3],Concentration,Run.Delta.Count);
    }
    public static Option7[] Rank(List<Option7> all,int tolerance,int min){
        double baseError=all[0].Values[0];var ok=all.Where(a=>a.Values[0]<=baseError*(1+tolerance/100d)&&a.Values[2]>=min).ToList();
        if(ok.Count==0)throw new Exception("条件を満たす案がありません。変更は適用されません。");
        Func<string,Option7,Option7> named=(label,a)=>new Option7{Name=label,Run=a.Run,Values=a.Values,Concentration=a.Concentration};
        double lowest=ok.Min(a=>a.Values[0]),few=ok.Min(a=>a.Concentration),many=ok.Max(a=>a.Values[2]);
        return new[]{named("再現品質",ok.OrderBy(a=>a.Values[0]).First()),named("多様性",ok.OrderByDescending(a=>a.Values[2]).ThenBy(a=>a.Values[0]).First()),
          named("使用頻度",ok.OrderBy(a=>a.Concentration).ThenBy(a=>a.Values[3]).First()),
          named("総合",ok.OrderBy(a=>a.Values[0]/Math.Max(.001,lowest)+many/a.Values[2]+a.Concentration/few).First())};
    }
}
partial class MainWindow {
    internal sealed partial class Editor6 {
        readonly NumericUpDown tolerance7=Num(0,100,5),minimum7=Num(1,10000,1);
        async void Compare7(){
            if(running!=null)return;
            pending=null;var pool=new List<Option7>();
            var ids=Enumerable.Range(0,d.M.Cells.Count).Where(i=>scope.SelectedIndex==1?selected.Contains(i):scope.SelectedIndex==0||d.M.Cells[i].Weight>1).ToArray();
            try{
                for(int k=0;k<=4;k++){
                    var run=running=new Studio.Run{Trials=(int)steps.Value,Seconds=(int)seconds.Value,Stale=(int)stale.Value,Seed=(int)seed.Value,Limit=(int)max.Value,Method=algorithm.SelectedIndex,
                      Quality=k==1?100:k==2?25:70,Diversity=k==1?0:k==2?100:k==3?15:(int)div.Value,Frequency=k==3?40:k==4?8:0};
                    var choice=new Option7{Run=run,Name="現在"};
                    stats.Text="比較中 "+k+" / 4　各探索の上限は個別に適用されます。";
                    await Task.Run(()=>{
                        if(k>0)d.Improve(ids,run,v=>{});
                        using(choice.Render(d,true)){}
                    });
                    if(run.Stop){stats.Text="比較を中断しました。";return;}
                    pool.Add(choice);
                }
                var options=Option7.Rank(pool,(int)tolerance7.Value,(int)minimum7.Value);
                using(var f=new LabForm{Text="条件を満たす最良案（現在を含む5候補）",Width=860,Height=310,Font=Font,StartPosition=FormStartPosition.CenterParent}){
                    var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,ItemHeight=26};
                    list.Items.AddRange(options);list.SelectedIndex=0;
                    var header=LabelOf(pool[0].ToString());header.Dock=DockStyle.Top;
                    var button=Btn("選んだ案をプレビュー",()=>f.DialogResult=DialogResult.OK,true);button.Dock=DockStyle.Bottom;
                    f.Controls.AddRange(new Control[]{list,button,header});
                    if(f.ShowDialog(this)!=DialogResult.OK){stats.Text="比較終了。変更なし";return;}
                    var chosen=options[list.SelectedIndex];pending=chosen.Run;
                    Image6(best,chosen.Render(d,false));ShowStats(chosen.Values,chosen.Name+"（未適用）");
                }
            }catch(Exception ex){stats.Text=ex.Message;MessageBox.Show(this,ex.Message);}
            finally{running=null;}
        }
    }
}
