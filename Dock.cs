using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

sealed class DockBar:Form {
    static readonly string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraWall","launchers.txt");
    internal class Entry {
        public string File{get;set;}
        public string Folder{get;set;}
        public string Picture{get;set;}
        public bool Divider{get;set;}
        public override string ToString(){return (Divider?"│ ":"")+(string.IsNullOrEmpty(Folder)?"":Folder+" / ")+Path.GetFileNameWithoutExtension(File);}
    }
    static bool Local(string f){return !string.IsNullOrEmpty(f)&&f.Length>3&&char.IsLetter(f[0])&&f[1]==':'&&f[2]=='\\'&&File.Exists(f);}
    static bool Valid(string f){return Local(f)&&f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase);}
    internal static Entry[] Items(string file){
        try{
            if(File.Exists(file)){
                var text=File.ReadAllText(file);
                var items=text.TrimStart().StartsWith("[")?new JavaScriptSerializer().Deserialize<Entry[]>(text):
                    File.ReadAllLines(file).Select(f=>new Entry{File=f}).ToArray();
                var valid=items.Where(i=>i!=null&&Valid(i.File)).GroupBy(i=>i.File,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(12).ToArray();
                if(valid.Length>0)return valid;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
        return new[]{"notepad.exe","calc.exe"}.Select(n=>Path.Combine(Environment.SystemDirectory,n)).Where(Valid).Select(f=>new Entry{File=f}).ToArray();
    }
    internal static string[] ResolveTargets(string file){return Items(file).Select(i=>i.File).ToArray();}
    public static string Names(){return string.Join(" · ",Items(path).Select(i=>i.ToString()));}
    static string Shortcut(string f){
        if(!Local(f)||!f.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return f;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(f);
        return string.IsNullOrWhiteSpace((string)link.Arguments)?(string)link.TargetPath:null;
    }
    public static void Choose(Form owner){
        using(var form=new Form{Text="Aura  /  Launcher dock",ClientSize=new Size(525,385),StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,AllowDrop=true}){
            var list=new ListBox{Bounds=new Rectangle(16,42,315,265),AllowDrop=true,HorizontalScrollbar=true};
            var group=new TextBox{Bounds=new Rectangle(346,170,160,26),MaxLength=28};
            var divider=new CheckBox{Bounds=new Rectangle(346,205,165,26),Text="Separator before"};
            var hint=new Label{Bounds=new Rectangle(16,13,495,24),Text="Drop up to 12 apps or shortcuts here. Give apps the same folder to group them."};
            form.Controls.AddRange(new Control[]{list,group,divider,hint,new Label{Text="Folder name",Bounds=new Rectangle(346,148,155,21)}});
            Func<Entry> selected=()=>list.SelectedItem as Entry;
            Action refresh=()=>{if(selected()!=null)list.Items[list.SelectedIndex]=selected();};
            bool loading=false;
            list.SelectedIndexChanged+=delegate{
                loading=true;var item=selected();group.Text=item==null?"":item.Folder;divider.Checked=item!=null&&item.Divider;loading=false;
            };
            group.TextChanged+=delegate{if(!loading&&selected()!=null)selected().Folder=group.Text;};
            group.Leave+=delegate{refresh();};
            divider.CheckedChanged+=delegate{if(!loading&&selected()!=null){selected().Divider=divider.Checked;refresh();}};
            foreach(var item in Items(path))list.Items.Add(item);
            if(list.Items.Count>0)list.SelectedIndex=0;
            Action<string[]> add=files=>{
                foreach(string raw in files){
                    string f=null;try{f=Shortcut(raw);}catch(Exception){}
                    if(!Valid(f)){hint.Text="Choose local .exe files or shortcuts without extra arguments.";continue;}
                    if(list.Items.Cast<Entry>().Any(i=>string.Equals(i.File,f,StringComparison.OrdinalIgnoreCase)))continue;
                    if(list.Items.Count>=12){hint.Text="The dock holds 12 apps. Remove one first.";break;}
                    list.SelectedIndex=list.Items.Add(new Entry{File=f});
                }
            };
            foreach(Control target in new Control[]{list,form}){
                target.DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
                target.DragDrop+=(o,e)=>add((string[])e.Data.GetData(DataFormats.FileDrop));
            }
            Action<int> move=delta=>{
                var item=selected();int index=list.SelectedIndex+delta;
                if(item==null||index<0||index>=list.Items.Count)return;
                list.Items.Remove(item);list.Items.Insert(index,item);list.SelectedIndex=index;
            };
            Action<string,int,int,Action> button=(label,x,y,action)=>{
                var btn=new Button{Text=label,Bounds=new Rectangle(x,y,78,32)};
                btn.Click+=delegate{action();};form.Controls.Add(btn);
            };
            button("Add",346,42,()=>{using(var picker=new OpenFileDialog{Filter="Apps|*.exe;*.lnk",Multiselect=true,DereferenceLinks=false})if(picker.ShowDialog(form)==DialogResult.OK)add(picker.FileNames);});
            button("Remove",428,42,()=>{int n=list.SelectedIndex;if(n>=0){list.Items.RemoveAt(n);list.SelectedIndex=Math.Min(n,list.Items.Count-1);}});
            button("Up",346,83,()=>move(-1));button("Down",428,83,()=>move(1));
            button("Icon…",346,245,()=>{var i=selected();if(i!=null)using(var p=new OpenFileDialog{Filter="Icons|*.ico;*.png"})if(p.ShowDialog(form)==DialogResult.OK&&Local(p.FileName))i.Picture=p.FileName;});
            button("Reset icon",428,245,()=>{if(selected()!=null)selected().Picture=null;});
            button("Cancel",346,330,()=>form.Close());
            button("Save",428,330,()=>{
                if(list.Items.Count==0){hint.Text="Add an app before saving.";return;}
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var items=list.Items.Cast<Entry>().ToArray();
                foreach(var i in items)i.Folder=(i.Folder??"").Trim();
                File.WriteAllText(path,new JavaScriptSerializer().Serialize(items));form.Close();
            });
            form.ShowDialog(owner);
        }
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    readonly List<ContextMenuStrip> menus=new List<ContextMenuStrip>();
    readonly Timer monitor=new Timer{Interval=3000},zoom=new Timer{Interval=22};
    readonly Dictionary<Button,Entry[]> groups=new Dictionary<Button,Entry[]>();
    readonly Dictionary<Button,Bitmap[]> images=new Dictionary<Button,Bitmap[]>();
    HashSet<string> active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    Button hovered;
    internal bool Running(string file){return active.Contains(file);}
    public bool MenuOpen{get{return menus.Any(m=>m.Visible);}}
    public bool Near(Point p){return MenuOpen||Rectangle.Inflate(Bounds,Visible?26:6,Visible?22:6).Contains(p);}
    void RefreshRunning(){
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var running=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Process.GetProcesses())using(p){
            try{running.Add(p.ProcessName);}
            catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        foreach(var items in groups.Values)foreach(var i in items)
            if(running.Contains(Path.GetFileNameWithoutExtension(i.File)))names.Add(i.File);
        if(!active.SetEquals(names)){active=names;Invalidate(true);}
    }
    static Bitmap Picture(Entry i){
        try{
            if(Local(i.Picture)){
                if(i.Picture.EndsWith(".ico",StringComparison.OrdinalIgnoreCase))using(var ico=new Icon(i.Picture,32,32))return ico.ToBitmap();
                using(var im=Image.FromFile(i.Picture))return new Bitmap(im,32,32);
            }
        }catch(Exception){}
        using(var icon=Icon.ExtractAssociatedIcon(i.File))return icon.ToBitmap();
    }
    public DockBar(Rectangle bounds,int x,int y):this(bounds,x,y,Items(path),null){}
    internal DockBar(Rectangle bounds,int x,int y,string[] targets,Action<Process> probe)
        :this(bounds,x,y,targets.Select(t=>new Entry{File=t}).ToArray(),probe){}
    internal DockBar(Rectangle bounds,int x,int y,Entry[] items,Action<Process> probe){
        var area=Screen.FromRectangle(bounds).WorkingArea;
        var slots=items.GroupBy(i=>string.IsNullOrWhiteSpace(i.Folder)?"app:"+i.File:"folder:"+i.Folder,StringComparer.OrdinalIgnoreCase).ToArray();
        int spacing=Math.Min(124,(area.Width-8)/Math.Max(1,slots.Length));
        BackColor=Color.FromArgb(30,30,46);FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;int left=5;
        foreach(var slot in slots){
            var item=slot.First();bool folder=slot.Key.StartsWith("folder:");
            var b=new Button{Text=folder?"▸ "+item.Folder:Path.GetFileNameWithoutExtension(item.File),UseMnemonic=false,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,TextImageRelation=TextImageRelation.ImageBeforeText,Bounds=new Rectangle(left,4,spacing-2,46),AutoEllipsis=true,Cursor=Cursors.Hand};
            groups[b]=slot.ToArray();
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(85,63,125);
            try{using(var im=Picture(item)){images[b]=new[]{22,25,28,31}.Select(n=>new Bitmap(im,n,n)).ToArray();b.Image=images[b][0];}}catch(Exception){}
            b.MouseEnter+=delegate{hovered=b;zoom.Start();};
            b.MouseLeave+=delegate{hovered=null;zoom.Start();};
            b.Paint+=(o,e)=>{
                if(item.Divider)e.Graphics.DrawLine(Pens.SlateGray,0,6,0,b.Height-6);
                if(groups[b].Any(i=>active.Contains(i.File)))e.Graphics.FillRectangle(Brushes.Aquamarine,b.Width/2-9,b.Height-4,18,3);
            };
            Action<string> launch=f=>{
                try{
                    if(!Valid(f)){MessageBox.Show("This app moved. Edit the Launcher dock in Studio.","Aura");return;}
                    var start=new ProcessStartInfo(f){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(f)};
                    if(probe!=null&&f==Application.ExecutablePath)start.Arguments="--dock-probe";
                    using(var child=Process.Start(start)){if(probe!=null)probe(child);}
                }catch(Exception ex){if(probe!=null)throw;MessageBox.Show(ex.Message,"Aura");}
            };
            if(folder){
                var menu=new ContextMenuStrip();menus.Add(menu);
                foreach(var i in slot){string f=i.File;menu.Items.Add(Path.GetFileNameWithoutExtension(f),null,delegate{launch(f);});}
                b.Click+=delegate{menu.Show(b,new Point(0,b.Height));};
            }else b.Click+=delegate{launch(item.File);};
            Controls.Add(b);left+=spacing;
        }
        zoom.Tick+=delegate{
            bool changed=false;
            foreach(var pair in images){
                var b=pair.Key;int k=Array.IndexOf(pair.Value,b.Image),end=b==hovered?3:0;
                if(k!=end){b.Image=pair.Value[k+Math.Sign(end-k)];changed=true;}
            }
            if(!changed)zoom.Stop();
        };
        monitor.Tick+=delegate{RefreshRunning();};
        VisibleChanged+=delegate{if(Visible){RefreshRunning();monitor.Start();}else{monitor.Stop();zoom.Stop();hovered=null;foreach(var p in images)p.Key.Image=p.Value[0];}};
        int w=left+3;
        Bounds=new Rectangle(Math.Max(area.Left,Math.Min(area.Right-w,bounds.Left+bounds.Width*x/100-w/2)),Math.Max(area.Top,Math.Min(area.Bottom-54,bounds.Top+bounds.Height*y/100-27)),w,54);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){
            monitor.Stop();zoom.Stop();
            foreach(var menu in menus)menu.Dispose();
            foreach(var pair in images){pair.Key.Image=null;foreach(var im in pair.Value)im.Dispose();}
            images.Clear();monitor.Dispose();zoom.Dispose();
        }
        base.Dispose(disposing);
    }
}
