using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Windows.Forms;

partial class Aura {
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string StartupPreferences=@"Software\AuraWall";
    const string StartupName="AuraWall";

    static string StartupCommand(string executable){
        return "\""+executable+"\" --startup";
    }

    static string ReadStartup(RegistryKey user){
        using(var run=user.OpenSubKey(RunPath))
            return run==null?null:run.GetValue(StartupName) as string;
    }

    // A staged release must never replace the installed launcher in the Run key.
    static bool StagedPath(string path){
        return path!=null&&path.StartsWith(UpdateHome+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    static void RememberLauncher(){
        if(StagedPath(Application.ExecutablePath))return;
        using(var prefs=Registry.CurrentUser.CreateSubKey(StartupPreferences))
            prefs.SetValue("Launcher",Application.ExecutablePath);
    }
    static string Launcher(RegistryKey prefs,string executable,string previous,bool updated){
        if(!updated&&!StagedPath(executable))return executable;
        string saved=prefs.GetValue("Launcher") as string;
        if(!StagedPath(saved)&&File.Exists(saved))return saved;
        if(previous!=null&&previous.StartsWith("\"",StringComparison.Ordinal)&&previous.EndsWith("\" --startup",StringComparison.Ordinal)
            &&previous.Length>StartupCommand("").Length){
            string path=previous.Substring(1,previous.Length-StartupCommand("").Length);
            if(!StagedPath(path)&&File.Exists(path))return path;
        }
        return null;
    }
    // A missing entry after first launch is an opt-out, including external removal.
    // Older versions had no marker, so preserve their setting on migration.
    static bool RegisterStartup(RegistryKey user,string executable,bool fresh,bool updated,bool? choice){
        string previous=ReadStartup(user);
        using(var prefs=user.CreateSubKey(StartupPreferences)){
            bool first=prefs.GetValue("StartupInitialized")==null;
            bool enable=choice??(previous!=null||(first&&fresh));
            string launcher=Launcher(prefs,executable,previous,updated);
            if(launcher!=null)prefs.SetValue("Launcher",launcher);
            if(enable&&launcher==null)throw new IOException("Open the installed Aura.exe once to register startup.");
            string command=StartupCommand(launcher);
            string desired=enable?command:null;
            if(!string.Equals(previous,desired,StringComparison.OrdinalIgnoreCase)){
                using(var run=user.CreateSubKey(RunPath)){
                    if(enable)run.SetValue(StartupName,command,RegistryValueKind.String);
                    else run.DeleteValue(StartupName,false);
                }
                if(ReadStartup(user)!=desired)throw new IOException("Windows did not save the startup setting.");
            }
            if(first)prefs.SetValue("StartupInitialized",1,RegistryValueKind.DWord);
            return enable;
        }
    }

    static string StartupReport(RegistryKey user){
        var command=ReadStartup(user);
        if(command==null)return "Off. No sign-in entry for this Windows account.";
        using(var prefs=user.OpenSubKey(StartupPreferences)){
            string path=prefs==null?null:prefs.GetValue("Launcher") as string;
            if(!File.Exists(path)||StagedPath(path)||!string.Equals(command,StartupCommand(path),StringComparison.OrdinalIgnoreCase))
                return "Launcher missing or changed. Reopen the installed Aura.exe.";
            return "Registered for sign-in. Windows Startup Apps must also allow Aura. Launcher: "+path;
        }
    }
    void DiagnoseStartup(){
        try{
            startupEnabled=ReadStartup(Registry.CurrentUser)!=null;
            Post("startup-report "+StartupReport(Registry.CurrentUser));
        }catch(Exception ex){Post("startup-report "+ex.Message);}
    }
    void ConfigureStartup(bool? choice){
        try{
            startupEnabled=RegisterStartup(Registry.CurrentUser,Application.ExecutablePath,newProfile,
                Environment.GetCommandLineArgs().Contains("--updated"),choice);
            if(choice.HasValue||newProfile&&startupEnabled)
                Post(startupEnabled?"startup-state on":"startup-state off");
        }catch(Exception ex){
            Post("startup-state error "+ex.Message);
        }
        DiagnoseStartup();
    }

    // Exercise real registry reads and writes under an isolated, non-startup key.
    static void TestStartupRegistration(){
        string sandbox=@"Software\AuraStartupTest-"+Guid.NewGuid().ToString("N");
        try{
            using(var user=Registry.CurrentUser.CreateSubKey(sandbox)){
                string app=Application.ExecutablePath;
                string moved=Path.Combine(Path.GetTempPath(),"Aura with spaces","Aura.exe");
                Require(RegisterStartup(user,app,true,false,null),"New Windows profile");
                Require(ReadStartup(user)==StartupCommand(app),"Wrong sign-in command");
                Require(RegisterStartup(user,moved,false,true,null)&&ReadStartup(user)==StartupCommand(app),"Staged update replaced launcher");
                Require(!RegisterStartup(user,moved,false,true,false)&&StartupReport(user).StartsWith("Off."),"Staged opt-out");
                Require(RegisterStartup(user,moved,false,true,true)&&ReadStartup(user)==StartupCommand(app)&&StartupReport(user).Contains(app),"Staged re-enable");
                Require(!RegisterStartup(user,moved,false,true,false),"Staged second disable");
                Require(RegisterStartup(user,app,false,false,true),"Launcher restore");
                Require(RegisterStartup(user,moved,false,false,null)&&ReadStartup(user)=="\""+moved+"\" --startup","Moved installation");
                Require(StartupReport(user).StartsWith("Launcher missing"),"Missing launcher diagnostic");
                Require(!RegisterStartup(user,moved,false,false,false)&&ReadStartup(user)==null,"Disable startup");
                Require(!RegisterStartup(user,app,true,false,null)&&ReadStartup(user)==null,"Startup opt-out lost");
                Require(RegisterStartup(user,app,false,false,true),"Re-enable startup");
                using(var run=user.OpenSubKey(RunPath,true))run.DeleteValue(StartupName);
                Require(!RegisterStartup(user,app,false,false,null),"External removal ignored");
                using(var legacy=user.CreateSubKey("Legacy"))
                    Require(!RegisterStartup(legacy,app,false,false,null),"Existing opt-out lost on upgrade");
            }
        }finally{Registry.CurrentUser.DeleteSubKeyTree(sandbox,false);}
    }
}
