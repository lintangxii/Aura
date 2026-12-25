import * as E from './engine.js'
import {validatePackage} from './package.mjs'
const $=q=>document.querySelector(q), all=q=>[...document.querySelectorAll(q)]
import {plasmaBridge} from './plasma.js'
const plasma=!window.chrome?.webview
const main=$('main'),stage=$('#stage'),bridge=window.chrome?.webview??plasmaBridge(location.search==='?wall'),send=m=>bridge.postMessage(m)
const wall=location.search==='?wall',test=location.search==='?test'
import {fields,sample,statsMessage,stats,widgets} from './motion.js'
let gaming=false,blocked=false,hiddenPage=false,remaining=0,deadline=0
function suspendScene(value){
 if(value===blocked)return
 blocked=value
 if(wall&&blocked){
 remaining=deadline?Math.max(1,deadline-Date.now()):0
 clearTimeout(delay)
 }
 E.suspend(blocked||hiddenPage)
 if(wall&&!blocked)rotate(remaining)
}
let spotifyStatus='disconnected'
function spotifyControls(){
 return '<hr><h3>Spotify</h3><p>'+esc(spotifyStatus)+'</p>'+(spotifyStatus==='connected'?btn('spotifyOff','Disconnect'):'<p>Register http://127.0.0.1:43821/aura as the redirect URI. Enter the public client ID only.</p><input class="wide" id="client" placeholder="Spotify client ID" maxlength="32" value="'+esc(localStorage.client||'')+'"><br><br>'+btn('spotifyOn','Connect Spotify'))+'<p>Uses the Music widget. Sign-in lasts until Aura exits.</p>'
}
const defaults={fabric:'Off',fabricSize:100,clothColor:'#8258ef',hairColor:'#632f71',mountY:0,damping:4,front:true,keyColor:'#00ff00',tolerance:0,lx:0,ly:0,lsize:100,lopacity:100,shading:'Studio',outline:1,matchStrength:65,matchLight:false,shadow:40,paint:'#ffffff',surface:false,rough:60,metal:0,widgets:[],note:'',ink:'#ffffff',clock12:false,tracking:true,blink:true,physics:true,wind:0,expression:'relaxed',reactive:false,parallax:false,dayNight:false,fit:'cover',volume:0,saturation:100,hue:0,tint:'#ffffff',sun:35,glow:0,keys:[],duration:12,zoom:100,pan:0,city:'',weatherText:'',autoPause:true,collection:''}
const panels=['Model','Animation','Physics','Timeline','Background','Layers','Effects','Widgets','Camera','Audio']
const widgetKinds=['Clock','Analog','Calendar','System','Notes','Music','Visualizer','Weather','Launcher']
let bootSelect=false,widgetIndex=0,at=0,displays=['Primary'],monitor=Number(location.hash.slice(1))||0,boot=false,queue=[],delay=0
let sorting='Recent',filter='All',folder='',columns=3
const savedFor=()=>JSON.parse(localStorage['live'+monitor]||'null')
const pending=()=>JSON.parse(localStorage['pending'+monitor]||localStorage['live'+monitor]||localStorage.pending||'null')
const liveLabel=()=> 'Display '+(monitor+1)
const extraPaths={Physics:'M4 3H20L22 20Q16 15 12 19T2 20ZM9 4L7 16M15 4L17 15',Layers:'M2 8L12 3 22 8 12 13ZM2 12L12 17 22 12M2 16L12 21 22 16',Timeline:'M4 4V20M12 4V20M20 4V20M1 8H7M9 15H15M17 10H23',Widgets:'M3 3H10V10H3ZM14 3H21V10H14ZM3 14H10V21H3ZM14 14H21V21H14Z',Camera:'M2 7H7L9 4H15L17 7H22V20H2ZM16 13A4 4 0 1 1 8 13A4 4 0 1 1 16 13',Audio:'M3 10V14M8 5V19M13 2V22M18 7V17M22 10V14',Settings:'M4 7H20M4 17H20M8 4V10M16 14V20',Themes:'M12 3L22 9 12 15 2 9ZM2 14L12 20 22 14',Discover:'M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12M16 8L14 14 8 16 10 10Z'}
const options=(items,value)=>items.map(v=>'<option '+(v===value?'selected':'')+'>'+esc(v)+'</option>').join('')
const monitorMenu=(allowAll=false)=>'<select id="monitor" aria-label="Target monitor">'+displays.map((d,i)=>'<option value="'+i+'" '+(i===monitor&&!(allowAll&&allScreens)?'selected':'')+'>Display '+(i+1)+' · '+esc(d)+'</option>').join('')+(allowAll?'<option value="all" '+(allScreens?'selected':'')+'>All screens</option>':'')+'</select>'
let apps="notepad · calc"
function features(){
 const launcher=state.widgets.find(w=>w.type==='Launcher')
 if(wall)send(launcher?'dock '+Math.round(launcher.x)+' '+Math.round(launcher.y):'dock -1 -1')
 else if(launcher)send('dock-list')
 const types=state.widgets.map(a=>a.type)
 send('features '+(types.some(t=>t!=='Launcher')?'widgets ':'')+(types.includes('Visualizer')?'visualizer ':'')+(state.follow||state.parallax||state.tracking&&/\.vrm$/i.test(state.modelName)?'pointer ':'')+(state.reactive||types.includes('Visualizer')?'audio ':'')+(types.includes('Music')?'music ':'')+(types.includes('System')?'metrics ':'')+(state.autoPause?'':'always'))
}
async function weather(a=state){
 if(!a.city||!a.widgets.some(w=>w.type==='Weather'))return
 try{
 const geo=await (await fetch('https://geocoding-api.open-meteo.com/v1/search?count=1&name='+encodeURIComponent(a.city))).json()
 const city=geo.results?.[0];if(!city)throw Error()
 const data=await (await fetch('https://api.open-meteo.com/v1/forecast?current=temperature_2m&latitude='+city.latitude+'&longitude='+city.longitude)).json()
 a.weatherText=city.name+'   '+Math.round(data.current.temperature_2m)+'°C · Open-Meteo'
 }catch{a.weatherText='Weather unavailable'}
}
setInterval(weather,1800000)
function nativeCompatible(scene){
 const s={...defaults,...scene}
 return s.video&&!s.volume&&s.speed===1&&s.fit==='cover'&&!s.model&&!s.layer&&!s.parallax&&
 !s.reactive&&!s.dayNight&&!s.blur&&!s.hue&&s.bright===100&&s.saturation===100&&
 s.fx==='None'&&!s.keys?.length
}
function useNative(scene,id,all=false){
 // Applying to all displays stops their playlists once the batch succeeds.
 return window.auraNative&&(all||localStorage['rotate'+id]!=='yes')&&nativeCompatible(scene)
}
if(!wall&&window.auraNative){
 const {source}=await import('./video.js')
 const active=new Map(),transfers=new Map()

 window.nativeStop=token=>{active.delete(token);transfers.delete(token)}
 window.nativePrepare=async(id,token,width,height)=>{
 try{
 const s={...defaults,...JSON.parse(localStorage['pending'+id]||localStorage['live'+id]||'null')}
 if(!nativeCompatible(s))throw Error('Unsupported scene')
 active.set(token,s)
 const blob=await source(s,E.asset,width,height)
 if(active.get(token)!==s)return
 if(!blob.size||blob.size>268435456)throw Error('Unsupported file size')
 const key=JSON.stringify([s.bg,blob.size,localStorage.video30,localStorage.videoScale,
 localStorage.videoShare==='off'?id:null])
 const {widgets,note,ink,autoPause,clock12,weatherText,city}=s
 transfers.set(token,blob)
 send('rust-scene '+token+' '+JSON.stringify({key,bytes:blob.size,widgets,note,ink,autoPause,clock12,weatherText,city}))
 }catch{window.nativeStop(token);send('rust-failed '+token)}
 }
 window.nativeCopied=token=>transfers.delete(token)
 bridge.addEventListener('sharedbufferreceived',async event=>{
 if(!event.additionalData?.startsWith('rust '))return
 const token=event.additionalData.slice(5),bytes=event.getBuffer()
 try{
 const blob=transfers.get(token),target=new Uint8Array(bytes)
 let offset=0
 for await(const data of blob.stream()){target.set(data,offset);offset+=data.length}
 if(offset!==target.length)throw Error()
 send('rust-ready '+token)
 }catch{send('rust-failed '+token)}
 finally{bridge.releaseBuffer(bytes);transfers.delete(token)}
 })
}
function color(k,label){return '<label>'+label+' <input type="color" data-key="'+k+'" value="'+esc(state[k])+'"></label>'}
function widgetControls(){
 let a=state.widgets[widgetIndex]
 const range=(k,name,min,max)=>'<label>'+name+'<output>'+a[k]+'%</output><input type="range" data-widget="'+k+'" min="'+min+'" max="'+max+'" value="'+a[k]+'"></label>'
 return '<div class="kinds">'+widgetKinds.map(t=>btn('add:'+t,t,'',state.widgets.some(w=>w.type===t)?'on':'')).join('')+'</div><hr>'+(a?
 '<h3>'+a.type+'</h3><p>Drag on the preview to position.</p>'+range('size','Size',40,180)+range('opacity','Opacity',15,100)+
 (a.type==='Launcher'&&!plasma?'<p id="dockNames">'+esc(apps)+'</p>'+btn('dockPick','Edit launcher dock')+'<p>Drop apps into the editor. Group apps by folder, change icons or add separators.</p>'+setting('hideDock','Hide until pointer approaches',false):'')+
 (a.type==='Notes'?'<textarea id="note" maxlength="180" placeholder="Write a note">'+esc(state.note)+'</textarea>':'')+
 (a.type==='Clock'?check('clock12','12-hour clock'):'')+
 (a.type==='Music'?row(btn('prev','⏮'),btn('toggleMedia','Play / pause'),btn('next','⏭')):'')+
 (a.type==='Weather'?'<p>Send city to Open-Meteo for local temperature.</p><input id="city" placeholder="City" value="'+esc(state.city)+'">'+btn('forecast','Update'):'')+
 color('ink','Widget color')+'<br>'+btn('dropWidget','Remove '+a.type):'<p>Select a widget above to add it to this scene.</p>')
}
function timeline(){
 return '<p>Pause at a time, adjust the model or camera, then add a keyframe.</p>'+slider('duration','Loop length',2,60,1,' s')+
 '<label>Playhead <output id="stamp">'+(at*state.duration).toFixed(1)+' s</output><input type="range" id="seek" min="0" max="1000" value="'+at*1000+'"></label>'+
 btn('keyframe','Set keyframe','Plus','primary')+'<hr>'+state.keys.map((a,i)=>row(btn('seek:'+i,(a.at*state.duration).toFixed(1)+' s'),'<small>'+a.x+', '+a.y+' · '+a.scale+'%</small>',fill,btn('cut:'+i,'×'))).join('')+
 '<br>'+btn('replay','Play timeline','Animation')
}
function scrub(p){
 at=p;playing=false;E.pause(true);E.seek(p*state.duration)
 const pose=sample(state,p)
 for(const f of fields)state[f]=Math.round(pose[f])
}
function refreshTimeline(){
 if(!$('#seek')||!playing)return
 at=(E.time()/state.duration)%1
 $('#seek').value=at*1000;$('#stamp').textContent=(at*state.duration).toFixed(1)+' s'
}
let lastTimeline=0
function updateTimeline(now){
 if(page!=='Studio'||panel!=='Timeline'||now-lastTimeline<100)return
 lastTimeline=now;refreshTimeline()
}
let detectedGame=''
const gameModes={adaptive:'Adaptive widgets',live:'Live widgets',freeze:'Freeze everything',play:'Keep playing'}
const profileName=name=>name.trim().replace(/\.exe$/i,'').toLowerCase()
const validGame=name=>name.length>0&&name.length<=100&&!/^[-.]|[,;\\/:*?"<>|\x00-\x1f]/.test(name)&&!['java','javaw','__proto__'].includes(name)
function readProfiles(){
 try{
 const entries=Object.entries(JSON.parse(localStorage.gameProfiles||'{}'))
 return Object.fromEntries(entries.filter(([name,mode])=>validGame(name)&&Object.hasOwn(gameModes,mode)).slice(0,64))
 }catch{return {}}
}
const gameProfiles=test?{}:readProfiles()
function activeMode(){
 const id=profileName(detectedGame)
 return !gaming&&Object.hasOwn(gameProfiles,id)?gameProfiles[id]:'adaptive'
}
function configureGames(){
 send('profiles '+JSON.stringify(gameProfiles))
 send(localStorage.detectGames==='off'?'detect off':'detect on '+[localStorage.gameRules||'',...Object.keys(gameProfiles)].join(','))
}
function detectionStatus(){
 return detectedGame?detectedGame+' · '+gameModes[activeMode()]:localStorage.detectGames==='off'?'Automatic detection off':'No game detected'
}
function profileEditor(){
 const names=Object.keys(gameProfiles).sort()
 return '<h3>Game profiles</h3><p>Enter a process name, or use Mindustry for the Java game. Profiles add games to automatic detection. Exclusions still win.</p>'+
 '<label>Game<input id="profileGame" class="wide" maxlength="104" placeholder="Mindustry or dota2.exe" value="'+esc(detectedGame)+'"></label>'+
 '<label>During play<select id="profileMode">'+Object.entries(gameModes).map(([id,label])=>'<option value="'+id+'" '+(id===activeMode()?'selected':'')+'>'+label+'</option>').join('')+'</select></label>'+
 '<p>Adaptive refreshes system readings every 3 seconds. Live refreshes CPU and RAM every second. Both pause video. Keep playing overrides smart idle and fullscreen pause.</p>'+
 btn('saveGame','Save profile','','primary')+names.map((name,i)=>'<div class="gameEntry"><span>'+esc(name)+'<small>'+gameModes[gameProfiles[name]]+'</small></span>'+btn('editGame'+i,'Edit')+btn('removeGame'+i,'Remove')+'</div>').join('')
}
function editGame(k){
 const name=Object.keys(gameProfiles).sort()[parseInt(k.match(/\d+$/)?.[0])]
 if(k.startsWith('editGame')){
 $('#profileGame').value=name;$('#profileMode').value=gameProfiles[name];return
 }
 if(k==='saveGame'){
 const id=profileName($('#profileGame').value)
 if(!validGame(id))return toast('Use a game name without a folder path, such as Mindustry.')
 if(!Object.hasOwn(gameProfiles,id)&&Object.keys(gameProfiles).length>=64)return toast('Remove a profile first. The limit is 64.')
 gameProfiles[id]=$('#profileMode').value
 }else delete gameProfiles[name]
 localStorage.gameProfiles=JSON.stringify(gameProfiles)
 configureGames()
 $('#profiles').innerHTML=profileEditor()
 $('#gameStatus').textContent=detectionStatus()
 refreshPlaybackLabel()
 toast(k==='saveGame'?'Profile saved':'Profile removed')
}
function gameSettings(){
 return '<label><input id="detectGames" type="checkbox" '+(localStorage.detectGames==='off'?'':'checked')+'> Automatically detect games</label>'+
 '<p id="gameStatus">'+esc(detectionStatus())+'</p><p>Includes windowed and background games. Resumes when the last game exits.</p>'+
 '<label>Game exceptions and additions<input class="wide" id="gameRules" maxlength="1024" placeholder="MyGame.exe, -Ignored.exe" value="'+esc(localStorage.gameRules||'')+'"></label>'+
 '<p>Separate executable names with commas. Add a hyphen before a name to ignore it. Changes save when you leave the field.</p>'+
 '<div id="profiles">'+profileEditor()+'</div><label><input id="gaming" type="checkbox" '+(gaming?'checked':'')+'> Keep paused manually</label><p>Overrides profiles with adaptive widgets. Stays paused after games close.</p>'
}
let automatic=false,updateText='Version 0.4.9',startupReport='Check sign-in registration for this Windows account.'
const enabled=(id,initial)=>localStorage[id]===undefined?initial:localStorage[id]==='on'
const setting=(id,name,initial=true)=>'<label><input type="checkbox" id="'+id+'" '+(enabled(id,initial)?'checked':'')+'> '+name+'</label>'
function sendPerformance(){
 send('performance '+(enabled('smartIdle',true)?' idle':'')+(enabled('saveMemory',true)?' memory':'')+(enabled('hideDock',false)?' hide':''))
}
let dashboardTimer,lastDashboard
function showDashboard(data){
 const host=$('#dashboard')
 if(!host)return
 lastDashboard=data
 const percent=n=>Number.isFinite(n)?n.toFixed(2)+'%':'—'
 const metrics=[['CPU',percent(data.cpu)],['GPU 3D',percent(data.graphics)],['Decode',percent(data.decode)],['Private RAM',data.memory+' MiB']]
 host.innerHTML='<div class="usage">'+metrics.map(([name,value])=>'<div><small>'+name+'</small><strong>'+value+'</strong></div>').join('')+'</div>'+
 (data.displays.map(d=>'<div class="screenRate"><span>Display '+d.id+' · '+esc(d.engine)+'<small>'+esc(d.state)+'</small></span><b>'+(d.fps==null?'—':d.fps.toFixed(1))+' FPS</b></div>').join('')||'<p>No wallpapers running.</p>')
}
function performancePanel(){
 return '<h2>Performance</h2><div id="dashboard">Measuring Aura…</div><p>Aura and its WebView2 processes · updated every 2 seconds. FPS counts wallpaper frames. A dash means data is unavailable.</p>'+setting('smartIdle','Smart idle')+'<p>Pause each display when windows cover its entire work area.</p>'+
 setting('saveMemory','Save memory while paused')+'<p>Unload video decoders and 3D resources after 2.5 seconds.</p>'+
 '<h2>Video wallpapers</h2>'+setting('videoShare','Share video decoding across displays')+
 '<p>Use the same muted library video and speed to synchronize screens.</p>'+
 setting('videoScale','Fit video resolution to the display')+setting('video30','Limit wallpaper video to 30 FPS',false)+
 '<p>Aura caches playback copies locally. Unsupported videos and files over 256 MiB play at original quality.</p>'+btn('clearPlayback','Clear video cache')+'<hr>'+
 setting('hideDock','Hide dock until pointer approaches',false)+'<hr>'
}
function updatePanel(){
 return '<hr><h2>Updates · 0.4.9</h2><label><input type="checkbox" id="automatic" '+(automatic?'checked':'')+'> Install stable updates automatically</label>'+
 '<p>Check GitHub daily. Verified updates take effect on the next launch.</p><p id="updateText">'+esc(updateText)+'</p>'+
 row(btn('checkRelease','Check now'),btn('accessRelease','GitHub access'))+btn('resetRelease','Use original version on next launch','','flat')
}
function settings(){
 const desktop=plasma?'<h2>KDE Plasma</h2><p>Change the wallpaper type in Desktop and Wallpaper settings to stop Aura. Windows gaming, system audio, launcher and media integrations are unavailable.</p>'+controls():
 performancePanel()+'<h2>Gaming</h2>'+gameSettings()+'<label>When an app goes fullscreen<select id="scope">'+options(['Pause all displays','Pause covered display'],localStorage.scope||'Pause all displays')+'</select></label><p>Uses each scene’s fullscreen pause setting.</p><hr><h2>Desktop</h2><label>Target display'+monitorMenu()+'</label><br>'+controls()+
 '<label><input type="checkbox" id="boot" '+(boot?'checked':'')+'> Start Aura when I sign in to Windows</label><p id="startupReport" style="overflow-wrap:anywhere">'+esc(startupReport)+'</p>'+btn('diagnoseStartup','Check startup')
 return '<div class="prefs"><div class="panel">'+desktop+'<hr><h2>Appearance</h2><label>Interface<select id="appearance">'+options(['Midnight','OLED','Light'],localStorage.theme||'Midnight')+'</select></label><label>Accent <input type="color" id="accent" value="'+(localStorage.accent||'#c79aff')+'"></label><label><input type="checkbox" id="match" '+(localStorage.match==='yes'?'checked':'')+'> Match scene accent</label>'+(plasma?'':spotifyControls()+updatePanel())+'</div>'+
 '<div class="panel"><h2>Playlist</h2><p>Pick wallpapers in playback order. Starts on '+liveLabel()+'.</p><label>Minutes per wallpaper<input type="number" id="minutes" min="1" max="1440" value="'+(localStorage['minutes'+monitor]||15)+'"></label><br>'+row(btn('rotate','Start rotation','Animation','primary'),btn('noRotate','Stop'))+'<hr>'+[...saved,...originals].map((a,i)=>'<label><input type="checkbox" data-playlist="'+i+'" '+(playlist().includes(key(a))?'checked':'')+'> '+esc(a.name)+'</label>').join('')+'</div></div>'
}
function playlist(){
 const available=new Set([...saved,...originals].map(key))
 return [...new Set(JSON.parse(localStorage['playlist'+monitor]||'[]'))].filter(id=>available.has(id))
}
function rotate(resumeMs=0){
 clearTimeout(delay)
 deadline=0;remaining=0
 if(!wall||blocked||localStorage['rotate'+monitor]!=='yes')return
 saved=JSON.parse(localStorage.saved||'[]')
 if(playlist().length<2)return
 const interval=resumeMs||Math.max(1,+localStorage['minutes'+monitor]||15)*60000
 deadline=Date.now()+interval
 delay=setTimeout(()=>{
 saved=JSON.parse(localStorage.saved||'[]')
 const ids=playlist()
 if(ids.length<2)return
 const choices=ids.map(id=>[...saved,...originals].find(a=>key(a)===id)).filter(Boolean)
 if(!choices.length)return
 const next=choices[(choices.findIndex(a=>key(a)===key(state))+1)%choices.length]
 localStorage['live'+monitor]=JSON.stringify(next)
 openScene(next)
 },interval)
}
window.addEventListener('storage',e=>{
 if(wall&&['rotate'+monitor,'minutes'+monitor,'playlist'+monitor,'saved'].includes(e.key))rotate()
 if(e.key==='live'+monitor&&!wall){applied=savedFor();if(page==='Home'&&applied)openScene(applied)}
})
function theme(){
 document.body.dataset.theme=localStorage.theme||'Midnight'
 const accent=localStorage.match==='yes'?['#c998ff','#fa97cc','#8cddbd','#ffb785'][state.bg]:localStorage.accent
 document.documentElement.style.setProperty('--accent',accent||'#c79aff')
}
let workshopTest=false
let workshopURL='http://127.0.0.1:43822',gallery=[],loadedGallery=false
const localPosts=()=>JSON.parse(localStorage.posts||'[]')
async function submitLocal(){
 if(!ready)return toast('Wait for the scene to load.')
 const current=state
 const preview=thumb()
 const blob=await pack()
 if(current!==state)return
 if(blob.size>33554432)throw Error('32 MiB scene limit')
 const id=crypto.randomUUID()
 await E.asset(id,blob)
 localStorage.posts=JSON.stringify([{id,name:current.name,bytes:blob.size,thumb:preview,pending:true},...localPosts()])
 if(current!==state)return
 page='Discover';favorites=false;draw();toast('Added to your local review queue.')
}
async function localAction(k){
 const [op,id]=k.split(':')
 const posts=localPosts(),p=posts.find(a=>a.id===id)
 if(!p)return
 if(op==='review')return navigate('Studio',await unpack(await E.asset(id)))
 if(op==='approve')p.pending=false
 if(op==='archive')p.pending=true
 localStorage.posts=JSON.stringify(posts)
 draw()
}
function workshopPanel(){
 const posts=localPosts()
 return '<h2>On this PC</h2><p>Library → Submit locally adds a snapshot to your review queue. Nothing is uploaded.</p>'+
 posts.map(a=>row('<img class="post" alt="" src="'+esc(a.thumb)+'">','<div><h3>'+esc(a.name)+'</h3><p>'+(a.pending?'Awaiting review':'Approved locally')+'</p></div>',fill,btn('review:'+a.id,'Open'),a.pending?btn('approve:'+a.id,'Approve','','primary'):btn('archive:'+a.id,'Unlist'))).join('')+
 '<h2>Optional workshop server</h2><p>Run workshop/start.cmd to browse the separate loopback server.</p>'+
 row('<input class="grow" id="workshopURL" readonly aria-label="Workshop server" value="'+esc(workshopURL)+'">',btn('browse','Browse','Discover','primary'))+
 (loadedGallery&&!gallery.length?'<p>No approved scenes yet.</p>':'')+
 gallery.map((a,i)=>row('<h3>'+esc(a.name)+'</h3>',fill,'<small>'+Math.ceil(a.bytes/1024)+' KB</small>',btn('download:'+i,'Import'))).join('')
}
async function workshopTask(k){
 if(k==='browse'){
 const target=new URL($('#workshopURL').value.trim())
 if((target.origin!=='http://127.0.0.1:43822')||target.username||target.password||target.search||target.hash)throw Error('This build uses the local workshop only.')
 const base=target.href.replace(/\/$/,'')
 const res=await fetch(base+'/scenes',{redirect:'error',credentials:'omit',signal:AbortSignal.timeout(10000)})
 if(!res.ok)throw Error('Workshop unavailable')
 const items=await res.json()
 if(!Array.isArray(items))throw Error('Invalid workshop catalog')
 gallery=items.filter(a=>typeof a.name==='string'&&/^[a-f0-9-]{36}$/.test(a.id)&&a.bytes<=33554432).slice(0,250)
 loadedGallery=true;localStorage.workshopURL=workshopURL=base
 if(page==='Discover')draw()
 }else if(k==='submit'){
 const body=await pack()
 if(body.size>33554432)throw Error('This scene exceeds the workshop’s 32 MiB limit.')
 if(!confirm('Send “'+state.name+'” and its embedded media to '+workshopURL+' for local moderator review? Only submit assets you may share.'))return
 const res=await fetch(workshopURL+'/scenes',{method:'POST',body,headers:{'X-Aura':'submit','Content-Type':'application/octet-stream'},credentials:'omit',redirect:'error'})
 if(res.status!==202)throw Error('Submission failed ('+res.status+')')
 toast('Sent for moderator review')
 }else{
 const a=gallery[+k.split(':')[1]]
 const res=await fetch(workshopURL+'/scenes/'+a.id,{credentials:'omit',redirect:'error'})
 if(!res.ok||Number(res.headers.get('Content-Length'))!==a.bytes)throw Error('Size mismatch or missing scene')
 const blob=await res.blob()
 if(blob.size!==a.bytes)throw Error('Download incomplete')
 await navigate('Studio',await unpack(blob));toast('Previewing workshop scene. Save to keep it.')
 }
}
function discover(){
 return workshopPanel()+'<p>Local collection · Choose a scene to customize it.</p><div class="grid discover">'+catalog.map((a,i)=>'<button class="tile" data-act="demo:'+i+'"><div class="art" style="'+E.bg(a.bg)+';filter:hue-rotate('+a.hue+'deg)"></div><span>'+esc(a.name)+'</span></button>').join('')+'</div><h2>Share scenes</h2><p>Import a local Aura package, or export a scene from the Library.</p>'+row(btn('package','Import .aura','Plus'))
}
function libraryTools(){
 return '<div class="filters"><select id="filter">'+options(['All','3D','Video','Image'],filter)+'</select><select id="folder">'+options(['Collections',...new Set(saved.map(a=>a.collection).filter(Boolean))],folder||'Collections')+'</select><select id="sort">'+options(['Recent','A–Z'],sorting)+'</select><input id="cols" aria-label="Grid columns" type="range" min="2" max="5" value="'+columns+'"></div>'
}
async function pack(){
 let parts=[],manifest={scene:structuredClone(state),files:[]}
 const a=manifest.scene
 a.name=(a.name.trim()||'Untitled scene').slice(0,80)
 a.widgets=a.widgets.filter(w=>w.type!=='Launcher')
 for(const k of ['id','thumb','city','weatherText','note','sourceLayer'])delete a[k]
 for(const k of ['model','bg','layer']){
 if(typeof a[k]!=='string'||['fox','pip'].includes(a[k]))continue
 const f=await E.asset(a[k]);parts.push(f);manifest.files.push({k,size:f.size,type:f.type})
 }
 validatePackage(a,manifest.files,parts.reduce((n,f)=>n+f.size,0))
 const header=new TextEncoder().encode(JSON.stringify(manifest))
 if(header.length>200000)throw Error('The scene metadata exceeds 200 KB.')
 return new Blob(['AURA2',new Uint32Array([header.length]),header,...parts])
}
async function unpack(file){
 if(await file.slice(0,5).text()!=='AURA2')throw Error('Not an Aura 2 package')
 let len=new DataView(await file.slice(5,9).arrayBuffer()).getUint32(0,true)
 if(len>200000||9+len>file.size)throw Error('Invalid scene metadata')
 const {scene:a,files}=JSON.parse(await file.slice(9,9+len).text())
 validatePackage(a,files,file.size-9-len)
 const out={...preset('Imported scene',0),...defaults,bgName:'',modelName:'',video:false}
 for(const k of Object.keys(out)){
 const val=a[k]
 if(typeof out[k]===typeof val&&['string','boolean','number'].includes(typeof val)){
 if(typeof val==='number'&&(!Number.isFinite(val)||Math.abs(val)>10000))throw Error('Invalid number')
 out[k]=val
 }
 }
 out.city='';out.weatherText='';out.note='';out.volume=0;out.reactive=false
 out.widgets=(a.widgets||[]).filter(w=>widgetKinds.includes(w.type)&&!['Music','Visualizer','Weather','Launcher'].includes(w.type)).slice(0,8).map(w=>({type:w.type,x:+w.x,y:+w.y,size:+w.size,opacity:+w.opacity}))
 out.keys=(a.keys||[]).slice(0,300).map(v=>Object.fromEntries(['at',...fields].map(k=>[k,Number(v[k])||0])))
 if(![out.keyColor,out.paint,out.hairColor,out.clothColor].every(c=>/^#[0-9a-f]{6}$/i.test(c))||out.volume<0||out.volume>100)throw Error('Invalid color')
 if(!/^#[0-9a-f]{6}$/i.test(out.ink)||!/^#[0-9a-f]{6}$/i.test(out.tint)||out.density>150||out.duration<1||out.speed<.25||out.speed>3)throw Error('Invalid scene settings')
 if(['fox','pip'].includes(a.model))out.model=a.model
 let offset=9+len
 for(const {k,size,type} of files){
 if(!['model','bg','layer'].includes(k)||!Number.isSafeInteger(size)||size<0||offset+size>file.size)throw Error('Invalid asset')
 const id=crypto.randomUUID()
 await E.asset(id,file.slice(offset,offset+size,type));out[k]=id;offset+=size
 }
 return out
}
function packagePicker(){
 const input=document.createElement('input');input.type='file';input.accept='.aura'
 input.onchange=async()=>{if(input.files[0])await navigate('Studio',await unpack(input.files[0]))}
 input.click()
}
function filterList(){
 let out=[...saved,...originals].filter(a=>(!favorites||fav.includes(key(a)))&&a.name.toLowerCase().includes(search.toLowerCase()))
 if(page==='Library'){
 out=out.filter(a=>(!folder||a.collection===folder)&&(filter==='All'||(a.model?'3D':a.video?'Video':'Image')===filter))
 if(sorting==='A–Z')out.sort((a,b)=>a.name.localeCompare(b.name))
 }
 return out
}
function showMenu(pageName){
 return '<div class="nav">'+logo+['Home','Library','Discover','Widgets','Studio','Themes','Favorites','Settings'].map(k=>btn(k,k==='Studio'?'Create':k,k,(k===(favorites?'Favorites':pageName))?'on':'')).join('')+fill+(status!=='off'&&!plasma?btn('stop','Stop live','Stop'):'')+'</div>'
}
function content(){
 switch(page){
 case 'Home':return home()
 case 'Settings':return settings()
 case 'Discover':return discover()
 case 'Themes':return '<p>Saved themes include the background, model, effects and widget layout.</p>'+row(btn('Studio','Create theme','Plus','primary'),btn('package','Import .aura'))+tiles(saved,'theme')
 default:return library()
 }
}
let allScreens=false,batch=null
function applyEverywhere(){
 if(!ready)return toast('Load a valid scene first.')
 if(batch||status==='loading'||bootSelect||queue.length)return toast('Please wait for the current wallpaper.')
 batch={scene:JSON.stringify(state),index:0,count:displays.length,failed:[]}
 allScreens=false
 draw()
 applyNextScreen()
}
function applyNextScreen(){
 const {index,count,scene}=batch
 if(index===count){
 const failed=batch.failed
 batch=null
 toast(failed.length?'Could not apply to display '+failed.join(', '):'Wallpaper applied to all '+count+' screens')
 draw()
 return
 }
 try{localStorage['pending'+index]=scene}
 catch{finishScreen(index,false);return}
 toast('Applying wallpaper to display '+(index+1)+' of '+count+'…')
 send((useNative(JSON.parse(scene),index,true)?'native-':'')+'apply-screen '+index)
}
function finishScreen(i,ok){
 if(!batch||batch.index!==i)return
 try{
 if(ok){
 localStorage['live'+i]=batch.scene
 localStorage['stopped'+i]='no'
 localStorage['rotate'+i]='no'
 if(!i)localStorage.applied=batch.scene
 if(i===monitor){applied=JSON.parse(batch.scene);status='active';playing=true}
 }
 }catch{ok=false}
 delete localStorage['pending'+i]
 if(!ok)batch.failed.push(i+1)
 batch.index++
 applyNextScreen()
}
async function applyScene(a){
 if(status==='loading')return toast('Applying…')
 status='loading';localStorage['pending'+monitor]=JSON.stringify(a);send(useNative(a,monitor)?'native-apply':'apply')
 toast('Applying to '+liveLabel()+'…')
}

const names=['Midnight Bloom','Neon District','Verdant Mist','Ember Dunes']
const preset=(name,i)=>({name,bg:i,fx:['Petals','Rain','Fireflies','None'][i],density:65,bright:100,blur:0,speed:1,clip:0,loop:true,follow:false,motion:'Still',light:100,x:0,y:0,pitch:0,yaw:0,scale:100,fps:30})
const fox={...preset('Forest Scout',2),model:'fox',modelName:'Fox.glb',yaw:-53,follow:true,scale:115,y:6}
const catalog=['Violet Hour','City Storm','Morning Fog','Desert Drift','Moonlit Snow','Electric Rain','Woodland Clock','Sandstorm'].map((name,i)=>({...preset(name,i%4),hue:[32,0,8,5,-28,35,0,15][i],fx:['Petals','Storm','Fog','Fireflies','Snow','Rain','Fireflies','Fog'][i],widgets:i===6?[{type:'Clock',x:50,y:30,size:180,opacity:100}]:[],parallax:true}))
const pip={...preset('Pip · Night Shift',1),model:'pip',modelName:'Pip.vrm',motion:'Float',wind:15,fx:'Rain',glow:5,tint:'#a9eaff'}
let originals=[...names.map(preset),fox,pip]
if(test) localStorage.clear()
let saved=JSON.parse(localStorage.saved||'[]'),applied=plasma?savedFor():JSON.parse(localStorage.applied||'null')
let state=applied||originals[0],page='Home',panel='Animation',status='off',playing=true,ready=false,version=0,toastTimer,search='',favorites=false
const esc=v=>String(v).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
function toast(text){let a=$('aside');a.hidden=false;a.textContent=text;clearTimeout(toastTimer);toastTimer=setTimeout(()=>a.hidden=true,3800)}
function error(e){let m=e.message||String(e);toast(m);if(wall||test)send('fail '+m)}
window.onunhandledrejection=e=>error(e.reason)
window.onerror=m=>error(m)
const paths={...extraPaths,
 Home:'M3 10L12 3 21 10V21H15V14H9V21H3Z',
 Library:'M3 4H21V20H3ZM3 16L9 10 14 15 17 12 21 16M16 8h1',
 Studio:'M12 2Q13 11 22 12Q13 13 12 22Q11 13 2 12Q11 11 12 2Z',
 Favorites:'M12 21L3 12C-2 4 8 1 12 7C16 1 26 4 21 12Z',
 Model:'M12 2L22 7V17L12 22 2 17V7ZM2 7L12 12 22 7M12 12V22',
 Animation:'M6 3V21L21 12Z',Background:'M3 4H21V20H3ZM3 16L9 10 14 15 17 12 21 16M16 8h1',
 Effects:'M4 13C0 7 8 6 8 6C12-1 20 4 19 8C24 9 22 15 19 15H6M8 18L7 21M13 18L12 21M18 18L17 21',
 Clock:'M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12M12 6V12L16 14',
 Display:'M2 4H22V17H2ZM12 17V21M7 21H17',
 Plus:'M12 4V20M4 12H20',Pause:'M8 5V19M16 5V19',Stop:'M5 5H19V19H5Z',
 Back:'M20 12H4L11 5M4 12L11 19',Save:'M4 3H17L21 7V21H3V3ZM8 3V9H16V3M8 21V14H16V21'}
const icon=k=>'<svg viewBox="0 0 24 24"><path d="'+paths[k]+'"/></svg>'
const btn=(id,label,ic='',cls='')=>'<button data-act="'+id+'" class="'+cls+'">'+(ic?icon(ic):'')+esc(label)+'</button>'
const row=(...c)=>'<div class="row">'+c.join('')+'</div>'
const fill='<div class="grow"></div>'
const logo='<div class="logo"><i class="ring"></i>AURA</div>'
const tiles=(list,prefix,selected)=>'<div class="grid">'+list.map((a,i)=>'<button class="tile '+(selected&&key(a)===key(selected)?'selected':'')+'" data-act="'+prefix+i+'"><div class="art" style="'+(a.thumb?'background-image:url('+a.thumb+')':typeof a.bg==='number'?E.bg(a.bg):'')+'"></div><span>'+esc(a.name)+'</span></button>').join('')+'</div>'
const slider=(k,label,min,max,step=1,unit='')=>'<label>'+label+'<output>'+state[k]+unit+'</output><input type="range" data-key="'+k+'" data-unit="'+unit+'" min="'+min+'" max="'+max+'" step="'+step+'" value="'+state[k]+'"></label>'
const select=(k,label,items,numeric=false)=>'<label>'+label+'<select data-key="'+k+'">'+items.map((a,i)=>'<option value="'+esc(numeric?i:a)+'" '+(state[k]===(numeric?i:a)?'selected':'')+'>'+esc(a)+'</option>').join('')+'</select></label>'
const check=(k,label)=>'<label><input type="checkbox" data-key="'+k+'" '+(state[k]?'checked':'')+'> '+label+'</label>'
const speed=()=>slider('speed','Speed',.25,3,.05,'×')
const modelButton=()=>btn('model','Import model','Plus','wide')
const media=()=>btn('media','Import image / video','Plus','wide')
const apply=()=>row(displays.length>1?monitorMenu(true):'',btn('apply',allScreens?'Apply to all':'Apply wallpaper','Display','primary'))
let list=[],fav=JSON.parse(localStorage.fav||'[]')
let displaySleeping=false,smartSleeping=false
function playbackLabel(){
 if(detectedGame&&activeMode()!=='play')return 'Gaming mode · '+detectedGame+' · Paused'
 if(gaming)return 'Paused by Gaming mode'
 if(status==='off')return 'Preview'
 if(status==='paused')return 'Paused on '+liveLabel()
 if(smartSleeping)return liveLabel()+' paused by smart idle'
 if(displaySleeping)return liveLabel()+' paused for fullscreen app'
 return 'Playing on '+liveLabel()
}
function refreshPlaybackLabel(){
 const label=$('#playbackLabel')
 if(label)label.textContent=playbackLabel()
}
const key=a=>a.id||a.name
function controls(){
 const live=status!=='off'
 return live?row(btn('toggle',status==='paused'?'Resume':'Pause',status==='paused'?'Animation':'Pause'),plasma?'':btn('stop','Stop','Stop')):''
}
function home(){
 return '<div class="hero mount"><article><h1>'+esc(state.name)+'</h1><p id="playbackLabel">'+playbackLabel()+'</p>'+row(btn('edit','Customize','Studio',status==='off'?'':'primary'),status==='off'?apply():row(controls(),displays.length>1?btn('applyAll','Apply to all screens','Display'):''))+'</article></div>'+
 row('<h2>'+(saved.length?'Your library':'Featured wallpapers')+'</h2>',fill,btn('Library','See all  ›','','flat'))+
 tiles(list.slice(0,4),'item')+
 '<h2>Desktop overview</h2>'+row('<div class="widget">'+icon('Clock')+'<div id="clock"></div></div>','<div class="widget">'+icon('Display')+'<div><h3>'+liveLabel()+'</h3><p>'+esc(displays[monitor])+'</p></div></div>','<button class="widget" data-act="Studio">'+icon('Model')+'<div><h3>Aura Studio</h3><p>Create a 3D scene</p></div></button>')
}
function library(){
 return '<div class="split"><div class="grow scroll">'+row(btn('Library','All wallpapers','',!favorites?'primary':''),btn('Favorites','Favorites','Favorites',favorites?'primary':''),fill,btn('media','Import','Plus'))+
 libraryTools()+'<div id="results" style="--columns:'+columns+'">'+tiles(list,'item',state)+'</div></div><div class="panel"><div class="preview mount"></div>'+row('<h2 style="overflow-wrap:anywhere">'+esc(state.name)+'</h2>',fill,btn('fav','','Favorites',fav.includes(key(state))?'on':''))+
 '<p>'+(state.model?'3D scene':state.video?'Video':'Animated scene')+' · '+liveLabel()+'</p><br>'+apply()+'<br><br>'+btn('edit','Customize','Studio')+'<hr><h3>Playback</h3>'+speed()+select('fps','Frame rate',[24,30,60])+ '<hr>'+btn('export','Export .aura','Save')+'<br><br>'+btn('submitLocal','Submit locally','Discover')+(loadedGallery?'<br><br>'+btn('submit','Send to local server'):'')+(state.id?'<br><br>'+btn('copy','Save a copy')+'<hr>'+btn('delete','Remove from library'):'')+'</div></div>'
}
function props(){
 const has=state.model
 const settings={
 Physics:'<p>Simulated attachments for upright models. VRM head and neck bones anchor the mesh.</p>'+select('fabric','Attachment',['Off','Cape','Hair','Both'])+slider('fabricSize','Length and width',40,160,1,'%')+slider('mountY','Attachment height',-100,100)+slider('wind','Wind',0,100)+slider('damping','Damping',1,24,1,'%')+color('clothColor','Cape')+color('hairColor','Hair')+check('physics','VRM spring bones'),
 Timeline:timeline(),
 Layers:'<p>Add a transparent image or remove a solid background by color.</p><br>'+btn('addLayer','Add image','Plus')+(state.layer?'<br><br>'+(state.sourceLayer?btn('undoMask','Restore original'):btn('mask','AI cutout','Studio','primary'))+check('front','In front of model')+color('keyColor','Remove color')+slider('tolerance','Color tolerance',0,250)+slider('lsize','Scale',5,250,1,'%')+slider('lx','Horizontal',-100,100)+slider('ly','Vertical',-100,100)+slider('lopacity','Opacity',0,100,1,'%')+btn('removeLayer','Remove image'):''),

 Widgets:widgetControls(),
 Audio:'<p>Use local playback levels to animate the scene. No microphone or recording.</p>'+check('reactive','React to system audio')+'<br><meter id="peak" max="1" value="0"></meter><hr>'+(state.video?slider('volume','Video volume',0,100,1,'%'):'<p>Import a video for a soundtrack.</p>'),
 Camera:select('shading','Shading',['Studio','Classic'])+slider('outline','Ink outline',0,3,1,' px')+slider('zoom','Zoom',50,220,1,'%')+slider('pan','Camera pan',-80,80)+check('parallax','Mouse parallax')+slider('sun','Light angle',-180,180,1,'°')+color('tint','Key light')+check('matchLight','Match background light')+slider('matchStrength','Match strength',0,100,1,'%')+slider('shadow','Contact shadow',0,100,1,'%')+slider('glow','Outline glow',0,30)+check('dayNight','Local day / night cycle'),
 Animation:has? (E.clips().length?select('clip','Embedded clip',[...E.clips(),'No clip'],true)+check('loop','Loop animation'):'<p>No embedded animation. Choose a motion preset.</p>')+select('motion','Motion preset',['Still','Float','Spin','Sway','Pulse','Bounce'])+speed()+check('follow','Follow cursor')+(E.isAvatar()?'<hr><h3>Avatar</h3>'+check('tracking','Head and eye tracking')+check('blink','Auto blink')+select('expression','Expression',['neutral','happy','sad','angry','surprised','relaxed'])+check('physics','Spring bones')+slider('wind','Wind',0,100):'')+'<hr>'+btn('restart','Restart clip','Animation'):'<p>Add a model to animate it.</p><br>'+modelButton()+'<br><br>'+btn('fox','Use demo fox'),
 Model:(has?'<p>'+esc(state.modelName)+'</p>'+slider('scale','Scale',5,300,1,'%')+slider('x','Horizontal',-100,100)+slider('y','Vertical',-65,65)+slider('yaw','Rotation',-180,180,1,'°')+slider('pitch','Tilt',-180,180,1,'°')+slider('light','Lighting',0,200,1,'%')+color('paint','Material tint')+check('surface','Override surface')+slider('rough','Roughness',0,100)+slider('metal','Metallic',0,100)+btn('remove','Remove model')+'<hr>':'')+modelButton()+'<br><br>'+btn('fox','Use demo fox')+'<br><br>'+btn('pip','Use Pip avatar'),
 Background:'<label>Collection<input id="collection" maxlength="36" placeholder="Optional name" value="'+esc(state.collection)+'"></label><br><p>'+esc(state.bgName||names[state.bg])+'</p><br>'+media()+(typeof state.bg==='string'&&!state.video?'<br><br>'+btn('lift','Lift subject','Studio'):'')+select('fit','Image / video fit',['cover','contain','fill'])+slider('saturation','Saturation',0,200,1,'%')+slider('hue','Hue',-180,180)+slider('bright','Brightness',0,180,1,'%')+slider('blur','Blur',0,20,1,' px')+speed(),
 Effects:select('fx','Atmosphere',['None','Rain','Petals','Snow','Fireflies','Fog','Storm'])+slider('wind','Wind',0,100)+check('autoPause','Pause in fullscreen apps')+slider('density','Particles',0,150)+speed()+select('fps','Frame rate',[24,30,60])
 }
 return '<h2>'+panel+'</h2><hr>'+settings[panel]
}
function studio(){
 return '<div class="studio">'+row(btn('Home','','Back','flat'),logo,'<input aria-label="Scene name" style="width:25%" maxlength="55" id="title" value="'+esc(state.name)+'">',fill,btn('full','Preview'),btn('save','Save','Save'),apply())+
 '<div class="split"><div class="nav panel"><h2>Scene</h2>'+panels.map(k=>btn(k,k,k,k===panel?'on':'')).join('')+fill+btn('new','New scene','Plus')+modelButton()+'</div>'+
 '<div class="center"><div class="frame mount"></div>'+row(btn('play',playing?'Pause':'Play',playing?'Pause':'Animation'),'<small>Drag to move · Scroll to resize</small>',fill,btn('reset','Reset position'))+
 '<div><div class="tools"><h3>Backgrounds</h3>'+fill+btn('media','Import','Plus')+'</div>'+tiles(originals.slice(0,4),'bg',originals[state.bg])+'</div></div>'+
 '<div class="panel" id="props">'+props()+'</div></div></div>'
}
function clock(){
 if($('#clock'))$('#clock').innerHTML='<h2>'+new Date().toLocaleTimeString([],{hour:'2-digit',minute:'2-digit'})+'</h2><p>'+new Date().toLocaleDateString([],{weekday:'short',month:'short',day:'numeric'})+'</p>'
}
if(!wall)setInterval(()=>{if(!blocked)clock()},10000)
function lightingControls(){
 for(const [key,active] of [['outline',state.shading==='Studio'],['matchStrength',state.matchLight]]){
 const input=$('[data-key="'+key+'"]')
 if(input){input.disabled=!active;input.parentElement.style.opacity=active?'1':'.55'}
 }
}
function draw(){
 if(wall)return
 clearInterval(dashboardTimer)
 if(page!=='Settings')lastDashboard=null
 if(!plasma&&page==='Settings'){
 const sampleDashboard=()=>{if((test||!document.hidden)&&page==='Settings')send('dashboard')}
 sampleDashboard()
 dashboardTimer=setInterval(sampleDashboard,2000)
 }
 list=filterList();theme()
 const fullscreen=document.body.classList.contains('full')
 if(!fullscreen)document.body.append(stage)
 main.innerHTML=page==='Studio'?studio():showMenu(page)+'<section><div class="header"><h1>'+ (page==='Home'?('Good '+(new Date().getHours()<12?'morning':new Date().getHours()<18?'afternoon':'evening')):favorites?'Favorites':page)+'</h1><input id="search" placeholder="Search wallpapers" value="'+esc(search)+'"></div>'+content()+'</section>'
 if(page==='Settings'&&lastDashboard)showDashboard(lastDashboard)
 if(page==='Studio'&&panel==='Camera')lightingControls()
 const mount=$('.mount')
 if(!fullscreen)mount?.prepend(stage)
 clock()
 const hide=!mount&&!fullscreen
 if(hide!==hiddenPage){
 hiddenPage=hide;send(hide?'preview off':'preview on')
 E.suspend(blocked||hide)
 }
 if(state.video&&ready)E.pause(!playing)
 if($('#results')&&!list.length)$('#results').innerHTML='<br><p>No wallpapers here yet.</p>'
}
async function openScene(a){
 let v=++version;ready=false;state=structuredClone({...defaults,...a});at=0;widgetIndex=0;playing=true;draw();features();weather();rotate()
 try{await E.load(state);if(v!==version)return;ready=true;draw();if(wall)send('loaded')}
 catch(e){if(v===version)error(e)}
}
function navigate(to,a){
 allScreens=false
 page=to==='Favorites'?'Library':to;favorites=to==='Favorites';search=''
 if(to==='Home'&&status==='paused')playing=false;panel=a.model?'Animation':'Background'
 return openScene(a).then(()=>{if(page==='Home'&&status==='paused'){playing=false;E.pause(true)}})
}
function thumb(){
 const c=document.createElement('canvas');c.width=360;c.height=202
 let ctx=c.getContext('2d')
 if(typeof state.bg==='number'){
 let im=$('#atlas')
 if(im?.naturalWidth)ctx.drawImage(im,state.bg%2*im.width/2,Math.floor(state.bg/2)*im.height/2,im.width/2,im.height/2,0,0,360,202)
 }else if(state.video)ctx.drawImage($('video'),0,0,360,202)
 else if(E.backgroundPhoto())ctx.drawImage(E.backgroundPhoto(),0,0,360,202)
 function layerThumb(){
 if(!state.layer)return
 ctx.save();ctx.globalAlpha=state.lopacity/100
 const l=$('#cutout'),f=Math.min(360/l.width,202/l.height)*state.lsize/100
 ctx.drawImage(l,180+3.6*state.lx-f*l.width/2,101+2.02*state.ly-f*l.height/2,f*l.width,f*l.height)
 ctx.restore()
 }
 if(!state.front)layerThumb()
 if(state.model)ctx.drawImage($('#gl'),0,0,360,202)
 if(state.front)layerThumb()
 ctx.drawImage($('#fx'),0,0,360,202)
 return c.toDataURL('image/jpeg',.79)
}
const atlas=new Image();atlas.id='atlas';atlas.hidden=true;atlas.src='skies.png';document.body.append(atlas)
async function save(){
 if(!ready)return toast('Wait for a valid scene to finish loading.')
 const entry=structuredClone(state)
 entry.name=(entry.name.trim()||'Untitled scene').slice(0,80)
 entry.id ||= crypto.randomUUID()
 entry.thumb=thumb()
 const next=[entry,...saved.filter(a=>a.id!==entry.id)]
 localStorage.saved=JSON.stringify(next)
 saved=next
 Object.assign(state,{id:entry.id,thumb:entry.thumb,name:entry.name})
 draw();toast('Saved to Library')
}
let masking=false
async function matte(){
 if(masking)return
 const original=state,src=state.layer
 if(!src)return toast('Add an image layer first.')
 masking=true;toast('Finding the subject locally…')
 try{
 const {isolate}=await import('./matte.js')
 const b=await isolate(await E.asset(src))
 if(state!==original)return
 const id=crypto.randomUUID();await E.asset(id,b)
 await openScene({...state,sourceLayer:src,layer:id,tolerance:0})
 toast('Background removed. Restore original to undo.')
 }finally{masking=false}
}
function pick(model,dropped=null,layer=false){
 let input=document.createElement('input');input.type='file';input.accept=model?'.glb,.gltf,.vrm,.obj,.fbx':'.gif,.png,.jpg,.jpeg,.webp,.mp4,.webm'
 if(layer)input.accept='.png,.webp,.jpg,.jpeg'
 input.onchange=async()=>{
 let file=dropped||input.files[0];if(!file)return
 const id=crypto.randomUUID()
 let video=/\.(mp4|webm)$/i.test(file.name)
 if(!model&&!video)await createImageBitmap(file).then(i=>i.close())
 await E.asset(id,file)
 if(layer)return openScene({...state,sourceLayer:null,layer:id})
 const base=page==='Studio'?{...state}:preset(file.name.replace(/\.[^.]*$/,''),0)
 if(page!=='Studio')base.fx='None'
 if(model)Object.assign(base,{model:id,modelName:file.name,clip:0,yaw:0,pitch:0,x:0,y:0,scale:100,motion:'Still'})
 else Object.assign(base,{bg:id,bgName:file.name,video})
 panel=model?'Animation':'Background';page='Studio';await openScene(base)
 }
 if(dropped)return input.onchange()
 input.click()
}
document.ondragover=e=>e.preventDefault()
document.ondrop=async e=>{
 e.preventDefault()
 const f=e.dataTransfer.files[0];if(!f||wall)return
 if(/\.aura$/i.test(f.name))return navigate('Studio',await unpack(f))
 if(!/\.(glb|gltf|vrm|fbx|obj|webp|png|jpe?g|mp4|webm|gif)$/i.test(f.name))return toast('Unsupported file')
 return pick(/\.(glb|gltf|vrm|obj|fbx)$/i.test(f.name),f)
}
async function act(k){
 if(k==='saveGame'||/^(editGame|removeGame)\d+$/.test(k))return editGame(k)
 if(batch&&['apply','applyAll','rotate','noRotate','stop','toggle'].includes(k))return toast('Applying wallpaper…')
 if(k==='submitLocal')return submitLocal()
 if(/^(review|approve|archive):/.test(k))return localAction(k)
 if(k==='submit'||k==='browse'||k.startsWith('download:'))return workshopTask(k)
 if(k.startsWith('item')){
 const choice=list[+k.slice(4)]
 if(!choice)return
 page='Library'
 return openScene(choice)
 }
 if(k.startsWith('bg')){panel='Background';return openScene({...state,bg:+k.slice(2),bgName:null,video:false})}
 if(k.startsWith('demo:'))return navigate('Studio',catalog[+k.slice(5)])
 if(k.startsWith('theme'))return navigate('Studio',saved[+k.slice(5)])
 if(k.startsWith('add:')){
 const type=k.slice(4)
 widgetIndex=state.widgets.findIndex(a=>a.type===type)
 if(widgetIndex<0){
 widgetIndex=state.widgets.length
 state.widgets.push({type,x:20+Math.floor(widgetIndex/3)*30,y:18+widgetIndex%3*32,size:100,opacity:95})
 }
 features();return draw()
 }
 if(k.startsWith('cut:')){state.keys.splice(+k.slice(4),1);return draw()}
 if(k.startsWith('seek:')){scrub(state.keys[+k.slice(5)].at);return draw()}
 if(k==='Widgets'&&page!=='Studio'){page='Studio';panel='Widgets';return draw()}
 if(panels.includes(k)){panel=k;return draw()}
 switch(k){
 case 'Discover':case 'Settings':case 'Themes':page=k;favorites=false;return draw()
 case 'lift':{
 if(state.layer&&!confirm('Replace your current overlay with the image subject?'))return
 const original=state
 toast('Extracting subject on this PC…')
 const {isolate}=await import('./matte.js')
 const cut=await isolate(await E.asset(state.bg));if(state!==original)return
 const id=crypto.randomUUID();await E.asset(id,cut)
 panel='Layers';return openScene({...state,layer:id,sourceLayer:null,tolerance:0,bg:0,bgName:'Midnight Bloom',lx:0,ly:0,lsize:100})
 }
 case 'mask':return matte()
 case 'undoMask':return openScene({...state,layer:state.sourceLayer,sourceLayer:null})
 case 'spotifyOn':{
 const id=$('#client').value.trim()
 if(!/^[a-zA-Z0-9]{32}$/.test(id))return toast('Enter a 32-character public client ID.')
 localStorage.client=id;spotifyStatus='Waiting for browser approval…';send('spotify '+id);return draw()
 }
 case 'spotifyOff':return send('spotify disconnect')
 case 'dockPick':return send('dock-pick')
 case 'clearPlayback':await E.clearVideoCache();return toast('Video cache cleared')
 case 'diagnoseStartup':return send('startup diagnose')
 case 'checkRelease':return send('update check')
 case 'accessRelease':return send('update access')
 case 'resetRelease':if(confirm('Disable automatic updates and switch back to your original copy on next launch?'))send('update reset');return
 case 'addLayer':return pick(false,null,true)
 case 'removeLayer':delete state.sourceLayer;delete state.layer;return openScene(state)
 case 'dropWidget':state.widgets.splice(widgetIndex,1);widgetIndex=0;features();return draw()
 case 'forecast':state.city=$('#city').value.trim();return weather()
 case 'prev':case 'next':case 'toggleMedia':return send('player '+(k==='toggleMedia'?'toggle':k))
 case 'package':return packagePicker()
 case 'export':{
 const a=document.createElement('a');a.href=URL.createObjectURL(await pack());a.download=state.name+'.aura';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),30000);return
 }
 case 'copy':delete state.id;state.name+=' copy';return save()
 case 'keyframe':{
 if(playing)scrub(E.time()/state.duration%1)
 if(state.keys.length>=300&&!state.keys.some(a=>Math.abs(at-a.at)<=.001))return toast('This timeline already has 300 keyframes.')
 state.keys=state.keys.filter(a=>Math.abs(at-a.at)>.001)
 state.keys.push({at,...Object.fromEntries(fields.map(k=>[k,state[k]]))})
 state.keys.sort((a,b)=>a.at-b.at);return draw()
 }
 case 'replay':scrub(0);playing=true;E.seek(null);E.pause(false);return draw()
 case 'rotate':{
 const ids=playlist()
 if(ids.length<2)return toast('Select at least two scenes')
 localStorage['minutes'+monitor]=Math.min(1440,Math.max(1,+$('#minutes').value||15))
 localStorage['rotate'+monitor]='yes'
 return applyScene([...saved,...originals].find(a=>key(a)===ids[0]))
 }
 case 'noRotate':localStorage['rotate'+monitor]='no';return toast('Rotation stopped')
 case 'Home':return navigate(k,applied||originals[0])
 case 'Favorites':case 'Library':filter='All';folder='';return navigate(k,(k==='Favorites'?[...saved,...originals].find(a=>fav.includes(key(a))):saved[0])||originals[0])
 case 'Studio':return navigate(k,fox)
 case 'edit':return navigate('Studio',state)
 case 'new':return navigate('Studio',preset('Untitled scene',0))
 case 'media':return pick(false)
 case 'model':return pick(true)
 case 'pip':panel='Animation';return openScene({...state,model:'pip',modelName:'Pip.vrm',scale:100,yaw:0,follow:false,motion:'Float',clip:0})
 case 'fox':panel='Animation';return openScene({...state,model:'fox',modelName:'Fox.glb',clip:0,yaw:-53,scale:115})
 case 'remove':return openScene({...state,model:null})
 case 'reset':Object.assign(state,{x:0,y:0,pitch:0,yaw:0,scale:100});return draw()
 case 'play':
 if(playing)scrub(E.time()/state.duration%1)
 else{playing=true;E.seek(null);E.pause(false)}
 return draw()
 case 'restart':at=0;E.seek(0);E.seek(null);E.playClip();playing=true;E.pause(false);return draw()
 case 'save':return save()
 case 'full':document.body.append(stage);document.body.classList.add('full');if(state.video)E.pause(!playing);return toast('Click or press Esc to return')
 case 'fav':{let id=key(state);fav=fav.includes(id)?fav.filter(a=>a!==id):[...fav,id];localStorage.fav=JSON.stringify(fav);return draw()}
 case 'delete':if(confirm('Remove this saved scene from your library?')){saved=saved.filter(a=>a.id!==state.id);localStorage.saved=JSON.stringify(saved);return act('Library')}break
 case 'applyAll':return applyEverywhere()
 case 'apply':if(allScreens)return applyEverywhere();if(!ready)return toast('Load a valid scene first.');localStorage['rotate'+monitor]='no';return applyScene(state)
 case 'stop':localStorage['stopped'+monitor]='yes';send(k);break
 case 'toggle':send(k);break
 }
}
main.onclick=e=>{let k=e.target.closest('button')?.dataset.act;if(k)act(k).catch(error)}
main.onchange=e=>{
 if(e.target.id==='gameRules'){
 localStorage.gameRules=e.target.value.trim()
 configureGames()
 }
}
main.oninput=e=>{
 const a=e.target,k=a.dataset.key
 if(a.id==='monitor'){
 if(batch||status==='loading'){a.value=allScreens?'all':monitor;return toast('Please wait for the current wallpaper.')}
 allScreens=a.value==='all'
 if(allScreens)return draw()
 monitor=+a.value;send('select '+monitor);applied=savedFor();if(page==='Home')return navigate('Home',applied||originals[0]);return draw()}
 if(a.id==='appearance'){localStorage.theme=a.value;return theme()}
 if(a.id==='match'){localStorage.match=a.checked?'yes':'no';return theme()}
 if(a.id==='accent'){localStorage.accent=a.value;return theme()}
 if(['video30','videoScale','videoShare'].includes(a.id)){localStorage[a.id]=a.checked?'on':'off';if(window.auraNative)send('video-settings');return}
 if(['smartIdle','saveMemory','hideDock'].includes(a.id)){localStorage[a.id]=a.checked?'on':'off';sendPerformance();return}
 if(a.id==='automatic'){automatic=a.checked;return send('update '+(automatic?'on':'off'))}
 if(a.id==='gaming')return send(a.checked?'game on':'game off')
 if(a.id==='detectGames'){
 localStorage.detectGames=a.checked?'on':'off'
 configureGames()
 $('#gameStatus').textContent=detectionStatus()
 return
 }
 if(a.id==='scope'){localStorage.scope=a.value;send(a.selectedIndex?'scope covered':'scope all');return}
 if(a.id==='boot')return send('startup '+(a.checked?'yes':'no'))
 if(a.id==='seek'){scrub(+a.value/1000);$('#stamp').textContent=(at*state.duration).toFixed(1)+' s';const b=$('[data-act="play"]');b.innerHTML=icon('Animation')+'Play';return}
 if(a.id==='note'){state.note=a.value;return}
 if(a.id==='collection'){state.collection=a.value;return}
 if(a.dataset.playlist!==undefined){
 let id=key([...saved,...originals][+a.dataset.playlist])
 localStorage['playlist'+monitor]=JSON.stringify(a.checked?[...playlist(),id]:playlist().filter(v=>v!==id));return
 }
 if(a.dataset.widget){state.widgets[widgetIndex][a.dataset.widget]=+a.value;a.previousElementSibling.textContent=a.value+'%';return}
 if(a.id==='filter'){filter=a.value;return draw()}
 if(a.id==='folder'){folder=a.value==='Collections'?'':a.value;return draw()}
 if(a.id==='sort'){sorting=a.value;return draw()}
 if(a.id==='cols'){columns=+a.value;$('#results').style.setProperty('--columns',columns);return}
 if(a.id==='search'){
 const position=a.selectionStart
 search=a.value;page='Library';draw()
 $('#search').focus();$('#search').setSelectionRange(position,position)
 return
 }
 if(a.id==='title'){state.name=a.value;return}
 if(!k)return
 state[k]=a.type==='checkbox'?a.checked:typeof state[k]==='number'?+a.value:a.value
 if(a.type==='range')a.previousElementSibling.textContent=a.value+a.dataset.unit
 if(['reactive','autoPause','follow','parallax','tracking'].includes(k))features()
 if(k==='duration'&&!playing){
 scrub(at)
 $('#stamp').textContent=(at*state.duration).toFixed(1)+' s'
 }
 if(k==='volume'&&state.video){$('video').muted=!state.volume;if(playing&&!blocked&&!hiddenPage)$('video').play().catch(error)}
 if(k==='shading'||k==='matchLight')lightingControls()
 if(k==='clip'||k==='loop')E.playClip()
}
function exitFull(){if(document.body.classList.contains('full')){document.body.classList.remove('full');draw()}}
stage.onclick=exitFull;document.onkeydown=e=>{if(e.key==='Escape')exitFull()}
let drag,widgetDrag
stage.onpointerdown=e=>{
 if(page!=='Studio'||wall)return
 if(e.target.closest('.badge')){
 widgetIndex=state.widgets.findIndex(a=>a.type===e.target.closest('.badge').dataset.type)
 widgetDrag=state.widgets[widgetIndex];stage.setPointerCapture(e.pointerId);return
 }
 if(!state.model)return
 stage.setPointerCapture(e.pointerId);drag=[e.clientX,e.clientY,state.x,state.y]
}
stage.onlostpointercapture=()=>{drag=null;if(widgetDrag){widgetDrag=null;panel='Widgets';draw()}}
stage.onpointermove=e=>{
 let r=stage.getBoundingClientRect()
 E.pointer((e.clientX-r.x)/r.width,(e.clientY-r.y)/r.height)
 if(widgetDrag){
 widgetDrag.x=Math.max(5,Math.min(95,(e.clientX-r.x)/r.width*100))
 widgetDrag.y=Math.max(5,Math.min(95,(e.clientY-r.y)/r.height*100));return
 }
 if(drag){
 state.x=Math.max(-100,Math.min(100,Math.round(drag[2]+(e.clientX-drag[0])*103/r.height)))
 state.y=Math.max(-65,Math.min(65,Math.round(drag[3]+(e.clientY-drag[1])*103/r.height)))
 if(panel==='Model')$('#props').innerHTML=props()
 }
}
stage.onwheel=e=>{if(page==='Studio'&&state.model&&!wall){state.scale=Math.max(5,Math.min(300,state.scale-Math.sign(e.deltaY)*5));if(panel==='Model')$('#props').innerHTML=props()}}
bridge.addEventListener('message',e=>{
 let m=e.data
 if(m.startsWith('dashboard '))return showDashboard(JSON.parse(m.slice(10)))
 if(m.startsWith('startup-report ')){
 startupReport=m.slice('startup-report '.length)
 if($('#startupReport'))$('#startupReport').textContent=startupReport
 return
 }
 if(m.startsWith('startup-state ')){
 const result=m.slice(14)
 if(result.startsWith('error '))return toast('Could not save Windows startup. '+result.slice(6))
 return toast(result==='on'?'Aura will start at sign-in. Change this in Settings → Desktop.':'Start at sign-in turned off.')
 }
 if(m==='video-fallback')return toast('Video optimization unavailable. Playing the original file.')
 if(m==='trim'||m==='retain'){E.memoryBudget(m==='trim');return}
 if(m.startsWith('updates ')){
 automatic=m.startsWith('updates on ')
 updateText=m.slice(automatic?11:12)
 if($('#automatic'))$('#automatic').checked=automatic
 if($('#updateText'))$('#updateText').textContent=updateText
 return
 }
 if(m.startsWith('plasmaError '))return toast(m.slice(12))
 if(m==='suspend'||m==='wake'){suspendScene(m==='suspend');return}
 if(m.startsWith('detected ')){
 detectedGame=m.slice(9)
 if($('#gameStatus'))$('#gameStatus').textContent=detectionStatus()
 refreshPlaybackLabel()
 return
 }
 if(m.startsWith('sleep ')){
 const [,id,value]=m.split(' ')
 if(+id===monitor){displaySleeping=value==='yes';smartSleeping=value==='idle';refreshPlaybackLabel()}
 return
 }
 if(m==='game on'||m==='game off'){
 gaming=m==='game on'
 if($('#gameStatus'))$('#gameStatus').textContent=detectionStatus()
 refreshPlaybackLabel()
 if($('#gaming'))$('#gaming').checked=gaming
 toast(gaming?'Manual pause on':detectedGame&&activeMode()!=='play'?'Still paused for '+detectedGame:'Manual pause off')
 return
 }
 if(test&&m==='test-workshop'){workshopTest=true;return}
 if(m.startsWith('spotify ')){spotifyStatus=m.slice(8);if(page==='Settings')draw();toast('Spotify · '+spotifyStatus);return}
 if(m.startsWith('apps ')){apps=m.slice(5);stats.apps=apps;if($('#dockNames'))$('#dockNames').textContent=apps;return}
 if(m==='widget-tick'||statsMessage(m)){
 if(wall&&blocked)widgets(state,stage.clientWidth,stage.clientHeight,stats.peak,performance.now())
 if($('#peak'))$('#peak').value=stats.peak
 return
 }
 if(m==='stop-all'){
 queue=[];bootSelect=false
 for(const key of Object.keys(localStorage))if(/^live\d+$/.test(key))localStorage['stopped'+key.slice(4)]='yes'
 send('stopped-all');return
 }
 if(m.startsWith('screens ')){
 let [,data,enabled,mode]=m.split(' ')
 displays=data.split(',');boot=enabled==='yes';draw()
 if(mode==='boot'){
 const assignments=displays.map((_,i)=>i).filter(i=>localStorage['live'+i]&&localStorage['stopped'+i]!=='yes')
 if(assignments.length){
 queue=assignments;monitor=queue.shift();bootSelect=true;send('select '+monitor)
 }
 }
 return
 }
 if(wall){
 if(m==='reload')openScene(pending())
 else if(m.startsWith('pointer')){let [,x,y,w,h]=m.split(' ');E.pointer(x/w,y/h)}
 else if(m==='pause'||m==='play')suspendScene(m==='pause')
 }else{
 if(m.startsWith('screen-result ')){
 const [,id,result]=m.split(' ')
 return finishScreen(+id,result==='ok')
 }
 if(batch||!m.startsWith('status '))return
 const [,idx,mode]=m.split(' ')
 if(+idx!==monitor)return
 m=mode
 if(m==='loading')return
 if(bootSelect){bootSelect=false;return applyScene(savedFor())}
 const failed=m==='off'&&status==='loading'
 if(failed)delete localStorage['pending'+monitor]
 const completed=(m==='active'||(plasma&&m==='paused'))&&localStorage['pending'+monitor]
 if(completed){localStorage['stopped'+monitor]='no'
 applied=pending();localStorage['live'+monitor]=JSON.stringify(applied);if(!monitor)localStorage.applied=JSON.stringify(applied);delete localStorage['pending'+monitor]
 toast(plasma?'Wallpaper applied':'Wallpaper applied · Minimize Aura to keep it running')
 if(page==='Home')openScene(applied)
 }
 if((failed||completed)&&queue.length){monitor=queue.shift();bootSelect=true;send('select '+monitor)}
 status=m;if(page==='Home'){playing=m!=='paused';E.pause(!playing)}
 draw()
 }
})
if(wall){document.body.className='wall';await openScene(plasma?savedFor()||originals[0]:pending())}
else{
 sendPerformance()
 send(localStorage.scope==='Pause covered display'?'scope covered':'scope all')
 configureGames()
 // A hidden WebView can defer video.play() until the editor becomes visible.
 if(window.auraQuietStart)suspendScene(true)
 if(window.auraNativeFixture){
 const {testMovie}=await import('./test-video.mjs')
 await E.asset('native-fixture',testMovie())
 window.testApplyNative=speed=>applyScene({...savedFor(),speed})
 localStorage.videoShare='on'
 for(const i of [0,1]){
 localStorage['live'+i]=JSON.stringify({...preset('Native test',3),video:true,bg:'native-fixture',
 widgets:[{type:'Calendar',x:30,y:30,size:100,opacity:100}]})
 localStorage['stopped'+i]='no'
 localStorage['rotate'+i]='no'
 delete localStorage['pending'+i]
 }
 }
 const resume=window.auraResume
 if(resume){
 monitor=resume.monitor
 applied=savedFor()
 }
 window.auraDraft=()=>batch||queue.length||bootSelect||status==='loading'?null:
 ({monitor,state,page,panel,widgetIndex,at,playing,search,folder,favorites,allScreens})
 await navigate(resume?.page||'Home',resume?.state||state)
 if(resume){
 ({panel,widgetIndex,at,playing,search,folder,favorites,allScreens}=resume)
 draw();E.pause(!playing)
 delete window.auraResume
 }
 send('ready')
}
if(test||wall)window.auraFrames=0
if(wall)window.auraFrameCount=E.frameCount
if(window.auraBenchmark)window.auraStyle=(shading,outline)=>{
 Object.assign(state,{shading,outline,matchLight:false})
}
E.start(wall?null:updateTimeline)
async function regressions(wait){
 const failures=[]
 let total=0
 const check=(pass,name)=>{total++;if(!pass)failures.push(name)}
 await navigate('Settings',state)
 if(window.auraBenchmark){
 // Two snapshots are needed for CPU. Allow for slow initial Windows counter discovery.
 for(let i=0;i<100&&!$('#dashboard .usage strong')?.textContent.includes('%');i++)await wait(100)
 check($('#dashboard .usage strong')?.textContent.includes('%')&&$('#dashboard').textContent.includes('MiB'),'live process dashboard '+$('#dashboard')?.innerText)
 }
 $('#profileGame').value='Mindustry.exe';$('#profileMode').value='live'
 await act('saveGame')
 check(readProfiles().mindustry==='live'&&$('.gameEntry'),'save game profile')
 await act('editGame0')
 check($('#profileMode').value==='live'&&$('#profileGame').value==='mindustry','edit game profile')
 await act('removeGame0')
 check(!readProfiles().mindustry&&!$('.gameEntry'),'remove game profile')
 showDashboard({cpu:0.54,graphics:1,decode:null,memory:120,displays:[{id:1,engine:'Rust',state:'Playing',fps:30}]})
 check($('#dashboard').textContent.includes('30.0 FPS')&&$('#dashboard').textContent.includes('0.54%'),'dashboard values')
 check(performancePanel().includes('smartIdle')&&performancePanel().includes('saveMemory')&&updatePanel().includes('checkRelease'),'performance and update settings')
 await act('Studio');await act('Camera')
 input('[data-key="shading"]','Classic')
 check($('[data-key="outline"]').disabled,'Classic disables the ink pass')
 input('[data-key="shading"]','Studio')
 check(!$('[data-key="outline"]').disabled,'Studio enables ink')
 const toggle=$('[data-key="matchLight"]')
 toggle.click();check($('[data-key="matchStrength"]').disabled!==toggle.checked,'background strength control')
 toggle.click()
 await act('Home')
 const initialStatus=status
 status='active';displaySleeping=true;refreshPlaybackLabel()
 check($('#playbackLabel')?.textContent.includes('fullscreen'),'fullscreen pause label')
 smartSleeping=true;check(playbackLabel().includes('smart idle'),'smart idle label');smartSleeping=false
 gaming=true;refreshPlaybackLabel()
 check($('#playbackLabel')?.textContent.includes('Gaming mode'),'gaming pause label')
 detectedGame='Custom Racer';refreshPlaybackLabel()
 check($('#playbackLabel')?.textContent.includes(detectedGame)&&detectionStatus().includes(detectedGame),'automatic game label')
 detectedGame=''
 gaming=false;displaySleeping=false;refreshPlaybackLabel()
 check($('#playbackLabel')?.textContent.startsWith('Playing'),'resume label')
 status=initialStatus;refreshPlaybackLabel()
 function input(selector,value){
 const el=$(selector)
 el.value=value;el.dispatchEvent(new Event('input',{bubbles:true}))
 }
 await act('Library')
 input('#search','Fox')
 input('#search','Neon')
 await act('item0')
 check(search==='Neon'&&list.length===1&&state.name==='Neon District','selection loses search')
 await act('Library');await act('fav');await act('Favorites')
 if(list.length)await act('item0')
 check(favorites,'selection leaves favorites')
 await act('Studio');await act('Timeline')
 input('#seek',500)
 await act('restart');const start=E.time();await wait(320)
 check(E.time()>start,'restart after seek stays frozen')
 await act('Timeline');await act('play')
 check(Math.abs(at-E.time()/state.duration%1)<.01,'pause playhead mismatch')
 await act('Widgets')
 for(const type of widgetKinds)await act('add:'+type)
 check(state.widgets.every(w=>w.x>=0&&w.x<=100&&w.y>=0&&w.y<=100),'widget placed off screen')
 const launcher=state.widgets.find(w=>w.type==='Launcher')
 check(!!launcher&&!!$('[data-act="dockPick"]'),'launcher configuration visible')
 const exported=await pack()
 const metaLength=new DataView(await exported.slice(5,9).arrayBuffer()).getUint32(0,true)
 check(!JSON.parse(await exported.slice(9,9+metaLength).text()).scene.widgets.some(w=>w.type==='Launcher'),'dock excluded from export')
 state.note='private';state.city='private';state.volume=40;state.reactive=true
 const packed=await pack(),restored=await unpack(packed)
 check(!restored.note&&!restored.city&&!restored.volume&&!restored.reactive&&!restored.widgets.some(w=>['Music','Weather','Launcher','Visualizer'].includes(w.type)),'export privacy')
 const rejects=async file=>{try{await unpack(file);return false}catch{return true}}
 const fixture=(scene,files=[],tail='')=>{
 const chunk=new TextEncoder().encode(JSON.stringify({scene,files}))
 return new Blob(['AURA2',new Uint32Array([chunk.length]),chunk,tail])
 }
 check(await rejects(new Blob([packed,'extra'])),'trailing package data')
 check(await rejects(fixture({name:'truncated'},[{k:'layer',size:9,type:'image/png'}],'x')),'short asset')
 check(await rejects(fixture({name:'bad',zoom:0})),'zero zoom')
 check(await rejects(fixture({name:'bad',bg:12})),'unknown background')
 check(await rejects(fixture({name:'bad',keys:[{at:1}]})),'incomplete keyframe')
 check(await rejects(fixture({name:'bad',widgets:[{type:'Notes',x:150,y:0}]})),'invalid widget')
 check(await rejects(fixture({name:'bad',video:true})),'missing video')
 localStorage.playlist0=JSON.stringify(['removed',key(fox),key(fox)])
 check(playlist().length===1&&playlist()[0]===key(fox),'playlist keeps deleted or duplicate IDs')
 localStorage.removeItem('playlist0')
 await navigate('Studio',fox)
 await act('add:Clock');await act('add:Calendar');await act('dropWidget')
 check(state.widgets.length===1&&state.widgets[0].type==='Clock','widget removal')
 await act('full');exitFull()
 check(stage.parentElement===document.querySelector('.mount'),'preview restore')
 await navigate('Studio',fox)
 await act('Timeline');scrub(.5);await act('keyframe');state.x=11;await act('keyframe')
 check(state.keys.length===1&&state.keys[0].x===11,'duplicate frame replacement')
 const {testMovie}=await import('./test-video.mjs')
 await act('new')
 await pick(false,testMovie())
 if(window.auraBenchmark){
 window.testVideoScene=JSON.stringify({...state,volume:0,fx:'None'})
 window.testAllScreens=async()=>{
 displays=displays.slice(0,2)
 await navigate('Studio',JSON.parse(window.testVideoScene))
 localStorage.rotate1='yes';localStorage.stopped1='yes'
 const picker=$('#monitor')
 picker.value='all';picker.dispatchEvent(new Event('input',{bubbles:true}))
 if(!allScreens||$('#monitor').value!=='all')throw Error('All screens picker')
 const snapshot=JSON.stringify(state)
 $('[data-act="apply"]').click()
 if(!batch)throw Error('Batch not started')
 for(let i=0;i<100&&batch;i++)await wait(100)
 window.allScreensPassed=!batch&&!allScreens&&monitor===0&&[0,1].every(i=>
 localStorage['live'+i]===snapshot&&!localStorage['pending'+i]&&localStorage['rotate'+i]==='no'&&localStorage['stopped'+i]==='no')
 }
 }
 const movie=$('video')
 await wait(250)
 check(ready&&movie.videoWidth===96&&movie.currentTime>0&&!movie.paused,'video import and autoplay')
 await act('play');await wait(80)
 check(movie.paused,'pause video')
 await act('play');await wait(100)
 await act('full');await wait(140)
 check(!movie.paused&&stage.clientWidth===innerWidth,'video in full preview')
 draw();await wait(80)
 check(stage.clientWidth===innerWidth,'preview survives redraw')
 exitFull()
 await act('Settings');await wait(130)
 check(movie.paused,'hidden video still playing')
 await E.asset('video-v1:test',testMovie())
 await act('clearPlayback')
 check(!await E.asset('video-v1:test')&&await E.asset(state.bg),'clear cached videos preserves original')
 check($('#startupReport')&&$('[data-act="diagnoseStartup"]'),'startup diagnostic')
 check($('#boot')?.type==='checkbox'&&$('#automatic')?.type==='checkbox','startup and updates settings')
 for(const id of ['smartIdle','saveMemory','hideDock','videoShare','videoScale','video30']){
 const option=$('#'+id),start=option.checked
 option.click();check(enabled(id,!start)!==start,id+' toggle');option.click()
 }
 await act('Widgets');await wait(150)
 check(!movie.paused,'restore hidden video')
 await act('Timeline');input('#seek',350)
 input('[data-key="duration"]',20)
 check(E.time()===7&&$('#stamp').textContent==='7.0 s','duration change leaves stale playhead')
 await act('Audio');input('[data-key="volume"]',1);await wait(120)
 check(movie.paused,'volume unpauses video')
 await act('play');await wait(120)
 suspendScene(true)
 input('[data-key="volume"]',0)
 const videoTime=movie.currentTime
 await wait(140)
 check(movie.paused&&movie.currentTime===videoTime,'game mode suspends media despite volume input')
 E.memoryBudget(true);await wait(2800)
 check(!movie.hasAttribute('src'),'release sleeping decoder')
 E.memoryBudget(false)
 suspendScene(false);await wait(350)
 check(!movie.paused&&movie.currentTime!==videoTime,'video resumes after gaming')
 await act('play');suspendScene(true);suspendScene(false)
 check(movie.paused,'gaming preserves manual video pause')
 const gif=Uint8Array.from(atob('R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw=='),c=>c.charCodeAt(0))
 await pick(false,new File([gif],'animation.gif',{type:'image/gif'}))
 suspendScene(true)
 check($('#sky').style.backgroundImage==='none','CSS animation suspended')
 suspendScene(false)
 check($('#sky').style.backgroundImage.startsWith('url('),'CSS animation restored')
 await navigate('Studio',fox)
 await Promise.all([openScene(pip),openScene(fox),openScene(originals[0])])
 check(ready&&!state.model&&!E.isAvatar()&&!E.clips().length,'stale model after rapid selection')
 await navigate('Library',originals[0]);input('#search','Ne')
 const searchBox=$('#search');searchBox.setSelectionRange(1,1)
 searchBox.dispatchEvent(new Event('input',{bubbles:true}))
 check($('#search').selectionStart===1,'search caret')
 for(const name of ['Midnight','Light','OLED']){
 await act('Settings');input('#appearance',name)
 check(document.body.dataset.theme===name,'theme '+name)
 }
 localStorage.removeItem('theme')
 await navigate('Studio',fox)
 await act('Animation')
 input('[data-key="clip"]',2)
 check(state.clip===2,'clip selector')
 input('[data-key="speed"]',1.5)
 check(state.speed===1.5,'speed control')
 await act('Background')
 input('#collection','Motion')
 check(state.collection==='Motion','collection input')
 await act('Timeline');scrub(0);state.y=10;await act('keyframe')
 scrub(.5);state.y=30;await act('keyframe')
 check(sample(state,.25).y===20&&sample(state,.95).y===30,'timeline bounds')
 await act('cut:0');check(state.keys.length===1&&state.keys[0].at===.5,'delete keyframe')
 await act('full');document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))
 check(!document.body.classList.contains('full'),'Escape closes preview')
 // A local post must show its own image even if a different photo was saved last.
 const swatch=document.createElement('canvas')
 swatch.width=swatch.height=32
 const paint=swatch.getContext('2d')
 async function loadPhoto(color){
 paint.fillStyle=color;paint.fillRect(0,0,32,32)
 await pick(false,new File([await new Promise(done=>swatch.toBlob(done))],'photo.png',{type:'image/png'}))
 }
 await act('new');state.fx='None'
 await loadPhoto('red');await save()
 await act('new');state.fx='None'
 await loadPhoto('blue');await submitLocal()
 const preview=new Image();preview.src=localPosts()[0].thumb;await preview.decode()
 paint.drawImage(preview,0,0,32,32)
 const pixel=paint.getImageData(15,15,1,1).data
 check(pixel[2]>210&&pixel[0]<40,'local post thumbnail reused another image')
 localStorage.removeItem('posts');localStorage.removeItem('saved');saved=[]
 localStorage.removeItem('fav');fav=[]
 await navigate('Studio',fox)
 if(failures.length)throw Error(failures.length+'/'+total+' regressions: '+failures.join(', '))
 return total
}
if(test){
 const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms))
 const regressionsPassed=await regressions(wait)
 await navigate('Home',originals[0])
 await wait(450);send('homeShot');await wait(550);await act('Studio');await wait(700)
 const file=new File([await (await fetch('Fox.glb')).arrayBuffer()],'Fox.glb')
 await E.asset('testModel',file)
 await openScene({...state,model:'testModel',modelName:file.name});await wait(400)
 if(!ready||E.clips().length<3)throw Error('Expected three fox clips')
 const snapshot=()=>$('#gl').toDataURL()
 let pic=snapshot()
 await act('bg1');await act('Animation');state.clip=2;E.playClip()
 await wait(500)
 if(pic===snapshot())throw Error('GL frame did not change')
 pic=snapshot();await wait(350)
 if(pic===snapshot())throw Error('Animation stalled')
 await save();await act('Library');document.querySelector('aside').hidden=true;await wait(400);send('libraryShot');await wait(550);await act('edit')
 if(!ready||state.clip!==2||state.bg!==1)throw Error('Scene did not round trip')
 const orig=structuredClone(state)
 if(window.auraBenchmark){
 await act('Camera')
 scrub(.25)
 state.fx='None';state.follow=false
 let previous=''
 for(const [shading,outline,matchLight,shot] of [
 ['Classic',0,false,'classicShot'],['Studio',0,false,'studioShot'],
 ['Studio',1,false,'inkShot'],['Studio',1,true,'matchShot']]){
 Object.assign(state,{shading,outline,matchLight,matchStrength:65})
 draw();$('aside').hidden=true
 await wait(420)
 const image=snapshot()
 if(image===previous||$('#gl').getContext('webgl2').getError())throw Error('Render comparison failed: '+shot)
 previous=image;send(shot);await wait(250)
 }
 await navigate('Studio',orig)
 }
 await act('Timeline');scrub(0);state.x=-40;await act('keyframe');scrub(1);state.x=40;await act('keyframe')
 if(sample(state,.5).x!==0)throw Error('Keyframe interpolation')
 await act('Widgets');await act('add:Clock');await act('add:System')
 const img=new File([await (await fetch('skies.png')).blob()],'layer.png',{type:'image/png'})
 await pick(false,img,true)
 if(!ready||!state.layer)throw Error('Layer load')
 await matte()
 if(!state.sourceLayer||state.sourceLayer===state.layer)throw Error('AI cutout failed')
 await act('undoMask')
 state.tolerance=100;state.lsize=25;state.lx=30
 const restored=await unpack(await pack())
 if(!restored.layer||restored.widgets.length!==2||restored.keys.length!==2)throw Error('Package state')
 await openScene(restored)
 if(!ready||E.clips().length<3)throw Error('Package asset')
 await wait(300)
 if($('#cutout').hidden||$('#cutout').width<100)throw Error('Cutout restore')
 delete state.layer;await openScene(state)
 await wait(350);send('widgetsShot');await wait(400)
 for(const name of ['Settings','Themes','Discover','Studio','Audio','Effects','Background','Camera','Timeline','Model'])await act(name)
 await submitLocal()
 const post=localPosts()[0]
 await act('approve:'+post.id)
 if(localPosts()[0].pending)throw Error('Local approval')
 await act('review:'+post.id)
 if(!ready)throw Error('Local review')
 if(workshopTest){
 await act('Discover');await act('browse')
 if(gallery[0]?.name!=='Aura local test')throw Error('Workshop catalog')
 await act('download:0')
 if(!ready||state.model!=='pip')throw Error('Workshop import')
 }
 const obj=new File(['v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n'],'sample.obj')
 await E.asset('testObj',obj);await openScene({...fox,model:'testObj',modelName:obj.name})
 if(!ready)throw Error('OBJ')
 const response=await fetch('bunny.fbx').catch(()=>({ok:false}))
 if(response.ok){
 await E.asset('testFbx',await response.blob());await openScene({...fox,model:'testFbx',modelName:'bunny.fbx'})
 if(!ready)throw Error('FBX')
 }
 await navigate('Studio',{...pip,fabric:'Both',wind:44,yaw:47});await act('Physics');await wait(1050)
 if(!E.isAvatar()||!ready)throw Error('Avatar')
 $('aside').hidden=true;send('avatarShot');await wait(500)
 await navigate('Studio',orig)
 await wait(1000);$('aside').hidden=true;await wait(150)
 localStorage.pending0=JSON.stringify(state);send('pass '+regressionsPassed+' regressions '+(workshopTest?'workshop ':'')+'AI timeline widgets layer package OBJ VRM '+(response.ok?'FBX ':'')+E.clips().join(', '))
}




