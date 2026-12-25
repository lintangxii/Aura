using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using Windows.Media.Control;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Aura : Form {
    [DllImport("user32.dll")] static extern IntPtr FindWindow(string c,string n);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string c,string n);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr w,int m,IntPtr a,IntPtr b,int flags,int timeout,out IntPtr result);
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr w,IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr w);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w,int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr w,int i,int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,int flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr w,uint key,byte alpha,int flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr w,ref Point p);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out RectangleEdges r);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out RectangleEdges r);
    struct RectangleEdges { public int left,top,right,bottom; }
    static readonly IntPtr zero=IntPtr.Zero;
    static string root=Application.StartupPath;
    static bool test,check;
    static CoreWebView2Environment env;
    WebView2 view;
    sealed class DesktopWindow:Form {
        protected override bool ShowWithoutActivation {get{return true;}}
    }
    class Surface {
        public Form desk;
        public DockBar dock;public int dockX,dockY;
        public WebView2 live;
        public CoreWebView2 Core {get{return live.CoreWebView2;}}
        public NativeScene scene;
        public string moviePath,token;
        public System.Threading.Tasks.TaskCompletionSource<bool> pending;
        public IntPtr output;
        public bool nativeVideo;
        public Rectangle bounds;
        public bool opening;
        public bool idle, paused, sleeping, loading, audio, music, metrics, pointer, autoPause=true;
        public bool Awake {get{return !loading&&!paused&&!sleeping;}}
        public bool gaming,visualizer,widgets;
        public bool WidgetsAwake {get{return !loading&&!paused&&(!sleeping||gaming);}}
        public bool SampleAudio {get{return audio&&(Awake||WidgetsAwake&&(nativeVideo||visualizer));}}
        public Point last;
    }
    Dictionary<int,Surface> surfaces=new Dictionary<int,Surface>();
    int selected;
    bool startup,quietStart;
    protected override bool ShowWithoutActivation {get{return quietStart;}}
    MMDeviceEnumerator devices;
    MMDevice endpoint;
    GlobalSystemMediaTransportControlsSessionManager sessions;
    Spotify spotify=new Spotify();
    bool reading;
    string title="";
    Timer meter=new Timer { Interval=1000 };
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] ulong[] memory);
    long idle0,total0;
    bool newProfile,startupEnabled;
    void Post(string text) { if(view!=null && !view.IsDisposed && view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsString(text); }
    Screen[] Screens {get{return Screen.AllScreens.OrderByDescending(a=>a.Primary).ToArray();}}
    void Setup(){
        bool enabled=startupEnabled;
        Post("screens "+string.Join(",",Screens.Select(a=>a.Bounds.Width+"×"+a.Bounds.Height))+" "+(enabled?"yes":"no")+" "+(startup?"boot":"manual"));
        if(!startup)Status();
        startup=false;
    }
    static async System.Threading.Tasks.Task<T> Finish<T>(Windows.Foundation.IAsyncOperation<T> op){
        for(int n=0;n<80&&op.Status==Windows.Foundation.AsyncStatus.Started;n++)await System.Threading.Tasks.Task.Delay(40);
        return op.GetResults();
    }
    bool previewMetrics,gpuBusy,previewSleeping,manualGame;
    bool allDisplays=true,previewVisible=true;
    bool PreviewAwake {get{return !previewSleeping&&previewVisible;}}
    ToolStripMenuItem gameSwitch;
    string gpu="-";
    Dictionary<string,System.Diagnostics.CounterSample> previous;
    int gpuTicksToSkip;
    bool GpuSampleDue(bool gaming){
        // Reading every Windows GPU engine is expensive. Average three meter
        // ticks while gaming, but keep CPU, RAM and media on the one-second tick.
        if(gaming&&gpuTicksToSkip>0){gpuTicksToSkip--;return false;}
        gpuTicksToSkip=gaming?2:0;
        return true;
    }
    static bool Is3DEngine(string name){
        return name.EndsWith("engtype_3D",StringComparison.OrdinalIgnoreCase);
    }
    void SampleGpu(){
        try{
            var sample=new System.Diagnostics.PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
            var next=new Dictionary<string,System.Diagnostics.CounterSample>();
            float usage=0;
            foreach(string name in sample.Keys){
                if(!Is3DEngine(name))continue;
                var value=sample[name].Sample;
                next[name]=value;
                System.Diagnostics.CounterSample old;
                if(previous!=null&&previous.TryGetValue(name,out old))usage+=System.Diagnostics.CounterSample.Calculate(old,value);
            }
            if(previous!=null)gpu=Math.Max(0,Math.Min(100,(int)usage)).ToString();
            previous=next;
        }catch{gpu="-";}
    }
    int widgetDelay;
    bool WidgetSampleDue(bool adaptive){
        if(adaptive&&widgetDelay>0){widgetDelay--;return false;}
        widgetDelay=adaptive?2:0;
        return true;
    }
    async void Stats(object sender,EventArgs args){
        if(!WidgetSampleDue(GameMode=="adaptive"))return;
        foreach(var screen in surfaces.Values){
            if(!screen.WidgetsAwake)continue;
            if(screen.nativeVideo)RefreshWeather(screen);
            else if(screen.gaming&&screen.widgets)screen.Core.PostWebMessageAsString("widget-tick");
        }
        bool stats=PreviewAwake&&previewMetrics||surfaces.Values.Any(a=>a.WidgetsAwake&&a.metrics);
        bool music=PreviewAwake&&previewMusic||surfaces.Values.Any(a=>a.WidgetsAwake&&a.music);
        if(!stats)gpuTicksToSkip=0;
        if(!stats&&!music)return;
        long i,k,u; GetSystemTimes(out i,out k,out u);
        long total=k+u;
        long cpu=100-100*(i-idle0)/Math.Max(1,total-total0);idle0=i;total0=total;
        ulong[] mem=new ulong[8];mem[0]=64;GlobalMemoryStatusEx(mem);
        if(!gpuBusy&&stats&&GpuSampleDue(GameMode=="live")){
            gpuBusy=true;
            await System.Threading.Tasks.Task.Run((Action)SampleGpu);gpuBusy=false;if(IsDisposed)return;
        }
        var info="stats "+Math.Max(0,Math.Min(100,cpu))+" "+(mem[0]>>32)+" "+gpu+" "+title;
        if(PreviewAwake&&(previewMetrics||previewMusic))Post(info);
        string system="CPU  "+Math.Max(0,Math.Min(100,cpu))+"%  "+(gpu=="-"?"":"GPU  "+gpu+"%  ")+"RAM  "+(mem[0]>>32)+"%";
        foreach(var a in surfaces.Values)if(a.WidgetsAwake&&(a.metrics||a.music)){
            if(a.nativeVideo){
                a.scene.system=system;
                DrawWidgets(a,0,false);
            }else a.Core.PostWebMessageAsString(info);
        }
        if(reading||!music)return;
        reading=true;
        try {
            if(spotify.Connected){await spotify.Update(null);title=spotify.Song;return;}
            if(sessions==null)sessions=await Finish(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var active=sessions.GetCurrentSession();
            if(active==null)title="";
            else {var data=await Finish(active.TryGetMediaPropertiesAsync());title=data.Title+" · "+data.Artist;}
        }catch{title="";}finally{reading=false;}
    }
    bool previewAudio,previewMusic;
        NotifyIcon tray;
    Timer timer=new Timer { Interval=50 };
    int ticks;
    static string testPath=Path.Combine(Path.GetTempPath(),"AuraTestView");
    void Fail(string s) {
        if(test||check){Environment.ExitCode=1;File.WriteAllText(Path.Combine(testPath,"error.txt"),s);Close();}
        else if(quietStart&&tray!=null)tray.ShowBalloonTip(5000,"Aura",s,ToolTipIcon.Warning);
        else MessageBox.Show(this,s,"Aura");
    }
    Aura(bool boot){quietStart=startup=boot&&!test;benchmark=test&&Environment.GetCommandLineArgs().Contains("--gaming-test");
        Text="Aura"; BackColor=Color.FromArgb(16,17,27);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(1440,880); MinimumSize=new Size(900,580);
        if(quietStart){ShowInTaskbar=false;WindowState=FormWindowState.Minimized;}
        else if(test){ShowInTaskbar=false; ClientSize=new Size(1230,760); }
        else if(Screen.PrimaryScreen.WorkingArea.Width<1480 || Screen.PrimaryScreen.WorkingArea.Height<930) WindowState=FormWindowState.Maximized;
        editorHidden=quietStart&&!check;
        if(!test&&!check)openSignal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,SignalName);
        Shown+=async delegate{if(test)File.AppendAllText(Path.Combine(testPath,"trace.log"),"Shown ");
            try{
                if(quietStart){
                    tray.Visible=true;Hide();
                    for(int n=0;n<120&&!IsDisposed;n++){
                        if(FindWindow("Progman",null)!=zero&&FindWindow("Shell_TrayWnd",null)!=zero)break;
                        await System.Threading.Tasks.Task.Delay(250);
                    }
                    if(IsDisposed)return;
                }
                await OpenEditor();
            }catch(Exception e){Fail(e.ToString());}
        };
        if(!test){
            var menu=new ContextMenuStrip();
            menu.Items.Add("Open Aura",null,delegate{Restore();});
            gameSwitch=new ToolStripMenuItem("Gaming mode (manual)"){CheckOnClick=true};
            gameSwitch.Click+=delegate{SetManualGame(gameSwitch.Checked);};
            menu.Items.Add(gameSwitch);
            menu.Items.Add("Pause / resume",null,delegate{Toggle();});
            menu.Items.Add("Stop wallpaper",null,delegate{StopFromTray();});
            menu.Items.Add("Exit Aura",null,delegate{exiting=true;Close();});
            tray=new NotifyIcon{Icon=Icon,Text="Aura",ContextMenuStrip=menu};
            tray.DoubleClick+=delegate{Restore();};
            Resize+=delegate{if(WindowState==FormWindowState.Minimized && surfaces.Count>0) Hide();};
        }
        gameTimer.Tick+=delegate{ScanGames();};
        FormClosing+=ClosingEditor;
        videoTimer.Tick+=VideoTick;timer.Tick+=Tick;timer.Start();meter.Tick+=Stats;meter.Start();
    }
    async System.Threading.Tasks.Task Init(WebView2 v,string query){
        v.Dock=DockStyle.Fill; v.DefaultBackgroundColor=BackColor;
        await v.EnsureCoreWebView2Async(env);
        var c=v.CoreWebView2;
        browserId=(int)c.BrowserProcessId;
        if(nativeEnabled&&v==view)await c.AddScriptToExecuteOnDocumentCreatedAsync("window.auraNative=true");
        if(benchmark)await c.AddScriptToExecuteOnDocumentCreatedAsync("window.auraBenchmark=true");
        if(v==view&&draft!=null)await c.AddScriptToExecuteOnDocumentCreatedAsync("window.auraResume=JSON.parse("+new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(draft)+")");
        if(nativeTest&&!hostStarted&&v==view)await c.AddScriptToExecuteOnDocumentCreatedAsync("window.auraNativeFixture=true");
        if(quietStart&&v==view)await c.AddScriptToExecuteOnDocumentCreatedAsync("window.auraQuietStart=true");
        if(v!=view||nativeEnabled)VideoRequests(c,v);
        c.SetVirtualHostNameToFolderMapping("aura.local",Path.Combine(root,"ui"),CoreWebView2HostResourceAccessKind.Deny);
        c.Settings.AreDefaultContextMenusEnabled=false;
        c.Settings.AreDevToolsEnabled=false;
        c.Settings.AreBrowserAcceleratorKeysEnabled=false;
        c.Settings.IsStatusBarEnabled=false;
        c.NavigationStarting+=(o,e)=>{if(e.Uri!="https://aura.local/index.html"+(query??"?wall#"+surfaces.FirstOrDefault(x=>x.Value.live==v).Key))e.Cancel=true;};
        c.NewWindowRequested+=(o,e)=>{
            e.Handled=true;
            // Only connect the specific wallpaper window requested by Apply.
            if(v!=view)return;
            foreach(var pair in surfaces){
                var s=pair.Value;
                if(!s.opening||e.Uri!="https://aura.local/index.html?wall#"+pair.Key)continue;
                e.NewWindow=s.Core;
                s.opening=false;
                break;
            }
        };
        c.WebMessageReceived+=async (o,e)=>{
            if(exiting||v.IsDisposed||!e.Source.StartsWith("https://aura.local/index.html"))return;
            string msg=e.TryGetWebMessageAsString();
            if(nativeEnabled&&v==view&&e.Source=="https://aura.local/index.html"&&msg.StartsWith("rust-")){NativeMessage(msg);return;}
            Surface surface=surfaces.Values.FirstOrDefault(a=>a.live==v);
            if(v==view&&nativeEnabled&&msg=="video-fallback"){Post(msg);return;}
            bool preferNative=v==view&&nativeEnabled&&msg.StartsWith("native-apply");
            if(preferNative)msg=msg.Substring(7);
            if(v==view&&(!test||testingVideo)&&msg.StartsWith("apply-screen ")){
                int target;
                if(!int.TryParse(msg.Substring(13),out target))return;
                Surface existing;
                if(target<0||target>=Screens.Length||(surfaces.TryGetValue(target,out existing)&&existing.loading)){
                    Post("screen-result "+target+" failed");return;
                }
                await Apply(target,preferNative);return;
            }
            if(v==view&&msg=="dashboard"){await Dashboard();return;}
            if(v==view&&msg.StartsWith("profiles ")){GameProfiles(msg.Substring(9));return;}
            if(test){
                if(msg=="ready"){Setup();if(Environment.GetCommandLineArgs().Contains("--workshop-test"))Post("test-workshop");}
                if(msg=="classicShot"||msg=="studioShot"||msg=="matchShot"||msg=="inkShot"||msg=="homeShot"||msg=="libraryShot"||msg=="avatarShot"||msg=="widgetsShot"){
                    using(var shot=File.Create(Path.Combine(testPath,msg+".png")))await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                    return;
                }
                if(msg.StartsWith("fail")){Fail(msg);return;}
                if(surface!=null && msg=="loaded"){
                    if(testingVideo){surface.loading=false;Sync(surface);ScreenApplied(surface);return;}
                    await System.Threading.Tasks.Task.Delay(800);
                    string info=await c.ExecuteScriptAsync("JSON.stringify([innerWidth,innerHeight,document.querySelector('#gl').width])");
                    string expected="["+surface.bounds.Width+","+surface.bounds.Height+","+surface.bounds.Width+"]";
                    if(GetParent(surface.desk.Handle)==zero || info.Trim('"')!=expected){
                        Fail("Unexpected desktop renderer dimensions: "+info+" expected "+expected);return;
                    }
                    File.AppendAllText(Path.Combine(testPath,"pass.txt")," desktop child "+GetParent(surface.desk.Handle)+" "+info);
                    if(selected==0&&Screens.Length>1){
                        selected=1;
                        await view.CoreWebView2.ExecuteScriptAsync("localStorage.pending1=localStorage.pending0");
                        await Apply();return;
                    }
                    if(benchmark)await Benchmark();
                    if(surfaces.Count>1){
                        var primary=surfaces[0];primary.loading=false;primary.paused=true;Sync(primary);
                        if(surface.paused||primary.desk.Handle==surface.desk.Handle)throw new Exception("Displays not independent");
                        Remove(1);
                        if(!primary.desk.IsHandleCreated)throw new Exception("Primary detached");
                        primary.paused=false;Sync(primary);
                        File.AppendAllText(Path.Combine(testPath,"pass.txt")," independent pause/remove");
                    }
                    Stop();File.AppendAllText(Path.Combine(testPath,"pass.txt")," complete");Close();return;
                }
                if(msg.StartsWith("pass")){
                    using(var bar=new DockBar(Screen.PrimaryScreen.Bounds,40,50)){
                        if(bar.Controls.Count<1 || !Screen.PrimaryScreen.Bounds.Contains(bar.Bounds))throw new Exception("Dock layout failed");
                    }
                    TestDock();msg+=" dock-layout dock-click";
                    using(var stream=File.Create(Path.Combine(testPath,"studio.png")))await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
                    File.WriteAllText(Path.Combine(testPath,"pass.txt"),msg);await Apply();
                }
                return;
            }
            if(v==view){
                if(msg.StartsWith("select ")){int j;if(int.TryParse(msg.Substring(7),out j)&&j>=0&&j<Screens.Length){selected=j;Status();}}
                if(msg=="game on"||msg=="game off")SetManualGame(msg=="game on");
                if(msg=="detect off")ConfigureDetection(null);
                if(msg.StartsWith("detect on "))ConfigureDetection(msg.Substring(10));
                if(msg=="scope all"||msg=="scope covered"){allDisplays=msg=="scope all";CheckForeground();}
                if(msg=="preview on"||msg=="preview off"){previewVisible=msg=="preview on";Budget(view,previewSleeping||!previewVisible);}
                if(msg.StartsWith("performance "))PerformanceSettings(msg);
                if(msg.StartsWith("update ")&&!check)UpdateCommand(msg);
                if(msg=="apply")await Apply(-1,preferNative);
                if(msg=="video-settings"){
                    foreach(var pair in surfaces.ToArray()){
                        var output=pair.Value;
                        if(output.nativeVideo&&!output.loading&&!output.desk.IsDisposed)
                            await OpenSurface(pair.Key,true,output.paused);
                    }
                }
                if(msg=="stopped-all"){
                    try{File.Delete(StopMarker);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                if(msg=="stop")Remove(selected);
                if(msg=="toggle"){Surface a;if(surfaces.TryGetValue(selected,out a)){a.paused=!a.paused;Sync(a);Status();}}
                if(msg=="dock-list")Post("apps "+DockBar.Names());
                if(msg=="dock-pick"){
                    try{
                        DockBar.Choose(this);
                        foreach(var screen in surfaces.Values)if(screen.dock!=null)DockAt(screen,screen.dockX,screen.dockY);
                        Post("apps "+DockBar.Names());
                    }catch(Exception ex){Fail(ex.Message);}
                }
                if(msg=="ready"){
                    bool firstReady=!hostStarted;
                    hostStarted=editorReady=true;
                    draft=null;
                    if(firstReady&&check&&quietStart&&!nativeTest)await c.ExecuteScriptAsync("localStorage.live0=JSON.stringify({name:'Startup test',bg:0,fx:'None',fps:30});localStorage.stopped0='no';localStorage.stopped1='yes'");
                    if(firstReady){
                        if(check)TestStartupRegistration();
                        else ConfigureStartup(null);
                    }
                    if(File.Exists(StopMarker))Post("stop-all");
                    Setup();Post(previewSleeping?"suspend":"wake");
                    Budget(view,previewSleeping||!previewVisible);
                    if(!check){
                        if(firstReady)StartUpdates();else ReportUpdate(updateStatus);
                        if(spotify.Connected)Post("spotify connected");
                    }
                    if(manualGame)Post("game on");
                    Post("detected "+detectedGame);
                    if(check&&firstReady){
                        await System.Threading.Tasks.Task.Delay(1250);
                        const int WM_GETICON=0x7F;
                        IntPtr small,large;
                        SendMessageTimeout(Handle,WM_GETICON,zero,zero,2,500,out small);
                        SendMessageTimeout(Handle,WM_GETICON,(IntPtr)1,zero,2,500,out large);
                        if(Icon==null||tray.Icon!=Icon||small==zero||large!=Icon.Handle){
                            Fail("Window or tray icon missing");return;
                        }
                        if(nativeTest){
                            try{await TestNativePlayback();}catch(Exception e2){Fail(e2.ToString());return;}
                        }else if(quietStart){
                            for(int n=0;n<60&&(!surfaces.ContainsKey(0)||surfaces[0].loading);n++)await System.Threading.Tasks.Task.Delay(200);
                            if(IsDisposed)return;
                            if(Visible||!tray.Visible||surfaces.Count!=1||!surfaces.ContainsKey(0)||surfaces[0].loading){
                                Fail("Startup restoration or tray visibility failed");return;
                            }
                        }
                        var ui=await view.CoreWebView2.ExecuteScriptAsync("JSON.stringify([document.querySelector('h1').innerText,document.querySelectorAll('.tile').length,document.querySelector('.hero').innerText])");
                        File.WriteAllText(Path.Combine(testPath,"startup.txt"),"registration, move, update, disable, re-enable, migration passed. "+(quietStart?"hidden tray, display restored, stopped display skipped ":"")+ui);Close();return;
                    }
                }
                if(msg.StartsWith("features ")){previewAudio=msg.Contains("audio");previewMusic=msg.Contains("music");previewMetrics=msg.Contains("metrics");}
                if(!check&&msg=="startup diagnose"){DiagnoseStartup();Setup();}
                if(!check&&(msg=="startup yes"||msg=="startup no")){
                    ConfigureStartup(msg=="startup yes");
                    Setup();
                }
                if(msg.StartsWith("spotify ")){
                    try{
                        if(msg=="spotify disconnect"){spotify.Close();spotify=new Spotify();title="";Post("spotify disconnected");}
                        else{await spotify.Connect(msg.Substring(8));Post("spotify connected");}
                    }catch(Exception ex){Post("spotify error "+ex.Message);}
                }
                if(msg.StartsWith("player ")&&spotify.Connected){
                    try{await spotify.Update(msg.Substring(7));}catch(Exception ex){Fail(ex.Message);}return;
                }
                if(msg.StartsWith("player ")&&sessions!=null){
                    try{var player=sessions.GetCurrentSession();if(player!=null){
                        if(msg=="player next")await Finish(player.TrySkipNextAsync());
                        if(msg=="player toggle")await Finish(player.TryTogglePlayPauseAsync());
                        if(msg=="player prev")await Finish(player.TrySkipPreviousAsync());
                    }}catch(Exception ex){Fail(ex.Message);}
                }
            }else if(surface!=null){
                if(msg.StartsWith("dock ")){
                    var coords=msg.Split(' ');int x,y;
                    if(coords.Length==3&&int.TryParse(coords[1],out x)&&int.TryParse(coords[2],out y))DockAt(surface,x,y);
                }
                if(msg.StartsWith("features ")){surface.audio=msg.Contains("audio");surface.visualizer=msg.Contains("visualizer");surface.widgets=msg.Contains("widgets");surface.music=msg.Contains("music");surface.metrics=msg.Contains("metrics");surface.pointer=msg.Contains("pointer");surface.autoPause=!msg.Contains("always");}
                if(msg=="video-fallback")Post(msg);
                if(msg=="loaded"){surface.loading=false;CheckForeground();Sync(surface);ScreenApplied(surface);Status();}
                if(msg.StartsWith("fail")){Remove(surfaces.First(pair=>pair.Value==surface).Key);Fail(msg);}
            }
        };
        if(test){c.NavigationCompleted+=(o,e)=>File.AppendAllText(Path.Combine(testPath,"trace.log"),e.WebErrorStatus.ToString());} if(query!=null)c.Navigate("https://aura.local/index.html"+query);
    }
    void DockAt(Surface a,int x,int y){
        if(a.dock!=null){a.dock.Dispose();a.dock=null;}
        a.dockX=x;a.dockY=y;
        if(x>=0&&x<=100&&y>=0&&y<=100)a.dock=new DockBar(a.bounds,x,y);
    }
    bool dashboardBusy;
    long dashboardTime;
    Dictionary<int,double> dashboardCpu;
    Dictionary<string,System.Diagnostics.CounterSample> dashboardGpu;
    readonly Dictionary<int,Tuple<Surface,ulong>> dashboardFrames=new Dictionary<int,Tuple<Surface,ulong>>();
    void ResetDashboard(){
        dashboardTime=0;dashboardCpu=null;dashboardGpu=null;dashboardFrames.Clear();
    }
    async System.Threading.Tasks.Task Dashboard(){
        if(dashboardBusy||editorHidden||WindowState==FormWindowState.Minimized)return;
        var editor=view;
        dashboardBusy=true;
        try{
            var now=System.Diagnostics.Stopwatch.GetTimestamp();
            double seconds=(now-dashboardTime)/(double)System.Diagnostics.Stopwatch.Frequency;
            if(dashboardTime!=0&&seconds<1)return;
            if(seconds>5)ResetDashboard();
            var processes=Cpu();
            long memory=0;
            foreach(int id in processes.Keys){
                try{using(var p=System.Diagnostics.Process.GetProcessById(id))memory+=p.PrivateMemorySize64;}
                catch(ArgumentException){}catch(InvalidOperationException){}
            }
            double? cpu=null;
            if(dashboardCpu!=null)cpu=processes.Where(p=>dashboardCpu.ContainsKey(p.Key)).Sum(p=>p.Value-dashboardCpu[p.Key])/(seconds*10*Environment.ProcessorCount);
            var gpu=await System.Threading.Tasks.Task.Run(()=>GpuCounters());
            if(editor!=view||editorHidden||IsDisposed)return;
            var next=new Dictionary<string,System.Diagnostics.CounterSample>();
            double? graphics=null,decode=null;
            if(gpu!=null)foreach(string name in gpu.Keys){
                bool graphicsEngine=Is3DEngine(name);
                if(!graphicsEngine&&!name.EndsWith("engtype_VideoDecode",StringComparison.OrdinalIgnoreCase))continue;
                if(!processes.Keys.Any(id=>name.StartsWith("pid_"+id+"_",StringComparison.OrdinalIgnoreCase)))continue;
                next[name]=gpu[name].Sample;
                System.Diagnostics.CounterSample old;
                if(dashboardGpu==null||!dashboardGpu.TryGetValue(name,out old))continue;
                var usage=System.Diagnostics.CounterSample.Calculate(old,next[name]);
                if(graphicsEngine)graphics=(graphics??0)+usage;else decode=(decode??0)+usage;
            }
            var displays=new List<object>();
            foreach(var entry in surfaces.OrderBy(p=>p.Key).ToArray()){
                var a=entry.Value;
                ulong frames=0;
                bool available=!a.loading;
                if(available&&a.nativeVideo)frames=Rust.aura_frames(a.output);
                else if(available&&a.Awake)available=ulong.TryParse(await a.Core.ExecuteScriptAsync("window.auraFrameCount?.()"),out frames);
                if(editor!=view||editorHidden||IsDisposed)return;
                Tuple<Surface,ulong> before;
                double? fps=null;
                if(!a.loading&&!a.Awake)fps=0;
                else if(available&&dashboardFrames.TryGetValue(entry.Key,out before)&&before.Item1==a&&frames>=before.Item2)fps=(frames-before.Item2)/seconds;
                if(available&&a.Awake)dashboardFrames[entry.Key]=Tuple.Create(a,frames);
                else dashboardFrames.Remove(entry.Key);
                displays.Add(new {id=entry.Key+1,engine=a.nativeVideo?"Rust":"WebView2",fps,
                    state=a.loading?"Loading":a.paused?"Paused":a.idle?"Idle":a.Awake?"Playing":a.WidgetsAwake?"Widgets only":"Sleeping"});
            }
            dashboardCpu=processes;dashboardTime=now;dashboardGpu=next;
            Post("dashboard "+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {cpu,graphics,decode,memory=memory/1048576,displays}));
        }catch(InvalidOperationException){ResetDashboard();}
        catch(COMException){ResetDashboard();}
        catch(System.ComponentModel.Win32Exception){ResetDashboard();}
        finally{dashboardBusy=false;}
    }
    void Status(){
        Surface a;Post("status "+selected+" "+(!surfaces.TryGetValue(selected,out a)?"off":a.loading?"loading":a.paused?"paused":"active"));
        ReportSleep();
    }
    void ReportSleep(){
        Surface a;
        Post("sleep "+selected+" "+(surfaces.TryGetValue(selected,out a)&&a.sleeping?(a.idle?"idle":"yes"):"no"));
    }
    void Sync(Surface a){if(!a.loading){
            if(a.nativeVideo){NativePlayback(a);return;}
            a.Core.PostWebMessageAsString(a.paused||a.sleeping?"pause":"play");
            Budget(a.Core,!a.Awake);
        }}
    void Toggle(){bool pause=surfaces.Values.Any(a=>!a.paused);foreach(var a in surfaces.Values){a.paused=pause;Sync(a);}Status();}
    void DisposeSurface(int id){
        dashboardFrames.Remove(id);
        Surface a;if(!surfaces.TryGetValue(id,out a))return;
        surfaces.Remove(id);
        CloseNative(a);
        if(a.dock!=null)a.dock.Dispose();
        a.desk.Dispose();
        DropUnusedEnvironment();
    }
    void Remove(int id){
        if(batchTarget==id){batchTarget=-1;Post("screen-result "+id+" failed");}
        DisposeSurface(id);
        if(tray!=null)tray.Visible=editorHidden||quietStart||surfaces.Count>0;
        Status();
    }
    void Stop(){foreach(int id in surfaces.Keys.ToArray())Remove(id);}
    void SetManualGame(bool on){
        manualGame=on;
        if(gameSwitch!=null)gameSwitch.Checked=on;
        Post(on?"game on":"game off");
        CheckForeground();
    }
    bool CoversDisplay(IntPtr window,Rectangle screen){
        if(window==zero||window==Handle||IsIconic(window))return false;
        RectangleEdges r,client;
        if(!GetWindowRect(window,out r)||!Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom).Contains(screen))return false;
        // Maximized windows can extend past the monitor while leaving the taskbar visible.
        if(!GetClientRect(window,out client)||client.right<screen.Width||client.bottom<screen.Height)return false;
        var name=new System.Text.StringBuilder(128);
        GetClassName(window,name,name.Capacity);
        string kind=name.ToString();
        return kind!="WorkerW"&&kind!="Progman"&&kind!="Shell_TrayWnd"&&kind!="Shell_SecondaryTrayWnd";
    }
    void CheckForeground(){
        IntPtr w=GetForegroundWindow();
        bool desktop=w!=zero&&(w==FindWindow("Progman",null)||FindWindowEx(w,zero,"SHELLDLL_DefView",null)!=zero||
            surfaces.Values.Any(a=>!a.loading&&a.desk.IsHandleCreated&&
            (GetParent(a.desk.Handle)==w||a.dock!=null&&a.dock.IsHandleCreated&&a.dock.Handle==w)));
        var covered=new HashSet<Rectangle>();
        foreach(var screen in Screen.AllScreens){
            var b=screen.Bounds;
            if(test){
                if(simulatedGame.HasValue&&simulatedGame.Value.Contains(b))covered.Add(b);
                continue;
            }
            // A game can stay fullscreen on one monitor while another has focus.
            var center=new Point(b.Left+b.Width/2,b.Top+b.Height/2);
            if((!desktop&&CoversDisplay(w,b))||CoversDisplay(GetAncestor(WindowFromPoint(center),2),b))covered.Add(b);
        }
        if(nativeTest)covered.Clear();
        bool fullscreen=covered.Count>0;
        string mode=GameMode;
        bool gaming=mode!=""&&mode!="play";
        bool liveWidgets=gaming&&mode!="freeze";
        var windows=smartIdle&&mode==""&&surfaces.Count>0?(test||nativeTest?simulatedWindows:OpaqueWindows()):null;
        bool suspend=gaming||fullscreen||(!test&&(!Visible||WindowState==FormWindowState.Minimized));
        if(suspend!=previewSleeping){
            previewSleeping=suspend;
            Post(suspend?"suspend":"wake");Budget(view,suspend||!previewVisible);
        }
        foreach(var a in surfaces.Values){
            if(a.loading||a.desk.IsDisposed||!a.desk.IsHandleCreated)continue;
            bool idle=windows!=null&&!covered.Contains(a.bounds)&&FullyCovered(Screen.FromRectangle(a.bounds).WorkingArea,windows);
            bool sleep=gaming||idle||mode!="play"&&a.autoPause&&fullscreen&&(allDisplays||covered.Contains(a.bounds));
            if(sleep!=a.sleeping||idle!=a.idle||liveWidgets!=a.gaming){
                a.gaming=liveWidgets;
                a.idle=idle;
                a.sleeping=sleep;Sync(a);
                Surface current;
                if(surfaces.TryGetValue(selected,out current)&&a==current)ReportSleep();
            }
            if(a.dock!=null){
                bool show=desktop&&!fullscreen&&!test&&(!hideDock||a.dock.Near(Cursor.Position));
                if(show&&!a.dock.Visible){a.dock.Show();a.dock.BringToFront();}
                if(!show&&a.dock.Visible&&!a.dock.MenuOpen)a.dock.Hide();
            }
        }
    }
    void Tick(object o,EventArgs e){
        EditorTick();
        if(timer.Interval>=200||++ticks%5==0)CheckForeground();
        bool sample=previewAudio&&PreviewAwake||surfaces.Values.Any(a=>a.SampleAudio);
        timer.Interval=sample&&GameMode=="adaptive"?100:sample||surfaces.Values.Any(a=>a.Awake&&a.pointer)?50:250;
        string level="level 0";
        if(sample){
            try{
                if(devices==null)devices=new MMDeviceEnumerator();
                if(endpoint==null)endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
                level="level "+(int)(100*endpoint.AudioMeterInformation.MasterPeakValue);
            }catch{if(endpoint!=null)endpoint.Dispose();endpoint=null;}
            if(previewAudio&&PreviewAwake)Post(level);
        }
        foreach(var pair in surfaces.ToArray()){
            var a=pair.Value;var desk=a.desk;
            if(a.loading)continue;
            if(desk.IsDisposed||!desk.IsHandleCreated||GetParent(desk.Handle)==zero){Remove(pair.Key);if(!editorHidden)Restore();continue;}
            Rectangle b=a.bounds;
            if(!a.WidgetsAwake)continue;
            if(a.nativeVideo){
                if(a.audio||a.scene.minute!=DateTime.Now.Minute)DrawWidgets(a,a.audio?int.Parse(level.Substring(6))/100f:0,a.audio);
                continue;
            }
            if(a.SampleAudio)a.Core.PostWebMessageAsString(level);
            Point p;
            if(a.Awake&&a.pointer&&GetCursorPos(out p)&&p!=a.last){
                a.last=p;a.Core.PostWebMessageAsString("pointer "+(p.X-b.X)+" "+(p.Y-b.Y)+" "+b.Width+" "+b.Height);
            }
        }
    }
    int batchTarget=-1;
    void ScreenApplied(Surface surface){
        Surface target;
        if(batchTarget<0||!surfaces.TryGetValue(batchTarget,out target)||target!=surface)return;
        Post("screen-result "+batchTarget+" ok");
        batchTarget=-1;
    }
    System.Threading.Tasks.Task Apply(int target=-1,bool native=false){
        if(target>=0)batchTarget=target;
        return OpenSurface(target<0?selected:target,native,false);
    }
    async System.Threading.Tasks.Task OpenSurface(int id,bool native,bool paused){
        string fallback=null;
        Surface a;
        if(surfaces.TryGetValue(id,out a)){
            if(a.loading)return;
            if(native&&a.nativeVideo){
                try{await LoadNative(id,a,paused);}catch(Exception e){fallback=e.Message;}
                if(fallback!=null)await UseBrowser(id,a,fallback);
                return;
            }
            if(!native&&a.live!=null){
                a.loading=true;a.paused=paused;a.Core.PostWebMessageAsString("reload");return;
            }
            // A renderer switch is not a stop. Keep pending and batch state intact.
            DisposeSurface(id);
        }
        try{
            IntPtr prog=FindWindow("Progman",null),result;
            if(prog==zero)throw new Exception("Windows Explorer desktop unavailable.");
            SendMessageTimeout(prog,0x052C,(IntPtr)13,(IntPtr)1,2,1500,out result);
            IntPtr icons=FindWindowEx(prog,zero,"SHELLDLL_DefView",null);
            bool raised=icons!=zero && (GetWindowLong(prog,-20)&0x200000)!=0;
            IntPtr parent=raised?prog:zero;
            if(!raised){
                IntPtr w=zero;
                while((w=FindWindowEx(zero,w,null,null))!=zero){
                    if(FindWindowEx(w,zero,"SHELLDLL_DefView",null)!=zero){parent=FindWindowEx(zero,w,"WorkerW",null);break;}
                }
            }
            if(parent==zero)throw new Exception("No compatible wallpaper layer was found. Try restarting Explorer.");
            var desk=new DesktopWindow{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-10000,0),BackColor=BackColor};
            desk.Show(); if(!quietStart)Activate(); IntPtr h=desk.Handle;
            var live=native?null:new WebView2();
            a=new Surface{desk=desk,live=live,paused=paused,bounds=Screens[id].Bounds,loading=true};
            surfaces.Add(id,a);
            if(live!=null){
                desk.Controls.Add(live);
                await EnsureEnvironment();
                if(desk.IsDisposed)return;
                await Init(live,null);
            }
            if(desk.IsDisposed)return;
            SetWindowLong(h,-16,(GetWindowLong(h,-16)&0x7fffffff)|0x40000000);
            SetParent(h,parent);
            if(GetParent(h)!=parent)throw new Exception("Windows could not attach the wallpaper.");
            SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000020|(raised?0x80000:0));
            if(raised&&!SetLayeredWindowAttributes(h,0,255,2))throw new Exception("Desktop layering failed.");
            Rectangle b=a.bounds;Point pt=b.Location;ScreenToClient(parent,ref pt);
            
            if(!SetWindowPos(h,raised?icons:zero,test||check?-20000:pt.X,pt.Y,b.Width,b.Height,0x10|0x20|0x40))throw new Exception("Unable to position the wallpaper.");
            if(native){
                if(Rust.aura_attach(h,b.Width,b.Height)!=1)throw new Exception("Native display setup failed.");
                a.output=h;
                await LoadNative(id,a,paused);
                return;
            }
            string uri="https://aura.local/index.html?wall#"+id;
            a.opening=true;
            if(view!=null&&(editorReady||test))await view.CoreWebView2.ExecuteScriptAsync("void window.open('"+uri+"','_blank')");
            if(a.opening&&!desk.IsDisposed){
                a.opening=false;a.Core.Navigate(uri);
            }
            if(desk!=null && !test){tray.Visible=true;timer.Start();}
        }catch(Exception e){
            if(a!=null&&a.desk.IsDisposed)return;
            if(native&&a!=null)fallback=e.Message;
            else{Remove(id);Fail(test||check?e.ToString():e.Message);}
        }
        if(fallback!=null)await UseBrowser(id,a,fallback);
    }
    [STAThread]static void Main(string[] args){
        if(args.Length==1&&args[0]=="--dock-probe"){Environment.ExitCode=23;return;}
        test=args.Length>0&&args[0]=="--test";check=args.Contains("--check");if(check)Directory.CreateDirectory(testPath);
        if(!test&&!check&&!args.Contains("--updated")&&!args.Contains("--skip-update")&&LaunchNewer(args.Contains("--startup")))return;
        if(test){Directory.CreateDirectory(testPath);File.WriteAllText(Path.Combine(testPath,"error.txt"),"");File.WriteAllText(Path.Combine(testPath,"pass.txt"),"");}bool first;
        using(var guard=new System.Threading.Mutex(true,(test||check)?"AuraWallpaperTest":"AuraWallpaperApp",out first)){
            if(!first){if(test||check||args.Contains("--startup"))return;try{using(var signal=System.Threading.EventWaitHandle.OpenExisting(SignalName))signal.Set();}
                catch(System.Threading.WaitHandleCannotBeOpenedException){MessageBox.Show("Aura is already running. Check the system tray.");}return;}
            Application.EnableVisualStyles();if(test)File.WriteAllText(Path.Combine(testPath,"trace.log"),"start ");if(test||check)Application.ThreadException+=(o,e)=>{
                Environment.ExitCode=1;
                File.AppendAllText(Path.Combine(testPath,"error.txt"),e.Exception.ToString()+Environment.NewLine);
                Application.ExitThread();
            };
            Application.Run(new Aura(args.Contains("--startup")));
        }
    }
}

