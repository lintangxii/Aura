import * as T from 'three'

// Draw ink along silhouettes and depth breaks (e.g. bangs over the face).
// Screen-space taps keep the stroke width independent of the model's scale.
let target,quad
function init(w,h){
 target=new T.WebGLRenderTarget(w,h,{
  samples:4,colorSpace:T.SRGBColorSpace,depthTexture:new T.DepthTexture(w,h)
 })
 const material=new T.ShaderMaterial({
  depthTest:false,depthWrite:false,
  uniforms:{
   frame:{value:target.texture},depthMap:{value:target.depthTexture},
   stepUV:{value:new T.Vector2()},nearPlane:{value:0}
  },
  vertexShader:`
   varying vec2 screenUV;
   void main(){screenUV=uv;gl_Position=vec4(position.xy,0.,1.);}
  `,
  fragmentShader:`
   varying vec2 screenUV;
   uniform sampler2D frame,depthMap;
   uniform vec2 stepUV;
   uniform float nearPlane;
   float depthAt(vec2 offset){
    return texture2D(depthMap,screenUV+offset).r;
   }
   void main(){
    vec4 c=texture2D(frame,screenUV);
    if(c.a>0.){
     float z=depthAt(vec2(0.));
     vec2 dx=vec2(stepUV.x,0.),dy=vec2(0.,stepUV.y);
     // Opposing taps cancel the depth gradient on flat, angled surfaces.
     float jump=max(depthAt(dx)+depthAt(-dx),depthAt(dy)+depthAt(-dy))-2.*z;
     float scale=max(1.-z,.00001);
     float line=smoothstep(.012,.045,jump*nearPlane/(scale*scale));
     c.rgb=mix(c.rgb,c.rgb*.035+vec3(.006,.002,.007)*c.a,line*.88);
    }
    gl_FragColor=c;
    #include <colorspace_fragment>
   }
  `
 })
 quad=new T.Mesh(new T.PlaneGeometry(2,2),material)
 quad.frustumCulled=false
}

export function releaseOutline(){
 if(!target)return
 target.dispose()
 quad.geometry.dispose()
 quad.material.dispose()
 target=quad=null
}
export function drawModel(renderer,scene,camera,width){
 if(!width){
  releaseOutline()
  renderer.render(scene,camera)
  return
 }
 const {width:w,height:h}=renderer.domElement
 if(!target)init(w,h)
 target.setSize(w,h)
 const u=quad.material.uniforms
 u.stepUV.value.set(width/w,width/h)
 u.nearPlane.value=camera.near
 renderer.setRenderTarget(target)
 try{renderer.render(scene,camera)}finally{renderer.setRenderTarget(null)}
 renderer.render(quad,camera)
}
