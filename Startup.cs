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

    // A missing entry after first launch is an opt-out, including external removal.
    // Older versions had no marker, so preserve their setting on migration.
    static bool RegisterStartup(RegistryKey user,string executable,bool fresh,bool updated,bool? choice){
        string previous=ReadStartup(user);
        using(var prefs=user.CreateSubKey(StartupPreferences)){
            bool first=prefs.GetValue("StartupInitialized")==null;
            bool enable=choice??(previous!=null||(first&&fresh));
            string command=StartupCommand(executable);
            // Keep sign-in pointed at the original launcher when running a staged update.
            if(updated&&previous!=null&&previous.EndsWith("\" --startup",StringComparison.Ordinal)
                &&previous.StartsWith("\"",StringComparison.Ordinal)&&previous.Length>StartupCommand("").Length
                &&File.Exists(previous.Substring(1,previous.Length-StartupCommand("").Length)))command=previous;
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

    void ConfigureStartup(bool? choice){
        try{
            startupEnabled=RegisterStartup(Registry.CurrentUser,Application.ExecutablePath,newProfile,
                Environment.GetCommandLineArgs().Contains("--updated"),choice);
            if(choice.HasValue||newProfile&&startupEnabled)
                Post(startupEnabled?"startup-state on":"startup-state off");
        }catch(Exception ex){
            Post("startup-state error "+ex.Message);
        }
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
                Require(RegisterStartup(user,moved,false,false,null)&&ReadStartup(user)=="\""+moved+"\" --startup","Moved installation");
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
