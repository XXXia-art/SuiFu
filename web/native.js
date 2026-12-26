// This bridge is available only in the desktop host. All reading and staging is local.
const shell=window.chrome?.webview
const desktop=!!shell?.postMessage
const ingest=new WeakSet()
let transferToken=0,confirmed=0,stagingTimer=0,isCapturing=false
function post(data){if(desktop)shell.postMessage(data)}
function actions(enabled){
 for(const id of ['fileCopy','fileDrag','fileOpen'])$(id).disabled=!enabled
}
function setNotice(text,bad=false){
 $('captureNote').textContent=text
 $('captureNote').hidden=!text
 $('captureNote').className=bad?'fill problem':'fill'
}
function staging(){
 if(!desktop)return
 actions(false);confirmed=0
 const token=++transferToken
 clearTimeout(stagingTimer)
 post({cmd:'invalidate'})
 if(!readyOutput()){$('fileCopy').textContent='全部复制';return}
 const files=allSelected()
 $('fileCopy').textContent='准备中…'
 stagingTimer=setTimeout(async()=>{
  try{
   const key=String(token)
   post({cmd:'begin',key,count:files.length})
   for(const {name,file} of files){
    if(transferToken!==token)return
    post({cmd:'item',key,name,size:file.size})
    const step=384*1024
    for(let n=0;n<file.size;n+=step){
      const buffer=new Uint8Array(await file.slice(n,n+step).arrayBuffer())
      if(transferToken!==token)return
      let s=''
      for(let i=0;i<buffer.length;i+=16384)s+=String.fromCharCode(...buffer.subarray(i,i+16384))
      post({cmd:'bytes',key,chunk:btoa(s)})
      if(n&&n%(4*step)===0)await pause()
    }
   }
   if(transferToken===token)post({cmd:'seal',key})
  }catch{
   if(token===transferToken){$('fileCopy').textContent='全部复制';tip('未能读取原件，请确认文件仍在原位置。')}
  }
 },100)
}
function sendFiles(cmd){
 if(confirmed===transferToken&&confirmed&&readyOutput()){
  resetArm()
  post({cmd,key:String(confirmed)})
 }
}
async function fetchAsset(msg,i){
 const r=await fetch('/'+msg.id+'/'+i,{cache:'no-store'})
 if(!r.ok)throw Error('capture')
 const n=msg.items[i],m=n.split('.').pop().toLowerCase()
 const file=new File([await r.blob()],n,{type:({pdf:'application/pdf',webp:'image/webp',png:'image/png',jpg:'image/jpeg',jpeg:'image/jpeg'})[m]})
 if(msg.type==='append'||msg.selectionCount&&i>0)validatedPicks.add(file)
 return file
}
async function incoming(e){
 const msg=e.data
 if(!msg)return
 if(msg.type==='append')return receiveAppend(msg)
 if(msg.type==='hello'){
  $('captureKeys').textContent=msg.hot?'Ctrl + Alt + X':'用按钮启动'
  $('selectionKeys').textContent=msg.bulkHot?'Ctrl + Alt + B':'点此开始'
  $('lineKeys').textContent=msg.lineHot?'Ctrl + Alt + L':'点此开始'
  $('quickKey').textContent=msg.lineHot?'在微信按 Ctrl + Alt + L':'打开微信，再点「两线选段」'
  $('readyHelp').textContent='在消息区点两处空隙，选中间的聊天。跨屏时可上下滚动。'
  const missing=[!msg.lineHot?'两线选段':'',!msg.bulkHot?'带附件截图':'',!msg.hot?'框选聊天':''].filter(Boolean)
  if(missing.length)setNotice('「'+missing.join('」「')+'」的全局快捷键不可用，请用对应按钮开始。',true)
 }
 if(msg.type==='tip')tip(msg.message)
 if(msg.type==='copied'&&msg.key===String(confirmed)){
  copiedKey=prepared?.key
  const missing=(reportsByShot.get(shot)||[]).filter(r=>!covered(r)).length
  setNotice(msg.message+(missing?' 仍有 '+missing+' 处原件待核对。':''),!!missing)
  tip('已更新剪贴板。请核对 AI 输入框中的文件数量。')
 }
 if(msg.type==='autoResult')copiedReceipt(msg)
 if(msg.type==='error'){
  confirmed=0;actions(false);$('fileCopy').textContent='全部复制';tip(msg.message)
 }
 if(msg.type==='ready'&&msg.key===String(transferToken)&&readyOutput()&&msg.count===allSelected().length){
  confirmed=transferToken;actions(true)
  $('fileCopy').textContent='全部复制（'+msg.count+'）'
  maybeCopy()
 }
 if(msg.type==='starting'){
  pendingAdd=null;isCapturing=true;readingOrder++;resetArm();autoPosted=0;copiedKey=null;lastAutoKey='';staging()
  $('viewer').close()
 }
 if(msg.type==='cancel'){
  isCapturing=false;setNotice(msg.message,true);staging()
 }
 if(msg.type==='shot'){
  const order=++readingOrder
  isCapturing=true;resetArm();actions(false)
  try{
   const fs=[]
   for(let i=0;i<msg.items.length;i++){
    const file=await fetchAsset(msg,i)
    if(order!==readingOrder)return
    fs.push(file);ingest.add(file)
    if(i){
     const boxes=cleanBoxes(msg.anchors?.[i],msg.width,msg.height)
     if(boxes.length)sourceAnchors.set(file,{pic:fs[0],boxes})
    }
   }
   const reports=saveReports(fs[0],fs,msg)
   if(order!==readingOrder)return
   const total=msg.selectionCount||0
   if(total){
    if(!Number.isInteger(total)||total<1||total!==fs.length-1||badSelection(fs.slice(1)))throw Error('selection count')
    bindPicks(fs[0],fs.slice(1))
   }
   const candidates=total||msg.lineMode||isSample?[]:pool.map(m=>m.file).filter(f=>!ingest.has(f))
   let extras=[...fs.slice(1),...candidates]
   let warning=!!msg.warning, info=msg.notice
   if(extras.length>30||extras.reduce((s,f)=>s+f.size,0)>100*1024*1024){
     extras=fs.slice(1);warning=true;info+=' 本地候选过多，请另选更小的素材文件夹。'
   }
   isCapturing=false
   const task=start(fs[0],extras)
   if(msg.autoCopy&&(total||$('auto').checked)&&msg.checkedAll&&!warning&&(total||reports.length===msg.reports?.length)){
     armed={id:msg.id,seq,total,lines:!!msg.lineMode,shot:fs[0],clean:true,files:fs.slice(1),rows:reports}
   }else post({cmd:'disarm',id:msg.id})
   if(msg.lineMode)setNotice('已按两条横线截取 '+msg.width+' × '+msg.height+' px　·　段内取到 '+(fs.length-1)+' 份附件。'+(info||''),warning)
   else if(total)setNotice('已截取 '+msg.width+' × '+msg.height+' px　·　已载入 '+total+' 份多选文件。'+(info||'')+(!msg.autoCopy&&!info?' 请核对后点「全部复制」。':''),warning)
   else setNotice('已截取 '+msg.width+' × '+msg.height+' px　·　'+msg.frames+' 帧　·　取到 '+(fs.length-1)+' 份候选。'+info,warning)
   await task
  }catch{
   if(order===readingOrder){
    isCapturing=false;resetArm();post({cmd:'disarm',id:msg.id})
    await start(null,[])
    setNotice('未能读取刚才的截图，请重新框选。',true)
   }
  }finally{post({cmd:'received',id:msg.id})}
 }
}
function initDesktop(){
 if(!desktop)return
 document.body.classList.add('desk')
 $('nativeTools').hidden=false;$('nativeButtons').hidden=false
 $('own').hidden=true;$('capture').hidden=false;$('captureSelection').hidden=false;$('captureLines').hidden=false;$('aboutLines').hidden=false
 $('mode').textContent='本地材料'
 $('helpTitle').textContent='使用提示'
 $('saveDir').hidden=true;$('saveZip').className='ghost'
 $('footerInfo').textContent='桌面试用版 0.6　·　不发送消息，不读取聊天数据库。'
 $('dirGuide').textContent='Windows 10 / 11 x64。'
 $('auto').onchange=()=>{
  if(!$('auto').checked&&!armed?.total)resetArm()
  post({cmd:'option',on:$('auto').checked})
 }
 $('auto').onchange()
 $('pasteFiles').hidden=false;$('pasteFiles').onclick=requestAppend
 $('captureLines').onclick=()=>{if(!saving&&!isCapturing)post({cmd:'captureLines'})}
 $('captureSelection').onclick=()=>{if(!saving&&!isCapturing)post({cmd:'captureSelection'})}
 $('capture').onclick=()=>{if(!saving&&!isCapturing)post({cmd:'capture'})}
 $('outbox').onclick=()=>post({cmd:'outbox'})
 $('fileCopy').onclick=()=>sendFiles('copy')
 $('fileOpen').onclick=()=>sendFiles('folder')
 $('fileDrag').addEventListener('mousedown',e=>{if(e.button===0){e.preventDefault();sendFiles('drag')}})
 $('fileDrag').addEventListener('keydown',e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();sendFiles('folder')}})
 shell.addEventListener('message',incoming)
 post({cmd:'hello'})
}
