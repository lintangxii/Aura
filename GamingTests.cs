using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class GameDetector {
    internal static void TestTracking(){
        using(var detector=new GameDetector(""))
        using(var window=new Form{Text="Mindustry",ShowInTaskbar=false}){
            // A hidden Java game may return to a launcher without exiting.
            detector.javaWindow=window.Handle;
            detector.Track(detector.self,"Mindustry",true);
            var original=detector.running;
            if(detector.Find()!="Mindustry"||original.IsClosed)
                throw new InvalidOperationException("Lost hidden game");
            window.Text="Launcher";
            detector.Find();
            if(!original.IsClosed)throw new InvalidOperationException("Retained stale game handle");
        }
    }
}

partial class Aura {
    bool benchmark,testingVideo;

    async Task CheckVideoPlayback(bool sleeping){
        for(int attempt=0;attempt<50;attempt++){
            await Task.Delay(120);
            int sources=0,mirrors=0,released=0;
            foreach(var s in surfaces.Values){
                if(s.loading)continue;
                string state=await s.live.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                    const info=window.videoProbe?.(), v=document.querySelector('video');
                    if(info?.role==='paused'&&!v.hasAttribute('src'))return 3;
                    if(!(window.auraFrameCount?.()>0))return 0;
                    if(info?.role==='mirror'&&info.frames>0&&!v.hasAttribute('src'))return 2;
                    return info?.role==='source'&&!v.paused&&v.videoWidth===96?1:0;
                })()");
                if(state=="1")sources++;
                if(state=="2")mirrors++;
                if(state=="3")released++;
            }
            if(sleeping?released==surfaces.Count:sources==1&&mirrors==surfaces.Count-1)return;
        }
        throw new Exception(sleeping?"Video decoder retained during gaming":"Shared video playback failed");
    }

    async Task TestVideoPlayback(){
        testingVideo=true;
        foreach(var s in surfaces.Values)
            await s.live.CoreWebView2.ExecuteScriptAsync("import('./video.js').then(m=>window.videoProbe=m.videoInfo)");
        if(surfaces.Count==2){
            await view.CoreWebView2.ExecuteScriptAsync("window.testAllScreens().catch(e=>window.allScreensPassed=e.message)");
            string result="null";
            for(int i=0;i<120&&result=="null";i++){
                await Task.Delay(100);
                result=await view.CoreWebView2.ExecuteScriptAsync("window.allScreensPassed");
            }
            Require(result=="true","Apply all screens failed "+result);
            File.AppendAllText(Path.Combine(testPath,"pass.txt")," apply-all-screens");
        }else{
            await view.CoreWebView2.ExecuteScriptAsync("localStorage.pending0=window.testVideoScene");
            surfaces[0].loading=true;
            surfaces[0].live.CoreWebView2.PostWebMessageAsString("reload");
        }
        await CheckVideoPlayback(false);
        SetDetectedGame("Video test");
        await CheckVideoPlayback(true);
        SetDetectedGame("");
        await CheckVideoPlayback(false);
        File.AppendAllText(Path.Combine(testPath,"pass.txt")," video-playback decoder-release resume");
    }
    Rectangle? simulatedGame;
    List<Rectangle> simulatedWindows;
    static byte[] UpdateFixture(string extra){
        using(var stream=new MemoryStream()){
            using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Create,true)){
                foreach(string file in new[]{"Aura.exe","Aura.exe.config","NAudio.dll","ui/index.html","ui/app.js","ui/engine.js","ui/video.js","WebView2Loader.dll","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll",extra})
                    using(var target=zip.CreateEntry("Aura/"+file).Open()){
                        if(!file.StartsWith(".."))using(var source=File.OpenRead(Path.Combine(root,file)))source.CopyTo(target);
                    }
            }
            return stream.ToArray();
        }
    }
    async Task TestUpdates(){
        Version version;
        var release=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<ReleaseInfo>(
            "{\"tag_name\":\"v9.0.0\",\"assets\":[{\"id\":3,\"name\":\"Aura-9.0.0-Windows.zip\",\"size\":123,\"digest\":\"sha256:"+new string('0',64)+"\"}]}");
        Require(SelectAsset(release,out version)!=null,"Matching GitHub release");
        release.draft=true;Require(SelectAsset(release,out version)==null,"Draft release");
        release.draft=false;release.prerelease=true;Require(SelectAsset(release,out version)==null,"Preview release");
        release.prerelease=false;release.tag_name="0.1.0";Require(SelectAsset(release,out version)==null,"Old release");
        var good=UpdateFixture("readme.txt");
        var path=Path.Combine(UpdateHome,Guid.NewGuid().ToString("N"));
        Require(File.Exists(Path.Combine(ExtractRelease(good,Digest(good),path),"Aura.exe")),"Valid archive");
        bool rejected=false;
        try{ExtractRelease(good,"wrong",path+"2");}catch(InvalidDataException){rejected=true;}
        Require(rejected&&!Directory.Exists(path+"2"),"Checksum rejection");
        var bad=UpdateFixture("../../outside");
        rejected=false;
        try{ExtractRelease(bad,Digest(bad),path+"3");}catch(InvalidDataException){rejected=true;}
        Require(rejected,"Unsafe archive path");
        SavePrivate("test-access","fixture");
        Require(ReadPrivate("test-access")=="fixture","Local account encryption");
        UpdateCommand("update reset");
        File.WriteAllText(UpdateFile("auto"),"on");
        release.tag_name="v9.0.0";
        release.assets[0].digest=Digest(good);
        release.assets[0].size=good.Length;
        var metadata=System.Text.Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(release));
        await RunUpdate(true,(endpoint,token,binary)=>Task.FromResult(binary?good:metadata));
        Require(LaunchNewer(false),"Staged version did not launch: "+updateStatus);
        string stage;
        Require(ValidStage(out stage)!=null,"No receipt");
        File.Delete(Path.Combine(stage,"ui","engine.js"));
        Require(!LaunchNewer(false)&&repairNeeded,"Incomplete stage launched");
        await RunUpdate(true,(endpoint,token,binary)=>Task.FromResult(binary?new byte[1]:metadata));
        Require(!File.Exists(UpdateFile("checked"))&&!LaunchNewer(false),"Interrupted download blocked retry");
        await RunUpdate(true,(endpoint,token,binary)=>Task.FromResult(binary?good:metadata));
        Require(LaunchNewer(false)&&!repairNeeded&&File.Exists(UpdateFile("checked")),"Redownload failed");
        Require(ValidStage(out stage)!=null,"Missing repaired stage");
        File.AppendAllText(Path.Combine(stage,"ui","index.html"),"corrupt");
        Require(!LaunchNewer(false),"Corrupt file accepted");
        File.WriteAllText(UpdateFile("current"),"interrupted");
        await RunUpdate(true,(endpoint,token,binary)=>Task.FromResult(binary?good:metadata));
        Require(LaunchNewer(false),"Damaged update pointer not replaced");
        File.AppendAllText(Path.Combine(testPath,"pass.txt")," interrupted-download staged-repair");
        UpdateCommand("update reset");
        Require(!Automatic&&!LaunchNewer(false),"Rollback retained active update");
    }
    static void Require(bool ok,string reason){
        if(!ok)throw new InvalidOperationException(reason);
    }
    Dictionary<int,double> Cpu(){
        var result=new Dictionary<int,double>();
        foreach(int id in (env==null?Enumerable.Empty<int>():env.GetProcessInfos().Select(i=>i.ProcessId)).Concat(new[]{Process.GetCurrentProcess().Id}).Distinct()){
            try{using(var p=Process.GetProcessById(id))result[id]=p.TotalProcessorTime.TotalMilliseconds;}
            catch(ArgumentException){}
        }
        return result;
    }
    static System.Diagnostics.InstanceDataCollection GpuCounters(){
        try{return new PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];}
        catch{return null;}
    }
    static string GpuUsage(InstanceDataCollection before,InstanceDataCollection after,Dictionary<int,double> processes){
        if(before==null||after==null)return "unavailable";
        double sum=0;int matches=0;
        foreach(string name in after.Keys){
            if(!Is3DEngine(name)||!before.Contains(name)||!processes.Keys.Any(pid=>name.StartsWith("pid_"+pid+"_",StringComparison.OrdinalIgnoreCase)))continue;
            sum+=CounterSample.Calculate(before[name].Sample,after[name].Sample);matches++;
        }
        return matches==0?"unavailable":sum.ToString("F2")+"%";
    }
    async Task<int[]> Frames(){
        var counts=new List<int>();
        foreach(var v in new[]{view}.Concat(surfaces.Values.Select(s=>s.live))){
            var raw=await v.CoreWebView2.ExecuteScriptAsync("window.auraFrames || 0");
            counts.Add(int.Parse(raw));
        }
        return counts.ToArray();
    }
    async Task<int> Measure(string name){
        await Task.Delay(1300);
        var gpu=GpuCounters();
        var before=await Frames();
        var first=Cpu();var clock=Stopwatch.StartNew();
        await Task.Delay(4000);
        var last=Cpu();clock.Stop();
        var after=await Frames();
        var usage=GpuUsage(gpu,GpuCounters(),last);
        var diff=after.Select((n,i)=>n-before[i]).ToArray();
        double cpu=last.Where(p=>first.ContainsKey(p.Key)).Sum(p=>p.Value-first[p.Key])*100/clock.Elapsed.TotalMilliseconds/Environment.ProcessorCount;
        File.AppendAllText(Path.Combine(testPath,"performance.txt"),name+" CPU "+cpu.ToString("F2")+"% GPU3D "+usage+" frames [editor, displays] "+string.Join(",",diff)+Environment.NewLine);
        return diff.Sum();
    }
    void TestDock(){
        string config=Path.Combine(testPath,"test-launchers.txt");
        File.WriteAllText(config,"missing.exe");
        Require(DockBar.ResolveTargets(config).Length>0,"Dock missing-target fallback failed");
        File.WriteAllLines(config,new[]{Application.ExecutablePath,Application.ExecutablePath,"gone.exe"});
        var targets=DockBar.ResolveTargets(config);
        Require(targets.Length==1&&targets[0]==Application.ExecutablePath,"Dock deduplication failed");
        var grouped=new[]{new DockBar.Entry{File=Application.ExecutablePath,Folder="Tools",Divider=true},
            new DockBar.Entry{File=Path.Combine(Environment.SystemDirectory,"notepad.exe"),Folder="Tools"}};
        File.WriteAllText(config,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(grouped));
        var entries=DockBar.Items(config);
        Require(entries.Length==2&&entries[0].Divider&&entries[1].Folder=="Tools","Dock metadata");
        using(var group=new DockBar(Screen.PrimaryScreen.Bounds,50,50,entries,null)){
            Require(group.Controls.Count==1&&group.Near(group.Location)&&!group.Near(new Point(-12000,-12000)),"Folder layout and auto-hide");
        }
        int clicks=0;
        using(var dock=new DockBar(Screen.PrimaryScreen.Bounds,0,100,targets,child=>{
            Require(child.WaitForExit(5000)&&child.ExitCode==23,"Dock process failed");
            clicks++;
        })){
            Require(Screen.PrimaryScreen.WorkingArea.Contains(dock.Bounds),"Dock edge clamp");
            dock.Location=new Point(-12000,-12000);
            dock.Show();
            Require(dock.Running(Application.ExecutablePath),"Running marker missing");
            ((Button)dock.Controls[0]).PerformClick();
            Require(clicks==1,"Expected exactly one dock click");
        }
    }
    async Task Benchmark(){
        await TestUpdates();
        GameDetector.TestTracking();
        widgetDelay=0;
        Require(WidgetSampleDue(true)&&!WidgetSampleDue(true)&&!WidgetSampleDue(true)&&WidgetSampleDue(true)&&WidgetSampleDue(false),"Adaptive widget cadence");
        gpuTicksToSkip=0;
        Require(GpuSampleDue(true)&&!GpuSampleDue(true)&&!GpuSampleDue(true)&&GpuSampleDue(true),"Gaming GPU sample interval");
        Require(GpuSampleDue(false)&&GpuSampleDue(false),"Immediate GPU sampling on resume");
        var games=new GameDetector("Custom Racer.exe, -dota2.exe, -Ignored-Win64-Shipping");
        Require(games.Matches("CUSTOM RACER",null)&&games.Matches("CS2",null)&&games.Matches("supertuxkart",null),"Game detection names");
        Require(!games.Matches("Dota2",null)&&!games.Matches("Ignored-Win64-Shipping",null),"Game exclusion");
        Require(!games.Matches("steam",null)&&!games.Matches("javaw",null)&&!games.Matches("EpicGamesLauncher",null),"Launcher or generic runtime detected");
        Require(Is3DEngine("pid_1_engtype_3d")&&Is3DEngine("pid_2_engtype_3D")&&!Is3DEngine("pid_1_engtype_copy"),"GPU engine detection");
        using(var window=new Form{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(-12000,-12000,800,600)}){
            window.Show();
            var bounds=window.Bounds;
            Require(CoversDisplay(window.Handle,bounds),"Unfocused fullscreen detection");
            Require(!CoversDisplay(window.Handle,new Rectangle(bounds.X,bounds.Y,801,600)),"Partial coverage treated as fullscreen");
            Require(!CoversDisplay(FindWindow("Progman",null),Screen.PrimaryScreen.Bounds),"Desktop treated as fullscreen");
        }
        File.WriteAllText(Path.Combine(testPath,"performance.txt"),"");
        foreach(var a in surfaces.Values){a.loading=false;a.sleeping=false;Sync(a);}
        var work=Screen.PrimaryScreen.WorkingArea;
        int middle=work.Left+work.Width/2;
        simulatedWindows=new List<Rectangle>{Rectangle.FromLTRB(work.Left,work.Top,middle,work.Bottom),Rectangle.FromLTRB(middle+1,work.Top,work.Right,work.Bottom)};
        CheckForeground();Require(!surfaces[0].idle,"Visible one-pixel gap");
        simulatedWindows.Add(Rectangle.FromLTRB(middle,work.Top,middle+1,work.Bottom));
        CheckForeground();Require(surfaces[0].idle&&surfaces[0].sleeping&&surfaces.Where(p=>p.Key!=0).All(p=>p.Value.Awake),"Tiled windows per display");
        PerformanceSettings("performance memory");
        Require(surfaces[0].Awake,"Idle opt-out");
        simulatedWindows=null;PerformanceSettings("performance idle memory");
        foreach(string mode in new[]{"Classic","Studio","Ink"}){
            string args=mode=="Classic"?"'Classic',0":mode=="Studio"?"'Studio',0":"'Studio',1";
            foreach(var v in new[]{view}.Concat(surfaces.Values.Select(s=>s.live)))
                await v.CoreWebView2.ExecuteScriptAsync("window.auraStyle("+args+")");
            Require(await Measure(mode)>0,"No frames in "+mode);
        }
        simulatedGame=Screen.PrimaryScreen.Bounds;
        CheckForeground();
        Require(surfaces.Values.All(a=>a.sleeping)&&previewSleeping,"Fullscreen did not stop all displays");
        Require(await Measure("fullscreen")==0,"Frames submitted during gaming");
        foreach(var a in surfaces.Values){
            Require(a.live.CoreWebView2.MemoryUsageTargetLevel.ToString()=="Low","Memory budget");
            Require(await a.live.CoreWebView2.ExecuteScriptAsync("window.auraTrimmed")== "0","GPU geometry not released");
        }
        allDisplays=false;CheckForeground();
        Require(surfaces[0].sleeping&&surfaces.Where(p=>p.Key!=0).All(p=>!p.Value.sleeping),"Covered-display scope");
        surfaces[0].autoPause=false;CheckForeground();
        Require(!surfaces[0].sleeping,"Scene override ignored");
        SetDetectedGame("First");
        Require(surfaces.Values.All(a=>a.sleeping),"Game did not suspend every display");
        GameProfiles("{\"first\":\"play\"}");
        Require(surfaces.Values.All(a=>a.Awake),"Play profile failed to override fullscreen");
        SetManualGame(true);
        Require(surfaces.Values.All(a=>!a.Awake&&a.WidgetsAwake),"Manual override failed");
        SetManualGame(false);
        GameProfiles("{\"First\":\"freeze\"}");
        Require(surfaces.Values.All(a=>!a.Awake&&!a.WidgetsAwake),"Frozen profile updated widgets");
        GameProfiles("{\"First\":\"live\"}");
        Require(GameMode=="live"&&surfaces.Values.All(a=>!a.Awake&&a.WidgetsAwake),"Live profile failed");
        GameProfiles("{}");
        simulatedGame=null;SetDetectedGame("Second");
        Require(previewSleeping&&surfaces.Values.All(a=>a.sleeping),"Resumed between games");
        SetManualGame(true);SetDetectedGame("");
        Require(surfaces.Values.All(a=>a.sleeping),"Game exit cleared manual Gaming mode");
        SetDetectedGame("First");SetManualGame(false);
        Require(surfaces.Values.All(a=>a.sleeping),"Manual switch overrode running game");
        surfaces[0].paused=true;
        SetDetectedGame("");
        Require(!previewSleeping&&surfaces.Values.All(a=>!a.sleeping)&&surfaces[0].paused,"Last game exit lost pause state");
        surfaces[0].paused=false;
        simulatedGame=Screen.PrimaryScreen.Bounds;surfaces[0].autoPause=true;
        SetDetectedGame("First");SetDetectedGame("");
        Require(surfaces[0].sleeping,"Game exit overrode fullscreen pause");
        SetManualGame(true);simulatedGame=null;CheckForeground();
        Require(surfaces.Values.All(a=>a.sleeping),"Windowed gaming mode");
        surfaces[0].autoPause=true;allDisplays=true;
        surfaces[0].paused=true;SetManualGame(false);
        Require(!surfaces[0].sleeping&&surfaces[0].paused,"Lost manual pause");
        surfaces[0].paused=false;Sync(surfaces[0]);
        Require(await Measure("resumed")>0,"Rendering failed to resume");
        await TestVideoPlayback();
        Require(surfaces.Values.All(a=>a.live.CoreWebView2.MemoryUsageTargetLevel.ToString()=="Normal"),"Memory budget not restored");
        File.AppendAllText(Path.Combine(testPath,"pass.txt")," gaming auto-detection smart-idle trim update-validation staged-launch rollback");
    }
}
