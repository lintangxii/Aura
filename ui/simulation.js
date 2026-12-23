import * as T from 'three'
const V=T.Vector3
// Fixed-step position-based solver. Each vertex stores its previous world position.
export class Garments {
 constructor(scene,pivot,avatar){
 this.scene=scene;this.pivot=pivot;this.avatar=avatar;this.parts=[];this.sum=0
 }
 dispose(){
 for(const p of this.parts){this.scene.remove(p.mesh);p.mesh.geometry.dispose();p.mesh.material.dispose()}
 this.parts=[];this.mode=''
 }
 build(hair,slot){
 const nx=hair?2:19,ny=hair?13:17
 const g=new T.BufferGeometry(),vertices=[],edges=[],indices=[]
 function connect(a,b,k){edges.push([a,b,vertices[a].rest.distanceTo(vertices[b].rest),k])}
 for(let j=0;j<ny;j++)for(let i=0;i<nx;i++){
 const u=i/(nx-1)-.5,v=j/(ny-1),q=vertices.length
 const angle=(slot/17-.5)*2.7
 const r=.26+.19*Math.min(1,v*3)
 const rest=hair?new V(Math.sin(angle)*r+u*.12*Math.cos(angle)*(1-.65*v),.41-v*(1.16+.08*Math.sin(slot)), -Math.cos(angle)*r-.08+u*.12*Math.sin(angle)):new V(u*(.94+.63*v),-.05-1.36*v,-.24-.33*v+.035*Math.cos(u*22))
 vertices.push({rest,x:new V(),old:new V(),fixed:j===0})
 if(i)connect(q,q-1,1)
 if(j)connect(q,q-nx,1)
 if(j&&i){
 connect(q,q-nx-1,.74);connect(q-1,q-nx,.74)
 indices.push(q-nx-1,q-1,q,q-nx-1,q,q-nx)
 }
 if(j>1)connect(q,q-2*nx,hair?.62:.25)
 if(i>1)connect(q,q-2,.28)
 }
 g.setAttribute('position',new T.Float32BufferAttribute(new Float32Array(vertices.length*3),3));g.setIndex(indices)
 const mesh=new T.Mesh(g,new T.MeshStandardMaterial({side:T.DoubleSide,roughness:.61}))
 mesh.frustumCulled=false;this.scene.add(mesh)
 this.parts.push({hair,mesh,vertices,edges,init:true,slot})
 }
 update(s,dt,t){
 const mode=s.fabric
 if(mode!==this.mode){
 this.dispose();this.mode=mode
 if(mode==='Cape'||mode==='Both')this.build(false,0)
 if(mode==='Hair'||mode==='Both')for(let i=0;i<18;i++)this.build(true,i)
 }
 if(!this.parts.length)return
 this.pivot.updateMatrixWorld(true)
 const scale=this.pivot.scale.x
 const head=this.avatar?.humanoid.getRawBoneNode('head'),neck=this.avatar?.humanoid.getRawBoneNode('neck')
 const origin=this.pivot.position
 const center=(node,y)=>node?node.getWorldPosition(new V()):new V(0,y,0).applyMatrix4(this.pivot.matrixWorld)
 const skull=center(head,.76),collar=center(neck,.48)
 const spheres=[[skull,.42],[origin,.37],[new V(0,.22,0).applyMatrix4(this.pivot.matrixWorld),.36]]
 this.sum=Math.min(this.sum+dt,.08)
 const h=1/60,steps=Math.floor(this.sum/h);this.sum-=steps*h
 const diff=new V(),base=new V(),pin=new V()
 for(const part of this.parts){
 const {vertices,edges,hair,slot,mesh}=part
 const anchor=hair?skull:collar
 const rot=hair&&head?head.getWorldQuaternion(new T.Quaternion()):this.pivot.quaternion
 mesh.material.color.set(hair?s.hairColor:s.clothColor)
 if(hair)mesh.material.color.multiplyScalar(.7+.3*(slot%4)/3)
 const size=scale*s.fabricSize/100*(hair&&s.model==='pip'?1.4:1)
 const back=new V(0,0,-1).applyQuaternion(rot)
 base.copy(anchor);base.y+=s.mountY*scale/100
 for(let step=0;step<Math.max(1,steps);step++){
 for(const v of vertices){
 pin.copy(v.rest).multiplyScalar(size).applyQuaternion(rot).add(base)
 if(v.fixed||part.init){v.x.copy(pin);v.old.copy(pin);continue}
 if(!steps)continue
 diff.subVectors(v.x,v.old).multiplyScalar(1-s.damping/100)
 v.old.copy(v.x)
 v.x.add(diff)
 v.x.x+=h*h*scale*(s.wind*.13)*(1+.48*Math.sin(3*t+slot*.18+v.x.y*3))
 v.x.y-=h*h*scale*6.5
 v.x.z+=h*h*scale*.027*s.wind*Math.cos(t*4+v.x.x*3)
 if(hair)v.x.lerp(pin,.009)
 }
 part.init=false
 for(let it=0;it<6;it++){
 for(const [i,j,len,k] of edges){
 let a=vertices[i],b=vertices[j]
 if(a.fixed&&b.fixed)continue
 diff.subVectors(a.x,b.x)
 const d=diff.length()||.0001
 diff.multiplyScalar((d-len*size)/d*k*(a.fixed||b.fixed?1:.5))
 if(!a.fixed)a.x.sub(diff)
 if(!b.fixed)b.x.add(diff)
 }
 for(const v of vertices)if(!v.fixed){
 if(!hair){
 const depth=diff.subVectors(v.x,base).dot(back)
 if(depth<.25*scale)v.x.addScaledVector(back,.25*scale-depth)
 }
 for(const [center,radius] of spheres){
 const r=(s.model==='pip'&&center===skull?.61:radius)*scale
 diff.subVectors(v.x,center)
 if(diff.lengthSq()<r*r)v.x.copy(center).add(diff.setLength(r))
 }
 }
 }
 }
 const pos=mesh.geometry.attributes.position
 vertices.forEach(({x},i)=>pos.setXYZ(i,x.x,x.y,x.z))
 pos.needsUpdate=true;mesh.geometry.computeVertexNormals()
 }
 }
}
