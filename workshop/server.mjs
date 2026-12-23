import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
import {randomUUID} from 'node:crypto'
import {pathToFileURL} from 'node:url'

export function workshop(dir){
 const pending=path.join(dir,'pending'),published=path.join(dir,'published')
 for(const d of [pending,published])fs.mkdirSync(d,{recursive:true})
 const valid=id=>/^[0-9a-f-]{36}$/.test(id)
 function approve(id){
 if(!valid(id))throw Error('Unknown submission')
 fs.renameSync(path.join(pending,id),path.join(published,id))
 }
 function list(folder){
 return fs.readdirSync(folder).filter(valid).flatMap(id=>{
 try{return [JSON.parse(fs.readFileSync(path.join(folder,id,'metadata.json'),'utf8'))]}catch{return []}
 }).sort((a,b)=>b.date.localeCompare(a.date))
 }
 const limit=32*1024*1024
 let busy=0
 const server=http.createServer(async(req,res)=>{
 res.setHeader('Access-Control-Allow-Origin','https://aura.local')
 res.setHeader('Access-Control-Allow-Methods','GET, POST, OPTIONS')
 res.setHeader('Access-Control-Allow-Headers','Content-Type, X-Aura')
 res.setHeader('X-Content-Type-Options','nosniff')
 res.setHeader('Content-Security-Policy',"default-src 'none'")
 const reply=(code,obj)=>{res.writeHead(code,{'Content-Type':'application/json'});res.end(JSON.stringify(obj))}
 const uri=req.url.split('?')[0]
 if(req.method==='OPTIONS')return reply(200,{})
 if(req.method==='GET'&&uri==='/scenes')return reply(200,list(published).slice(0,250))
 if(req.method==='GET'&&uri==='/'){
 const esc=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;')
 res.writeHead(200,{'Content-Type':'text/html; charset=utf-8'})
 return res.end('<title>Aura Workshop</title><h1>Aura Workshop</h1><p>Download a reviewed scene and drop it into Aura.</p>'+list(published).map(a=>'<p><a href="./scenes/'+a.id+'">'+esc(a.name)+'</a> · '+Math.ceil(a.bytes/1024)+' KB</p>').join(''))
 }
 const id=uri.slice(8)
 if(req.method==='GET'&&uri.startsWith('/scenes/')&&valid(id)){
 const file=path.join(published,id,'scene.aura')
 if(!fs.existsSync(file))return reply(404,{error:'Missing scene'})
 res.writeHead(200,{'Content-Type':'application/octet-stream','Content-Disposition':'attachment; filename="'+id+'.aura"','Content-Length':fs.statSync(file).size})
 const stream=fs.createReadStream(file);stream.on('error',()=>res.destroy());stream.pipe(res);return
 }
 if(req.method!=='POST'||uri!=='/scenes'||req.headers['x-aura']!=='submit')return reply(404,{error:'Unknown operation'})
 if(busy>=3||fs.readdirSync(pending).length>=100)return reply(429,{error:'Review queue full'})
 busy++
 try{
 const chunks=[];let n=0
 for await(const chunk of req){n+=chunk.length;if(n>limit)return reply(413,{error:'32 MiB maximum'});chunks.push(chunk)}
 const data=Buffer.concat(chunks)
 if(data.length<10||data.toString('ascii',0,5)!=='AURA2')throw Error()
 const end=data.readUInt32LE(5)+9
 if(end>200009||end>n)throw Error()
 const {scene,files}=JSON.parse(data.toString('utf8',9,end))
 if(typeof scene.name!=='string'||!scene.name.trim()||scene.name.length>80||!Array.isArray(files)||files.length>3||files.some(a=>!['model','bg','layer'].includes(a.k)||!Number.isSafeInteger(a.size)||a.size<0)||files.reduce((n,f)=>n+f.size,end)!==n)throw Error()
 const id=randomUUID(),folder=path.join(pending,id)
 const meta={name:scene.name.trim(),id,bytes:n,date:new Date().toISOString()}
 fs.mkdirSync(folder);fs.writeFileSync(path.join(folder,'scene.aura'),data);fs.writeFileSync(path.join(folder,'metadata.json'),JSON.stringify(meta))
 reply(202,{id})
 }catch{reply(400,{error:'Invalid package or storage unavailable'})}finally{busy--}
 })
 server.requestTimeout=30000
 return {server,approve,queue:()=>list(pending)}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
 const workshopApp=workshop(process.env.AURA_DATA||'workshop-data')
 const [, ,cmd,id]=process.argv
 if(cmd==='queue')console.table(workshopApp.queue())
 else if(cmd==='approve')workshopApp.approve(id)
 else workshopApp.server.listen(43822,'127.0.0.1',()=>console.log(workshopApp.server.address()))
}
