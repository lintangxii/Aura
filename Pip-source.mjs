import * as T from 'three/build/three.module.js'
import {GLTFExporter} from 'three/examples/jsm/exporters/GLTFExporter.js'
import {RoundedBoxGeometry} from 'three/examples/jsm/geometries/RoundedBoxGeometry.js'
import fs from 'node:fs'
globalThis.FileReader=class {
 async readAsArrayBuffer(b){this.result=await b.arrayBuffer();this.onloadend?.()}
 async readAsDataURL(b){this.result='data:application/octet-stream;base64,'+Buffer.from(await b.arrayBuffer()).toString('base64');this.onloadend?.()}
}
let scene=new T.Scene(),bones=[],eyes=[]
function part(parent,name,x,y,z,bone=true){
 const n=new T.Group();n.name=name;n.position.set(x,y,z);parent.add(n);if(bone)bones.push(name);return n
}
let count=0
function shell(p,x,y,z,w,h,d,c,r=.06){
 let geo=new RoundedBoxGeometry(w,h,d,3,r)
 let mesh=new T.Mesh(geo,new T.MeshStandardMaterial({color:c,metalness:.2,roughness:.3,emissive:c===blue?blue:0,emissiveIntensity:.55}))
 mesh.position.set(x,y,z);mesh.name='plate'+count++;p.add(mesh);return mesh
}
let white=0xe5ecff,dark=0x131b35,blue=0x3cddff,lav=0x876af0
const hips=part(scene,'hips',0,.74,0),spine=part(hips,'spine',0,.2,0),chest=part(spine,'chest',0,.18,0),neck=part(chest,'neck',0,.25,0),head=part(neck,'head',0,.21,0)
shell(hips,0,0,0,.42,.18,.3,dark)
shell(spine,0,.03,0,.45,.3,.32,lav)
shell(chest,0,.05,0,.58,.39,.38,white,.14)
shell(chest,0,.05,.18,.21,.14,.05,dark)
shell(chest,0,.05,.215,.14,.055,.03,blue)
shell(neck,0,0,0,.21,.17,.21,dark)
shell(head,0,.08,0,1,.78,.7,white,.28)
shell(head,0,.06,.225,.92,.55,.35,dark,.16)
shell(head,0,-.035,.405,.1,.018,.015,blue)
for(const [name,s] of [['left',1],['right',-1]]){
 const arm=part(chest,name+'UpperArm',s*.35,.09,0),low=part(arm,name+'LowerArm',s*.26,0,0),hand=part(low,name+'Hand',s*.27,0,0)
 shell(arm,s*.09,0,0,.28,.17,.18,dark)
 shell(low,s*.08,0,0,.28,.23,.24,white,.1)
 shell(hand,0,0,0,.16,.18,.21,lav)
 const leg=part(hips,name+'UpperLeg',s*.145,-.08,0),shin=part(leg,name+'LowerLeg',0,-.255,0),foot=part(shin,name+'Foot',0,-.26,.02)
 shell(leg,0,-.14,0,.185,.28,.2,dark)
 shell(shin,0,-.12,0,.235,.26,.235,white)
 shell(foot,0,0,.055,.24,.16,.34,lav)
 shell(head,s*.5,.08,0,.14,.33,.34,lav)
 shell(head,s*.56,.08,0,.05,.18,.18,blue)
 const eye=part(head,name+'Eye',s*.21,.105,.38)
 let mesh=shell(eye,0,0,.025,.092,.175,.053,blue)
 let shape=mesh.geometry.attributes.position.clone()
 for(let i=0;i<shape.count;i++)shape.setY(i,shape.getY(i)*.1)
 mesh.geometry.morphAttributes.position=[shape];mesh.updateMorphTargets();eyes.push(mesh.name)
}
let stalk=part(head,'stalk',0,.445,0,false)
shell(stalk,0,.12,0,.035,.24,.035,dark)
let bulb=part(stalk,'bulb',0,.26,0,false);shell(bulb,0,0,0,.16,.16,.16,blue,.08)
let data=await new GLTFExporter().parseAsync(scene,{trs:true})
const idx=name=>data.nodes.findIndex(n=>n.name===name)
const humanBones=Object.fromEntries(bones.map(name=>[name,{node:idx(name)}]))
data.extensionsUsed=[...(data.extensionsUsed||[]),'VRMC_vrm','VRMC_springBone']
data.extensions={...data.extensions,VRMC_vrm:{specVersion:'1.0',meta:{name:'Pip',authors:['Aura'],licenseUrl:'https://vrm.dev/licenses/1.0/'},humanoid:{humanBones},expressions:{preset:{blink:{morphTargetBinds:eyes.map(n=>({node:idx(n),index:0,weight:1}))}}}},VRMC_springBone:{specVersion:'1.0',springs:[{name:'Antenna',joints:['stalk','bulb'].map(n=>({node:idx(n),stiffness:.65,dragForce:.35,gravityPower:.04,gravityDir:[0,-1,0]}))}]}}
let bytes=Buffer.from(data.buffers[0].uri.split(',')[1],'base64');delete data.buffers[0].uri
let j=Buffer.from(JSON.stringify(data));j=Buffer.concat([j,Buffer.alloc((4-j.length%4)%4,32)])
const ints=(...args)=>Buffer.from(new Uint32Array(args).buffer)
fs.writeFileSync('ui/Pip.vrm',Buffer.concat([ints(0x46546c67,2,28+j.length+bytes.length,j.length,0x4e4f534a),j,ints(bytes.length,0x004e4942),bytes]))

