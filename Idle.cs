using System;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

partial class Aura {
    bool smartIdle=true,saveMemory=true,hideDock;
    delegate bool WindowVisitor(IntPtr w,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int attr,out RectangleEdges rect,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int attr,out int value,int size);

    // Subtract opaque rectangles, including windows tiled side by side.
    internal static bool FullyCovered(Rectangle area,List<Rectangle> windows){
        var gaps=new List<Rectangle>{area};
        foreach(var window in windows){
            for(int i=gaps.Count-1;i>=0;i--){
                var g=gaps[i];var r=Rectangle.Intersect(g,window);
                if(r.Width<=0||r.Height<=0)continue;
                gaps.RemoveAt(i);
                if(g.Top<r.Top)gaps.Add(Rectangle.FromLTRB(g.Left,g.Top,g.Right,r.Top));
                if(g.Bottom>r.Bottom)gaps.Add(Rectangle.FromLTRB(g.Left,r.Bottom,g.Right,g.Bottom));
                if(g.Left<r.Left)gaps.Add(Rectangle.FromLTRB(g.Left,r.Top,r.Left,r.Bottom));
                if(g.Right>r.Right)gaps.Add(Rectangle.FromLTRB(r.Right,r.Top,g.Right,r.Bottom));
            }
            if(gaps.Count==0)return true;
        }
        return false;
    }
    static List<Rectangle> OpaqueWindows(){
        var list=new List<Rectangle>();
        EnumWindows(delegate(IntPtr w,IntPtr unused){
            if(!IsWindowVisible(w)||IsIconic(w)||(GetWindowLong(w,-20)&0x800A0)!=0)return true;
            int cloaked;
            if(DwmGetWindowAttribute(w,14,out cloaked,4)==0&&cloaked!=0)return true;
            var name=new System.Text.StringBuilder(128);GetClassName(w,name,128);
            switch(name.ToString()){
                case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return true;
            }
            RectangleEdges r;
            if(DwmGetWindowAttribute(w,9,out r,16)==0&&r.right>r.left&&r.bottom>r.top)
                list.Add(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom));
            return true;
        },IntPtr.Zero);
        return list;
    }
    void Budget(WebView2 browser,bool rest){
        if(browser==null||browser.IsDisposed||browser.CoreWebView2==null)return;
        Budget(browser.CoreWebView2,rest);
    }
    void Budget(CoreWebView2 browser,bool rest){
        bool low=saveMemory&&rest;
        try{browser.MemoryUsageTargetLevel=low?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;}
        catch(NotImplementedException){}catch(COMException){}
        browser.PostWebMessageAsString(low?"trim":"retain");
    }
    void PerformanceSettings(string msg){
        smartIdle=msg.Contains(" idle");saveMemory=msg.Contains(" memory");hideDock=msg.Contains(" hide");
        Budget(view,previewSleeping||!previewVisible);
        foreach(var a in surfaces.Values)if(!a.loading&&a.live!=null)Budget(a.Core,!a.Awake);
        CheckForeground();
    }
}
