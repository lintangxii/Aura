import * as playback from './video.js'
import {drawModel,releaseOutline} from './outline.js'
import {styleMaterial,resetLighting,updateLighting} from './lighting.js'
import {Garments} from './simulation.js'
let garments
import * as T from 'three'
import {avatar,decode,widgets,stats,sample} from './motion.js'
let vrm=null,level=0,scrub=null
export const isAvatar=()=>!!vrm
export function seek(seconds){
 scrub=seconds
 if(seconds!==null){t=seconds;mixer?.setTime(seconds);if(s.video&&video.duration)video.currentTime=seconds%video.duration}
}
export const time=()=>t
// Video-only surfaces can bypass the Three.js render loop entirely.
export function frameCount(){
 if(!s)return null
 if(s.video&&!s.model&&s.fx==='None'){
 const session=playback.videoInfo()
 if(session?.role==='mirror')return session.frames
 const quality=video.getVideoPlaybackQuality?.()
 return quality?Math.max(0,quality.totalVideoFrames-quality.droppedVideoFrames):null
 }
 return window.auraFrames
}

const el=id=>document.getElementById(id)
const stage=el('stage'),sky=el('sky'),video=document.querySelector('video'),fx=el('fx'),ctx=fx.getContext('2d')
let db=await new Promise((yes,no)=>{
 const q=indexedDB.open('aura',1)
 q.onupgradeneeded=()=>q.result.createObjectStore('assets')
 q.onsuccess=()=>yes(q.result)
 q.onerror=()=>no(q.error)
})
export function asset(key,file){
 return new Promise((yes,no)=>{
 const tx=db.transaction('assets',file?'readwrite':'readonly'),s=tx.objectStore('assets')
 const q=file?s.put(file,key):s.get(key)
 tx.oncomplete=()=>yes(q.result)
 tx.onabort=()=>no(tx.error)
 })
}
export function clearVideoCache(){
 return new Promise((yes,no)=>{
 const tx=db.transaction('assets','readwrite')
 tx.objectStore('assets').delete(IDBKeyRange.bound('video-v1:','video-v1:\uffff'))
 tx.oncomplete=()=>yes()
 tx.onabort=()=>no(tx.error)
 })
}
const urls=new Map()
export async function url(key){
 if(!urls.has(key)){
 const blob=await asset(key)
 if(!blob)throw Error('Scene asset not found.')
 if(!urls.has(key))urls.set(key,URL.createObjectURL(blob))
 }
 return urls.get(key)
}
export function bg(i){return 'background-image:url(skies.png);background-size:201% 201%;background-position:'+(i%2*100)+'% '+(i>1?100:0)+'%'}
const layer=document.createElement('canvas'),paint=layer.getContext('2d')
layer.id='cutout';stage.insertBefore(layer,fx)
let photo=null
export const backgroundPhoto=()=>photo
let layerImage,signature,materials=[],contact,baseHeight,rim
function cutout(){
 if(!layerImage)return
 let key=s.keyColor+s.tolerance
 if(key===signature)return
 signature=key
 const w=layer.width,h=layer.height
 paint.clearRect(0,0,w,h);paint.drawImage(layerImage,0,0,w,h)
 if(!s.tolerance)return
 let im=paint.getImageData(0,0,w,h),p=im.data
 let rgb=parseInt(s.keyColor.slice(1),16),r=rgb>>16,g=rgb>>8&255,b=rgb&255
 for(let i=0;i<p.length;i+=4){
 const diff=Math.hypot(p[i]-r,p[i+1]-g,p[i+2]-b)
 p[i+3]*=Math.min(1,Math.max(0,(diff-s.tolerance)/18))
 }
 paint.putImageData(im,0,0)
}
let scene,camera,renderer,pivot,light,ambient,mixer,action,animations=[],s={},generation=0,t=0,prev=0,px=0,py=0,paused=false
export const clips=()=>animations.map((a,i)=>a.name||'Clip '+(i+1))
export function pointer(x,y){px=Math.max(-1,Math.min(1,x*2-1));py=Math.max(-1,Math.min(1,y*2-1))}
let suspended=false,started=false,frameId=0,onFrame=null
// CSS animated images keep repainting even without requestAnimationFrame.
const still=document.createElement('canvas')
still.hidden=true;sky.after(still)
function syncAnimatedImage(){
 const freeze=(suspended||paused)&&photo&&/\.(gif|webp|apng)$/i.test(s.bgName)
 if(freeze&&still.hidden){
 const scale=Math.min(1,2048/Math.max(photo.naturalWidth,photo.naturalHeight))
 still.width=Math.max(1,Math.round(photo.naturalWidth*scale))
 still.height=Math.max(1,Math.round(photo.naturalHeight*scale))
 still.getContext('2d').drawImage(photo,0,0,still.width,still.height)
 still.style.objectFit=s.fit;still.style.transform=sky.style.transform;still.style.filter=sky.style.filter
 still.hidden=false;sky.style.backgroundImage='none'
 }else if(!freeze&&!still.hidden){
 still.hidden=true;still.width=still.height=1
 if(photo)sky.style.backgroundImage='url('+photo.src+')'
 }
}
function syncVideo(){
 syncAnimatedImage()
 if(playback.sync(paused||suspended))return
 if(!video.hasAttribute('src'))return
 if(paused||suspended)video.pause()
 else if(video.paused)video.play().catch(()=>{})
}
export function pause(v){paused=v;syncVideo()}
export function suspend(v){
 if(v===suspended)return
 suspended=v
 if(v){
 cancelAnimationFrame(frameId);frameId=0
 }else if(started){
 prev=performance.now()
 frameId=requestAnimationFrame(frame)
 }
 syncVideo()
}
export function start(callback){
 onFrame=callback
 if(started)return
 started=true
 if(!suspended)frameId=requestAnimationFrame(frame)
}
export function playClip(){
 if(!mixer)return
 mixer.stopAllAction()
 action=null
 if(animations[s.clip]){
 action=mixer.clipAction(animations[s.clip])
 action.reset().setLoop(s.loop?T.LoopRepeat:T.LoopOnce,s.loop?Infinity:1)
 action.clampWhenFinished=true;action.play();mixer.update(0)
 }
}
function init(){
 renderer=new T.WebGLRenderer({canvas:el('gl'),preserveDrawingBuffer:true,antialias:true,alpha:true})
 scene=new T.Scene();camera=new T.PerspectiveCamera(38,1,.01,100);camera.position.z=5
 pivot=new T.Group()
 light=new T.DirectionalLight(0xffffff,2.1);light.position.set(3,5,4)
 ambient=new T.HemisphereLight(0xfffaff,0xb1b8fc,1.8)
 rim=new T.DirectionalLight(0xb59bff,2);rim.position.set(-3,1,-2)
 const canvas=document.createElement('canvas');canvas.width=canvas.height=128
 const ctx=canvas.getContext('2d'),g=ctx.createRadialGradient(64,64,0,64,64,64)
 g.addColorStop(0,'#000b');g.addColorStop(1,'#0000');ctx.fillStyle=g;ctx.fillRect(0,0,128,128)
 contact=new T.Mesh(new T.PlaneGeometry(1,1),new T.MeshBasicMaterial({transparent:true,map:new T.CanvasTexture(canvas),depthWrite:false}))
 contact.renderOrder=-1;scene.add(contact)
 scene.add(pivot,light,ambient,rim)
}
let trimTimer
export function memoryBudget(low){
 clearTimeout(trimTimer)
 if(!low)return
 // Leave the last rendered frame on screen. Three.js reuploads assets on the next draw.
 trimTimer=setTimeout(()=>{
 if(!suspended)return
 playback.trim()
 if(!renderer)return
 releaseOutline()
 release(scene)
 renderer.renderLists.dispose()
 if(window.auraFrames!==undefined)window.auraTrimmed=renderer.info.memory.geometries
 },2500)
}
function release(o){
 o.traverse(n=>{
 n.geometry?.dispose()
 for(const m of [].concat(n.material||[])){
 for(const v of Object.values(m))if(v?.isTexture)v.dispose()
 m.dispose()
 }
 n.skeleton?.dispose()
 })
}
export async function load(state){
 const id=++generation;s=state;t=0;paused=false
 garments?.dispose();garments=null
 if(pivot){releaseOutline();release(pivot);pivot.clear();renderer.clear()}
 mixer=null;action=null;animations=[];vrm=null;scrub=null
 playback.detach()
 video.pause();video.removeAttribute('src');video.load();video.style.display='none'
 for(const [key,u] of urls)if(key!==s.bg){URL.revokeObjectURL(u);urls.delete(key)}
 layerImage?.close();layerImage=null;layer.hidden=true;signature=null;materials=[];resetLighting()
 photo=null;syncAnimatedImage();sky.style.cssText=''
 if(typeof s.bg==='number')sky.style.cssText=bg(s.bg)
 else if(s.video&&await playback.attach(s,asset,paused||suspended)){
 if(id!==generation)return
 }else{
 if(id!==generation)return
 const u=await url(s.bg)
 if(id!==generation)return
 if(s.video){
 video.src=u;video.style.display='block';video.muted=true
 if(!paused&&!suspended)await video.play().catch(e=>{
 if(id!==generation||paused||suspended)return
 throw Error('Cannot play video: '+(video.error?.message||e.message))
 })
 }else{
 const image=new Image()
 image.src=u
 await image.decode()
 if(id!==generation)return
 photo=image;sky.style.backgroundImage='url('+u+')';syncAnimatedImage()
 }
 }
 if(id!==generation)return
 if(s.layer){
 const img=await createImageBitmap(await asset(s.layer))
 if(id!==generation){img.close();return}
 layerImage=img;const f=Math.min(1,2048/Math.max(img.width,img.height))
 layer.width=img.width*f;layer.height=img.height*f;layer.hidden=false;cutout()
 }
 if(!s.model)return
 if(!renderer)init()
 const manager=new T.LoadingManager()
 manager.setURLModifier(u=>{if(!/^(blob:|data:)/i.test(u))throw Error('Use a self-contained model with embedded textures.');return u})
 const bytes=['fox','pip'].includes(s.model)?await (await fetch(s.model==='pip'?'Pip.vrm':'Fox.glb')).arrayBuffer():await (await asset(s.model)).arrayBuffer()
 const gltf=await decode(bytes,s.modelName,manager)
 const obj=gltf.scene
 if(id!==generation){release(obj);return}
 const box=new T.Box3().setFromObject(obj,true),size=box.getSize(new T.Vector3())
 const factor=2.45/Math.max(size.x,size.y,size.z)
 if(!isFinite(factor))throw Error('The model has no visible geometry.')
 baseHeight=size.y*factor/2
 obj.traverse(n=>{
  for(const m of [].concat(n.material||[])){
   if(!m.color)continue
   styleMaterial(m)
   // The Warfarin hair mask contains fringe strands at ~40% opacity.
   // The exported 50% cutoff leaves holes that the depth outline traces.
   const fringe=m.userData.shader==='Qktu'&&m.userData.Q91f===2450&&
    /_hair_/.test(m.name)&&!m.transparent&&m.alphaTest===.5
   materials.push([m,m.color.clone(),m.roughness,m.metalness,fringe])
  }
 })
 const offset=new T.Group()
 offset.add(obj);offset.position.copy(box.getCenter(new T.Vector3())).negate()
 const scaled=new T.Group();scaled.scale.setScalar(factor);scaled.add(offset);pivot.add(scaled)
 vrm=gltf.vrm;garments=new Garments(scene,pivot,vrm);animations=gltf.animations;mixer=new T.AnimationMixer(obj);playClip()
}
const dots=Array.from({length:150},()=>[Math.random(),Math.random(),Math.random()])
function effects(w,h){
 ctx.clearRect(0,0,w,h)
 if(s.fx==='None')return
 if(s.fx==='Fog'||s.fx==='Storm'){
 ctx.globalAlpha=s.fx==='Storm'?.1+Math.pow(Math.max(0,Math.sin(t*2.1)*Math.cos(t*.7)),30):.18
 for(let i=0;i<6;i++){
 let g=ctx.createRadialGradient(w*((i*.2+t*.035)%1),h*.8,0,w*((i*.2+t*.035)%1),h*.8,w*.39)
 g.addColorStop(0,'#ceddff');g.addColorStop(1,'#ceddff00');ctx.fillStyle=g;ctx.fillRect(0,0,w,h)
 }
 if(s.fx==='Fog')return
 }
 let rain=s.fx==='Rain'||s.fx==='Storm',petal=s.fx==='Petals',spark=s.fx==='Fireflies'
 ctx.fillStyle=petal?'#ffb5de':spark?'#ffec97':'#def0ff'
 for(let i=0;i<s.density;i++){
 let [a,b,c]=dots[i],k=(.4+c)*h/650
 let x=(a+t*s.wind*.001+Math.sin(t*(.5+c)+i)*.04*(rain?0:1)+1)%1*w
 let y=((b+t*(rain?.64:spark?-.045:.087)*(.5+c))%1+1)%1*h
 ctx.globalAlpha=spark?.45+.4*Math.sin(i+t*2):rain?.26:.72
 ctx.beginPath()
 ctx.ellipse(x,y,Math.max(.5,k*(rain?.6:1.9)),k*(rain?12:petal?5:2),rain?.17:t+i,0,Math.PI*2);ctx.fill()
 }
}
let lastWidth,lastHeight
function frame(now){
 if(suspended)return
 frameId=requestAnimationFrame(frame)
 const w=stage.clientWidth,h=stage.clientHeight
 if(!w||!h||now-prev<1000/(s.fps||30)-1)return
 let dt=Math.min(.1,(now-prev)/1000);prev=now
 const fw=s.fx==='None'?1:w,fh=s.fx==='None'?1:h
 const resized=w!==lastWidth||h!==lastHeight
 lastWidth=w;lastHeight=h
 if(fx.width!==fw||fx.height!==fh){fx.width=fw;fx.height=fh}
 if(typeof s.bg==='number'&&(resized||!sky.dataset.crop||sky.dataset.crop!==String(s.bg)||!sky.style.backgroundSize.includes('px'))){
 const iw=Math.max(w,h*16/9)*1.006,ih=iw*9/16
 sky.style.backgroundSize=2*iw+'px '+2*ih+'px'
 sky.style.backgroundPosition=((w-iw)/2-(s.bg%2)*iw)+'px '+((h-ih)*(s.bg===0?.07:.5)-Math.floor(s.bg/2)*ih)+'px'
 sky.dataset.crop=String(s.bg)
 }
 if(onFrame)onFrame(now)
 if(paused||scrub!==null)dt=0
 t+=dt*s.speed
 const hour=new Date().getHours()
 const daylight=s.dayNight?.65+.35*Math.max(0,Math.sin((hour-6)*Math.PI/12)):1
 level+=(Math.min(1,stats.peak*2.8)-level)*.38
 const beat=s.reactive?level:0
 widgets(s,w,h,level,now)
 const par=s.parallax
 sky.style.transform=video.style.transform=par?'scale(1.08) translate('+(-px*2.2)+'%,'+(-py*2.2)+'%)':'none'
 if(typeof s.bg!=='number')sky.style.backgroundSize=s.fit==='fill'?'100% 100%':s.fit
 if(layerImage){
 cutout();layer.style.transform='translate('+(s.lx+(par?px*4:0))+'%,'+(s.ly+(par?py*4:0))+'%) scale('+s.lsize/100+')'
 layer.style.objectFit='contain';layer.style.opacity=s.lopacity/100
 layer.style.zIndex=s.front?'1':'0'
 if(!s.front&&layer.nextSibling!==el('gl'))stage.insertBefore(layer,el('gl'))
 if(s.front&&layer.nextSibling!==fx)stage.insertBefore(layer,fx)
 }
 if(typeof s.bg!=='number')sky.style.backgroundRepeat='no-repeat'
 video.style.objectFit=s.fit
 video.volume=s.volume/100
 video.muted=s.volume===0||(!location.search.includes('wall')&&document.hidden)
 let filter='brightness('+(s.bright*daylight+beat*20)+'%) blur('+s.blur+'px) saturate('+s.saturation+'%) hue-rotate('+s.hue+'deg)'
 if(s.bright===100&&daylight===1&&!beat&&!s.blur&&s.saturation===100&&!s.hue)filter='none'
 if(sky.style.filter!==filter){sky.style.filter=video.style.filter=filter}
 if(s.video&&video.playbackRate!==s.speed)video.playbackRate=s.speed
 const backdrop=s.video?playback.background():photo
 if(renderer&&pivot.children.length){
 if(el('gl').width!==w||el('gl').height!==h)renderer.setSize(w,h,false)
 camera.aspect=w/h;camera.updateProjectionMatrix()
 const a=s.keys?.length&&scrub===null?sample(s,t/s.duration%1):s
 camera.position.z=5*100/a.zoom
 camera.position.x=a.pan/30
 for(const [m,color,rough,metal,fringe] of materials){
 if(fringe)m.alphaTest=s.shading==='Studio' ? .22 : .5
 m.color.copy(color).multiply(new T.Color(s.paint))
 if(rough!==undefined)m.roughness=s.surface?s.rough/100:rough
 if(metal!==undefined)m.metalness=s.surface?s.metal/100:metal
 }
 contact.visible=s.shadow>0
 contact.material.opacity=s.shadow/100
 contact.scale.set(2.6*a.scale/100,.37*a.scale/100,1)
 contact.position.set(a.x/30,-a.y/30-baseHeight*a.scale/100,-.02)
 light.position.set(Math.sin(s.sun*Math.PI/180)*5,4,Math.cos(s.sun*Math.PI/180)*5)
 updateLighting(s,typeof s.bg==='number'?el('atlas'):backdrop,now,camera.aspect,light,ambient,rim,a.light,beat,daylight)
 mixer.update(dt*s.speed)
 avatar(vrm,s,dt*s.speed,px,py,t,level)
 pivot.position.set(a.x/30,-a.y/30+(s.motion==='Float'?.16*Math.sin(t*2):s.motion==='Bounce'?.35*Math.abs(Math.sin(t*2)):0),0)
 pivot.rotation.set(a.pitch*Math.PI/180+(s.follow?py*.23:0),a.yaw*Math.PI/180+(s.motion==='Spin'?t*.7:s.motion==='Sway'?.38*Math.sin(t):0)+(s.follow?px*.6:0),0)
 pivot.scale.setScalar(a.scale/100*(s.motion==='Pulse'?1+.05*Math.sin(t*3):1)*(1+beat*.1))
 el('gl').style.filter=s.glow?'drop-shadow(0 0 '+s.glow+'px '+s.tint+')':'none'
 garments?.update(s,dt*s.speed,t)
 drawModel(renderer,scene,camera,s.shading==='Studio'?s.outline:0)
 }
 if(window.auraFrames!==undefined&&(renderer&&pivot.children.length||s.fx!=='None'||par))window.auraFrames++
 if(s.fx!=='None')effects(w,h)
}


