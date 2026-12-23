using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;

sealed class Spotify {
    const string redirect="http://127.0.0.1:43821/aura";
    readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)};
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    string id,token,refresh;
    DateTime expires,next;
    bool playing;
    TcpListener server;
    public bool Connected {get{return token!=null;}}
    public string Song {get;private set;}
    public void Close(){if(server!=null)server.Stop();server=null;token=refresh=Song=null;}
    static string Encode(byte[] bytes){return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');}
    static string RandomString(){byte[] b=new byte[36];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return Encode(b);}
    async Task Exchange(Dictionary<string,string> body){
        body["client_id"]=id;
        using(var result=await http.PostAsync("https://accounts.spotify.com/api/token",new FormUrlEncodedContent(body))){
            if(!result.IsSuccessStatusCode)throw new Exception("Spotify authorization failed. Check your app ID and redirect URI.");
            var data=json.Deserialize<Dictionary<string,object>>(await result.Content.ReadAsStringAsync());
            token=(string)data["access_token"];
            if(data.ContainsKey("refresh_token"))refresh=(string)data["refresh_token"];
            expires=DateTime.UtcNow.AddSeconds(Convert.ToInt32(data["expires_in"])-90);
        }
    }
    public async Task Connect(string clientId){
        if(!Regex.IsMatch(clientId,@"\A[a-zA-Z0-9]{32}\z"))throw new Exception("Enter the 32-character Spotify client ID.");
        if(server!=null)throw new Exception("Sign-in already open.");
        id=clientId;
        string verifier=RandomString(),state=RandomString(),challenge;
        using(var hash=SHA256.Create())challenge=Encode(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        var listener=new TcpListener(IPAddress.Loopback,43821);
        listener.ExclusiveAddressUse=true;listener.Start();server=listener;
        try{
            string url="https://accounts.spotify.com/authorize?response_type=code&client_id="+id+"&redirect_uri="+Uri.EscapeDataString(redirect)+"&scope=user-read-playback-state%20user-modify-playback-state&state="+state+"&code_challenge_method=S256&code_challenge="+challenge;
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            var wait=listener.AcceptTcpClientAsync();
            if(await Task.WhenAny(wait,Task.Delay(180000))!=wait)throw new Exception("Spotify sign-in timed out.");
            using(var client=await wait)
            using(var stream=client.GetStream()){
                var first=new StreamReader(stream,Encoding.ASCII,false,4096,true).ReadLineAsync();
                if(await Task.WhenAny(first,Task.Delay(5000))!=first)throw new Exception("Incomplete callback.");
                string line=await first;
                if(line==null||!line.StartsWith("GET /aura?"))throw new Exception("Unexpected callback.");
                var values=HttpUtility.ParseQueryString(new Uri("http://127.0.0.1"+line.Split(' ')[1]).Query);
                if(values["state"]!=state||String.IsNullOrEmpty(values["code"]))throw new Exception("Spotify authorization was declined or expired.");
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nReturn to Aura to check sign-in. You can close this tab.");
                await stream.WriteAsync(reply,0,reply.Length);
                await Exchange(new Dictionary<string,string>{{"grant_type","authorization_code"},{"code",values["code"]},{"redirect_uri",redirect},{"code_verifier",verifier}});
            }
        }finally{listener.Stop();server=null;}
    }
    public async Task Update(string command){
        if(!Connected)return;
        if(command==null&&DateTime.UtcNow<next)return;
        next=DateTime.UtcNow.AddSeconds(6);
        if(DateTime.UtcNow>expires)await Exchange(new Dictionary<string,string>{{"grant_type","refresh_token"},{"refresh_token",refresh}});
        var method=HttpMethod.Get;
        string suffix="";
        if(command!=null){
            if(command=="toggle"){suffix=playing?"/pause":"/play";method=HttpMethod.Put;}
            else if(command=="next"||command=="prev"){suffix=command=="next"?"/next":"/previous";method=HttpMethod.Post;}
            else return;
        }
        using(var req=new HttpRequestMessage(method,"https://api.spotify.com/v1/me/player"+suffix)){
            req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            using(var res=await http.SendAsync(req)){
                if((int)res.StatusCode==429){next=DateTime.UtcNow.AddMinutes(2);throw new Exception("Spotify rate limit. Wait before retrying.");}
                if(!res.IsSuccessStatusCode)throw new Exception("Spotify "+(int)res.StatusCode+". Check account access and active playback device.");
                if(command!=null){next=DateTime.MinValue;return;}
                if(res.StatusCode==HttpStatusCode.NoContent){Song="Spotify · No active device";return;}
                dynamic data=json.DeserializeObject(await res.Content.ReadAsStringAsync());
                playing=data["is_playing"];
                Song="Spotify · "+(data["item"]==null?"Idle":data["item"]["name"]+" · "+data["item"]["artists"][0]["name"]);
            }
        }
    }
}
