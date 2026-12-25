// Windows wallpapers share only muted copies of the same asset at the same speed.
const isWall=location.search==='?wall'&&!!window.chrome?.webview
const on=(name)=>localStorage[name]!=='off'
const cap=()=>localStorage.video30==='on'
const preferenceKeys=['video30','videoScale','videoShare']
const mirror=document.createElement('canvas')
mirror.id='videoMirror'
mirror.hidden=true
const video=document.querySelector('video')
video.after(mirror)
let session=null,serial=0
const ready=new Map()
let preview=null

const bridge=window.chrome?.webview
let queue=Promise.resolve()
function convert(file,width,height,limit){
 const run=()=>new Promise((resolve,reject)=>{
 const token=crypto.randomUUID()
 const done=(value,error)=>{
 clearTimeout(timeout)
 bridge.removeEventListener('sharedbufferreceived',buffer)
 bridge.removeEventListener('message',message)
 if(error)reject(error);else resolve(value)
 }
 const timeout=setTimeout(()=>done(null,Error('Conversion timed out')),120000)
 function message({data}){
 if(data==='video-failed '+token)done(null,Error('Video conversion unavailable'))
 if(data==='video-original '+token)done(new Blob())
 }
 async function buffer(event){
 if(!event.additionalData?.endsWith(' '+token))return
 const bytes=event.getBuffer()
 try{
 if(event.additionalData==='in '+token){
 const target=new Uint8Array(bytes),reader=file.stream().getReader()
 let offset=0
 while(true){
 const {done,value}=await reader.read()
 if(done)break
 target.set(value,offset);offset+=value.length
 }
 bridge.postMessage('video-convert '+token)
 }else done(new Blob([bytes],{type:'video/mp4'}))
 }catch(e){done(null,e)}
 finally{bridge.releaseBuffer(bytes)}
 }
 bridge.addEventListener('sharedbufferreceived',buffer)
 bridge.addEventListener('message',message)
 bridge.postMessage(['video-prepare',token,file.size,width,height,limit?30:0].join(' '))
 })
 const task=queue.then(run,run)
 queue=task.then(()=>{},()=>{})
 return task
}
async function source(s,asset,w,h){
 const original=await asset(s.bg)
 if(!original)throw Error('Scene asset not found.')
 const limit=cap(),scale=on('videoScale')
 if(!scale&&!limit)return original
 if(original.size>256*1024*1024){bridge.postMessage('video-fallback');return original}
 if(!scale)w=h=8192
 const id=['video-v1',s.bg,w,h,limit].join(':')
 const cached=await asset(id)
 if(cached)return cached.size?cached:original
 if(!ready.has(id))ready.set(id,(async()=>{
 try{
 const blob=await convert(original,w,h,limit)
 await asset(id,blob).catch(()=>{})
 return blob.size?blob:original
 }catch(e){console.warn(e);bridge.postMessage('video-fallback');return original}
 finally{ready.delete(id)}
 })())
 return ready.get(id)
}

function clearVideo(){
 video.pause()
 if(video.hasAttribute('src')){
 const url=video.src
 video.removeAttribute('src');video.load()
 URL.revokeObjectURL(url)
 }
 video.style.display='none'
}
function clearMirror(){
 mirror.hidden=true;mirror.width=mirror.height=1
}
function paint(frame,w,h){
 const iw=frame.displayWidth||frame.videoWidth,ih=frame.displayHeight||frame.videoHeight
 if(!iw||!ih)return
 const ratio=Math.min(1,Math.max(w/iw,h/ih))
 const width=Math.round(iw*ratio),height=Math.round(ih*ratio)
 if(mirror.width!==width||mirror.height!==height){mirror.width=width;mirror.height=height}
 mirror.getContext('2d',{alpha:false}).drawImage(frame,0,0,width,height)
 mirror.hidden=false
}
// The wallpaper WebView remains a transparent widget layer. Keep unsupported
// scenes on the original player so their audio and effects are preserved.
function eligible(p){
 const s=p.s
 return window.auraNative&&!p.skipNative&&on('videoShare')&&!s.volume&&s.speed===1&&
 s.fit==='cover'&&!s.model&&!s.layer&&!s.parallax&&!s.reactive&&!s.dayNight&&
 !s.blur&&!s.hue&&s.bright===100&&s.saturation===100
}
function releaseNative(p){
 if(!p.native)return
 bridge.postMessage('rust-stop')
 document.body.classList.remove('rust-video')
 p.native=null
}
function fallback(p){
 if(!p||p!==session||!p.native)return
 releaseNative(p);p.skipNative=true;p.role='paused'
 if(!p.sleeping)start(p).catch(console.warn)
}
if(window.auraNative){
 bridge.addEventListener('message',e=>{if(e.data==='rust-error')fallback(session)})
 bridge.addEventListener('sharedbufferreceived',async e=>{
 if(!e.additionalData?.startsWith('rust '))return
 const bytes=e.getBuffer(),p=session,n=p?.native
 try{
 if(!n||e.additionalData!=='rust '+n.token)return
 const target=new Uint8Array(bytes),reader=n.blob.stream().getReader()
 let offset=0
 while(true){
 const {done,value}=await reader.read()
 if(done||p.native!==n)break
 target.set(value,offset);offset+=value.length
 }
 if(p.native===n)bridge.postMessage('rust-ready '+n.token)
 }catch{if(n&&p.native===n)fallback(p)}
 finally{bridge.releaseBuffer(bytes)}
 })
}
function stop(p){
 releaseNative(p)
 ++serial
 clearInterval(p.watch)
 if(p.ticket)video.cancelVideoFrameCallback(p.ticket)
 p.ticket=0
 if(p.owner)p.owner.peers.delete(p)
 if(p.hub?.get(p.name)===p){
 p.hub.delete(p.name)
 for(const peer of p.peers)if(!peer.win.closed)peer.promote()
 p.peers.clear()
 }
 p.owner=p.hub=null
 if(video.readyState>=1)p.time=video.currentTime
 video.pause()
 p.role='paused'
}
function broadcast(p){
 if(p.ticket||p.role!=='source'||!p.peers.size)return
 const tick=()=>{
 p.ticket=0
 if(p.role!=='source')return
 for(const peer of p.peers){
 try{if(peer.win.closed)p.peers.delete(peer);else peer.draw(video)}catch(e){p.peers.delete(peer);peer.promote(true)}
 }
 broadcast(p)
 }
 p.ticket=video.requestVideoFrameCallback(tick)
}
async function start(p,solo=false){
 const id=++serial
 const {s,asset}=p
 const valid=()=>id===serial&&p===session
 const w=Math.round(innerWidth*devicePixelRatio),h=Math.round(innerHeight*devicePixelRatio)
 const share=!solo&&on('videoShare')&&!s.volume&&window.opener&&video.requestVideoFrameCallback
 p.role='starting'
 if(eligible(p)){
 const blob=await source(s,asset,...window.auraNative)
 if(!valid())return
 if(blob.size>0&&blob.size<=256*1024*1024){
 const token=crypto.randomUUID()
 p.native={blob,token};p.role='native'
 document.body.classList.add('rust-video')
 const key=encodeURIComponent(JSON.stringify([s.bg,blob.size,cap(),on('videoScale')]))
 bridge.postMessage(['rust-start',token,blob.size,key].join(' '))
 return
 }
 }
 if(share){
 const hub=window.opener.auraStreams??=new Map()
 const name=[s.bg,s.speed,cap(),on('videoScale')].join(':')
 let owner=hub.get(name)
 p.win=window;p.area=w*h
 // Preserve the larger display's detail even if the smaller one started first.
 if(owner&&!owner.win.closed&&p.area>owner.area){
 p.time=owner.yieldSource()
 owner=null
 }
 if(owner&&!owner.win.closed){
 clearVideo()
 p.role='mirror';p.owner=owner
 p.draw=v=>{
 if(!valid())return
 paint(v,w,h);p.time=v.currentTime;p.frames++
 }
 p.promote=solo=>setTimeout(()=>{
 if(!valid())return
 stop(p);start(p,solo).catch(console.warn)
 },80)
 p.watch=setInterval(()=>{if(valid()&&owner.win.closed)p.promote()},1000)
 owner.peers.add(p);owner.publish()
 return
 }
 p.hub=hub;p.name=name;p.peers=new Set();p.publish=()=>broadcast(p)
 p.yieldSource=()=>{
 stop(p);clearVideo()
 const stamp=serial
 setTimeout(()=>{if(session===p&&serial===stamp&&!p.sleeping)start(p).catch(console.warn)},50)
 return p.time
 }
 hub.set(name,p)
 }
 if(!video.hasAttribute('src')){
 const blob=await source(s,asset,w,h)
 if(!valid())return
 video.src=URL.createObjectURL(blob)
 if(p.time)video.currentTime=p.time
 }
 video.playbackRate=s.speed;video.muted=!s.volume;video.volume=s.volume/100
 video.style.display='block'
 try{await video.play()}catch(e){
 if(!valid())return
 bridge.postMessage('video-fallback')
 const original=await asset(s.bg)
 if(!valid())return
 clearVideo();video.src=URL.createObjectURL(original);video.style.display='block'
 await video.play()
 }
 if(!valid())return
 clearMirror()
 p.role='source'
 broadcast(p)
}
export function detach(){
 preview=null
 if(session){stop(session);session=null;clearVideo()}
 clearMirror()
}
export async function attach(s,asset,sleeping){
 if(!isWall)return false
 session={s,asset,role:'paused',time:0,frames:0,sleeping}
 if(!sleeping)await start(session)
 return true
}
export function sync(sleeping){
 if(!session){
 if(preview&&!sleeping){
 video.src=preview.url;video.currentTime=preview.time
 video.style.display='block';preview=null;clearMirror()
 }
 return false
 }
 session.sleeping=sleeping
 if(session.native)return true
 if(sleeping&&session.role!=='paused')stop(session)
 else if(!sleeping&&session.role==='paused')start(session).catch(console.warn)
 return true
}
export function trim(){
 if(!session){
 if(video.readyState>=2&&video.paused&&video.hasAttribute('src')){
 preview={url:video.src,time:video.currentTime}
 paint(video,960,540);background()
 video.removeAttribute('src');video.load();video.style.display='none'
 }
 return
 }
 if(session.role!=='paused')return
 if(video.readyState>=2){paint(video,960,540);background()}
 else if(!mirror.hidden&&mirror.width>960){
 const small=document.createElement('canvas')
 small.width=960;small.height=Math.max(1,Math.round(mirror.height*960/mirror.width))
 small.getContext('2d').drawImage(mirror,0,0,small.width,small.height)
 mirror.width=small.width;mirror.height=small.height
 mirror.getContext('2d').drawImage(small,0,0)
 }
 clearVideo()
}
export function background(){
 if(!mirror.hidden){
 mirror.style.objectFit=video.style.objectFit
 mirror.style.filter=video.style.filter
 mirror.style.transform=video.style.transform
 return mirror
 }
 return video
}
export function videoInfo(){
 return session&&{opener:!!window.opener,role:session.role,frames:session.frames,time:session.time,mirror:[mirror.width,mirror.height]}
}
window.addEventListener('storage',e=>{
 if(!session||!preferenceKeys.includes(e.key))return
 const p=session,paused=p.sleeping
 stop(p);clearVideo()
 const stamp=serial
 if(!paused)setTimeout(()=>{if(serial===stamp&&session===p&&!p.sleeping)start(p).catch(console.warn)},180)
})
window.addEventListener('pagehide',detach)
