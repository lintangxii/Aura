using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Aura {
    // Only the editor owns a draft. Wallpaper forms and the tray outlive it.
    bool editorHidden, editorReady, hostStarted, exiting, savingDraft;
    string draft;
    int editorGeneration;
    Task<CoreWebView2Environment> environmentTask;
    int browserId;
    Task browserExit=Task.FromResult(false);
    readonly System.Threading.EventWaitHandle openSignal;
    const string SignalName="Local\\Aura.OpenEditor";
    readonly bool editorTest=check&&Environment.GetCommandLineArgs().Contains("--editor-test");

    async Task EnsureEnvironment(){
        // A new controller cannot use this profile during WebView2 shutdown.
        // Wait off the UI thread so native rendering and the tray stay responsive.
        await browserExit;
        if(env!=null||exiting)return;
        if(environmentTask==null){
            string folder=(test||check)?Path.Combine(testPath,"testprofile"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall","Profile");
            newProfile=!Directory.Exists(folder);
            environmentTask=CoreWebView2Environment.CreateAsync(null,folder);
        }
        var creating=environmentTask;
        try{env=await creating;}
        finally{if(environmentTask==creating)environmentTask=null;}
    }
    async Task OpenEditor(){
        if(view!=null||exiting)return;
        previewVisible=true;
        var editor=new WebView2();
        view=editor;
        Controls.Add(editor);
        try{
            await EnsureEnvironment();
            if(exiting)return;
            if(test)File.AppendAllText(Path.Combine(testPath,"trace.log"),"env ");
            await Init(editor,test?"?test":"");
        }catch(Exception ex){
            if(exiting)return;
            if(view==editor){view=null;editor.Dispose();DropUnusedEnvironment();}
            Fail(ex.ToString());
        }
    }
    void HideEditor(){
        if(exiting)return;
        editorHidden=true;
        ResetDashboard();
        editorGeneration++;
        tray.Visible=true;
        Hide();
        CheckForeground();
    }
    async void Restore(){
        if(exiting)return;
        editorHidden=false;
        editorGeneration++;
        quietStart=false;
        ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();
        CheckForeground();
        await OpenEditor();
    }
    string StopMarker {get{
        string home=check||test?testPath:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall");
        return Path.Combine(home,"stop-wallpapers");
    }}
    void StopFromTray(){
        // The library belongs to the editor. Persist this intent across tray exit
        // and let the next editor sync it before restoring screens.
        try{File.WriteAllText(StopMarker,"");}
        catch(IOException e){Fail(e.Message);return;}
        catch(UnauthorizedAccessException e){Fail(e.Message);return;}
        if(editorReady)Post("stop-all");
        Stop();
    }
    void DropUnusedEnvironment(){
        if(view!=null||surfaces.Values.Any(a=>a.live!=null))return;
        env=null;
        var id=browserId;
        browserId=0;
        if(id==0||exiting)return;
        browserExit=Task.Run(()=>{
            try{using(var process=System.Diagnostics.Process.GetProcessById(id))process.WaitForExit(15000);}
            catch(ArgumentException){} // Already exited.
            catch(InvalidOperationException){}
            catch(System.ComponentModel.Win32Exception){}
        });
    }
    bool EditorBusy(){
        return batchTarget>=0||surfaces.Values.Any(a=>a.loading||a.opening||a.pending!=null);
    }
    async Task ReleaseEditor(){
        if(!editorHidden||!editorReady||savingDraft||EditorBusy()||view==null||exiting)return;
        var editor=view;
        int generation=editorGeneration;
        savingDraft=true;
        try{
            // The JS queue may still be committing an all-screen apply or startup restore.
            var snapshot=await editor.CoreWebView2.ExecuteScriptAsync("window.auraDraft?.()");
            if(exiting||editor!=view||generation!=editorGeneration||!editorHidden||EditorBusy()||
               string.IsNullOrEmpty(snapshot)||snapshot=="null")return;
            draft=snapshot;
            editorReady=false;
            previewVisible=previewMetrics=previewMusic=previewAudio=false;
            view=null;
            Controls.Remove(editor);
            editor.Dispose();
            DropUnusedEnvironment();
        }catch(Exception ex){
            if(!exiting)System.Diagnostics.Trace.WriteLine(ex.Message);
        }finally{savingDraft=false;}
    }
    void EditorTick(){
        if(openSignal!=null&&openSignal.WaitOne(0))Restore();
        if(editorHidden&&editorReady&&!savingDraft)TryReleaseEditor();
    }
    async void TryReleaseEditor(){await ReleaseEditor();}
    async Task TestEditorLifecycle(){
        var screens=surfaces.Values.ToArray();
        for(int cycle=0;cycle<2;cycle++){
            var ids=env.GetProcessInfos().Select(p=>p.ProcessId).ToArray();
            Require(ids.Length>0,"Editor never started");
            await view.CoreWebView2.ExecuteScriptAsync("localStorage.reopenProof='ok';window.auraDraft().state.note='Unpublished draft'");
            var before=screens.Select(a=>Rust.aura_frames(a.output)).ToArray();
            HideEditor();
            for(int n=0;n<140;n++){
                await Task.Delay(100);
                if(view==null&&!System.Diagnostics.Process.GetProcessesByName("msedgewebview2").Any(p=>ids.Contains(p.Id)))break;
            }
            Require(view==null&&env==null,"Editor still attached");
            Require(!System.Diagnostics.Process.GetProcessesByName("msedgewebview2").Any(p=>ids.Contains(p.Id)),"WebView processes survived");
            for(int i=0;i<screens.Length;i++)Require(Rust.aura_frames(screens[i].output)>before[i],"Video stalled on editor close");
            SetManualGame(true);
            before=screens.Select(a=>Rust.aura_frames(a.output)).ToArray();
            await Task.Delay(850);
            Require(before.SequenceEqual(screens.Select(a=>Rust.aura_frames(a.output))),"Hidden gaming pause failed");
            SetManualGame(false);
            editorHidden=false;
            await OpenEditor();
            for(int n=0;n<140&&!editorReady;n++)await Task.Delay(100);
            Require(editorReady&&await view.CoreWebView2.ExecuteScriptAsync("localStorage.reopenProof==='ok'")=="true","Editor reopen failed");
            Require(await view.CoreWebView2.ExecuteScriptAsync("window.auraDraft().state.note==='Unpublished draft'")=="true","Lost unsaved draft");
            foreach(var screen in screens)Require(screen.nativeVideo&&screen.live==null,"Reopen changed wallpaper");
            NativeLog("PASS editor shutdown, no remaining WebView2 processes, tray gaming and reopen");
        }
    }
    async Task CheckDetachedFallback(){
        HideEditor();
        for(int n=0;n<60&&view!=null;n++)await Task.Delay(100);
        Require(view==null,"Tray did not release editor");
        int id=surfaces.Keys.First();
        var a=surfaces[id];
        await UseBrowser(id,a,"fixture");
        await WaitRenderer(id,false);
        Require(view==null,"Compatibility fallback reopened editor");
        StopFromTray();
        Require(view==null&&surfaces.Count==0&&File.Exists(StopMarker),"Tray stop reloaded the editor");
        editorHidden=false;
        await OpenEditor();
        for(int n=0;n<140&&(!editorReady||File.Exists(StopMarker));n++)await Task.Delay(100);
        Require(editorReady&&!File.Exists(StopMarker)&&await view.CoreWebView2.ExecuteScriptAsync("localStorage.stopped0==='yes'")=="true","Stop was not saved");
        NativeLog("PASS fallback and stop with editor closed");
    }
    void ClosingEditor(object sender,FormClosingEventArgs e){
        if(!exiting&&!check&&!test&&e.CloseReason==CloseReason.UserClosing&&surfaces.Count>0){
            e.Cancel=true;HideEditor();return;
        }
        exiting=true;
        if(openSignal!=null)openSignal.Dispose();
        ReplaceDetector(null);gameTimer.Dispose();StopUpdates();
        timer.Stop();meter.Stop();videoTimer.Stop();spotify.Close();Stop();
        if(endpoint!=null)endpoint.Dispose();
        if(devices!=null)devices.Dispose();
        if(tray!=null)tray.Dispose();
    }
}
