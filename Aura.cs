using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using Windows.Media.Control;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

class Aura : Form {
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
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out RectangleEdges r);
    struct RectangleEdges { public int left,top,right,bottom; }
    static readonly IntPtr zero=IntPtr.Zero;
    static string root=Application.StartupPath;
    static bool test,check;
    static CoreWebView2Environment env;
    WebView2 view=new WebView2();
    class Surface {
        public Form desk;
        public DockBar dock;public int dockX,dockY;
        public WebView2 live;
        public Rectangle bounds;
        public bool paused, sleeping, loading, audio, music, metrics, autoPause=true;
        public Point last;
    }
    Dictionary<int,Surface> surfaces=new Dictionary<int,Surface>();
    int selected;
    bool startup;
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
    string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    void Post(string text) { if(!view.IsDisposed && view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsString(text); }
    Screen[] Screens {get{return Screen.AllScreens.OrderByDescending(a=>a.Primary).ToArray();}}
    void Setup(){
        bool enabled=false;
        using(var k=Registry.CurrentUser.OpenSubKey(runKey)) enabled=k!=null&&k.GetValue("AuraWall")!=null;
        Post("screens "+string.Join(",",Screens.Select(a=>a.Bounds.Width+"×"+a.Bounds.Height))+" "+(enabled?"yes":"no")+" "+(startup?"boot":"manual"));
        startup=false; Status();
    }
    static async System.Threading.Tasks.Task<T> Finish<T>(Windows.Foundation.IAsyncOperation<T> op){
        for(int n=0;n<80&&op.Status==Windows.Foundation.AsyncStatus.Started;n++)await System.Threading.Tasks.Task.Delay(40);
        return op.GetResults();
    }
    bool previewMetrics,gpuBusy;
    string gpu="-";
    System.Diagnostics.InstanceDataCollection previous;
    void SampleGpu(){
        try{
            var sample=new System.Diagnostics.PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
            if(previous!=null){
                float usage=0;
                foreach(string name in sample.Keys){
                    if(!name.EndsWith("engtype_3D")||!previous.Contains(name))continue;
                    usage+=System.Diagnostics.CounterSample.Calculate(previous[name].Sample,sample[name].Sample);
                }
                gpu=Math.Max(0,Math.Min(100,(int)usage)).ToString();
            }
            previous=sample;
        }catch{gpu="-";}
    }
    async void Stats(object sender,EventArgs args){
        long i,k,u; GetSystemTimes(out i,out k,out u);
        long total=k+u;
        long cpu=100-100*(i-idle0)/Math.Max(1,total-total0);idle0=i;total0=total;
        ulong[] mem=new ulong[8];mem[0]=64;GlobalMemoryStatusEx(mem);
        if(!gpuBusy&&(previewMetrics||surfaces.Values.Any(a=>a.metrics&&!a.paused&&!a.sleeping))){
            gpuBusy=true;
            await System.Threading.Tasks.Task.Run((Action)SampleGpu);gpuBusy=false;if(IsDisposed)return;
        }
        var info="stats "+Math.Max(0,Math.Min(100,cpu))+" "+(mem[0]>>32)+" "+gpu+" "+title;
        Post(info);
        foreach(var a in surfaces.Values)if(!a.loading&&!a.paused&&!a.sleeping)a.live.CoreWebView2.PostWebMessageAsString(info);
        if(reading || !surfaces.Values.Any(a=>a.music)&&!previewMusic)return;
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
        else MessageBox.Show(this,s,"Aura");
    }
    Aura(bool boot){startup=boot;
        Text="Aura"; BackColor=Color.FromArgb(16,17,27);
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(1440,880); MinimumSize=new Size(900,580);
        if(test){ShowInTaskbar=false; ClientSize=new Size(1230,760); }
        else if(Screen.PrimaryScreen.WorkingArea.Width<1480 || Screen.PrimaryScreen.WorkingArea.Height<930) WindowState=FormWindowState.Maximized;
        Controls.Add(view);
        Shown+=async delegate{if(test)File.AppendAllText(Path.Combine(testPath,"trace.log"),"Shown ");
            try{
                string folder=(test||check)?Path.Combine(testPath,"testprofile"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall","Profile");
                env=await CoreWebView2Environment.CreateAsync(null,folder);
                if(test)File.AppendAllText(Path.Combine(testPath,"trace.log"),"env ");await Init(view,test?"?test":"");
            }catch(Exception e){Fail(e.ToString());}
        };
        if(!test){
            var menu=new ContextMenuStrip();
            menu.Items.Add("Open Aura",null,delegate{Restore();});
            menu.Items.Add("Pause / resume",null,delegate{Toggle();});
            menu.Items.Add("Stop wallpaper",null,delegate{Stop();Restore();});
            menu.Items.Add("Exit Aura",null,delegate{Close();});
            tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="Aura",ContextMenuStrip=menu};
            tray.DoubleClick+=delegate{Restore();};
            Resize+=delegate{if(WindowState==FormWindowState.Minimized && surfaces.Count>0) Hide();};
        }
        timer.Tick+=Tick;timer.Start();meter.Tick+=Stats;meter.Start();
        FormClosing+=delegate{timer.Stop();meter.Stop();spotify.Close();Stop();if(endpoint!=null)endpoint.Dispose();if(devices!=null)devices.Dispose();if(tray!=null)tray.Dispose();};
    }
    void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
    async System.Threading.Tasks.Task Init(WebView2 v,string query){
        v.Dock=DockStyle.Fill; v.DefaultBackgroundColor=BackColor;
        await v.EnsureCoreWebView2Async(env);
        var c=v.CoreWebView2;
        c.SetVirtualHostNameToFolderMapping("aura.local",Path.Combine(root,"ui"),CoreWebView2HostResourceAccessKind.Deny);
        c.Settings.AreDefaultContextMenusEnabled=false;
        c.Settings.AreDevToolsEnabled=false;
        c.Settings.AreBrowserAcceleratorKeysEnabled=false;
        c.Settings.IsStatusBarEnabled=false;
        c.NavigationStarting+=(o,e)=>{if(e.Uri!="https://aura.local/index.html"+(query??"?wall#"+surfaces.FirstOrDefault(x=>x.Value.live==v).Key))e.Cancel=true;};
        c.NewWindowRequested+=(o,e)=>e.Handled=true;
        c.WebMessageReceived+=async (o,e)=>{
            if(!e.Source.StartsWith("https://aura.local/index.html"))return;
            string msg=e.TryGetWebMessageAsString();
            Surface surface=surfaces.Values.FirstOrDefault(a=>a.live==v);
            if(test){
                if(msg=="ready"){Setup();if(Environment.GetCommandLineArgs().Contains("--workshop-test"))Post("test-workshop");}
                if(msg=="homeShot"||msg=="libraryShot"||msg=="avatarShot"||msg=="widgetsShot"){
                    using(var output=File.Create(Path.Combine(testPath,msg+".png")))await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,output);
                    return;
                }
                if(msg.StartsWith("fail")){Fail(msg);return;}
                if(surface!=null && msg=="loaded"){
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
                    msg+=" dock-layout";
                    using(var stream=File.Create(Path.Combine(testPath,"studio.png")))await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
                    File.WriteAllText(Path.Combine(testPath,"pass.txt"),msg);await Apply();
                }
                return;
            }
            if(v==view){
                if(msg.StartsWith("select ")){int j;if(int.TryParse(msg.Substring(7),out j)&&j>=0&&j<Screens.Length){selected=j;Status();}}
                if(msg=="apply")await Apply();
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
                    Setup();
                    if(check){
                        await System.Threading.Tasks.Task.Delay(1250);
                        var ui=await c.ExecuteScriptAsync("JSON.stringify([document.querySelector('h1').innerText,document.querySelectorAll('.tile').length,document.querySelector('.hero').innerText])");
                        File.WriteAllText(Path.Combine(testPath,"startup.txt"),ui);Close();return;
                    }
                }
                if(msg.StartsWith("features ")){previewAudio=msg.Contains("audio");previewMusic=msg.Contains("music");previewMetrics=msg.Contains("metrics");}
                if(msg.StartsWith("startup ")){
                    try{using(var k=Registry.CurrentUser.CreateSubKey(runKey)){
                        if(msg=="startup yes")k.SetValue("AuraWall","\""+Application.ExecutablePath+"\" --startup");
                        else k.DeleteValue("AuraWall",false);
                    }}catch(Exception ex){Fail(ex.Message);}Setup();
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
                if(msg.StartsWith("features ")){surface.audio=msg.Contains("audio");surface.music=msg.Contains("music");surface.metrics=msg.Contains("metrics");surface.autoPause=!msg.Contains("always");}
                if(msg=="loaded"){surface.loading=false;Status();Sync(surface);}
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
    void Status(){
        Surface a;Post("status "+selected+" "+(!surfaces.TryGetValue(selected,out a)?"off":a.loading?"loading":a.paused?"paused":"active"));
    }
    void Sync(Surface a){if(!a.loading)a.live.CoreWebView2.PostWebMessageAsString(a.paused||a.sleeping?"pause":"play");}
    void Toggle(){bool pause=surfaces.Values.Any(a=>!a.paused);foreach(var a in surfaces.Values){a.paused=pause;Sync(a);}Status();}
    void Remove(int id){
        Surface a;if(surfaces.TryGetValue(id,out a)){surfaces.Remove(id);if(a.dock!=null)a.dock.Dispose();a.desk.Dispose();}
        if(tray!=null)tray.Visible=surfaces.Count>0;
        Status();
    }
    void Stop(){foreach(int id in surfaces.Keys.ToArray())Remove(id);}
    void Tick(object o,EventArgs e){
        bool sample=previewAudio&&Visible||surfaces.Values.Any(a=>a.audio&&!a.paused&&!a.sleeping);
        string level="level 0";
        if(sample){
            try{
                if(devices==null)devices=new MMDeviceEnumerator();
                if(endpoint==null)endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
                level="level "+(int)(100*endpoint.AudioMeterInformation.MasterPeakValue);
            }catch{if(endpoint!=null)endpoint.Dispose();endpoint=null;}
            if(previewAudio&&Visible)Post(level);
        }
        ticks++;
        foreach(var pair in surfaces.ToArray()){
            var a=pair.Value;var desk=a.desk;var live=a.live;
            if(a.loading)continue;
            if(desk.IsDisposed||!desk.IsHandleCreated||GetParent(desk.Handle)==zero){Remove(pair.Key);Restore();continue;}
            Rectangle b=a.bounds;
            if(a.dock!=null && ticks%3==0){
                IntPtr foreground=GetForegroundWindow();
                bool desktop=foreground==FindWindow("Progman",null)||foreground==GetParent(desk.Handle)||FindWindowEx(foreground,zero,"SHELLDLL_DefView",null)!=zero||foreground==a.dock.Handle;
                if(desktop&&!a.dock.Visible){a.dock.Show();a.dock.BringToFront();}
                if(!desktop&&a.dock.Visible)a.dock.Hide();
            }
            if(ticks%15==0){
                var w=GetForegroundWindow();RectangleEdges r;
                bool full=a.autoPause&&w!=FindWindow("Progman",null)&&w!=GetParent(desk.Handle)&&FindWindowEx(w,zero,"SHELLDLL_DefView",null)==zero&&GetWindowRect(w,out r)&&r.left<=b.Left&&r.top<=b.Top&&r.right>=b.Right&&r.bottom>=b.Bottom;
                if(full!=a.sleeping){a.sleeping=full;Sync(a);}
            }
            if(a.paused||a.sleeping)continue;
            if(a.audio)live.CoreWebView2.PostWebMessageAsString(level);
            Point p;
            if(GetCursorPos(out p)&&p!=a.last){
                a.last=p;live.CoreWebView2.PostWebMessageAsString("pointer "+(p.X-b.X)+" "+(p.Y-b.Y)+" "+b.Width+" "+b.Height);
            }
        }
    }
    async System.Threading.Tasks.Task Apply(){
        int id=selected;
        Surface a;
        if(surfaces.TryGetValue(id,out a)){
            if(a.loading)return;
            a.loading=true;a.paused=false;a.live.CoreWebView2.PostWebMessageAsString("reload");return;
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
            var desk=new Form{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-10000,0),BackColor=BackColor};
            desk.Show(); Activate(); IntPtr h=desk.Handle;
            var live=new WebView2();
            a=new Surface{desk=desk,live=live,bounds=Screens[id].Bounds,loading=true};
            surfaces.Add(id,a);desk.Controls.Add(live);
            await Init(live,null);
            if(desk.IsDisposed)return;
            SetWindowLong(h,-16,(GetWindowLong(h,-16)&0x7fffffff)|0x40000000);
            SetParent(h,parent);
            if(GetParent(h)!=parent)throw new Exception("Windows could not attach the wallpaper.");
            SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000020|(raised?0x80000:0));
            if(raised&&!SetLayeredWindowAttributes(h,0,255,2))throw new Exception("Desktop layering failed.");
            Rectangle b=a.bounds;Point pt=b.Location;ScreenToClient(parent,ref pt);
            
            if(!SetWindowPos(h,raised?icons:zero,test?-20000:pt.X,pt.Y,b.Width,b.Height,0x10|0x20|0x40))throw new Exception("Unable to position the wallpaper.");
            live.CoreWebView2.Navigate("https://aura.local/index.html?wall#"+id);
            if(desk!=null && !test){tray.Visible=true;timer.Start();}
        }catch(Exception e){Remove(id);Fail(test?e.ToString():e.Message);}
    }
    [STAThread]static void Main(string[] args){
        test=args.Length>0&&args[0]=="--test";check=args.Contains("--check");if(check)Directory.CreateDirectory(testPath);
        if(test){Directory.CreateDirectory(testPath);File.WriteAllText(Path.Combine(testPath,"error.txt"),"");File.WriteAllText(Path.Combine(testPath,"pass.txt"),"");}bool first;
        using(var guard=new System.Threading.Mutex(true,(test||check)?"AuraWallpaperTest":"AuraWallpaperApp",out first)){
            if(!first){if(test||check)return;MessageBox.Show("Aura is already running. Check the system tray.");return;}
            Application.EnableVisualStyles();if(test)File.WriteAllText(Path.Combine(testPath,"trace.log"),"start ");if(test||check)Application.ThreadException+=(o,e)=>{
                Environment.ExitCode=1;
                File.WriteAllText(Path.Combine(testPath,"error.txt"),e.Exception.ToString());
                Application.Exit();
            };
            Application.Run(new Aura(args.Contains("--startup")));
        }
    }
}

