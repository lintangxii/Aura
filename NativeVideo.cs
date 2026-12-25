using System;
using System.Drawing;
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
        [DllImport(Dll)] internal static extern IntPtr aura_attach(IntPtr hwnd,int width,int height);
        [DllImport(Dll)] internal static extern int aura_commit();
        [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)] internal static extern int aura_bind(IntPtr hwnd,string uri);
        [DllImport(Dll)] internal static extern int aura_tick();
        [DllImport(Dll)] internal static extern int aura_trim();
        [DllImport(Dll)] internal static extern int aura_awake(IntPtr hwnd,int awake);
        [DllImport(Dll)] internal static extern ulong aura_frames(IntPtr hwnd);
        [DllImport(Dll)] internal static extern void aura_release(IntPtr hwnd,int detach);
    }
    readonly Timer videoTimer=new Timer{Interval=12};
    static readonly bool rustOptIn=Environment.GetCommandLineArgs().Contains("--rust-video");
    readonly bool nativeTest=check&&rustOptIn&&Environment.GetCommandLineArgs().Contains("--native-test");
    async Task TestNativePlayback(){
        int count=Math.Min(2,Screens.Length);
        for(int n=0;n<120;n++){
            if(surfaces.Count==count&&surfaces.Values.All(a=>a.nativeVideo&&Rust.aura_frames(a.output)>3))break;
            await Task.Delay(100);
        }
        var screens=surfaces.Values.ToArray();
        Require(screens.Length==count&&screens.All(a=>a.nativeVideo&&Rust.aura_frames(a.output)>3),"Native playback failed");
        foreach(var a in screens){
            Require(await a.Core.ExecuteScriptAsync("document.querySelectorAll('#overlay .badge').length")=="1","Widget missing");
            using(var image=new MemoryStream()){
                await a.Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                image.Position=0;
                using(var bitmap=new Bitmap(image)){
                    int opaque=0,clear=0;
                    for(int y=0;y<bitmap.Height;y+=5)for(int x=0;x<bitmap.Width;x+=5){
                        if(bitmap.GetPixel(x,y).A>0)opaque++;else clear++;
                    }
                    NativeLog("Widget pixels "+opaque+" clear "+clear);
                    Require(opaque>0&&clear>opaque,"Widget overlay obscures video");
                }
            }
        }
        if(count==2){
            screens[0].paused=true;Sync(screens[0]);
            ulong still=Rust.aura_frames(screens[0].output),moving=Rust.aura_frames(screens[1].output);
            await Task.Delay(1200);
            Require(Rust.aura_frames(screens[0].output)==still&&Rust.aura_frames(screens[1].output)>moving,"Independent pause failed");
            screens[0].paused=false;Sync(screens[0]);
        }
        SetManualGame(true);
        var before=screens.Select(s=>Rust.aura_frames(s.output)).ToArray();
        await Task.Delay(3200);
        Require(before.SequenceEqual(screens.Select(s=>Rust.aura_frames(s.output))),"Rendering while paused");
        SetManualGame(false);
        await Task.Delay(3000);
        for(int i=0;i<count;i++)Require(screens[i].nativeVideo&&Rust.aura_frames(screens[i].output)>before[i],"Resume failed");
        // A different playback speed must hand back to the original player.
        await view.CoreWebView2.ExecuteScriptAsync("localStorage.pending0=JSON.stringify({...JSON.parse(localStorage.live0),speed:1.25})");
        surfaces[0].Core.PostWebMessageAsString("reload");
        await Task.Delay(1800);
        Require(!surfaces[0].nativeVideo&&await surfaces[0].Core.ExecuteScriptAsync("document.querySelector('video').currentTime>0")=="true","Browser fallback failed");
        NativeLog("PASS overlay, independent pause, gaming, resume and fallback");
    }
    int pauseGeneration;
    string moviePath,movieKey;
    bool nativeDisabled;
    void NativeLog(string message){
        if(check||test)File.AppendAllText(Path.Combine(testPath,"native.log"),message+Environment.NewLine);
        else System.Diagnostics.Trace.WriteLine(message);
    }
    async Task<bool> AttachNative(Surface a){
        if(nativeDisabled||test||!rustOptIn||
            !File.Exists(Path.Combine(root,"aura_video.dll")))return false;
        try{
            var h=a.desk.Handle;
            var visual=Rust.aura_attach(h,a.bounds.Width,a.bounds.Height);
            if(visual==zero)throw new InvalidOperationException("DirectComposition unavailable");
            a.output=h;
            var controller=await env.CreateCoreWebView2CompositionControllerAsync(h);
            if(a.desk.IsDisposed){controller.Close();return false;}
            a.overlay=controller;
            controller.Bounds=new Rectangle(Point.Empty,a.bounds.Size);
            controller.DefaultBackgroundColor=Color.Transparent;
            controller.RootVisualTarget=Marshal.GetObjectForIUnknown(visual);
            controller.IsVisible=true;
            Marshal.ThrowExceptionForHR(Rust.aura_commit());
            videoTimer.Tick-=VideoTick;
            videoTimer.Tick+=VideoTick;
            NativeLog("Composition ready "+a.bounds.Size);
            return true;
        }catch(Exception e){
            NativeLog(e.ToString());nativeDisabled=true;
            if(a.overlay!=null){a.overlay.Close();a.overlay=null;}
            if(a.output!=zero){Rust.aura_release(a.output,1);a.output=zero;}
            return false;
        }
    }
    async Task InitNativeVideo(Surface a){
        var web=a.Core;
        var bounds=Screens.Select(s=>s.Bounds).OrderByDescending(b=>b.Width*b.Height).First();
        await web.AddScriptToExecuteOnDocumentCreatedAsync("window.auraNative=["+bounds.Width+","+bounds.Height+"]");
        CoreWebView2SharedBuffer pending=null;
        string token=null,key=null;
        Action cancel=()=>{if(pending!=null){pending.Dispose();pending=null;}};
        a.live.Disposed+=delegate{cancel();};
        web.WebMessageReceived+=(sender,e)=>{
            if(!e.Source.StartsWith("https://aura.local/index.html?wall#")||a.output==zero)return;
            string msg=e.TryGetWebMessageAsString();
            if(!msg.StartsWith("rust-"))return;
            try{
                var args=msg.Split(' ');
                if(msg=="rust-stop"){cancel();UnbindNative(a);return;}
                if(nativeDisabled)throw new InvalidOperationException("Fallback");
                if(args[0]=="rust-start"){
                    int size;Guid guid;
                    if(args.Length!=4||!Guid.TryParse(args[1],out guid)||args[3].Length>512||
                       !int.TryParse(args[2],out size)||size<1||size>268435456)throw new InvalidDataException();
                    cancel();token=args[1];key=args[3];
                    if(moviePath!=null&&movieKey==key){BindNative(a);return;}
                    if(moviePath!=null)throw new InvalidOperationException("Different video");
                    pending=env.CreateSharedBuffer((ulong)size);
                    web.PostSharedBufferToScript(pending,CoreWebView2SharedBufferAccess.ReadWrite,"\"rust "+token+"\"");
                }else if(msg=="rust-ready "+token&&pending!=null){
                    if(moviePath==null){
                        string path=Path.Combine(Path.GetTempPath(),"AuraRust-"+Guid.NewGuid().ToString("N")+".mp4");
                        using(var file=new FileStream(path,FileMode.CreateNew)){
                            moviePath=path;movieKey=key;
                            using(var stream=pending.OpenStream())stream.CopyTo(file);
                        }
                    }
                    cancel();
                    if(key!=movieKey)throw new InvalidOperationException("Different video");
                    BindNative(a);
                }
            }catch(Exception ex){
                cancel();NativeLog(ex.Message);UnbindNative(a);
                web.PostWebMessageAsString("rust-error");
            }
        };
    }
    void BindNative(Surface a){
        Marshal.ThrowExceptionForHR(Rust.aura_bind(a.output,new Uri(moviePath).AbsoluteUri));
        a.nativeVideo=true;
        NativePlayback(a);
        NativeLog("Bound "+a.bounds.Size);
    }
    async void NativePlayback(Surface a){
        Rust.aura_awake(a.output,a.paused||a.sleeping?0:1);
        videoTimer.Start();
        int generation=++pauseGeneration;
        if(!saveMemory||surfaces.Values.Any(s=>s.nativeVideo&&!s.paused&&!s.sleeping))return;
        await Task.Delay(2500);
        if(!IsDisposed&&generation==pauseGeneration&&saveMemory&&surfaces.Values.Any(s=>s.nativeVideo)){
            Rust.aura_trim();
            NativeLog("Trimmed native decoder");
        }
    }
    void VideoTick(object sender,EventArgs args){
        int result=Rust.aura_tick();
        if(result<0){
            NativeLog("Native playback failed "+result.ToString("X"));nativeDisabled=true;
            foreach(var a in surfaces.Values.Where(s=>s.nativeVideo).ToArray()){
                UnbindNative(a);a.Core.PostWebMessageAsString("rust-error");
            }
        }
        if(!surfaces.Values.Any(a=>a.nativeVideo&&!a.sleeping&&!a.paused))videoTimer.Stop();
    }
    void UnbindNative(Surface a){
        if(a.nativeVideo){Rust.aura_release(a.output,0);a.nativeVideo=false;}
        if(!surfaces.Values.Any(s=>s.nativeVideo)){
            videoTimer.Stop();
            if(moviePath!=null){
                try{File.Delete(moviePath);}catch(IOException){}catch(UnauthorizedAccessException){}
                movieKey=moviePath=null;
            }
        }
    }
    void CloseNative(Surface a){
        if(a.output==zero)return;
        UnbindNative(a);
        if(a.overlay!=null){a.overlay.RootVisualTarget=null;a.overlay.Close();a.overlay=null;}
        a.live.Dispose();
        Rust.aura_release(a.output,1);a.output=zero;
    }
}
