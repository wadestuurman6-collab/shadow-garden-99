using System;
using System.Reflection;
using System.Text;
using System.IO;
using System.Net;
using System.Linq;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using MusicBeePlugin;

// Protocol simulation only. No sockets, adapters, media or live controls are opened.
static class RemoteChecks
{
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    private static readonly Type address=typeof(Plugin).Assembly.GetType("MusicBeePlugin.PhoneAddress");
    private static readonly Type protocol=typeof(Plugin).Assembly.GetType("MusicBeePlugin.PhoneProtocol");
    private static readonly Type request=typeof(Plugin).Assembly.GetType("MusicBeePlugin.PhoneRequest");
    private const string host="192.168.51.7:49160",origin="http://"+host;
    private static readonly IPAddress pc=IPAddress.Parse("192.168.51.7"),phone=IPAddress.Parse("192.168.51.11");
    private static object Create(Type type,params object[] args)=>Activator.CreateInstance(type,All,null,args,null);
    private static object Get(object o,string name)=>o.GetType().GetProperty(name,All).GetValue(o);
    private static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,All).Invoke(o,args);
    private static object Parse(string message)
    {
        using var stream=new MemoryStream(Encoding.ASCII.GetBytes(message));
        return request.GetMethod("Read",All).Invoke(null,new object[]{stream});
    }
    private static int count;
    private static void Check(bool ok,string s)
    {
        if(!ok)throw new InvalidOperationException(s);
        Console.WriteLine("PASS "+s);count++;
    }
    private static string Send(object p,string route,string body="",string key="",string site=origin,
        string target=host,IPAddress from=null,string action="POST",string marker="remote")
    {
        string message=action+" "+route+" HTTP/1.1\r\nHost: "+target+"\r\nOrigin: "+site+"\r\nX-Shadow: "+marker+
            "\r\nX-Shadow-Key: "+key+"\r\nContent-Length: "+body.Length+"\r\n\r\n"+body;
        return Encoding.UTF8.GetString((byte[])Call(p,"Answer",from??phone,Parse(message)));
    }
    private static string Content(string response)=>response.Substring(response.IndexOf("\r\n\r\n",StringComparison.Ordinal)+4);
    private static Dictionary<string,object> Json(string response)=>new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Content(response));
    private static bool Status(string response,int code)=>response.StartsWith("HTTP/1.1 "+code+" ");
    private static int Main()
    {
        try
        {
            var net=Create(address,pc,IPAddress.Parse("255.255.255.0"),"fixture","Private network");
            bool Valid(string s)=>(bool)address.GetMethod("Private",All).Invoke(null,new object[]{IPAddress.Parse(s)});
            Check(Valid("192.168.1.4")&&Valid("172.16.3.1")&&Valid("172.31.31.1")&&Valid("10.1.2.3"),"Private IPv4 only");
            Check(!Valid("172.32.0.1")&&!Valid("127.0.0.1")&&!Valid("0.0.0.0")&&!Valid("::1")&&!Valid("203.0.113.4"),"Public, loopback and wildcard addresses excluded");
            Check((bool)Call(net,"Allows",phone)&&!(bool)Call(net,"Allows",IPAddress.Parse("192.168.53.2")),"Peer restricted to selected subnet");
            var p=Create(protocol,net,49160);
            string pair=(string)Get(p,"Code");
            Check(pair.Length==25 && pair!=(string)Get(Create(protocol,net,49160),"Code"),"New sessions get different random codes");
            Call(p,"Publish","SONG","ARTIST","<LYRIC> 🌒",true);
            string page=Send(p,"/",action:"GET");
            Check(Status(page,200)&&page.Contains("Shadow Garden") && !page.Contains(pair) && !page.Contains("LYRIC") &&
                !page.Contains("ARTIST"),"Unpaired page contains no code or current song");
            Check(page.Contains("Content-Security-Policy:") && page.Contains("Cache-Control: no-store") &&
                page.Contains("X-Frame-Options: DENY")&&!page.Contains("localStorage")&&!page.Contains("innerHTML"),"Self-contained page with text metadata and no browser persistence");
            Check(Status(Send(p,"/status"),403)&&Status(Send(p,"/play"),403)&&Call(p,"TakeCommand")==null,"Pairing required before any state or actions");
            Check(Status(Send(p,"/pair",pair,site:""),403)&&Status(Send(p,"/pair",pair,site:"http://another.invalid"),403)&&Status(Send(p,"/pair",pair,target:"alias.invalid"),403),
                "Exact origin and host enforced");
            Check(Status(Send(p,"/pair",pair,marker:""),403)&&Status(Send(p,"/pair",pair,from:IPAddress.Parse("192.168.54.1")),403),"Requires same subnet and remote request header");
            string reply=Send(p,"/pair",pair);
            string key=(string)Json(reply)["key"];
            Check(Status(reply,200)&&pair!=key&&key.Length==25&&(string)Get(p,"Code")=="","Successful pair consumes code and issues separate session key");
            Check(Status(Send(p,"/pair",pair),409)&&Status(Send(p,"/play",key:pair),403),"One phone only, expired code cannot control playback");
            Check(Status(Send(p,"/play",key:key,from:IPAddress.Parse("192.168.51.12")),403),"Session bound to paired device address");
            string published=Send(p,"/status",key:key);
            var status=Json(published);
            Check((string)status["title"]=="SONG" && (string)status["artist"]=="ARTIST" && (string)status["lyric"]=="<LYRIC> 🌒" &&
                (bool)status["playing"] && status.Count==4,"Paired phone receives only title, artist, active lyric and playback state");
            Check(published.Contains("Content-Length: "+Encoding.UTF8.GetByteCount(Content(published))),"Unicode metadata uses byte length");
            Call(p,"Details","data:image/jpeg;base64,YQ==","before","after","Scene","Queue");
            Call(p,"Publish","SONG","ARTIST","LINE",true);
            var full=Json(Send(p,"/status",key:key));
            Check(full.ContainsKey("details") && !Send(p,"/status").Contains("before"),"Artwork, preview and lyric context remain paired only");
            foreach(var action in new[]{"play","previous","next","louder","softer","mix","rotate","skipmix","append","world","venue","dimmer","lighter","place/8","scene/32"})
            {
                var session=Create(protocol,net,49160);
                string secret=(string)Json(Send(session,"/pair",(string)Get(session,"Code")))["key"];
                Check(Status(Send(session,"/"+action,key:secret),200) && Status(Send(session,"/"+action,key:secret),429) &&
                    (string)Call(session,"TakeCommand")==action && Call(session,"TakeCommand")==null,"Single dispatch with debounce for "+action);
            }
            Check(Status(Send(p,"/other",key:key),404)&&Status(Send(p,"/next",key:key,action:"GET"),403),"No other actions or GET playback");
            Check(Parse("GET / HTTP/1.1\r\nHost: fixture\r\nHost: again\r\n\r\n")==null &&
                Parse("POST / HTTP/1.1\r\nContent-Length: 9999\r\n\r\n")==null &&
                Parse("POST / HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n")==null,"Malformed or oversize requests declined");
            Check((bool)Call(p,"Invite"),"Explicit second phone invitation");
            var guest=IPAddress.Parse("192.168.51.21");
            var guestKey=(string)Json(Send(p,"/pair",(string)Get(p,"Code"),from:guest))["key"];
            Check(Status(Send(p,"/status",key:key),200)&&Status(Send(p,"/status",key:guestKey,from:guest),200)&&Status(Send(p,"/status",key:guestKey),403),"Two independently bound sessions");
            Call(p,"Party",new[]{"First","Second"},new[]{"Glass"},new[]{"Ocean"},.7,3500,82,1);
            Check(Status(Send(p,"/vote/0",key:guestKey,from:guest),200)&&Status(Send(p,"/vote/2",key:key),404),"Vote limited to the preview");
            Check(Status(Send(p,"/move/1/0",key:key),200)&&Status(Send(p,"/move/0/25",key:key),404),"Reorder constrained to preview indexes");
            Call(p,"End");
            Check(Status(Send(p,"/status",key:key),410) && (string)Get(p,"Code")=="","Stopping discards transient session");
            var locked=Create(protocol,net,49160);
            for(int i=0;i<5;i++)Send(locked,"/pair","invalid");
            Check((bool)Get(locked,"Done") && (string)Get(locked,"Code")=="","Session ends after five failed pairings");
            var stale=Create(protocol,net,49160);
            protocol.GetField("deadline",All).SetValue(stale,DateTime.UtcNow.AddSeconds(-2));
            Check((bool)Get(stale,"Done") && Status(Send(stale,"/",action:"GET"),410) && (int)protocol.GetField("Lifetime",All).GetRawConstantValue()==1800000,
                "Thirty minute expiry enforced before responding");
            Console.WriteLine("Remote checks passed: "+count);return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
