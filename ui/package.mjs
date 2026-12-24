// Shared by the local workshop and Studio. Validate before writing any assets.
const pose={x:[-100,100],y:[-65,65],yaw:[-180,180],pitch:[-180,180],
 scale:[5,300],light:[0,200],zoom:[50,220],pan:[-80,80]}
const limits={...pose,speed:[.25,3],duration:[2,60],density:[0,150],volume:[0,100],
 wind:[0,100],bright:[0,180],blur:[0,20],fabricSize:[40,160],damping:[1,24],
 mountY:[-100,100],tolerance:[0,250],lx:[-100,100],ly:[-100,100],lsize:[5,250],
 lopacity:[0,100],saturation:[0,200],hue:[-180,180],sun:[-180,180],glow:[0,30],
 outline:[0,3],matchStrength:[0,100],rough:[0,100],metal:[0,100],shadow:[0,100]}
function validateNumbers(object,spec,required){
 for(const [key,[min,max]] of Object.entries(spec)){
  if(!required&&!Object.hasOwn(object,key))continue
  const n=object[key]
  if(!Number.isFinite(n)||n<min||n>max)throw Error('Invalid scene field: '+key)
 }
}
export function validatePackage(scene,files,bytes){
 if(!scene||typeof scene.name!=='string'||!scene.name.trim()||scene.name.length>80)
  throw Error('Invalid scene name')
 if(!Array.isArray(files)||files.length>3)throw Error('Invalid asset list')
 const seen=new Set()
 for(const file of files){
  if(!file||!['bg','model','layer'].includes(file.k)||seen.has(file.k)||
     !Number.isSafeInteger(file.size)||file.size<=0||file.size>bytes||typeof file.type!=='string')
   throw Error('Invalid or duplicate asset')
  seen.add(file.k);bytes-=file.size
 }
 if(bytes!==0)throw Error('Unexpected package length')
 if(seen.has('bg')?typeof scene.bg!=='string':!Number.isInteger(scene.bg)||scene.bg<0||scene.bg>3||scene.video)
  throw Error('Missing or invalid background')
 if(Boolean(scene.layer)!==seen.has('layer')||
    Boolean(scene.model&&!['fox','pip'].includes(scene.model))!==seen.has('model'))
  throw Error('Missing model or image layer')
 validateNumbers(scene,limits,false)
 if(scene.shading!==undefined&&!["Classic","Studio"].includes(scene.shading))throw Error("Invalid shading mode")
 if(scene.fps!==undefined&&![24,30,60].includes(scene.fps))throw Error('Invalid frame rate')
 const {widgets=[],keys=[]}=scene
 if(!Array.isArray(widgets)||widgets.length>9||!Array.isArray(keys)||keys.length>300)
  throw Error('Invalid widget or keyframe count')
 const types=new Set()
 for(const w of widgets){
  if(!w||typeof w.type!=='string'||types.has(w.type))throw Error('Invalid widget')
  types.add(w.type)
  validateNumbers(w,{x:[0,100],y:[0,100],size:[40,180],opacity:[15,100]},true)
 }
 let previous=-1
 for(const frame of keys){
  validateNumbers(frame,{...pose,at:[0,1]},true)
  if(frame.at<=previous)throw Error('Keyframes must be in time order')
  previous=frame.at
 }
}
