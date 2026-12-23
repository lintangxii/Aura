import * as T from 'three'
import {GLTFLoader} from './loaders/GLTFLoader.js'
import {FBXLoader} from './loaders/FBXLoader.js'
import {OBJLoader} from './loaders/OBJLoader.js'
import {VRMLoaderPlugin,VRMUtils} from './libs/three-vrm.module.min.js'
export async function decode(bytes,name,manager){
 if(/\.obj$/i.test(name)){
 const scene=new OBJLoader(manager).parse(new TextDecoder().decode(bytes))
 return {scene,animations:[]}
 }
 if(/\.fbx$/i.test(name)){
 const scene=new FBXLoader(manager).parse(bytes,'')
 return {scene,animations:scene.animations}
 }
 const loader=new GLTFLoader(manager)
 if(/\.vrm$/i.test(name))loader.register(parser=>new VRMLoaderPlugin(parser))
 const gltf=await loader.parseAsync(bytes,'')
 const vrm=gltf.userData.vrm
 if(vrm){
 VRMUtils.rotateVRM0(vrm)
 gltf.vrm=vrm
 }
 return gltf
}
export function avatar(vrm,s,dt,x,y,t,level){
 if(!vrm)return
 const rig=vrm.humanoid
 const head=rig.getNormalizedBoneNode('head')
 if(head)head.rotation.set(s.tracking?y*.24:0,s.tracking?x*.5:0,0)
 for(const side of ['left','right']){
 const arm=rig.getNormalizedBoneNode(side+'UpperArm')
 if(arm)arm.rotation.z=(side==='left'?-1:1)*(1.24+.035*Math.sin(t*2))
 const eye=rig.getNormalizedBoneNode(side+'Eye')
 if(eye)eye.rotation.set(s.tracking?y*.12:0,s.tracking?x*.22:0,0)
 }
 const m=vrm.expressionManager
 if(m){
 for(const e of ['happy','sad','angry','surprised','relaxed'])m.setValue(e,s.expression===e?1:0)
 m.setValue('blink',s.blink?Math.max(0,1-Math.abs(t%4-2)*9):0)
 m.setValue('aa',s.reactive?level:0)
 }
 if(vrm.springBoneManager){
 for(const j of vrm.springBoneManager.joints){
 if(!j.auraGravity)j.auraGravity=[j.settings.gravityDir.clone(),j.settings.gravityPower]
 const [dir,g]=j.auraGravity
 const force=dir.clone().multiplyScalar(g)
 force.x+=s.wind/100*(.8+.2*Math.sin(t*2))
 j.settings.gravityPower=force.length()
 j.settings.gravityDir.copy(force.normalize())
 }
 }
 if(s.physics)vrm.update(dt)
 else{rig.update();m?.update()}
}
export const fields=['x','y','yaw','pitch','scale','light','zoom','pan']
export function sample(s,p){
 const frames=s.keys
 if(!frames?.length)return s
 const b=frames.findIndex(k=>k.at>=p)
 if(b<=0)return frames[b===0?0:frames.length-1]
 const a=frames[b-1],c=frames[b],f=(p-a.at)/(c.at-a.at)
 return Object.fromEntries(fields.map(k=>[k,a[k]+(c[k]-a[k])*f]))
}
export function statsMessage(m){
 if(m.startsWith('stats ')){
 const [,cpu,ram,gpu,...song]=m.split(' ')
 stats.cpu=cpu;stats.ram=ram;stats.gpu=gpu;stats.track=song.join(' ')
 return true
 }
 if(m.startsWith('level ')){stats.peak=+m.slice(6)/100;return true}
 return false
}
export const stats={cpu:'–',ram:'–',track:'',peak:0}
const stage=document.querySelector('#stage')
let overlay=document.createElement('div')
overlay.id='overlay';stage.append(overlay)
let now=0,bars=Array(28).fill(0)
export function widgets(s,w,h,level,stamp){
 if(stamp-now<80)return
 now=stamp
 const date=new Date()
 let enabled=(s.widgets||[]).filter(a=>a.type!=='Launcher'||location.search!=='?wall')
 for(const el of [...overlay.children])if(!enabled.some(a=>a.type===el.dataset.type))el.remove()
 for(const a of enabled){
 let el=[...overlay.children].find(n=>n.dataset.type===a.type)
 if(!el){
 el=document.createElement('div');el.className='badge';el.dataset.type=a.type
 overlay.append(el)
 }
 el.style.cssText='left:'+a.x+'%;top:'+a.y+'%;opacity:'+a.opacity/100+';font-size:'+Math.max(6,h*a.size/4100)+'px;color:'+s.ink
 const options={
 Launcher:'◆  '+(stats.apps||'notepad · calc'),
 Clock:date.toLocaleTimeString([],{hour:'2-digit',minute:'2-digit',hour12:s.clock12}),
 Calendar:date.toLocaleDateString([],{weekday:'long',month:'short',day:'numeric'}),
 System:'CPU  '+stats.cpu+'%  '+(stats.gpu&&stats.gpu!=='-'?'GPU  '+stats.gpu+'%  ':'')+'RAM  '+stats.ram+'%',
 Notes:s.note||'My note',
 Music:'♫  '+(stats.track||'No media playing'),
 Weather:s.weatherText||'Weather unavailable'
 }
 if(a.type==='Visualizer'){
 bars.shift();bars.push(level)
 el.innerHTML=bars.map(v=>'<i style="height:'+(0.15+v*2.3)+'em"></i>').join('')
 }else if(a.type==='Analog'){
 el.innerHTML='<i style="transform:rotate('+(date.getHours()*30+date.getMinutes()/2)+'deg)"></i><i style="transform:rotate('+(date.getMinutes()*6)+'deg)"></i>'
 }else el.textContent=options[a.type]||''
 }
}
