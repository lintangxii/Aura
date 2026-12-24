// Qt WebEngine shares storage between Studio and the wallpaper on this screen.
// The installed editor can be newer than the long-lived wallpaper view.
const rendererVersion='development'
export function plasmaBridge(wall) {
 const events=new EventTarget()
 const emit=data=>events.dispatchEvent(new MessageEvent('message',{data}))
 const paused=()=>localStorage.auraPaused==='yes'
 const status=()=>emit('status 0 '+(paused()?'paused':'active'))
 let request=null
 window.addEventListener('storage',({key,newValue})=>{
  if(wall){
   if(key==='auraRenderer'&&newValue&&newValue!==rendererVersion){
    location.reload()
    return
   }
   if(key==='auraApply'){
    request=newValue
    emit('reload')
   }
   if(key==='auraPaused')emit(paused()?'pause':'play')
  }else if(key==='auraResult'&&request){
   const result=JSON.parse(newValue)
   if(result.id!==request)return
   request=null
   if(result.error){
    emit('status 0 off')
    emit('plasmaError '+result.error)
   }else status()
  }
 })
 events.postMessage=message=>{
  if(message==='ready'){
   if(!wall)localStorage.auraRenderer=rendererVersion
   delete localStorage.pending0
   status()
  }
  if(message==='apply'){
   request=crypto.randomUUID()
   localStorage.auraApply=request
  }
  if(message==='loaded')emit(paused()?'pause':'play')
  if(wall&&request&&(message==='loaded'||message.startsWith('fail '))){
   const error=message.slice(5)
   // Persist even if Studio closes during loading.
   if(message==='loaded'&&localStorage.pending0){
    localStorage.live0=localStorage.pending0
    localStorage.applied=localStorage.pending0
   }
   localStorage.auraResult=JSON.stringify({id:request,error:message==='loaded'?'':error})
   request=null
  }
  if(message==='toggle'){
   localStorage.auraPaused=paused()?'no':'yes'
   status()
  }
 }
 return events
}
