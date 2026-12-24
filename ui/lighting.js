import * as T from 'three'

// Keep the loader's skinning, texture maps, transparency and physical highlights.
// Only change the lighting result, in linear space before output conversion.
const studio={value:false}
export function styleMaterial(m){
 if(!m.isMeshStandardMaterial)return
 const face=/face|iris|brow|eyewhite/i.test(m.name)
 const hair=/hair(?!shadow)/i.test(m.name)
 m.customProgramCacheKey=()=>'aura-'+face+'-'+hair
 m.onBeforeCompile=shader=>{
 shader.uniforms.auraStudio=studio
 shader.fragmentShader='uniform bool auraStudio;\n'+shader.fragmentShader.replace('#include <opaque_fragment>',`
 #if NUM_DIR_LIGHTS >= 2 && NUM_HEMI_LIGHTS > 0
 if(auraStudio){
   vec3 V=normalize(vViewPosition);
   vec3 L=directionalLights[0].direction;
   vec3 key=directionalLights[0].color * 0.4;
   vec3 fill=mix(hemisphereLights[0].groundColor,hemisphereLights[0].skyColor,normal.y*.5+.5)*.6;
   float facing=clamp(dot(normal,V),0.,1.);
   float nl=dot(normal,L);
   float band=smoothstep(-.12,.18,nl);
   float lit=.64*band+.36*max(0.,nl);
   vec3 illumination=fill*vec3(.31,.26,.32)+key*lit*vec3(.89,.85,.78);
   if(${face}) illumination=mix(fill*.49+key*.72,illumination,.26);
   vec3 base=diffuseColor.rgb;
   base=max(vec3(0.),mix(vec3(dot(base,vec3(.213,.715,.072))),base,1.12));
   vec3 ink=base*illumination;
   float edge=1.-smoothstep(.03,.29,facing);
   float back=max(0.,dot(normal,directionalLights[1].direction));
   vec3 rim=directionalLights[1].color * back * pow(1.-facing,2.);
   if(${hair}){
     // A narrow horizontal sheen across the crown, broken up by strand normals.
     ink*=mix(vec3(.68,.37,.43),vec3(1.),lit);
     float streak=1.-smoothstep(.015,.105,abs(normal.y-L.y*.55));
     ink+=key*(base+.16)*streak*max(nl,0.)*.43;
   }
   ink+=rim*(base+.14)*.62;
   ink+=reflectedLight.directSpecular*(1.-roughnessFactor)*.7;
   ink*=1.-edge*(${face}?.24:.78);
   outgoingLight=mix(ink+totalEmissiveRadiance,outgoingLight,metalnessFactor);
 }
 #endif
 #include <opaque_fragment>`)
 }
}

const swatch=document.createElement('canvas')
swatch.width=swatch.height=16
const ctx=swatch.getContext('2d',{willReadFrequently:true})
const sky=new T.Color(),ground=new T.Color(),highlight=new T.Color()
let last='',next=0,exposure=1
export function resetLighting(){last='';next=0;exposure=1}

function sampleBackdrop(s,image,now,aspect){
 if(!image||!image.width&&!image.videoWidth||s.video&&image.readyState!==undefined&&image.readyState<2)return
 const signature=[s.bg,s.hue,s.saturation,s.bright,s.fit,aspect].join('/')
 const fresh=signature!==last
 if(!fresh&&(!s.video||now<next))return
 const atlas=typeof s.bg==='number'
 let w=(image.videoWidth||image.naturalWidth||image.width)/(atlas?2:1)
 let h=(image.videoHeight||image.naturalHeight||image.height)/(atlas?2:1)
 let x=atlas?s.bg%2*w:0,y=atlas?Math.floor(s.bg/2)*h:0
 if(atlas||s.fit==='cover'){
   const cw=Math.min(w,h*aspect),ch=Math.min(h,w/aspect)
   x+=(w-cw)/2;y+=(h-ch)*(s.bg===0?.07:.5);w=cw;h=ch
 }
 ctx.clearRect(0,0,16,16)
 ctx.filter='brightness('+s.bright+'%) saturate('+s.saturation+'%) hue-rotate('+s.hue+'deg)'
 ctx.drawImage(image,x,y,w,h,0,0,16,16)
 const data=ctx.getImageData(0,0,16,16).data
 const top=new T.Color(0),bottom=new T.Color(0),bright=new T.Color(0),pixel=new T.Color()
 let sum=0
 for(let i=0;i<data.length;i+=4){
   pixel.setRGB(data[i]/255,data[i+1]/255,data[i+2]/255).multiplyScalar(data[i+3]/255)
   const l=pixel.r*.213+pixel.g*.715+pixel.b*.072
   sum+=l
   const half=i<512?top:bottom
   half.add(pixel)
   bright.add(pixel.multiplyScalar(l*l))
 }
 const blend=fresh?1:.24
 function tint(target,c){
   const max=Math.max(c.r,c.g,c.b)
   if(max>0)c.multiplyScalar(1/max)
   else c.set(0xffffff)
   target.lerp(c.convertSRGBToLinear(),blend)
 }
 tint(sky,top);tint(ground,bottom);tint(highlight,bright)
 exposure+=((.52+sum/256)-exposure)*blend
 next=now+400;last=signature
}

export function updateLighting(s,image,now,aspect,light,ambient,rim,power,beat,daylight){
 studio.value=s.shading==='Studio'
 if(s.matchLight&&s.matchStrength>0)sampleBackdrop(s,image,now,aspect)
 const mix=s.matchLight&&last?T.MathUtils.clamp(s.matchStrength/100,0,1):0
 const level=power*(1+mix*(exposure-1))
 light.color.set(s.tint).lerp(highlight,mix*.78)
 ambient.color.set(studio.value?0xfffcfa:0xfffaff).lerp(sky,mix)
 ambient.groundColor.set(studio.value?0xffecec:0xb1b8fc).lerp(ground,mix)
 rim.color.set(studio.value?0xffebdf:0xb59bff).lerp(highlight,mix)
 light.intensity=level/40*(1+beat)
 ambient.intensity=level/60*daylight
 rim.intensity=studio.value?level/50:2
}
