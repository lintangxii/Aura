using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

partial class Aura {
    static readonly Version Release=new Version("0.4.5");
    static string UpdateHome {get{if(test||check)return Path.Combine(testPath,"updates");return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall","Updates");}}
    static string UpdateFile(string name){return Path.Combine(UpdateHome,name);}
    const string api="https://api.github.com/repos/lintangxii/Aura/releases/";
    readonly Timer updateTimer=new Timer{Interval=3600000};
    bool updating,updatesStopped;
    internal class ReleaseAsset {public long id{get;set;}public string name{get;set;}public string digest{get;set;}public long size{get;set;}}
    internal class ReleaseInfo {public string tag_name{get;set;}public bool prerelease{get;set;}public bool draft{get;set;}public ReleaseAsset[] assets{get;set;}}
    static Version ParseVersion(string tag){
        Version version;
        return tag!=null&&Regex.IsMatch(tag,@"^v?\d+\.\d+\.\d+$")&&Version.TryParse(tag.TrimStart('v'),out version)?version:null;
    }
    static ReleaseAsset SelectAsset(ReleaseInfo info,out Version version){
        version=ParseVersion(info.tag_name);
        if(info.draft||info.prerelease||version==null||version<=Release)return null;
        string expected="Aura-"+version+"-Windows.zip";
        return (info.assets??new ReleaseAsset[0]).FirstOrDefault(a=>a.id>0&&a.name==expected&&a.size>0&&a.size<=134217728&&Regex.IsMatch(a.digest??"","^sha256:[a-fA-F0-9]{64}$"));
    }
    static string Digest(byte[] bytes){
        using(var sha=SHA256.Create())return "sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    static string ExtractRelease(byte[] bytes,string digest,string directory){
        if(!string.Equals(Digest(bytes),digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Digest mismatch");
        if(Directory.Exists(directory))throw new IOException("Destination already exists");
        Directory.CreateDirectory(directory);
        long total=0;
        using(var archive=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
            if(archive.Entries.Count>4096)throw new InvalidDataException();
            foreach(var entry in archive.Entries){
                string name=entry.FullName;
                if(!name.StartsWith("Aura/",StringComparison.Ordinal)||name.Contains("\\")||name.Contains(":")||
                    name.Split('/').Any(s=>s==".."||s=="."||s.EndsWith(" ")||s.EndsWith(".")))throw new InvalidDataException();
                if(name.EndsWith("/"))continue;
                if(entry.Length>536870912-total)throw new InvalidDataException();
                total+=entry.Length;
                string file=Path.GetFullPath(Path.Combine(directory,name));
                if(!file.StartsWith(Path.GetFullPath(directory)+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var input=entry.Open())using(var output=new FileStream(file,FileMode.CreateNew)){
                    var buffer=new byte[65536];long count=0;int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0){
                        count+=n;if(count>entry.Length)throw new InvalidDataException();
                        output.Write(buffer,0,n);
                    }
                    if(count!=entry.Length)throw new InvalidDataException();
                }
            }
        }
        string folder=Path.Combine(directory,"Aura");
        foreach(string name in new[]{"Aura.exe","Aura.exe.config","NAudio.dll","ui/index.html","ui/app.js","ui/engine.js","ui/video.js","WebView2Loader.dll","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll"})
            if(!File.Exists(Path.Combine(folder,name)))throw new InvalidDataException();
        if(System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(folder,"Aura.exe")).Name!="Aura")throw new InvalidDataException();
        // Persist a receipt only after all files have been written and checked.
        File.WriteAllText(Path.Combine(directory,"receipt"),Receipt(folder));
        return folder;
    }
    static string Receipt(string folder){
        var entries=new List<string>();
        foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories).OrderBy(s=>s,StringComparer.Ordinal)){
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(file))
                entries.Add(file.Substring(folder.Length)+":"+BitConverter.ToString(sha.ComputeHash(input)));
        }
        return Digest(Encoding.UTF8.GetBytes(string.Join("\n",entries)));
    }
    static bool repairNeeded;
    static Version ValidStage(out string folder){
        folder=null;
        if(!File.Exists(UpdateFile("current")))return null;
        try{
            var parts=ReadPrivate("current").Split('|');
            var version=ParseVersion(parts[0]);
            if(version!=null&&version<=Release)return null;
            if(version==null||parts.Length!=2||!Regex.IsMatch(parts[1],"^[a-f0-9]{32}$"))throw new InvalidDataException();
            var directory=UpdateFile(parts[1]);
            var candidate=Path.Combine(directory,"Aura");
            if(!File.Exists(Path.Combine(candidate,"Aura.exe"))||
                File.ReadAllText(Path.Combine(directory,"receipt"))!=Receipt(candidate))throw new InvalidDataException();
            folder=candidate;
            return version;
        }catch(Exception){
            // Keep the stable launcher usable. The next successful stage atomically replaces current.
            repairNeeded=true;
            return null;
        }
    }
    static void SavePrivate(string name,string value){
        Directory.CreateDirectory(UpdateHome);
        string file=UpdateFile(name),temp=UpdateFile(Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(value),Encoding.UTF8.GetBytes(name),DataProtectionScope.CurrentUser));
        if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
    }
    static string ReadPrivate(string name){
        if(!File.Exists(UpdateFile(name)))return "";
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(UpdateFile(name)),Encoding.UTF8.GetBytes(name),DataProtectionScope.CurrentUser));
    }
    static bool LaunchNewer(bool boot){
        try{
            string folder;
            if(ValidStage(out folder)==null)return false;
            if(!test&&!check)RememberLauncher();
            string args=test?"--dock-probe":boot?"--startup --updated":"--updated";
            using(var process=Process.Start(new ProcessStartInfo(Path.Combine(folder,"Aura.exe"),args){WorkingDirectory=folder,UseShellExecute=false}))
                return process!=null&&(!test||process.WaitForExit(5000)&&process.ExitCode==23);
        }catch(Exception){return false;}
    }
    static async Task<byte[]> Fetch(string endpoint,string token,bool binary){
        using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
        using(var client=new HttpClient(handler){MaxResponseContentBufferSize=binary?134217728:2097152,Timeout=TimeSpan.FromMinutes(2)}){
            Uri url=new Uri(api+endpoint);
            for(int hop=0;hop<4;hop++){
                using(var req=new HttpRequestMessage(HttpMethod.Get,url)){
                    req.Headers.UserAgent.ParseAdd("Aura/"+Release);
                    req.Headers.Accept.ParseAdd(binary?"application/octet-stream":"application/vnd.github+json");
                    if(hop==0&&token.Length!=0)req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
                    using(var res=await client.SendAsync(req).ConfigureAwait(false)){
                        if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){
                            url=new Uri(url,res.Headers.Location);
                            if(url.Scheme!="https"||!url.IsDefaultPort||url.UserInfo!=""||
                                !(url.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)||url.Host.EndsWith(".github.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
                            continue;
                        }
                        if(res.StatusCode==System.Net.HttpStatusCode.NotFound)throw new FileNotFoundException();
                        res.EnsureSuccessStatusCode();
                        return await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    }
                }
            }
            throw new InvalidDataException();
        }
    }
    string updateStatus="Version "+Release;
    bool Automatic {get{return File.Exists(UpdateFile("auto"));}}
    void ReportUpdate(string message){
        updateStatus=message;
        if(!updatesStopped)Post("updates "+(Automatic?"on ":"off ")+message);
    }
    void StartUpdates(){
        updateTimer.Tick+=delegate{CheckDaily();};updateTimer.Start();
        ReportUpdate(repairNeeded?"Incomplete update. Check now to download again.":updateStatus);CheckDaily();
    }
    void CheckDaily(){
        if(Automatic&&(repairNeeded||DateTime.UtcNow-File.GetLastWriteTimeUtc(UpdateFile("checked"))>=TimeSpan.FromDays(1)))CheckRelease(true);
    }
    void StopUpdates(){updatesStopped=true;updateTimer.Dispose();}
    void UpdateCommand(string msg){
        try{
            Directory.CreateDirectory(UpdateHome);
            switch(msg){
                case "update on":File.WriteAllText(UpdateFile("auto"),"on");CheckRelease(true);break;
                case "update off":File.Delete(UpdateFile("auto"));ReportUpdate("Automatic updates off");break;
                case "update check":CheckRelease(false);break;
                case "update access":
                    using(var form=new Form{Text="Aura / GitHub Releases",ClientSize=new System.Drawing.Size(460,150),StartPosition=FormStartPosition.CenterParent}){
                        var field=new TextBox{Left=16,Top=63,Width=425,UseSystemPasswordChar=true};
                        var save=new Button{Text="Save",Left=340,Top=104,DialogResult=DialogResult.OK};
                        form.Controls.AddRange(new Control[]{field,save,new Label{Left=16,Top=15,Width=425,Height=45,Text="Optional read-only token for lintangxii/Aura (Contents: Read). Encrypted for this Windows account. Save a blank field to remove."}});
                        form.AcceptButton=save;
                        if(form.ShowDialog(this)==DialogResult.OK){
                            if(field.Text.Trim()=="")File.Delete(UpdateFile("access"));else SavePrivate("access",field.Text.Trim());
                            ReportUpdate("GitHub access updated. Check again.");
                        }
                    }
                    break;
                case "update reset":File.Delete(UpdateFile("auto"));File.Delete(UpdateFile("current"));ReportUpdate("Use the original Aura.exe after exiting to roll back.");break;
            }
        }catch(Exception){ReportUpdate("Could not save update preferences.");}
    }
    async void CheckRelease(bool automatic){await RunUpdate(automatic,Fetch);}
    async Task RunUpdate(bool automatic,Func<string,string,bool,Task<byte[]>> fetch){
        if(updating){ReportUpdate(updateStatus);return;}
        updating=true;
        try{
            ReportUpdate("Checking GitHub Releases…");
            string token=ReadPrivate("access");
            if(automatic)File.Delete(UpdateFile("checked"));
            byte[] metadata=await fetch("latest",token,false);
            if(updatesStopped)return;
            var info=new JavaScriptSerializer().Deserialize<ReleaseInfo>(Encoding.UTF8.GetString(metadata));
            Version version;
            var asset=SelectAsset(info,out version);
            if(version==null||info.draft||info.prerelease)throw new InvalidDataException();
            if(version<=Release){if(automatic)File.WriteAllText(UpdateFile("checked"),"");ReportUpdate("Aura "+Release+" is up to date.");return;}
            if(asset==null)throw new InvalidDataException();
            string staged;
            var pending=ValidStage(out staged);
            if(pending!=null&&pending>=version){if(automatic)File.WriteAllText(UpdateFile("checked"),"");ReportUpdate("Version "+version+" is ready on next launch.");return;}
            if(!automatic&&MessageBox.Show(this,"Install Aura "+version+" for the next launch?","Aura update",MessageBoxButtons.YesNo)!=DialogResult.Yes){ReportUpdate("Version "+version+" available.");return;}
            if(automatic&&!Automatic)return;
            ReportUpdate("Downloading Aura "+version+"…");
            byte[] bytes=await fetch("assets/"+asset.id,token,true);
            if(bytes.LongLength!=asset.size)throw new InvalidDataException();
            string id=Guid.NewGuid().ToString("N");
            await Task.Run(()=>ExtractRelease(bytes,asset.digest,UpdateFile(id)));
            if(updatesStopped||automatic&&!Automatic)return;
            SavePrivate("current",version+"|"+id);
            repairNeeded=false;
            if(automatic)File.WriteAllText(UpdateFile("checked"),"");
            ReportUpdate("Version "+version+" installed. Exit and reopen Aura.");
        }catch(FileNotFoundException){ReportUpdate("No visible release. For private releases set GitHub access.");}
        catch(InvalidDataException){ReportUpdate("Invalid release or checksum. Current version kept.");}
        catch(Exception){ReportUpdate("Update failed. Check access, connection and disk space.");}
        finally{updating=false;}
    }
}
