using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

sealed class DockBar:Form {
    static readonly string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall","launchers.txt");
    static string[] Targets(){
        return ResolveTargets(path);
    }
    internal static string[] ResolveTargets(string file){
        try{
            if(File.Exists(file)){
                var saved=File.ReadLines(file).Where(Valid).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToArray();
                if(saved.Length!=0)return saved;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return new[]{"notepad.exe","calc.exe"}.Select(n=>Path.Combine(Environment.SystemDirectory,n)).Where(Valid).ToArray();
    }
    static bool Valid(string f){
        return f.Length>3 && f[1]==':' && f[2]=='\\' && f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && File.Exists(f);
    }
    public static string Names(){return string.Join(" · ",Targets().Select(f=>Path.GetFileNameWithoutExtension(f)));}
    public static void Choose(Form owner){
        using(var picker=new OpenFileDialog{Title="Select up to six local desktop apps to replace your dock",Filter="Applications|*.exe",Multiselect=true,CheckFileExists=true}){
            if(picker.ShowDialog(owner)!=DialogResult.OK)return;
            if(picker.FileNames.Length>6||!picker.FileNames.All(Valid)){
                MessageBox.Show(owner,"Select up to six local .exe applications.");return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllLines(path,picker.FileNames);
        }
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    public DockBar(Rectangle bounds,int x,int y):this(bounds,x,y,Targets(),null){}
    internal DockBar(Rectangle bounds,int x,int y,string[] targets,Action<Process> probe){
        var area=Screen.FromRectangle(bounds).WorkingArea;
        int spacing=Math.Min(114,(area.Width-8)/Math.Max(1,targets.Length));
        BackColor=Color.FromArgb(30,30,46);FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;int left=5;
        foreach(string file in targets){
            string f=file;
            var b=new Button{Text=Path.GetFileNameWithoutExtension(f),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,TextImageRelation=TextImageRelation.ImageBeforeText,Bounds=new Rectangle(left,4,spacing-2,39),AutoEllipsis=true,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(85,63,125);
            try{using(var icon=Icon.ExtractAssociatedIcon(f))using(var im=icon.ToBitmap())b.Image=new Bitmap(im,22,22);}catch{}
            b.Click+=delegate{
                try{
                    if(!Valid(f)){
                        b.Enabled=false;b.Text="App moved";return;
                    }
                    var start=new ProcessStartInfo(f){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(f)};
                    if(probe!=null && f==Application.ExecutablePath)start.Arguments="--dock-probe";
                    using(var child=Process.Start(start)){
                        if(probe!=null)probe(child);
                    }
                }
                catch(Exception ex){if(probe!=null)throw;MessageBox.Show(ex.Message,"Aura");}
            };
            Controls.Add(b);left+=spacing;
        }
        int w=left+3;
        Bounds=new Rectangle(Math.Max(area.Left,Math.Min(area.Right-w,bounds.Left+bounds.Width*x/100-w/2)),Math.Max(area.Top,Math.Min(area.Bottom-47,bounds.Top+bounds.Height*y/100-23)),w,47);
    }
    protected override void Dispose(bool disposing){
        if(disposing)foreach(Button b in Controls)if(b.Image!=null)b.Image.Dispose();
        base.Dispose(disposing);
    }
}
