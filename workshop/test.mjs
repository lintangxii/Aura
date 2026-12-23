import {workshop} from './server.mjs'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import assert from 'node:assert/strict'
import {once} from 'node:events'
const dir=fs.mkdtempSync(path.join(os.tmpdir(),'aura-workshop-'))
const {server,approve,queue}=workshop(dir)
server.listen(0,'127.0.0.1')
await once(server,'listening')
const url='http://127.0.0.1:'+server.address().port+'/scenes'
const meta=Buffer.from(JSON.stringify({scene:{name:'Pip · test',model:'pip',bg:1},files:[]}))
const prefix=Buffer.alloc(9)
prefix.write('AURA2')
prefix.writeUInt32LE(meta.length,5)
const pkg=Buffer.concat([prefix,meta])
const post=body=>fetch(url,{method:'POST',body,headers:{'X-Aura':'submit'}})
try{
 assert.equal((await post('invalid')).status,400)
 const receipt=await post(pkg)
 assert.equal(receipt.status,202)
 const {id}=await receipt.json()
 assert.equal(queue().length,1)
 assert.deepEqual(await (await fetch(url)).json(),[])
 assert.equal((await fetch(url+'/'+id)).status,404)
 approve(id)
 assert.equal((await (await fetch(url)).json())[0].id,id)
 assert.deepEqual(Buffer.from(await (await fetch(url+'/'+id)).arrayBuffer()),pkg)
 console.log('PASS invalid input, private queue, approval, catalog and byte-identical download')
}finally{server.close();fs.rmSync(dir,{recursive:true,force:true})}
