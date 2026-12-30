using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace MusicBeePlugin;

public partial class Plugin
{
    public sealed partial class KaraokeLyricsControl
    {
        private RemoteWindow remoteWindow;
        private void OpenRemote()
        {
            if(parentPanel!=null){RootView.OpenRemote();return;}
            if(controlStopped || IsDisposed)return;
            if(remoteWindow!=null && !remoteWindow.IsDisposed){remoteWindow.Activate();return;}
            var w=new RemoteWindow(this);
            remoteWindow=w;
            w.FormClosed+=delegate{if(remoteWindow==w)remoteWindow=null;};
            w.Show(FindForm());
        }
        private void StopRemote()
        {
            var current=remoteWindow;
            remoteWindow=null;
            if(current!=null && !current.IsDisposed)current.Close();
        }
        private sealed class RemoteWindow : Form
        {
            private readonly KaraokeLyricsControl view;
            private PhoneLink server;
            
            private Button qr;
            private Form qrWindow;
            private string image="",track;
            private Bitmap thumb;
            private static readonly Lazy<System.Reflection.Assembly> barcode=new Lazy<System.Reflection.Assembly>(()=>System.Reflection.Assembly.Load(Bundle("Qr.bin")));
            internal static Bitmap MakeQr(string payload){
                var generator=barcode.Value.GetType("QRCoder.QRCodeGenerator");
                var type=generator.GetNestedType("ECCLevel");
                using var qr=(IDisposable)generator.GetMethod("GenerateQrCode",new[]{typeof(byte[]),type}).Invoke(null,new object[]{Encoding.UTF8.GetBytes(payload),Enum.Parse(type,"M")});
                var rows=(List<System.Collections.BitArray>)qr.GetType().GetProperty("ModuleMatrix").GetValue(qr,null);
                var bmp=new Bitmap(rows.Count*8,rows.Count*8);
                using var g=Graphics.FromImage(bmp);g.Clear(Color.White);
                for(int y=0;y<rows.Count;y++)for(int x=0;x<rows.Count;x++)if(rows[y][x])g.FillRectangle(Brushes.Black,x*8,y*8,8,8);
                return bmp;
            }
            private void Scan(){
                var p=server?.Protocol;if(p==null)return;
                if(p.Code.Length==0&&!p.Invite())return;
                try{
                    qrWindow?.Close();var img=MakeQr(p.Origin+"#"+p.Code);
                    var f=qrWindow=Desk32("Scan to pair",img.Width,img.Height);
                    f.BackgroundImage=img;f.FormClosed+=delegate{img.Dispose();qrWindow=null;};f.Show(this);
                }catch{state.Text="QR unavailable. Use the address and one-time code above.";}
            }
            private void RunPhone(string command){
                if(command=="play"||command=="next"||command=="previous"){view.PlaybackAction(command);return;}
                if(command=="venue"){view.NextVenue();if(view.cinema!=null)view.cinema.stage=true;return;}
                if(command=="lighter"||command=="dimmer"){view.vision.Intensity=Math.Max(25,Math.Min(150,view.vision.Intensity+(command=="lighter"?15:-15)));return;}
                if(command.StartsWith("move/")){
                    var parts=command.Split('/');view.personalWindow?.Move33(int.Parse(parts[1]),int.Parse(parts[2]));return;
                }
                if(command.StartsWith("place/")){if(view.cinema!=null)view.cinema.stage=true;view.vision.Place=int.Parse(command.Substring(6));return;}
                if(command=="world"||command.StartsWith("scene/")){
                    var style=view.LiveStyle.Copy();style.Scene=command=="world"?style.Kind(view.artist)%32+1:int.Parse(command.Substring(6));if(style.Scene==6)style.Scene++;
                    style.Colour=0;view.selectedStyle=style;view.DropWorlds();view.Invalidate();return;
                }
                if(command=="softer"||command=="louder"){
                    var hostApi=view.api;
                    if(view.singingVolume!=null||view.personalSleep!=null||hostApi.Player_GetVolume==IntPtr.Zero||hostApi.Player_SetVolume==IntPtr.Zero)return;
                    try{
                        float current=HostApiDelegates.Get<SingingGetVolumeDelegate>(hostApi.Player_GetVolume)();
                        if(current>=0&&current<=1)HostApiDelegates.Get<SingingSetVolumeDelegate>(hostApi.Player_SetVolume)(Math.Min(1,Math.Max(0,current+(command=="softer"?-.04f:.04f))));
                    }catch{}return;
                }
                if(command=="mix")view.OpenPersonalStudio();
                view.personalWindow?.PhoneMix(command);
            }
            private readonly ComboBox network;
            private readonly Button refresh,toggle;
            private readonly Label state,code,where;
            private readonly CheckBox consent;
            private readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer{Interval=450};
            private readonly Font prominent, mono;
            private readonly Color ink=Color.FromArgb(16,11,28),panel=Color.FromArgb(42,32,64),
                paper=Color.FromArgb(248,243,255),lilac=Color.FromArgb(208,182,253),gold=Color.FromArgb(255,215,147);
            private readonly float scale;
            private long checkedAt;
            private int U(int n)=>(int)Math.Round(n*scale);
            private T Place<T>(T c,int x,int y,int w,int h) where T : Control
            {
                c.Bounds=new Rectangle(U(x),U(y),U(w),U(h));
                Controls.Add(c);
                return c;
            }
            private Label Caption(string s,int x,int y,int w,int h,Color tone,Font face=null)
                =>Place(new Label{Text=s,UseMnemonic=false,Font=face??Font,ForeColor=tone,
                    AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
            private Button ActionAt(string s,int x,int y,int w,Action action,bool bright=false)
            {
                var b=Place(new Button{Text=s,BackColor=bright?lilac:panel,ForeColor=bright?ink:paper,
                    FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,w,37);
                b.FlatAppearance.BorderSize=0;
                b.Click+=(o,e)=>action();
                return b;
            }
            internal RemoteWindow(KaraokeLyricsControl owner)
            {
                view=owner;
                Text="Phone remote  ·  Shadow Garden";
                BackColor=ink;ForeColor=paper;
                ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;
                AutoScaleMode=AutoScaleMode.None;
                using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
                Font=new Font("Segoe UI",10f);
                prominent=new Font("Segoe UI Semibold",17f);
                mono=new Font("Consolas",16f,FontStyle.Bold);
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
                AutoScroll=true;AutoScrollMinSize=new Size(U(660),U(483));
                var screen=Screen.FromControl(owner).WorkingArea;
                ClientSize=new Size(Math.Min(U(660),Math.Max(260,screen.Width-40)),Math.Min(U(483),Math.Max(240,screen.Height-60)));
                Caption("S H A D O W   G A R D E N      /      P H O N E",22,12,616,26,gold);
                Caption("Use your phone as a remote",21,40,617,39,paper,prominent);
                Caption("Only use a trusted private network. Plain HTTP exposes the code, artwork, song, lyrics, mix preview and controls to this network. Anyone who intercepts them may control playback.",22,80,612,66,lilac);
                network=Place(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Local network",
                    FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=paper},22,167,454,36);
                refresh=ActionAt("Refresh",490,160,147,FindNetworks);
                consent=Place(new CheckBox{Text="Allow paired phones to see lyrics, score and mix, and control playback and lighting.",
                    ForeColor=paper},22,204,615,33);
                consent.CheckedChanged+=(s,e)=>UpdateControls();
                network.SelectedIndexChanged+=(s,e)=>UpdateControls();
                where=Caption("Start to get the address and one-time code.",22,251,616,30,lilac);
                code=Caption("OFFLINE",22,283,616,44,paper,mono);
                state=Caption("",22,329,613,65,gold);
                toggle=ActionAt("Start remote",22,418,186,Toggle,true);
                qr=ActionAt("Show QR",240,418,190,Scan);qr.Enabled=false;
                ActionAt("Close",495,418,141,Close);
                KeyPreview=true;
                KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();}};
                pulse.Tick+=(s,e)=>RefreshSession();
                FindNetworks();
            }
            private void FindNetworks()
            {
                if(server!=null)return;
                network.Items.Clear();
                foreach(var item in PhoneAddress.Available())network.Items.Add(item);
                if(network.Items.Count>0)network.SelectedIndex=0;
                consent.Checked=false;UpdateControls();
                state.Text=network.Items.Count>0?"Connect both devices to the same private network. Closing this window ends the session. Each session lasts up to 30 minutes.":
                    "No supported private IPv4 address found. Connect to a private Wi-Fi or Ethernet network and refresh.";
            }
            private void UpdateControls()
            {
                bool active=server!=null;
                refresh.Enabled=network.Enabled=consent.Enabled=!active;
                toggle.Enabled=active || (network.SelectedIndex>=0 && consent.Checked);
                toggle.Text=active?"Stop remote":"Start remote";
                toggle.BackColor=active?gold:lilac;
            }
            private void Toggle()
            {
                if(server!=null){StopLink("Remote stopped. The code and phone session have expired.");return;}
                if(!consent.Checked || !(network.SelectedItem is PhoneAddress selected) || view.controlStopped || view.IsDisposed)return;
                if(!selected.Present()){FindNetworks();return;}
                try
                {
                    var link=new PhoneLink(selected);
                    server=link;
                    link.Open();
                    checkedAt=0;
                    where.Text="Open  "+link.Protocol.Origin+"  on your phone, then enter";
                    pulse.Start();UpdateControls();RefreshSession();
                }
                catch
                {
                    StopLink("Windows couldn’t start the local remote. Check the network or use a different adapter.");
                }
            }
            private void RefreshSession()
            {
                var link=server;
                if(link==null)return;
                try
                {
                    var protocol=link.Protocol;
                    if(view.controlStopped || view.IsDisposed || !link.Running || protocol.Done)
                    {StopLink("Session ended. Each session expires after 30 minutes or five failed pairing attempts.");return;}
                    if(protocol.Milliseconds-checkedAt>=3000)
                    {
                        checkedAt=protocol.Milliseconds;
                        if(!link.Network.Present()){StopLink("The selected network changed. Refresh and start a new session.");return;}
                    }
                    // Dequeue only the fixed player actions, exclusively on MusicBee's UI thread.
                    string command=protocol.TakeCommand();
                    if(command!=null && server==link && link.Running && !protocol.Done)RunPhone(command);
                    var doc=view.document;
                    int now=view.ReadPosition();
                    int row=doc?.IsSynced==true && !view.memoryMode?view.FindActiveLine(now):-1;
                    string lyric="";
                    if(row>=0 && row<doc.Lines.Count)
                    {
                        var current=doc.Lines[row];
                        if(SignatureLayout.IsSeekable(doc,current) && now>=current.StartMs && now<current.EndMs)lyric=current.Text;
                    }
                    if(protocol.Count>0){
                        var titles=view.personalWindow?.Titles33()??new string[0];
                        protocol.Party(titles,WorldNames,Tour,view.DirectorPulse(view.AudioPosition()),view.AudioPosition(),view.heat33.Count==0?-1:Math.Max(0,100-Math.Abs(view.heat33.Last())/2),view.vision.Place);
                        
                        if(thumb!=view.albumArtwork||track!=view.trackIdentity){image=view.SleeveUrl(200);thumb=view.albumArtwork;track=view.trackIdentity;}
                        string Adjacent(int i)=>!view.memoryMode&&doc?.IsSynced==true&&i>=0&&i<doc.Lines.Count&&SignatureLayout.IsSeekable(doc,doc.Lines[i])?doc.Lines[i].Text:"";
                        protocol.Details(image,Adjacent(row-1),Adjacent(row+1),WorldNames[view.LiveStyle.Kind(view.artist)],view.personalWindow?.QueuePreview()??"");
                    }
                    protocol.Publish(view.title,view.artist,lyric,view.IsPlaybackActive());
                    var left=TimeSpan.FromMilliseconds(Math.Max(0,PhoneProtocol.Lifetime-protocol.Milliseconds));
                    string countdown=((int)left.TotalMinutes).ToString("00")+"m "+left.Seconds.ToString("00")+"s remaining.";
                    string pairing=protocol.Code;
                    qr.Enabled=protocol.Count<4;
                    if(pairing.Length==0)qrWindow?.Close();
                    qr.Text=pairing.Length==0?"Invite phone":"Show QR";
                    if(pairing.Length>0)
                    {
                        code.Text=string.Join("  ",Enumerable.Range(0,5).Select(i=>pairing.Substring(i*5,5)));
                        state.Text="One use per code. Up to four phones get full controls. "+countdown;
                    }
                    else
                    {
                        where.Text=protocol.Count+" / 4 phones connected";
                        code.Text="PAIRED";
                        state.Text=countdown+" Invite only trusted guests. Everyone gets full control.";
                    }
                }
                catch{StopLink("The network session stopped. Refresh to try again.");}
            }
            private void StopLink(string message)
            {
                pulse.Stop();
                var link=server;server=null;
                link?.Dispose();
                qrWindow?.Close();qr.Enabled=false;thumb=null;track=null;image="";where.Text="No active connection.";code.Text="OFFLINE";state.Text=message;
                consent.Checked=false;UpdateControls();
            }
            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                StopLink("Remote closed.");base.OnFormClosed(e);
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing)
                {
                    pulse.Dispose();server?.Dispose();server=null;
                    prominent?.Dispose();mono?.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}

// No discovery packets or interface-wide binding. The user chooses one address.
internal sealed class PhoneAddress
{
    internal readonly IPAddress Address,Mask;
    private readonly string adapter,label;
    internal PhoneAddress(IPAddress address,IPAddress mask,string id,string name)
    {Address=address;Mask=mask;adapter=id;label=name;}
    public override string ToString()=>label+"    /    "+Address;
    internal static bool Private(IPAddress ip)
    {
        if(ip==null || ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        var b=ip.GetAddressBytes();
        return b[0]==10 || b[0]==192 && b[1]==168 || b[0]==172 && b[1]>=16 && b[1]<=31;
    }
    internal bool Allows(IPAddress ip)
    {
        if(!Private(ip) || !Private(Address) || Mask==null || Mask.AddressFamily!=AddressFamily.InterNetwork)return false;
        var a=Address.GetAddressBytes();var b=ip.GetAddressBytes();var mask=Mask.GetAddressBytes();
        if(mask[0]!=255)return false;
        for(int i=0;i<4;i++) if((a[i]&mask[i])!=(b[i]&mask[i]))return false;
        return true;
    }
    internal static List<PhoneAddress> Available()
    {
        var list=new List<PhoneAddress>();
        try
        {
            foreach(var item in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(item.OperationalStatus!=OperationalStatus.Up || (item.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211 &&
                    item.NetworkInterfaceType!=NetworkInterfaceType.Ethernet && item.NetworkInterfaceType!=NetworkInterfaceType.GigabitEthernet))continue;
                try
                {
                    var p=item.GetIPProperties();
                    if(!p.GatewayAddresses.Any(g=>Private(g.Address)))continue;
                    foreach(var local in p.UnicastAddresses)
                        if(Private(local.Address) && local.IPv4Mask!=null)
                        {
                            var option=new PhoneAddress(local.Address,local.IPv4Mask,item.Id,item.Name);
                            if(option.Allows(local.Address))list.Add(option);
                        }
                }
                catch{}
            }
        }catch{}
        return list;
    }
    internal bool Present()=>Available().Any(item=>item.adapter==adapter && item.Address.Equals(Address) && item.Mask.Equals(Mask));
}

internal sealed class PhoneLink : IDisposable
{
    internal readonly PhoneAddress Network;
    internal PhoneProtocol Protocol {get;private set;}
    private readonly object gate=new object();
    private readonly HashSet<TcpClient> live=new HashSet<TcpClient>();
    private TcpListener listener;
    private System.Threading.Timer expiry;
    private volatile bool stopped;
    internal bool Running=>!stopped;
    internal PhoneLink(PhoneAddress network){Network=network;}
    internal void Open()
    {
        if(stopped || listener!=null || !Network.Present())throw new InvalidOperationException();
        listener=new TcpListener(Network.Address,0){ExclusiveAddressUse=true};
        listener.Start(6);
        Protocol=new PhoneProtocol(Network,((IPEndPoint)listener.LocalEndpoint).Port);
        expiry=new System.Threading.Timer(_=>Dispose(),null,PhoneProtocol.Lifetime,Timeout.Infinite);
        new Thread(Accept){IsBackground=true,Name="Shadow Garden paired phone"}.Start();
    }
    private void Accept()
    {
        try
        {
            while(!stopped && !Protocol.Done)
            {
                var client=listener.AcceptTcpClient();
                lock(gate)
                {
                    if(stopped || live.Count>=4 || !Network.Allows(((IPEndPoint)client.Client.RemoteEndPoint).Address))
                    {client.Close();continue;}
                    live.Add(client);
                }
                ThreadPool.QueueUserWorkItem(Serve,client);
            }
        }
        catch{}
        finally{Dispose();}
    }
    private void Serve(object state)
    {
        var client=(TcpClient)state;
        try
        {
            using var timeout=new System.Threading.Timer(_=>{try{client.Close();}catch{}},null,5000,Timeout.Infinite);
            client.ReceiveTimeout=client.SendTimeout=3000;
            var peer=((IPEndPoint)client.Client.RemoteEndPoint).Address;
            using var stream=client.GetStream();
            var request=PhoneRequest.Read(stream);
            if(request==null || stopped)return;
            var response=Protocol.Answer(peer,request);
            if(stopped)return;
            stream.Write(response,0,response.Length);
        }
        catch{}
        finally
        {
            lock(gate)live.Remove(client);
            client.Close();
            if(Protocol.Done)Dispose();
        }
    }
    public void Dispose()
    {
        lock(gate)
        {
            if(stopped)return;
            stopped=true;
            Protocol?.End();
            expiry?.Dispose();
            try{listener?.Stop();}catch{}
            foreach(var client in live)try{client.Close();}catch{}
            live.Clear();
        }
    }
}

internal sealed class PhoneRequest
{
    internal readonly Dictionary<string,string> Headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    internal string Method,Route,Body;
    internal string Get(string name)=>Headers.TryGetValue(name,out var value)?value:"";
    internal static PhoneRequest Read(Stream stream)
    {
        // Read a single bounded request. No files, query strings, cookies, uploads or redirects.
        var block=new StringBuilder();
        int marker=0;
        while(block.Length<8192 && marker!=4)
        {
            int c=stream.ReadByte();
            if(c<0 || c>126 || (c<32 && c!=13 && c!=10 && c!=9))return null;
            block.Append((char)c);
            marker=c=="\r\n\r\n"[marker]?marker+1:c==13?1:0;
        }
        if(marker!=4)return null;
        string[] lines=block.ToString().Split(new[]{"\r\n"},StringSplitOptions.None);
        string[] start=lines[0].Split(' ');
        if(start.Length!=3 || (start[0]!="POST" && start[0]!="GET") || start[2]!="HTTP/1.1")return null;
        var r=new PhoneRequest{Method=start[0],Route=start[1]};
        for(int i=1;i<lines.Length-2;i++)
        {
            int split=lines[i].IndexOf(':');
            if(split<=0)return null;
            string key=lines[i].Substring(0,split);
            if(key.Any(c=>!char.IsLetterOrDigit(c) && c!='-') || r.Headers.ContainsKey(key))return null;
            r.Headers.Add(key,lines[i].Substring(split+1).Trim());
        }
        int length=0;
        if(r.Headers.ContainsKey("Transfer-Encoding") || r.Headers.ContainsKey("Expect") ||
            (r.Headers.ContainsKey("Content-Length") && (!int.TryParse(r.Get("Content-Length"),out length) || length<0 || length>72)))return null;
        var body=new StringBuilder();
        for(int i=0;i<length;i++)
        {
            int value=stream.ReadByte();
            if(value<32 || value>126)return null;
            body.Append((char)value);
        }
        r.Body=body.ToString();
        return r;
    }
}

internal sealed class PhoneProtocol
{
    internal const int Lifetime=30*60*1000;
    private readonly object gate=new object();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly PhoneAddress network;
    private readonly string host;
    internal readonly string Origin;
    private readonly DateTime deadline=DateTime.UtcNow.AddMilliseconds(Lifetime);
    private string pairing=RandomKey(),session="",state="{}",queued;
    private int failures;
    private long lastPress=-500;
    private IPAddress phone;
    private readonly Dictionary<string,IPAddress> guests=new Dictionary<string,IPAddress>();
    private readonly Dictionary<string,int> ballots=new Dictionary<string,int>();
    private string[] choices=new string[0];
    private object party;
    internal int Count{get{lock(gate)return guests.Count;}}
    internal bool Invite(){
        lock(gate){if(Done||guests.Count==0||guests.Count>=4||pairing!="")return false;pairing=RandomKey();return true;}
    }
    internal void Party(string[] titles,string[] worlds,string[] venues,double pulse,int position,int score,int place){
        lock(gate){
            if(Done||guests.Count==0)return;
            if(!choices.SequenceEqual(titles)){choices=titles;ballots.Clear();}
            var votes=Enumerable.Range(0,titles.Length).Select(i=>ballots.Values.Count(b=>b==i)).ToArray();
            party=new{titles,worlds,venues,pulse,position,score,place,votes,count=guests.Count};
        }
    }
    private bool ended;
    internal long Milliseconds=>clock.ElapsedMilliseconds;
    internal bool Done{get{lock(gate)return ended || Milliseconds>=Lifetime || DateTime.UtcNow>=deadline;}}
    internal string Code{get{lock(gate)return Done?"":pairing;}}
    public PhoneProtocol(PhoneAddress address,int port)
    {network=address;host=address.Address+":"+port;Origin="http://"+host;}
    private static string RandomKey()
    {
        const string alphabet="ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        byte[] bytes=new byte[25];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
        var result=new StringBuilder();
        foreach(byte b in bytes)result.Append(alphabet[b&31]);
        return result.ToString();
    }
    private static bool Matches(string value,string expected)
    {
        if(expected.Length!=25 || value.Length!=25)return false;
        int different=0;
        for(int i=0;i<25;i++)different|=value[i]^expected[i];
        return different==0;
    }
    internal void End()
    {
        lock(gate){ended=true;phone=null;guests.Clear();ballots.Clear();details=party=null;choices=new string[0];pairing=session="";state="{}";queued=null;}
    }
    private object details;
    internal void Details(string image,string previous,string next,string theme,string mix){
        string Short(string value)=>value==null?"":value.Substring(0,Math.Min(value.Length,512));
        lock(gate){if(!Done && guests.Count>0)details=new{party,image,previous=Short(previous),next=Short(next),theme,mix=Short(mix)};}
    }
    internal void Publish(string title,string artist,string lyric,bool playing)
    {
        string Cap(string s)=>string.IsNullOrEmpty(s)?"":s.Length<=512?s:s.Substring(0,512);
        lock(gate)
        {
            if(Done)return;
            var json=new JavaScriptSerializer();
            state=details==null?json.Serialize(new {title=Cap(title),artist=Cap(artist),lyric=Cap(lyric),playing}):json.Serialize(new {title=Cap(title),artist=Cap(artist),lyric=Cap(lyric),playing,details});
        }
    }
    internal string TakeCommand()
    {
        lock(gate)
        {
            string action=queued;queued=null;
            return Done?null:action;
        }
    }
    private static byte[] Response(int status,string data,bool page=false)
    {
        string mime=page?"text/html":"application/json";
        string head="HTTP/1.1 "+status+(status==200?" OK":" Declined")+"\r\nConnection: close\r\nCache-Control: no-store\r\n"+
            "Pragma: no-cache\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\n"+
            "Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src data:; connect-src 'self'; form-action 'none'; frame-ancestors 'none'; base-uri 'none'\r\n"+
            "Content-Type: "+mime+"; charset=utf-8\r\nContent-Length: "+Encoding.UTF8.GetByteCount(data)+"\r\n\r\n";
        return Encoding.UTF8.GetBytes(head+data);
    }
    internal byte[] Answer(IPAddress peer,PhoneRequest r)
    {
        lock(gate)
        {
            if(Done)return Response(410,"{}");
            if(!network.Allows(peer) || !string.Equals(r.Get("Host"),host,StringComparison.Ordinal))return Response(403,"{}");
            if(r.Method=="GET" && r.Route=="/" && r.Body.Length==0)return Response(200,Page,true);
            if(r.Method!="POST" || r.Get("Origin")!=Origin || r.Get("X-Shadow")!="remote")return Response(403,"{}");
            if(r.Route=="/pair")
            {
                if(pairing==""||guests.Count>=4)return Response(409,"{}");
                if(!Matches(r.Body,pairing))
                {
                    if(++failures>=5){End();return Response(410,"{}");}
                    return Response(403,"{}");
                }
                pairing="";phone=peer;session=RandomKey();guests.Add(session,phone);
                return Response(200,"{\"key\":\""+session+"\"}");
            }
            string guest=guests.Keys.FirstOrDefault(k=>Matches(r.Get("X-Shadow-Key"),k));
            if(guest==null || !peer.Equals(guests[guest]) || r.Body.Length>0)
                return Response(403,"{}");
            if(r.Route=="/status")return Response(200,state);
            var fields=r.Route.Split('/');
            bool Number(int field,int limit)=>fields.Length>field&&fields[field].Length<=2&&fields[field].All(c=>c>='0'&&c<='9')&&int.TryParse(fields[field],out var x)&&x>=0&&x<limit;
            if(fields.Length==3&&fields[1]=="vote"&&Number(2,choices.Length)){
                ballots[guest]=int.Parse(fields[2]);return Response(200,"{}");
            }
            bool valid=fields.Length==4&&fields[1]=="move"&&Number(2,choices.Length)&&Number(3,choices.Length)
                ||fields.Length==3&&(fields[1]=="place"&&Number(2,9)||fields[1]=="scene"&&Number(2,33));
            if(!valid && r.Route!="/play" && r.Route!="/previous" && r.Route!="/next" && !new[]{"/louder","/softer","/mix","/rotate","/skipmix","/append","/world","/venue","/lighter","/dimmer"}.Contains(r.Route))return Response(404,"{}");
            if(queued!=null || Milliseconds-lastPress<340)return Response(429,"{}");
            queued=r.Route.Substring(1);lastPress=Milliseconds;
            return Response(200,"{}");
        }
    }

    // Fully local, no external fonts or assets. The session secret lives in the
    // current tab only. Metadata is inserted as text, never HTML.
    private const string Page=@"<!doctype html>
<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'>
<title>Shadow Garden · Remote</title>
<style>
*{box-sizing:border-box}body{margin:0;min-height:100vh;background:radial-gradient(circle at 86% 8%,#42285d,transparent 41%),radial-gradient(circle at 3% 88%,#282048,transparent 42%),#0c0917;color:#f9f2ff;font:16px/1.45 system-ui,sans-serif}
main{max-width:490px;margin:auto;padding:32px 22px 40px;text-align:center}header{display:flex;align-items:center;justify-content:space-between;text-transform:uppercase;letter-spacing:.24em;font-size:.7rem;font-weight:700;color:#d4b4fa}header span{color:#ffdb99}
.orbit{margin:48px auto 32px;width:105px;height:105px;position:relative;border-radius:50%;background:#0d0819;box-shadow:0 0 0 2px #d8b2ff,0 0 25px #a673ff,0 0 75px #925ad8,inset -8px 9px 18px #44236a}
.orbit:before{content:'';position:absolute;inset:25px -32px;transform:rotate(-24deg);border-radius:50%;border:1px solid #cfadff85}
.orbit:after{content:'';position:absolute;right:6px;top:10px;width:13px;height:13px;box-shadow:0 0 15px #ffce8a;background:#ffe4ad;border-radius:50%}
h1{font-size:1.85rem;line-height:1.12;margin:0;overflow-wrap:anywhere;letter-spacing:-.035em}p{color:#cab9e3;margin:12px 0 24px;overflow-wrap:anywhere}
label{display:block;text-align:left;font-size:.82rem;color:#ffdb99;margin:14px 0 6px}
input,button{width:100%;border-radius:17px;padding:16px;border:1px solid #ffffff2d;font:600 1rem system-ui,sans-serif;background:#312645;color:white}
input{background:#100e1d;font:1rem monospace;text-transform:uppercase;margin-bottom:12px}
button{touch-action:manipulation;cursor:pointer}button:active{transform:scale(.97)}button.primary{background:#e5d2ff;color:#140b20}
#lyric{min-height:115px;background:#ffffff08;padding:19px 13px;border-radius:22px;font-weight:600;font-size:1.28rem;color:#ffe2af;display:grid;place-items:center}
.controls{display:grid;grid-template-columns:1fr 1fr 1fr;gap:9px}.controls button{padding:15px 2px}#notice{font-size:.84rem;margin-top:24px}
select{background:#29193d;border:none;color:white;border-radius:12px;padding:12px;margin:12px 0;max-width:47%}
#requests button{font-size:.85rem;margin:5px 3px;padding:10px}#requests div{border-top:1px solid #ffffff22;padding:13px 0}#sleeve{width:112px;border-radius:14px;box-shadow:0 14px 48px #6d3b9a66}#before,#after{min-height:1.4em;opacity:.7}#queue{white-space:pre-line;font-size:.9rem;line-height:1.65}.controls{margin-top:10px}body.sing main{max-width:96vw}body.sing #lyric{font-size:clamp(28px,5vw,70px)}body.sing #sleeve,body.sing h1,body.sing #mixes,body.sing header{display:none}
[hidden]{display:none!important}
</style></head><body><main>
<header>Shadow Garden <span>Remote</span></header><div class='orbit'></div>
<section id='pair'><h1>Pair your phone</h1>
<p>Use the code shown in the MusicBee remote window. Keep this tab open while you listen.</p>
<label for='code'>One-time code</label><input id='code' maxlength='50' autocomplete='off' autocorrect='off' autocapitalize='characters' spellcheck='false'>
<button class='primary' id='connect'>Pair with MusicBee</button>
</section>
<section id='deck' hidden><img id='sleeve' alt=''><h1 id='title'>Now playing</h1><p id='artist'></p><p id='before'></p><p id='lyric'></p><p id='after'></p>
<div class='controls'><button id='previous'>Previous</button><button class='primary' id='play'>Play</button><button id='next'>Next</button></div>
<div class='controls'><button id='softer'>Vol −</button><button id='full'>Karaoke</button><button id='louder'>Vol +</button></div>
<div id='mixes'><canvas style='width:100%;height:48px' id='viz' width='490' height='54'></canvas>
<p id='coach'></p><div class='controls'><button id='dimmer'>Light −</button><button id='venue'>Venue</button><button id='lighter'>Light +</button></div>
<select aria-label='Venue' id='place'></select> <select aria-label='Artist world' id='scene'></select>
<button id='glow'>Audience light</button><button id='world'>Next world</button><p id='queue'></p><div id='requests'></div>
<div class='controls'><button id='mix'>New mix</button><button id='rotate'>Move first ↓</button><button id='skipmix'>Drop first</button></div>
<button id='append'>Add mix to Now Playing</button></div></section>
<p id='notice' role='status'>Plain HTTP · Trusted private networks only</p></main>
<script>
'use strict';
const by=id=>document.getElementById(id);
let key='',busy=false,closed=false,sending=false;
let glow=false,signature='',last=0,strength=0,beatAt=0;
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
async function tap(path){if(!key||sending||closed)return;sending=true;try{await request(path);setTimeout(update,510)}catch{end()}finally{sending=false}}
by('glow').onclick=()=>{glow=!glow;by('glow').textContent=glow?'Light on · tap to stop':'Audience light';if(!glow)document.body.style.background=''};
function pulse33(t){
 if(closed)return;
 requestAnimationFrame(pulse33);if(t-last<50||!key)return;last=t;
 let c=by('viz').getContext('2d'),v=reduced?.33:strength*.68+.17*(1+Math.sin((t-beatAt)*.005));
 c.clearRect(0,0,490,54);for(let i=0;i<49;i++){let h=4+v*(31+17*Math.cos(i*.58+(reduced?0:t*.004)));c.fillStyle='hsl('+(254+i*1.25)+' 86% 77%)';c.fillRect(i*10,27-h/2,6,h)}
 if(glow)document.body.style.background='hsl(266 61% '+(12+13*v)+'%)'
}
requestAnimationFrame(pulse33);
function renderParty(p){
 if(!p)return;
 strength=p.pulse;beatAt=performance.now()-p.position;
 by('coach').textContent=p.count+' connected'+(p.score>=0?' · Last coach pitch '+p.score+'%':'');
 for(let id of ['place','scene']){
    let a=by(id);if(!a.options.length){(id==='place'?p.venues:p.worlds).forEach((v,i)=>{if(id!=='scene'||i!==6)a.add(new Option(v,i))});a.onchange=()=>tap(id+'/'+a.value)}
 }
 const stamp=JSON.stringify([p.titles,p.votes]);if(signature===stamp)return;signature=stamp;
 const list=by('requests');list.replaceChildren();
 p.titles.forEach((name,i)=>{
   let row=document.createElement('div');row.textContent=name;row.appendChild(document.createElement('br'));
   function add(text,path){let b=document.createElement('button');b.textContent=text;b.onclick=()=>tap(path);row.appendChild(b)}
   add('Request · '+p.votes[i],'vote/'+i);if(i)add('↑','move/'+i+'/'+(i-1));if(i<p.titles.length-1)add('↓','move/'+i+'/'+(i+1));if(i)add('First','move/'+i+'/0');list.appendChild(row)
 });
}
function tell(text){by('notice').textContent=text;}
function end(){
  closed=true;key='';document.body.style.background='';by('code').value='';by('deck').hidden=true;by('pair').hidden=false;
  by('connect').disabled=true;for(const id of ['title','artist','lyric'])by(id).textContent='';
  tell('Remote unavailable. Start a new session in Shadow Garden.');
}
async function request(path,body=''){
  const headers={'X-Shadow':'remote','Content-Type':'text/plain'};
  if(key)headers['X-Shadow-Key']=key;
  const res=await fetch('/'+path,{method:'POST',headers,body,cache:'no-store',credentials:'omit',redirect:'error',mode:'same-origin'});
  if(res.status===429){tell('Please wait a moment.');return null;}
  if(res.status===403 && path==='pair'){tell('Check your code. Five incorrect attempts end the session.');return null;}
  if(!res.ok)throw Error();
  return await res.json();
}
async function update(){
  if(!key||closed||busy)return;
  busy=true;
  try{
    const data=await request('status');
    if(!data||closed)return;
    by('title').textContent=data.title||'Now playing';by('artist').textContent=data.artist;
    let d=data.details||{};renderParty(d.party);
    if(d.image && by('sleeve').getAttribute('src')!==d.image)by('sleeve').src=d.image;
    by('before').textContent=d.previous||'';by('after').textContent=d.next||'';
    by('queue').textContent=d.mix?'One vote each · reorder resets votes':'Preview a mix before adding it';
    by('world').textContent='Change world · '+(d.theme||'Auto');
    if(data.lyric!==by('lyric').textContent && data.lyric && !matchMedia('(prefers-reduced-motion: reduce)').matches)by('lyric').animate?.([{opacity:.2,transform:'translateY(14px)'},{opacity:1,transform:'none'}],250);
    by('lyric').textContent=data.lyric||'Waiting for synced lyrics';
    by('play').textContent=data.playing?'Pause':'Play';tell('Paired · Local session');
  }catch{end();}finally{busy=false;}
}
by('connect').onclick=async()=>{
  if(closed)return;
  const code=by('code').value.toUpperCase().replace(/[\s-]/g,'');
  if(!/^[A-HJ-NP-Z2-9]{25}$/.test(code)){tell('Enter all 25 letters and digits from the computer.');return;}
  by('connect').disabled=true;
  try{
    const data=await request('pair',code);
    if(!data)return;
    key=data.key;by('code').value='';by('pair').hidden=true;by('deck').hidden=false;
    await update();setInterval(update,540);
  }catch{end();}finally{if(!closed)by('connect').disabled=false;}
};
by('code').onkeydown=e=>{if(e.key==='Enter'&&!by('connect').disabled)by('connect').click();};
if(location.hash.length===26){by('code').value=location.hash.slice(1);history.replaceState(null,'',location.pathname)}
by('full').onclick=async()=>{let on=document.body.classList.toggle('sing');by('full').textContent=on?'Exit':'Karaoke';try{if(on)await document.documentElement.requestFullscreen();else if(document.fullscreenElement)await document.exitFullscreen()}catch{}};
for(const id of ['play','previous','next','louder','softer','mix','rotate','skipmix','append','world','venue','lighter','dimmer'])by(id).onclick=async()=>{
  if(!key||sending||closed)return;
  if(id==='append'&&!confirm('Add the entire preview to MusicBee Now Playing?'))return;
  sending=true;try{await request(id);setTimeout(update,500);}catch{end();}finally{sending=false;}
};
</script></body></html>";
}

