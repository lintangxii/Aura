using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Aura {
    bool benchmark;
    Rectangle? simulatedGame;
    static void Require(bool ok,string reason){
        if(!ok)throw new InvalidOperationException(reason);
    }
    Dictionary<int,double> Cpu(){
        var result=new Dictionary<int,double>();
        foreach(int id in env.GetProcessInfos().Select(i=>i.ProcessId).Concat(new[]{Process.GetCurrentProcess().Id}).Distinct()){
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
        int clicks=0;
        using(var dock=new DockBar(Screen.PrimaryScreen.Bounds,0,100,targets,child=>{
            Require(child.WaitForExit(5000)&&child.ExitCode==23,"Dock process failed");
            clicks++;
        })){
            Require(Screen.PrimaryScreen.WorkingArea.Contains(dock.Bounds),"Dock edge clamp");
            dock.Location=new Point(-12000,-12000);
            dock.Show();
            ((Button)dock.Controls[0]).PerformClick();
            Require(clicks==1,"Expected exactly one dock click");
        }
    }
    async Task Benchmark(){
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
        simulatedGame=Screen.PrimaryScreen.Bounds;
        CheckForeground();
        Require(surfaces.Values.All(a=>a.sleeping)&&previewSleeping,"Fullscreen did not stop all displays");
        Require(await Measure("fullscreen")==0,"Frames submitted during gaming");
        allDisplays=false;CheckForeground();
        Require(surfaces[0].sleeping&&surfaces.Where(p=>p.Key!=0).All(p=>!p.Value.sleeping),"Covered-display scope");
        surfaces[0].autoPause=false;CheckForeground();
        Require(!surfaces[0].sleeping,"Scene override ignored");
        SetDetectedGame("First");
        Require(surfaces.Values.All(a=>a.sleeping),"Game did not suspend every display");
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
        File.AppendAllText(Path.Combine(testPath,"pass.txt")," gaming auto-detection");
    }
}
