using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using QRCoder;

// A single approved export, pinned by its content hashes for the lifetime of the session.
sealed class LocalViewer : IDisposable {
    public class Entry {public string id{get;set;} public int width{get;set;} public int height{get;set;}}
    public class Index {public Entry[] works{get;set;} public string detail{get;set;} public bool experiments{get;set;}}
    readonly Dictionary<string,string> files=new Dictionary<string,string>();
    readonly Dictionary<string,string> hashes;
    readonly string root;
    readonly string key=Guid.NewGuid().ToString("N");
    static readonly Dictionary<string,string> types=new Dictionary<string,string>{
        {".html","text/html"},{".css","text/css"},{".js","text/javascript"},{".json","application/json"},{".jpg","image/jpeg"},{".png","image/png"}};
    TcpListener listener;
    volatile bool closing;
    IPAddress address,mask;
    string host;
    public string Url {get;private set;}
    public int Requests;
    public volatile string Last="接続待ち";
    public int Count {get{return files.Count;}}
    static string SafePath(string dir,string name){
        if(!Regex.IsMatch(name,@"\A[a-zA-Z0-9._-]+\z")||name.Contains(".."))throw new IOException("無効なファイル名");
        string f=Path.Combine(dir,name);
        if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("リンクは対象外です");
        return f;
    }
    void Allow(string name){
        if(!hashes.ContainsKey(name))throw new IOException("出力目録にありません "+name);
        files[name]=hashes[name];
    }
    internal IEnumerable<string> Assets9(){return files.Keys.Where(n=>n!="game.json"&&(n.EndsWith(".json")||n.EndsWith(".jpg")||n.EndsWith(".png")));}
    internal byte[] Read9(string n){return Read(n);}
    byte[] Read(string name){
        string expected;
        if(!files.TryGetValue(name,out expected))throw new IOException("対象外");
        using(var f=File.OpenRead(SafePath(root,name))){
            if(f.Length>100000000||Images.Digest(f,CancellationToken.None)!=expected)throw new IOException("出力が変更されています");
            using(var data=new MemoryStream()){f.CopyTo(data);return data.ToArray();}
        }
    }
    T Document<T>(string name){
        Allow(name);
        return Disk.Json().Deserialize<T>(Encoding.UTF8.GetString(Read(name)).TrimStart('\ufeff'));
    }
    public LocalViewer(string dir){
        root=Path.GetFullPath(dir);
        hashes=Disk.Read<Dictionary<string,string>>(SafePath(root,"checksums.json"));
        var index=Document<Index>("manifest.json");
        foreach(string name in new[]{"index.html","style.css","viewer.js","camera.js","gpu.js","lab.js","discovery.js","hunt.js","game.json"})if(hashes.ContainsKey(name))Allow(name);
        var ids=new HashSet<string>();
        foreach(var w in index.works){
            if(!Regex.IsMatch(w.id,@"\A[a-f0-9]{32}\z")||w.width<1||w.height<1||w.width>2048||w.height>2048)throw new IOException("作品の形式が異なります");
            Allow(w.id+".jpg");Allow(w.id+".small.jpg");
            var map=Document<Publication.WebMap>(w.id+".json").layout;
            if(map.WorkId!=w.id)throw new IOException("作品IDが一致しません");
            foreach(var c in map.Cells){
                if(!Regex.IsMatch(c.MaterialId,@"\A[a-f0-9]{64}\z"))throw new IOException("不正な素材ID");
                string k=c.MaterialId+"-"+map.BackgroundRGB.ToString("X6")+"-"+(map.CropMode=="contain"?1:0);
                if(c.DetailId!=null&&Regex.IsMatch(c.DetailId,@"\A[a-f0-9]{64}\z"))ids.Add(c.DetailId+k.Substring(64));
                if(ids.Add(k)&&index.experiments)Allow(k+".jpg.png");
            }
            if(index.experiments)for(int x=0;x<w.width;x+=256)for(int y=0;y<w.height;y+=256)Allow(w.id+"-"+x/256+"-"+y/256+".jpg");
        }
        if(index.detail=="detail.json"){
            foreach(var pair in Document<Dictionary<string,List<Level>>>("detail.json")){
                if(!ids.Contains(pair.Key))throw new IOException("未使用の高精細素材");
                foreach(var l in pair.Value){
                    if(l.src!=pair.Key+"-"+l.px+".jpg")throw new IOException("目録が一致しません");
                    Allow(l.src);
                }
            }
        }
    }
    static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==172&&b[1]>=16&&b[1]<32||b[0]==192&&b[1]==168);
    }
    public static IEnumerable<UnicastIPAddressInformation> Interfaces(){
        return NetworkInterface.GetAllNetworkInterfaces().Where(a=>a.OperationalStatus==OperationalStatus.Up&&
          (a.NetworkInterfaceType==NetworkInterfaceType.Wireless80211||a.NetworkInterfaceType==NetworkInterfaceType.Ethernet))
          .SelectMany(a=>a.GetIPProperties().UnicastAddresses).Where(u=>Private(u.Address)&&u.IPv4Mask!=null);
    }
    bool Peer(IPAddress ip){
        if(IPAddress.IsLoopback(address))return IPAddress.IsLoopback(ip);
        if(!Private(ip))return false;
        var a=address.GetAddressBytes();var b=ip.GetAddressBytes();var m=mask.GetAddressBytes();
        for(int i=0;i<4;i++)if((a[i]&m[i])!=(b[i]&m[i]))return false;
        return true;
    }
    public void Start(UnicastIPAddressInformation lan){
        address=lan==null?IPAddress.Loopback:lan.Address;
        if(lan!=null){if(!Private(address))throw new IOException("LANアドレスを選択してください");mask=lan.IPv4Mask;}
        try{listener=new TcpListener(address,18434);listener.Start(8);}catch(SocketException){listener=new TcpListener(address,0);listener.Start(8);}
        host=listener.LocalEndpoint.ToString();Url="http://"+host+"/"+key+"/";
        var thread=new Thread(Listen){IsBackground=true};thread.Start();
    }
    void Listen(){
        while(!closing){
            try{
                using(var client=listener.AcceptTcpClient()){
                    if(!Peer(((IPEndPoint)client.Client.RemoteEndPoint).Address))continue;
                    client.ReceiveTimeout=2000;client.SendTimeout=3500;
                    using(var stream=client.GetStream()){
                        var buf=new byte[8192];int n=0;
                        while(n<buf.Length&&!closing){
                            int b=stream.ReadByte();if(b<0)break;buf[n++]=(byte)b;
                            if(n>=4&&buf[n-4]==13&&buf[n-3]==10&&buf[n-2]==13&&b==10)break;
                        }
                        var lines=Encoding.ASCII.GetString(buf,0,n).Split(new[]{"\r\n"},StringSplitOptions.None);
                        var match=Regex.Match(lines[0],@"\A(?:GET|HEAD) /"+key+@"/([a-zA-Z0-9._-]*) HTTP/1\.[01]\z");
                        string name=match.Groups[1].Value;
                        if(name=="")name="index.html";
                        byte[] body=null;string mime="text/plain";
                        if(match.Success&&lines.Count(s=>s.StartsWith("Host:",StringComparison.OrdinalIgnoreCase))==1&&lines.Contains("Host: "+host,StringComparer.OrdinalIgnoreCase)&&files.ContainsKey(name)){
                            try{body=Read(name);mime=types[Path.GetExtension(name)];}catch(IOException){}
                        }
                        if(closing)return;
                        var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+(body==null?"404 Not Found":"200 OK")+"\r\nConnection: close\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nCache-Control: no-store\r\nContent-Security-Policy: default-src 'self'; img-src 'self' blob:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'\r\nContent-Type: "+mime+"\r\nContent-Length: "+(body==null?0:body.Length)+"\r\n\r\n");
                        stream.Write(head,0,head.Length);
                        if(body!=null&&!lines[0].StartsWith("HEAD ")){
                            stream.Write(body,0,body.Length);Interlocked.Increment(ref Requests);
                            Last="最終接続  "+DateTime.Now.ToString("HH:mm:ss")+"   "+((IPEndPoint)client.Client.RemoteEndPoint).Address;
                        }
                    }
                }
            }catch(Exception ex){if(!closing)Last="通信終了  "+ex.Message;}
        }
    }
    public static Bitmap Code(string url){
        using(var qr=new QRCodeGenerator())
        using(var data=qr.CreateQrCode(url,QRCodeGenerator.ECCLevel.M))
        using(var code=new QRCode(data))return code.GetGraphic(6);
    }
    public void Dispose(){closing=true;if(listener!=null)listener.Stop();}
}

partial class MainWindow {
    static void TestServer(string dir,string log){
        using(var server=new LocalViewer(dir)){
            server.Start(null);
            using(var qr=LocalViewer.Code(server.Url))if(qr.Width<100)throw new Exception("QR");
            File.WriteAllText(Path.Combine(dir,"private.json"),"test");
            using(var wc=new WebClient()){
                wc.Proxy=null;
                foreach(string name in new[]{"","manifest.json","viewer.js","camera.js","gpu.js","detail.json","style.css","lab.js"}){
                    if(wc.DownloadData(server.Url+name).Length==0)throw new Exception("空 "+name);
                }
                foreach(string url in new[]{server.Url+"private.json",server.Url+"checksums.json",server.Url+"../manifest.json",server.Url+"..%2Fcatalog.json",server.Url+"viewer.js?x"}){
                    try{wc.DownloadData(url);throw new Exception("範囲外 "+url);}
                    catch(WebException e){using(var r=(HttpWebResponse)e.Response)if(r==null||r.StatusCode!=HttpStatusCode.NotFound)throw;}
                }
            }
            File.AppendAllText(Path.Combine(log,"result.txt"),"\r\nLoopback 8 OK / 5 denied; QR generated");
        }
    }
    static async void OpenViewer(Form owner,string folder,bool lan){
        if(folder==null)using(var pick=new FolderBrowserDialog{Description="自分で作成したWeb出力フォルダを選択（manifest.json と checksums.json が必要です）"}){
            if(pick.ShowDialog(owner)!=DialogResult.OK)return;folder=pick.SelectedPath;
        }
        try{
            owner.Enabled=false;
            using(var server=await Task.Run(()=>new LocalViewer(folder)))
            using(var window=new Form{Text=lan?"LAN 閲覧  /  iPhone Safari":"PC 内で鑑賞",ClientSize=new Size(660,530),StartPosition=FormStartPosition.CenterParent,Font=owner.Font,BackColor=paper,ForeColor=ink})
            using(var timer=new System.Windows.Forms.Timer{Interval=500}){
                owner.Enabled=true;
                var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
                window.Controls.Add(panel);
                var items=lan?LocalViewer.Interfaces().ToArray():new UnicastIPAddressInformation[0];
                var combo=new ComboBox{Width=420,DropDownStyle=ComboBoxStyle.DropDownList,Visible=lan};
                foreach(var u in items)combo.Items.Add(u.Address.ToString());
                if(items.Length>0)combo.SelectedIndex=0;
                var label=LabelOf(lan?"信頼できる同じ Wi-Fi で、下のアドレスを選び LAN 閲覧を開始します。\r\nURLを知る同一サブネットの端末が閲覧可能です。終了時に閉じてください。":"この PC のブラウザのみで表示します。");
                var url=new TextBox{Width=584,ReadOnly=true};
                var code=new PictureBox{Size=new Size(215,215),SizeMode=PictureBoxSizeMode.Zoom,Visible=lan};
                var status=LabelOf(lan&&items.Length==0?"利用できるプライベートIPv4がありません":"未開始");
                var file=LabelOf(server.Count+" ファイル   "+folder);file.MaximumSize=new Size(570,60);
                var go=Btn(lan?"LAN 閲覧を開始":"ブラウザで開く",()=>{},true);
                go.Enabled=!lan||items.Length>0;
                go.Click+=(s,e)=>{
                    try{
                        if(server.Url==null)server.Start(lan?items[combo.SelectedIndex]:null);
                        url.Text=server.Url;
                        if(lan){go.Enabled=combo.Enabled=false;code.Image=LocalViewer.Code(server.Url);}
                        else System.Diagnostics.Process.Start(server.Url);
                        timer.Start();
                    }catch(Exception ex){MessageBox.Show(ex.Message);window.Close();}
                };
                panel.Controls.AddRange(new Control[]{label,file,combo,go,url,code,status,Btn(lan?"LAN 閲覧を終了":"終了",window.Close)});
                timer.Tick+=(s,e)=>status.Text=server.Last+"   応答 "+server.Requests+" 件";
                window.Shown+=(s,e)=>{if(!lan)go.PerformClick();};
                window.ShowDialog(owner);
                if(code.Image!=null)code.Image.Dispose();
            }
        }catch(Exception ex){MessageBox.Show("Web出力を確認してください。\r\n"+ex.Message);}
        finally{owner.Enabled=true;}
    }
}
