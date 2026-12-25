using System;
using Microsoft.Web.WebView2.WinForms;
using System.IO;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Microsoft.Web.WebView2.Core;

partial class Aura {
    static async Task<T> Result<T>(Windows.Foundation.IAsyncOperation<T> op){
        while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(50);
        return op.GetResults();
    }
    static async Task<bool> ConvertVideo(string input,string output,int width,int height,bool cap){
        var src=await Result(StorageFile.GetFileFromPathAsync(input));
        var original=await Result(MediaEncodingProfile.CreateFromFileAsync(src));
        var v=original.Video;
        if(v==null||v.Width==0||v.Height==0||v.FrameRate.Denominator==0||v.FrameRate.Numerator==0)return false;
        double fps=(double)v.FrameRate.Numerator/v.FrameRate.Denominator;
        double ratio=Math.Min(1,Math.Max((double)width/v.Width,(double)height/v.Height));
        if(ratio>=1&&(!cap||fps<=30))return false;
        var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        if(original.Audio==null)profile.Audio=null;
        var video=profile.Video;
        video.Width=2*(uint)Math.Ceiling(v.Width*ratio/2);
        video.Height=2*(uint)Math.Ceiling(v.Height*ratio/2);
        bool reduce=cap&&fps>30;
        video.FrameRate.Numerator=reduce?30:v.FrameRate.Numerator;
        video.FrameRate.Denominator=reduce?1:v.FrameRate.Denominator;
        video.Bitrate=(uint)Math.Min(45000000,Math.Max(1800000,(double)video.Width*video.Height*(reduce?30:fps)*.115));
        using(File.Create(output)){}
        var dst=await Result(StorageFile.GetFileFromPathAsync(output));
        var encoder=new MediaTranscoder{HardwareAccelerationEnabled=true};
        var job=await Result(encoder.PrepareFileTranscodeAsync(src,dst,profile));
        if(!job.CanTranscode)throw new InvalidOperationException(job.FailureReason.ToString());
        var run=job.TranscodeAsync();
        while(run.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(100);
        run.GetResults();
        return true;
    }

    // A private WebView2 buffer carries bytes directly. The page never supplies a path.
    static readonly System.Threading.SemaphoreSlim convertSlot=new System.Threading.SemaphoreSlim(1);
    void VideoRequests(CoreWebView2 web,WebView2 owner){
        CoreWebView2SharedBuffer buffer=null;
        string token=null;
        bool busy=false,closed=false;
        int w=0,h=0;bool cap=false;
        web.NavigationStarting+=delegate{if(buffer!=null){buffer.Dispose();buffer=null;}};
        owner.Disposed+=delegate{closed=true;if(buffer!=null){buffer.Dispose();buffer=null;}};
        web.WebMessageReceived+=async(sender,e)=>{
            if(closed||busy||!(e.Source.StartsWith("https://aura.local/index.html?wall#")||nativeEnabled&&e.Source=="https://aura.local/index.html"))return;
            string msg=e.TryGetWebMessageAsString();
            if(!msg.StartsWith("video-"))return;
            var args=msg.Split(' ');
            string input=null,output=null;
            try{
                int size;Guid id;
                if(args.Length==6&&args[0]=="video-prepare"&&Guid.TryParse(args[1],out id)&&
                    int.TryParse(args[2],out size)&&size>0&&size<=268435456&&
                    int.TryParse(args[3],out w)&&int.TryParse(args[4],out h)&&w>0&&h>0&&w<=8192&&h<=8192){
                    if(buffer!=null)buffer.Dispose();
                    token=args[1];cap=args[5]=="30";
                    buffer=env.CreateSharedBuffer((ulong)size);
                    web.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"\"in "+token+"\"");
                    return;
                }
                if(msg!="video-convert "+token||buffer==null)return;
                busy=true;
                string prefix=Path.Combine(Path.GetTempPath(),"AuraVideo-"+Guid.NewGuid().ToString("N"));
                input=prefix+".mp4";output=prefix+".out.mp4";
                using(var stream=buffer.OpenStream())using(var file=new FileStream(input,FileMode.CreateNew))stream.CopyTo(file);
                buffer.Dispose();buffer=null;
                await convertSlot.WaitAsync();
                try{
                    if(closed)return;
                    bool changed=await Task.Run(()=>ConvertVideo(input,output,w,h,cap));
                    if(closed)return;
                    if(!changed){web.PostWebMessageAsString("video-original "+token);return;}
                    long length=new FileInfo(output).Length;
                    if(length<=0||length>268435456)throw new InvalidDataException();
                    using(var result=env.CreateSharedBuffer((ulong)length)){
                        using(var stream=result.OpenStream())using(var file=File.OpenRead(output))file.CopyTo(stream);
                        web.PostSharedBufferToScript(result,CoreWebView2SharedBufferAccess.ReadOnly,"\"out "+token+"\"");
                    }
                }finally{convertSlot.Release();}
            }catch(Exception ex){
                if(test)File.AppendAllText(Path.Combine(testPath,"trace.log"),ex.ToString());
                if(buffer!=null){buffer.Dispose();buffer=null;}
                if(!closed)web.PostWebMessageAsString("video-failed "+token);
            }finally{
                busy=false;
                foreach(var p in new[]{input,output})if(p!=null)try{File.Delete(p);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        };
    }
}
