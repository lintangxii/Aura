import * as ort from './libs/ort.wasm.min.mjs'
ort.env.wasm.numThreads=1
ort.env.wasm.wasmPaths=new URL('./libs/',import.meta.url).href
let session
function canvas(w,h){
 const c=document.createElement('canvas');c.width=w;c.height=h
 return c.getContext('2d',{willReadFrequently:true})
}
export async function isolate(blob){
 const source=await createImageBitmap(blob)
 try{
 const n=320,area=n*n,ctx=canvas(n,n)
 ctx.drawImage(source,0,0,n,n)
 const frame=ctx.getImageData(0,0,n,n),data=frame.data
 const pixels=new Float32Array(area*3)
 let max=1
 for(let i=0;i<area;i++)max=Math.max(max,data[i*4],data[i*4+1],data[i*4+2])
 for(let c=0;c<3;c++){
 let mean=[.485,.456,.406][c],sd=[.229,.224,.225][c]
 for(let i=0;i<area;i++)pixels[c*area+i]=(data[i*4+c]/max-mean)/sd
 }
 if(!session)session=await ort.InferenceSession.create(new Uint8Array(await (await fetch('u2netp.onnx')).arrayBuffer()),{executionProviders:['wasm']})
 const result=await session.run({[session.inputNames[0]]:new ort.Tensor('float32',pixels,[1,3,n,n])})
 const mask=result[session.outputNames[0]].data
 let lo=1,hi=0
 for(const p of mask){lo=Math.min(lo,p);hi=Math.max(hi,p)}
 if(hi-lo<.06)throw Error('No clear subject found. Try a photo with more contrast.')
 for(let i=0;i<area;i++)data[i*4+3]=Math.round(255*((mask[i]-lo)/(hi-lo)-.045)/.91)
 ctx.putImageData(frame,0,0)
 const scale=Math.min(1,4096/Math.max(source.width,source.height))
 const out=canvas(Math.round(source.width*scale),Math.round(source.height*scale))
 out.drawImage(source,0,0,out.canvas.width,out.canvas.height)
 out.globalCompositeOperation='destination-in';out.imageSmoothingQuality='high'
 out.drawImage(ctx.canvas,0,0,out.canvas.width,out.canvas.height)
 return await new Promise((resolve,reject)=>out.canvas.toBlob(b=>b?resolve(b):reject(Error('Could not encode the cutout.'))))
 }finally{source.close()}
}
