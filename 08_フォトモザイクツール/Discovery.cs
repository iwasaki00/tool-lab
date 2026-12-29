using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

partial class MainWindow {
    void Games9(){using(var d=new DiscoveryManager())d.ShowDialog(this);}
    void Home9(){
        using(var f=new Form{Text="PHOTO MOSAIC LAB   /   1.0.0",Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(590,360),BackColor=paper}){
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=3,RowCount=3};
            f.Controls.Add(grid);
            string[] names={"写真を登録する","世界を作る\r\nかんたん作成","作品を編集する","世界を育てる\r\n素材バンク → MEGA","世界を鑑賞する\r\n探索して遊ぶ","ゲームを作る","動画を作る","バックアップ\r\n素材バンク → MEGA","詳細・DEBUG LAB"};
            Action[] actions={ShowBank,SimpleMode,Manage,ShowBank,()=>OpenViewer(this,null,true),Games9,()=>OpenCinema(this),ShowBank,DebugLab};
            for(int i=0;i<3;i++){grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33));grid.RowStyles.Add(new RowStyle(SizeType.Percent,33));}
            for(int i=0;i<9;i++){
                var a=actions[i];var b=Btn(names[i],()=>{f.Close();a();},i==5);b.AutoSize=false;b.Dock=DockStyle.Fill;grid.Controls.Add(b);
            }
            f.ShowDialog(this);
        }
    }
    internal class DiscoveryManager:Form {
        public class Question {
            public string id;public int i;public bool auto;
            public override string ToString(){return (auto?"自動":"手動")+"　"+id.Substring(0,8)+"　配置 "+(i+1);}
        }
        public class Config {
            public bool enabled=true,hints=true;
            public string level="EASY",secret="";
            public List<string> include=new List<string>(),exclude=new List<string>();
            public List<Question> questions=new List<Question>();
            public Dictionary<string,object[]> badges;
        }
        readonly ComboBox work=new ComboBox{Width=260,DropDownStyle=ComboBoxStyle.DropDownList},level=new ComboBox{Width=120,DropDownStyle=ComboBoxStyle.DropDownList};
        readonly NumericUpDown cell=new NumericUpDown{Minimum=1,Width=90};
        readonly CheckBox enable=new CheckBox{Text="ゲーム有効",AutoSize=true},hint=new CheckBox{Text="ヒント",AutoSize=true};
        readonly Label info=new Label{AutoSize=true,MaximumSize=new Size(820,0)},status9=new Label{AutoSize=true,MaximumSize=new Size(820,0)};
        readonly ListBox list=new ListBox{Width=800,Height=167};
        readonly PictureBox image9=new PictureBox{Width=110,Height=110,SizeMode=PictureBoxSizeMode.Zoom,BackColor=ink};
        readonly FlowLayoutPanel sheet=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
        FilmWorld w;Config c;HashSet<string> reachable;
        string template=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"viewer");
        string Id9{get{return ((FilmWorld.Item)work.SelectedItem).id;}}
        string Material{get{return w.Map(Id9).Cells[(int)cell.Value-1].MaterialId;}}
        void Line(params Control[] items){
            var p=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,3,0,3)};
            p.Controls.AddRange(items);sheet.Controls.Add(p);
        }
        Button Do(string caption,Action act){return Btn(caption,()=>{try{if(w==null)throw new Exception("Web出力を開いてください。");act();}catch(Exception ex){status9.Text=ex.Message;}},false);}
        public DiscoveryManager(){
            Text="DISCOVERY WORLD   /   ゲームを作る";ClientSize=new Size(900,740);StartPosition=FormStartPosition.CenterParent;
            Font=new Font("Yu Gothic UI",10);BackColor=paper;ForeColor=ink;Controls.Add(sheet);
            level.Items.AddRange(new[]{"EASY","NORMAL","HARD","EXPERT","ENDLESS","CUSTOM"});
            Line(Btn("Web 出力を開く",()=>Pick9(),true),enable,hint,LabelOf("初期難易度"),level);
            Line(LabelOf("作品"),work,LabelOf("配置番号"),cell,Do("秘密の作品に指定",()=>{c.secret=Id9;Refresh9();}));
            Line(image9,info);
            Line(Do("出題対象に限定",()=>Policy(true)),Do("出題から除外",()=>Policy(false)),Do("制限を全解除",()=>{c.include.Clear();c.exclude.Clear();c.secret="";Refresh9();}));
            Line(LabelOf("事前作成　/　指定配置の PHOTO HUNT　　対象指定が空の場合は除外を除く全写真"));
            Line(list);
            Line(Do("手動で追加",()=>Put(false)),Do("選択を変更",()=>Put(true)),Do("選択を外す",()=>{if(list.SelectedIndex>=0)c.questions.RemoveAt(list.SelectedIndex);Refresh9();}),Do("10問を自動追加",Auto9));
            Line(Do("問題検証",()=>{Check9();status9.Text="全 "+c.questions.Count+" 問に到達可能です。";}),Do("別フォルダに Web 出力",Export9));
            Line(status9);
            work.SelectedIndexChanged+=(o,e)=>{if(work.SelectedItem!=null){cell.Maximum=w.Map(Id9).Cells.Count;cell.Value=1;Refresh9();}};
            cell.ValueChanged+=(o,e)=>Refresh9();
            FormClosing+=(o,e)=>{if(!sheet.Enabled)e.Cancel=true;};
            FormClosed+=(o,e)=>{if(image9.Image!=null)image9.Image.Dispose();};
            status9.Text="公開許可を確認した Web 出力を選択してください。元の世界と画像は変更しません。";
        }
        async void Pick9(){
            using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK){
                try{sheet.Enabled=false;status9.Text="配置・作品・目録を検証しています…";await Load9(d.SelectedPath);}
                catch(Exception ex){status9.Text=ex.Message;}finally{sheet.Enabled=true;}
            }
        }
        internal async Task Load9(string dir){
            var data=await Task.Run(()=>{using(var server=new LocalViewer(dir))return new FilmWorld(dir);});
            string config=data.FileIn("game.json");
            var conf=Disk.Read<Config>(File.Exists(config)?config:Path.Combine(template,"game.json"));
            var seen=new HashSet<string>{data.Data.start};var queue=new Queue<string>(seen);
            while(queue.Count>0)foreach(string id in data.Edges[queue.Dequeue()])if(seen.Add(id))queue.Enqueue(id);
            w=data;c=conf;reachable=seen;enable.Checked=c.enabled;hint.Checked=c.hints;level.SelectedItem=c.level;
            work.Items.Clear();work.Items.AddRange(w.Data.works.Where(a=>seen.Contains(a.id)).ToArray());work.SelectedIndex=0;
            status9.Text="到達可能 "+seen.Count+" / "+w.Works.Count+" 作品　　"+w.Title;
        }
        void Refresh9(){
            if(w==null||work.SelectedItem==null)return;
            var m=w.Map(Id9);int i=(int)cell.Value-1;
            using(var src=new Bitmap(w.FileIn(w.Works[Id9].image))){
                var b=new Bitmap(110,110);
                using(var gr=Graphics.FromImage(b))gr.DrawImage(src,new Rectangle(0,0,110,110),new RectangleF(src.Width*(i%m.Columns)/(float)m.Columns,src.Height*(i/m.Columns)/(float)m.Rows,src.Width/(float)m.Columns,src.Height/(float)m.Rows),GraphicsUnit.Pixel);
                if(image9.Image!=null)image9.Image.Dispose();image9.Image=b;
            }
            info.Text="素材　"+Material.Substring(0,16)+"…　"+(i/m.Columns+1)+"行 "+(i%m.Columns+1)+"列\r\n"+
            "対象限定 "+c.include.Count+"　除外 "+c.exclude.Count+"　"+(Allowed(Material)?"出題可":"対象外")+"\r\n秘密の作品　"+(w.Works.ContainsKey(c.secret)?w.Works[c.secret].name:"なし");
            list.Items.Clear();list.Items.AddRange(c.questions.ToArray());
        }
        void Policy(bool yes){c.include.Remove(Material);c.exclude.Remove(Material);(yes?c.include:c.exclude).Add(Material);Refresh9();}
        bool Allowed(string p){return !c.exclude.Contains(p)&&(c.include.Count==0||c.include.Contains(p));}
        void Put(bool edit){
            if(!Allowed(Material))throw new Exception("対象外です。");
            var q=new Question{id=Id9,i=(int)cell.Value-1};
            if(edit){if(list.SelectedIndex<0)throw new Exception("変更する問題を選択");c.questions[list.SelectedIndex]=q;}else c.questions.Add(q);
            Refresh9();
        }
        internal void Auto9(){
            int count=0;var rng=new Random(91+c.questions.Count);
            foreach(var id in reachable.OrderBy(a=>rng.Next())){
                var map=w.Map(id);
                foreach(int i in Enumerable.Range(0,map.Cells.Count).OrderBy(a=>rng.Next())){
                    if(Allowed(map.Cells[i].MaterialId)&&!c.questions.Any(a=>a.id==id&&a.i==i)){
                        c.questions.Add(new Question{id=id,i=i,auto=true});count++;break;
                    }
                }
                if(count==10)break;
            }
            Refresh9();status9.Text=count+" 問を追加しました。";
        }
        internal void Check9(){
            if(c.secret!=""&&(!reachable.Contains(c.secret)||c.secret==w.Data.start))throw new IOException("秘密の作品は開始作品以外を指定してください。");
            foreach(var q in c.questions)if(!reachable.Contains(q.id)||q.i<0||q.i>=w.Map(q.id).Cells.Count||!Allowed(w.Map(q.id).Cells[q.i].MaterialId))throw new IOException("到達不能・対象外の問題があります。");
            c.enabled=enable.Checked;c.hints=hint.Checked;c.level=level.Text;
        }
        internal void Rights9(Dictionary<string,BankFlags> grants,bool requireBank){
            var ids=new HashSet<string>();
            foreach(var item in w.Data.works){
                var m=w.Map(item.id);
                if(item.target!=m.TargetId)throw new IOException("目標画像の不一致");
                ids.Add(m.TargetId);ids.UnionWith(m.Cells.Select(tile=>tile.MaterialId));
            }
            if(c.include.Concat(c.exclude).Any(id=>!ids.Contains(id)))throw new IOException("未使用の素材指定があります。");
            foreach(string id in ids){
                BankFlags rights;
                if(grants.TryGetValue(id,out rights)?!rights.Enabled||!rights.Allowed:requireBank)
                    throw new IOException("バンクの使用・公開許可を確認できません。許可を確認し、世界を再出力してください。");
            }
        }
        internal string Write9(string parent){
            var flags=new Dictionary<string,BankFlags>();
            var bankFile=Path.Combine(PhotoBank.DefaultRoot,"bank.sqlite");
            if(File.Exists(bankFile))using(var db=new BankDb(bankFile))db.Load("info",flags);
            Rights9(flags,w.Data.lazy);
            c.badges=Disk.Read<Config>(Path.Combine(template,"game.json")).badges;
            if(new FilmWorld(w.Folder).Stamp!=w.Stamp)throw new IOException("世界が変更されました。もう一度開いてください。");
            var folder=Path.Combine(parent,"Discovery-"+Guid.NewGuid().ToString("N"));var temp=folder+".partial";
            Directory.CreateDirectory(temp);
            using(var approved=new LocalViewer(w.Folder)){
                foreach(var name in approved.Assets9())File.WriteAllBytes(Path.Combine(temp,name),approved.Read9(name));
            }
            foreach(var f in new[]{"index.html","viewer.js","style.css","lab.js","camera.js","gpu.js","discovery.js","hunt.js"})
                File.Copy(Path.Combine(template,f),Path.Combine(temp,f));
            Disk.Save(Path.Combine(temp,"game.json"),c,CancellationToken.None);
            Disk.Save(Path.Combine(temp,"checksums.json"),Directory.GetFiles(temp).ToDictionary(f=>Path.GetFileName(f),f=>Pyramid7.Hash(f)),CancellationToken.None);
            using(var check=new LocalViewer(temp)){}
            Directory.Move(temp,folder);return folder;
        }
        async void Export9(){
            try{
                Check9();
                if(MessageBox.Show(this,"出力済みの写真・作品に現在も使用許可がありますか？ 許可変更後はバンクから再出力してください。","出力範囲",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                using(var d=new FolderBrowserDialog())if(d.ShowDialog(this)==DialogResult.OK){
                    sheet.Enabled=false;status9.Text="出力中…";string dest=await Task.Run(()=>Write9(d.SelectedPath));status9.Text="完了　"+dest;
                }
            }catch(Exception ex){status9.Text=ex.Message;}finally{sheet.Enabled=true;}
        }
    }
}
