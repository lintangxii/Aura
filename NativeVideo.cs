using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

partial class Aura {
    // All native calls are serialized on the UI thread. No paths or window
    // handles are accepted from web content.
    static class Rust {
        const string Dll="aura_video.dll";
        [DllImport(Dll)] internal static extern int aura_attach(IntPtr hwnd,int width,int height);
        [DllImport(Dll)] internal static extern int aura_widget_count(IntPtr hwnd);
        [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)] internal static extern int aura_widget(IntPtr hwnd,UIntPtr slot,int kind,float x,float y,float size,float opacity,uint color,string text,float value);
        [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)] internal static extern int aura_bind(IntPtr hwnd,string uri);
        [DllImport(Dll)] internal static extern int aura_tick();
        [DllImport(Dll)] internal static extern IntPtr aura_failed_output();
        [DllImport(Dll)] internal static extern int aura_trim();
        [DllImport(Dll)] internal static extern int aura_awake(IntPtr hwnd,int awake);
        [DllImport(Dll)] internal static extern ulong aura_frames(IntPtr hwnd);
        [DllImport(Dll)] internal static extern void aura_release(IntPtr hwnd,int detach);
    }
    readonly Timer videoTimer=new Timer{Interval=12};
    static bool NativeAvailable(){
        if(test||Environment.GetCommandLineArgs().Contains("--legacy")||
           !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"aura_video.dll")))return false;
        // Probe the recovery API before the editor chooses any native displays.
        try{Rust.aura_failed_output();return true;}
        catch(DllNotFoundException){return false;}
        catch(BadImageFormatException){return false;}
        catch(EntryPointNotFoundException){return false;}
    }
    readonly bool nativeEnabled=NativeAvailable();
    readonly bool nativeTest=check&&Environment.GetCommandLineArgs().Any(a=>a=="--native-test"||a=="--fallback-test");
    async Task WaitRenderer(int id,bool native){
        for(int n=0;n<150;n++){
            Surface a;
            if(surfaces.TryGetValue(id,out a)&&!a.loading&&a.nativeVideo==native){
                if(native&&Rust.aura_frames(a.output)>3)return;
                if(!native&&a.live!=null){
                    // The shared secondary display paints a canvas without its own video clock.
                    if(await a.Core.ExecuteScriptAsync(@"(()=>{
                        if(!window.videoProbe)import('./video.js').then(m=>window.videoProbe=m.videoInfo);
                        const info=window.videoProbe?.();
                        return info?.role==='mirror'?info.frames>3:document.querySelector('video').currentTime>0;
                    })()")=="true")return;
                }
            }
            await Task.Delay(100);
        }
        throw new InvalidOperationException("Missing playback on display "+id+" native="+native);
    }
    async Task TestNativePlayback(){
        int count=Math.Min(2,Screens.Length);
        if(Environment.GetCommandLineArgs().Contains("--fallback-test")){
            for(int i=0;i<count;i++)await WaitRenderer(i,false);
            SetManualGame(true);
            foreach(var a in surfaces.Values)
                await a.Core.ExecuteScriptAsync("document.querySelector('#overlay .badge').textContent='stale'");
            await Task.Delay(2300);
            foreach(var a in surfaces.Values)
                Require(!a.Awake&&await a.Core.ExecuteScriptAsync("document.querySelector('#overlay .badge').textContent!=='stale' && document.querySelector('video').paused")=="true","Browser gaming widget failed");
            SetManualGame(false);
            NativeLog("PASS compatibility playback and gaming widgets");
            return;
        }
        for(int n=0;n<120;n++){
            if(surfaces.Count==count&&surfaces.Values.All(a=>a.nativeVideo&&Rust.aura_frames(a.output)>3))break;
            await Task.Delay(100);
        }
        var screens=surfaces.Values.ToArray();
        Require(screens.Length==count&&screens.All(a=>a.nativeVideo&&Rust.aura_frames(a.output)>3),"Native playback failed "+string.Join(",",screens.Select(a=>a.Awake+"/"+Rust.aura_frames(a.output))));
        foreach(var a in screens){
            Require(a.live==null&&a.desk.Controls.Count==0,"Unexpected browser on native surface");
            Require(Rust.aura_widget_count(a.output)==1,"Missing native calendar");
        }
        if(count==2){
            Require(screens[0].moviePath==screens[1].moviePath,"Identical video not shared");
            screens[0].paused=true;Sync(screens[0]);
            ulong still=Rust.aura_frames(screens[0].output),moving=Rust.aura_frames(screens[1].output);
            await Task.Delay(1200);
            Require(Rust.aura_frames(screens[0].output)==still&&Rust.aura_frames(screens[1].output)>moving,"Independent pause failed");
            screens[0].paused=false;Sync(screens[0]);
        }
        SetManualGame(true);
        // Force a calendar refresh without waiting for the next minute.
        foreach(var a in screens){a.scene.widgets[0].last="stale";a.scene.minute=-1;}
        var before=screens.Select(s=>Rust.aura_frames(s.output)).ToArray();
        await Task.Delay(3200);
        Require(screens.All(a=>a.scene.widgets[0].last!="stale"&&!a.Awake),"Native gaming widget failed");
        Require(before.SequenceEqual(screens.Select(s=>Rust.aura_frames(s.output))),"Rendering while paused");
        SetManualGame(false);
        await Task.Delay(3000);
        for(int i=0;i<count;i++)Require(screens[i].nativeVideo&&Rust.aura_frames(screens[i].output)>before[i],"Resume failed");
        await view.CoreWebView2.ExecuteScriptAsync("localStorage.videoShare='off';localStorage.pending0=JSON.stringify({...JSON.parse(localStorage.live0),widgets: ['Analog','Visualizer','Clock','Music','Notes','Weather','System','Calendar'].map((type,i)=>({type,x:50,y:10+i*10,size:100,opacity:95}))})");
        await Apply(0,true);
        await Task.Delay(1200);
        Require(Rust.aura_widget_count(surfaces[0].output)==8&&Rust.aura_frames(surfaces[0].output)>0,"Native widget reload failed");
        // Use the editor's actual routing path on the last restored screen.
        int target=selected;
        var web=view.CoreWebView2;
        await web.ExecuteScriptAsync("testApplyNative(1.25)");
        await WaitRenderer(target,false);
        if(count==2)Require(surfaces[1-target].nativeVideo,"Unsupported scene displaced the other decoder");
        Require(await surfaces[target].Core.ExecuteScriptAsync("document.querySelector('video').playbackRate")=="1.25","Lost custom speed");
        await web.ExecuteScriptAsync("testApplyNative(1)");
        await WaitRenderer(target,true);
        // Force a real Media Foundation open failure with a missing local file.
        var broken=surfaces[target];
        Rust.aura_release(broken.output,0);
        Marshal.ThrowExceptionForHR(Rust.aura_bind(broken.output,new Uri(broken.moviePath+".missing").AbsoluteUri));
        await WaitRenderer(target,false);
        if(count==2)Require(surfaces[1-target].nativeVideo,"Decoder failure displaced another video");
        await web.ExecuteScriptAsync("testApplyNative(1)");
        await WaitRenderer(target,true);
        if(editorTest)await TestEditorLifecycle();
        NativeLog("PASS mixed displays, unsupported speed, decoder failure and native recovery");
        if(count==2){
            Require(surfaces[0].moviePath!=surfaces[1].moviePath,"Independent decoder requested");
            var frames=Rust.aura_frames(surfaces[1].output);
            Remove(0);
            await Task.Delay(750);
            Require(Rust.aura_frames(surfaces[1].output)>frames,"Removing a screen stalled the other video");
        }
        if(editorTest)await CheckDetachedFallback();
        NativeLog("PASS native widgets, independent pause, gaming, resume and reload");
    }
    int pauseGeneration;
    void NativeLog(string message){
        if(check||test)File.AppendAllText(Path.Combine(testPath,"native.log"),message+Environment.NewLine);
        else System.Diagnostics.Trace.WriteLine(message);
    }
    class Widget {
        public string type {get;set;}
        public float x {get;set;}
        public float y {get;set;}
        public float size {get;set;}
        public float opacity {get;set;}
        public string last;
        public float value;
    }
    class NativeScene {
        public Widget[] widgets {get;set;}
        public string note {get;set;}
        public string weatherText {get;set;}
        public string city {get;set;}
        public DateTime weatherDue;
        public string ink {get;set;}
        public string key {get;set;}
        public int bytes {get;set;}
        public bool clock12 {get;set;}
        public bool autoPause {get;set;}
        public string system="CPU  –  RAM  –";
        public int minute=-1;
    }
    void DrawWidgets(Surface a,float level,bool sample){
        var s=a.scene;
        var now=DateTime.Now;
        s.minute=now.Minute;
        int slot=0;
        uint color;
        if(!uint.TryParse((s.ink??"").TrimStart('#'),System.Globalization.NumberStyles.HexNumber,null,out color))color=0xffffff;
        foreach(var w in s.widgets){
            string text="";
            int kind=0;
            float value=0;
            switch(w.type){
                case "Calendar":text=now.ToString("dddd, MMM d");break;
                case "Clock":kind=1;text=now.ToString(s.clock12?"hh:mm tt":"HH:mm");break;
                case "Weather":text=string.IsNullOrEmpty(s.weatherText)?"Weather unavailable":s.weatherText;break;
                case "System":text=s.system;break;
                case "Notes":text=string.IsNullOrEmpty(s.note)?"My note":s.note;break;
                case "Music":text="♫  "+(string.IsNullOrEmpty(title)?"No media playing":title);break;
                case "Analog":kind=2;value=(now.Hour%12)*60+now.Minute;break;
                case "Visualizer":kind=3;value=level;break;
                default:continue;
            }
            if(w.last==null||(kind==3?sample:w.last!=text||w.value!=value)){
                int hr=Rust.aura_widget(a.output,(UIntPtr)slot,kind,w.x,w.y,w.size,w.opacity,color,text,value);
                if(hr<0){
                    if(a.loading)Marshal.ThrowExceptionForHR(hr);
                    NativeLog("Widget drawing failed "+hr);return;
                }
                w.last=text;w.value=value;
            }
            slot++;
        }
    }
    // Weather belongs to the wallpaper even after the editor's browser exits.
    static readonly System.Net.Http.HttpClient forecasts=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(15)};
    class LocationResult {public City[] results {get;set;}}
    class City {public string name {get;set;}public double latitude {get;set;}public double longitude {get;set;}}
    class Forecast {public Reading current {get;set;}}
    class Reading {public double temperature_2m {get;set;}}
    readonly System.Collections.Generic.Dictionary<string,Task<string>> weatherRequests=
        new System.Collections.Generic.Dictionary<string,Task<string>>(StringComparer.OrdinalIgnoreCase);
    static async Task<string> WeatherLabel(string name){
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        var geo=json.Deserialize<LocationResult>(await forecasts.GetStringAsync(
            "https://geocoding-api.open-meteo.com/v1/search?count=1&name="+Uri.EscapeDataString(name)));
        var city=geo.results[0];
        string url=string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "https://api.open-meteo.com/v1/forecast?current=temperature_2m&latitude={0}&longitude={1}",
            city.latitude,city.longitude);
        var report=json.Deserialize<Forecast>(await forecasts.GetStringAsync(url));
        return city.name+"   "+Math.Round(report.current.temperature_2m)+"°C · Open-Meteo";
    }
    async void RefreshWeather(Surface a){
        var scene=a.scene;
        if(scene==null||scene.weatherDue>DateTime.UtcNow||string.IsNullOrWhiteSpace(scene.city)||
           !scene.widgets.Any(w=>w.type=="Weather"))return;
        scene.weatherDue=DateTime.UtcNow.AddMinutes(30);
        var name=scene.city.Trim();
        Task<string> request;
        if(!weatherRequests.TryGetValue(name,out request))weatherRequests[name]=request=WeatherLabel(name);
        try{
            scene.weatherText=await request;
        }catch(Exception){
            // Keep the last good reading if the weather service is offline.
            scene.weatherDue=DateTime.UtcNow.AddMinutes(5);
        }finally{
            Task<string> pending;
            if(weatherRequests.TryGetValue(name,out pending)&&pending==request)weatherRequests.Remove(name);
        }
        if(!exiting&&a.WidgetsAwake&&a.scene==scene)DrawWidgets(a,0,false);
    }
    void NativeMessage(string msg){
        var parts=msg.Split(new[]{' '},3);
        if(parts.Length<2)return;
        var a=surfaces.Values.FirstOrDefault(s=>s.token==parts[1]);
        if(a==null)return;
        try{
            if(a.pending!=null){
                if(parts[0]=="rust-scene"&&parts.Length==3){
                    a.scene=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<NativeScene>(parts[2]);
                    a.pending.TrySetResult(true);
                }else if(parts[0]=="rust-ready")a.pending.TrySetResult(true);
                else if(parts[0]=="rust-failed")a.pending.TrySetResult(false);
            }
        }catch(Exception ex){if(a.pending!=null)a.pending.TrySetException(ex);}
    }
    static async Task WaitNative(Surface a){
        var ready=a.pending.Task;
        if(await Task.WhenAny(ready,Task.Delay(135000))!=ready)throw new TimeoutException("Editor did not supply the video.");
        if(!await ready)throw new InvalidOperationException("Native transfer unavailable");
        a.pending=null;
    }
    readonly System.Threading.SemaphoreSlim transfer=new System.Threading.SemaphoreSlim(1,1);
    async Task LoadNative(int id,Surface a,bool paused=false){
        a.loading=true;
        UnbindNative(a);
        await transfer.WaitAsync();
        try{
            if(a.desk.IsDisposed)return;
            var web=view.CoreWebView2;
            var b=Screens.Select(sc=>sc.Bounds).OrderByDescending(rect=>rect.Width*rect.Height).First();
            a.token=Guid.NewGuid().ToString("N");
            a.pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            await web.ExecuteScriptAsync("void nativePrepare("+id+",'"+a.token+"',"+b.Width+","+b.Height+")");
            if(a.desk.IsDisposed)return;
            await WaitNative(a);
            var s=a.scene;
            if(s==null||s.bytes<=0||s.bytes>268435456||s.widgets==null||s.widgets.Length>32)throw new InvalidDataException();
            var shared=surfaces.Values.FirstOrDefault(other=>other.nativeVideo&&other.scene.key==s.key);
            if(shared!=null){
                a.moviePath=shared.moviePath;
                await web.ExecuteScriptAsync("nativeCopied('"+a.token+"')");
                if(a.desk.IsDisposed)return;
            }else{
                using(var buffer=env.CreateSharedBuffer((ulong)s.bytes)){
                    a.pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    web.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"\"rust "+a.token+"\"");
                    await WaitNative(a);
                    if(a.desk.IsDisposed)return;
                    a.moviePath=Path.Combine(Path.GetTempPath(),"AuraRust-"+Guid.NewGuid().ToString("N")+".mp4");
                    using(var file=new FileStream(a.moviePath,FileMode.CreateNew))
                    using(var stream=buffer.OpenStream())stream.CopyTo(file);
                }
            }
            Marshal.ThrowExceptionForHR(Rust.aura_bind(a.output,new Uri(a.moviePath).AbsoluteUri));
            a.nativeVideo=true;a.paused=paused;a.autoPause=s.autoPause;
            a.metrics=s.widgets.Any(w=>w.type=="System");
            a.music=s.widgets.Any(w=>w.type=="Music");
            a.audio=s.widgets.Any(w=>w.type=="Visualizer");
            var dock=s.widgets.FirstOrDefault(w=>w.type=="Launcher");
            DockAt(a,dock==null?-1:(int)Math.Round(dock.x),dock==null?-1:(int)Math.Round(dock.y));
            DrawWidgets(a,0,false);
            a.loading=false;
            tray.Visible=true;timer.Start();CheckForeground();Sync(a);ScreenApplied(a);Status();
            NativeLog("Bound "+a.bounds.Size+" badges "+Rust.aura_widget_count(a.output));
        }finally{transfer.Release();}
    }
    async void NativePlayback(Surface a){
        if(a.WidgetsAwake)DrawWidgets(a,0,false);
        Rust.aura_awake(a.output,a.paused||a.sleeping?0:1);
        videoTimer.Start();
        int generation=++pauseGeneration;
        if(!saveMemory||!surfaces.Values.Any(s=>s.nativeVideo&&(s.paused||s.sleeping)))return;
        await Task.Delay(2500);
        if(!IsDisposed&&generation==pauseGeneration&&saveMemory&&surfaces.Values.Any(s=>s.nativeVideo)){
            Rust.aura_trim();
            // Release the editor's temporary scene buffers once all decoders are idle.
            if(env==null&&surfaces.Values.All(s=>!s.Awake))
                GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,false);
            NativeLog("Trimmed native decoder");
        }
    }
    async Task UseBrowser(int id,Surface a,string reason){
        Surface current;
        if(IsDisposed||a.desk.IsDisposed||!surfaces.TryGetValue(id,out current)||current!=a)return;
        NativeLog("Falling back on display "+id+": "+reason);
        DisposeSurface(id);
        await OpenSurface(id,false,a.paused);
    }
    async void VideoTick(object sender,EventArgs args){
        int result=Rust.aura_tick();
        if(result<0){
            videoTimer.Stop();
            var id=Rust.aura_failed_output();
            var failed=surfaces.Values.FirstOrDefault(s=>s.output==id);
            var affected=surfaces.Where(p=>p.Value.nativeVideo&&(failed==null||p.Value.moviePath==failed.moviePath)).ToArray();
            await Task.WhenAll(affected.Select(p=>UseBrowser(p.Key,p.Value,"decoder "+result.ToString("X"))));
            if(surfaces.Values.Any(a=>a.nativeVideo&&a.Awake))videoTimer.Start();
        }
        if(!surfaces.Values.Any(a=>a.nativeVideo&&!a.sleeping&&!a.paused))videoTimer.Stop();
    }
    void UnbindNative(Surface a){
        if(a.nativeVideo){Rust.aura_release(a.output,0);a.nativeVideo=false;}
        if(a.pending!=null)a.pending.TrySetCanceled();
        if(a.token!=null&&view!=null&&!view.IsDisposed&&view.CoreWebView2!=null)
            view.CoreWebView2.ExecuteScriptAsync("nativeStop('"+a.token+"')");
        a.token=null;a.pending=null;a.scene=null;
        string file=a.moviePath;a.moviePath=null;
        if(file!=null&&!surfaces.Values.Any(s=>s.moviePath==file)){
            try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        if(!surfaces.Values.Any(s=>s.nativeVideo))videoTimer.Stop();
    }
    void CloseNative(Surface a){
        if(a.output==zero)return;
        UnbindNative(a);
        Rust.aura_release(a.output,1);a.output=zero;
    }
}
