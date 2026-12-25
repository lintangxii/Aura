using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

partial class Aura {
    readonly System.Windows.Forms.Timer gameTimer=new System.Windows.Forms.Timer{Interval=2000};
    bool scanningGames;
    GameDetector detector;
    string detectedGame="";
    readonly Dictionary<string,string> profiles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    string GameMode {
        get {
            if(manualGame)return "adaptive";
            if(nativeTest||detectedGame=="")return "";
            string mode;
            return profiles.TryGetValue(detectedGame,out mode)?mode:"adaptive";
        }
    }
    void GameProfiles(string json){
        if(json.Length>16384)return;
        Dictionary<string,string> next;
        try{next=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(json);}
        catch(ArgumentException){return;}
        catch(InvalidOperationException){return;}
        profiles.Clear();
        if(next!=null)foreach(var pair in next){
            if(pair.Value=="play"||pair.Value=="live"||pair.Value=="freeze")
                profiles[pair.Key]=pair.Value;
        }
        CheckForeground();
    }
    void ReplaceDetector(GameDetector next){
        // A running scan owns its detector until its continuation returns.
        if(detector!=null&&!scanningGames)detector.Dispose();
        detector=next;
    }
    void ConfigureDetection(string rules){
        gameTimer.Stop();
        ReplaceDetector(rules==null?null:new GameDetector(rules));
        if(detector==null){SetDetectedGame("");return;}
        gameTimer.Start();
        ScanGames();
    }
    async void ScanGames(){
        var current=detector;
        if(current==null||scanningGames)return;
        scanningGames=true;
        try{
            string result=await Task.Run(()=>current.Find());
            if(!IsDisposed&&!Disposing&&current==detector)SetDetectedGame(result);
        }catch(System.ComponentModel.Win32Exception){} // Retry a failed snapshot next tick.
        finally{
            if(current!=detector)current.Dispose();
            scanningGames=false;
        }
    }
    void SetDetectedGame(string name){
        if(detectedGame==name)return;
        detectedGame=name;
        Post("detected "+name);
        if(gameSwitch!=null)gameSwitch.Text=name==""?"Gaming mode (manual)":"Keep paused after game exits";
        CheckForeground();
    }
}

sealed partial class GameDetector : IDisposable {
    static readonly StringComparer ignoreCase=StringComparer.OrdinalIgnoreCase;
    static readonly HashSet<string> known=new HashSet<string>((
        "cs2 dota2 Mindustry Unturned SlayTheSpire2 sts2 Minecraft.Windows RobloxPlayerBeta "+
        "supertuxkart openttd RimWorldWin64 ProjectZomboid64 NSUNSC StarRail GTA5 GTA5_Enhanced "+
        "RDR2 eldenring Cyberpunk2077 r5apex RocketLeague LeagueOfLegends Overwatch Terraria "+
        "BaldursGate3 bg3 bg3_dx11 witcher3 helldivers2 factorio Warframe.x64 GenshinImpact "+
        "Hades Hades2 StardewValley ForzaHorizon5 RustClient RainbowSix SiegeX").Split(' '),ignoreCase);
    readonly HashSet<string> include=new HashSet<string>(ignoreCase),exclude=new HashSet<string>(ignoreCase);
    readonly Dictionary<string,HashSet<string>> catalog=new Dictionary<string,HashSet<string>>(ignoreCase);
    DateTime refresh;
    readonly int session,self;
    internal GameDetector(string rules){
        using(var p=Process.GetCurrentProcess()){session=p.SessionId;self=p.Id;}
        foreach(var raw in rules.Split(',', ';')){
            var entry=raw.Trim();
            bool skip=entry.StartsWith("-");
            if(skip)entry=entry.Substring(1).Trim();
            if(entry.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))entry=entry.Substring(0,entry.Length-4);
            if(entry.Length>0)(skip?exclude:include).Add(entry);
        }
    }
    void RefreshCatalog(){
        if(DateTime.UtcNow<refresh)return;
        refresh=DateTime.UtcNow.AddMinutes(1);
        try{
            using(var root=Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")){
                if(root==null)return;
                catalog.Clear();
                foreach(var id in root.GetSubKeyNames()){
                    using(var child=root.OpenSubKey(id)){
                        if(child==null||!object.Equals(child.GetValue("Flags"),17))continue;
                        string path=child.GetValue("MatchedExeFullPath") as string;
                        if(string.IsNullOrEmpty(path)||path.IndexOfAny(Path.GetInvalidPathChars())>=0)continue;
                        string key=Path.GetFileNameWithoutExtension(path);
                        HashSet<string> paths;
                        if(!catalog.TryGetValue(key,out paths))catalog[key]=paths=new HashSet<string>(ignoreCase);
                        paths.Add(path);
                    }
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
    internal bool Matches(string name,string path){
        if(exclude.Contains(name))return false;
        if(include.Contains(name))return true;
        if(known.Contains(name)||ignoreCase.Equals(name,"League of Legends")||
            name.EndsWith("-Win64-Shipping",StringComparison.OrdinalIgnoreCase))return true;
        string lower=name.ToLowerInvariant();
        if(lower.Contains("launcher")||lower.Contains("helper")||lower.Contains("anticheat")||
            lower.Contains("crash")||lower.Contains("updater")||lower=="steam"||lower=="discord"||
            lower=="java"||lower=="javaw"||lower=="crosvm"||lower=="gamebar")return false;
        HashSet<string> paths;
        return path!=null&&catalog.TryGetValue(name,out paths)&&paths.Contains(path);
    }
    delegate bool WindowCallback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder title,int capacity);
    IntPtr javaWindow;
    static string JavaTitle(IntPtr w,int id){
        int pid;GetWindowThreadProcessId(w,out pid);
        if(pid!=id)return "";
        var title=new StringBuilder(128);
        GetWindowText(w,title,title.Capacity);
        string t=title.ToString();
        if(t=="Mindustry"||t.StartsWith("Mindustry "))return "Mindustry";
        if(t=="Minecraft"||t.StartsWith("Minecraft 1."))return "Minecraft";
        return "";
    }
    // Never classify every Java application as a game. Include minimized and hidden windows.
    string JavaGame(int id){
        string game="";
        EnumWindows(delegate(IntPtr w,IntPtr unused){
            game=JavaTitle(w,id);
            if(game!="")javaWindow=w;
            return game=="";
        },IntPtr.Zero);
        return exclude.Contains(game)?"":game;
    }
    // A wait handle identifies this process even if Windows later reuses its PID.
    // Restricted processes simply fall back to the normal snapshot on each poll.
    const uint Synchronize=0x00100000, WaitTimeout=258;
    [DllImport("kernel32.dll")] static extern SafeWaitHandle OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(SafeWaitHandle handle,uint milliseconds);
    SafeWaitHandle running;
    string activeName;
    int javaPid;
    public void Dispose(){
        if(running!=null){running.Dispose();running=null;}
    }
    string Track(int id,string game,bool java=false){
        running=OpenProcess(Synchronize,false,id);
        activeName=game;
        javaPid=java?id:0;
        return game;
    }
    internal string Find(){
        if(running!=null){
            if(!running.IsInvalid&&WaitForSingleObject(running,0)==WaitTimeout&&
               (javaPid==0||JavaTitle(javaWindow,javaPid)==activeName))return activeName;
            // Another game may already be open. Scan before reporting a resume.
            Dispose();
        }
        RefreshCatalog();
        var processes=Process.GetProcesses();
        try{
            foreach(var p in processes){
                try{
                    if(p.Id==self||p.SessionId!=session)continue;
                    string name=p.ProcessName;
                    if(exclude.Contains(name))continue;
                    if(Matches(name,null))return Track(p.Id,name);
                    if(ignoreCase.Equals(name,"java")||ignoreCase.Equals(name,"javaw")){
                        string title=JavaGame(p.Id);
                        if(title!="")return Track(p.Id,title,true);
                    }else if(catalog.ContainsKey(name)&&Matches(name,p.MainModule.FileName))return Track(p.Id,name);
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}
            }
        }finally{foreach(var p in processes)p.Dispose();}
        return "";
    }
}
