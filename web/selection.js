// Files explicitly copied in one selection travel with one shot. Image and
// filename matching only decide where to annotate them, never whether to keep them.
const pickedFor=new WeakMap(),validatedPicks=new WeakSet()
let pendingAdd=null,requestNumber=0
// Ask the desktop host for a single validated CF_HDROP list on explicit click.
// A response belongs to the same screenshot, even if the user clears the UI.
function requestAppend(){
 if(!desktop||isSample||!shot||!ready||isCapturing||pendingAdd||busy||saving)return
 markEdited()
 pendingAdd={id:++requestNumber,seq,shot}
 exportsUpdate();staging()
 tip('正在读取剪贴板中的附件…')
 post({cmd:'appendSelection',request:pendingAdd.id})
}
async function receiveAppend(msg){
 const t=pendingAdd
 const live=()=>pendingAdd===t&&shot===t.shot&&seq===t.seq&&!isCapturing
 try{
  if(!t||t.id!==msg.request||!live())return
  if(msg.error)throw Error(msg.error)
  if(!msg.id||!Array.isArray(msg.items)||!msg.items.length||msg.items.length>30)throw Error('未取到完整的文件列表。')
  const files=[]
  for(let i=0;i<msg.items.length;i++){
   files.push(await fetchAsset(msg,i))
   if(!live())return
  }
  pendingAdd=null
  attachSelection(files)
 }catch(e){
  if(t&&t.id===msg.request&&live()){
   setNotice((msg.error||'未能读取完整的附件列表。')+' 本次没有追加文件，原有材料保持不变。',true)
   tip('请核对原有材料并重新复制缺少的附件。')
  }
 }finally{
  if(msg.id)post({cmd:'received',id:msg.id})
  if(t&&t.id===msg.request&&pendingAdd===t){pendingAdd=null;exportsUpdate();staging()}
 }
}
function bindPicks(base,files){
 for(const file of files){
  pickedFor.set(file,base)
  if(base)ingest.add(file)
 }
}
function adoptPending(base,files){
 if(!base)return
 for(const f of files)if(pickedFor.get(f)===null){pickedFor.set(f,base);ingest.add(f)}
}
function isPick(f){return !!shot&&pickedFor.get(f)===shot}
function badSelection(files){
 if(files.length>30)return '一次最多 30 份附件。'
 if(files.reduce((n,f)=>n+f.size,0)>100*1024*1024)return '附件合计超过 100 MB。'
 const invalid=files.find(f=>!f.size||!attachable(f)||f.size>maxBytes(f))
 if(invalid)return '「'+invalid.name+'」为空、超出大小限制或格式不支持。'
 return ''
}
function pasteBatch(e){
 const files=Array.from(e.clipboardData?.files||[])
 if(!files.length)return
 e.preventDefault()
 return attachSelection(files)
}
function attachSelection(files){
 if(isCapturing||pendingAdd||saving||busy){
  tip('正在处理上一批材料，完成后请重新粘贴。');return
 }
 const base=isSample?null:shot
 if(!base&&files.length===1&&shotType(files[0]))return acceptShot(files[0])
 const previous=isSample?[]:pool.map(m=>m.file)
 const combined=[...previous,...files]
 const problem=badSelection(combined)
 if(problem){
  markEdited()
  setNotice(problem+' 这次粘贴未加入任何文件，原有材料保持不变。',true)
  status('请检查这一批材料，避免只复制已有的文件。',true)
  tip('请核对数量，确认未遗漏后再点「全部复制」。');exportsUpdate();if(!confirmed)staging()
  return
 }
 bindPicks(base,files)
 start(base,combined)
}
function keepPicks(){
 const batch=pool.filter(m=>isPick(m.file)&&!m.error)
 if(!batch.length)return
 // If two items point at one row, avoid attaching two competing labels.
 const unclear=new Set()
 for(const m of batch){
  if(m.conflict||m.disputed)unclear.add(m)
  if(!m.hit)continue
  for(const other of pool){
   if(m===other||!other.hit||other.error)continue
   if(positions(m).some(p=>positions(other).some(q=>overlaps(p,q)))){
    unclear.add(m)
    if(isPick(other.file))unclear.add(other)
   }
  }
 }
 for(const m of batch){
  if(unclear.has(m)){m.hit=null;m.repeats=[]}
  m.disputed=m.conflict=false
  m.selected=true
 }
}
function unplacedPicks(){
 return pool.filter(m=>isPick(m.file)&&!m.hit&&!m.deferPlacement&&m.selected&&!m.error)
}
function pickedSummary(){
 const group=pool.filter(m=>isPick(m.file))
 if(!group.length)return null
 const count=group.filter(m=>m.selected).length
 const missing=group.filter(m=>!!m.error).length
 const loose=unplacedPicks().length
 const label='多选文件已勾选 '+count+' / '+group.length+' 份。'
 if(group.every(m=>m.deferPlacement)&&!missing)return {label:label+'原始长图模式，附件沿用文件列表顺序。',warn:count!==group.length}
 const info=missing?'有 '+missing+' 份不可用，请补齐后再复制。':loose?'其中 '+loose+' 份未定位，仍会附带。可点「标位置」补充关联。':count?'聊天文字保留在长图中。':'当前只会带上其他已勾选的内容。'
 return {label:label+info,warn:!!missing||!!loose||count!==group.length}
}
function refreshPickedSummary(){
 const box=$('batchSummary')
 const s=busy||!ready?null:pickedSummary()
 box.hidden=!s
 box.textContent=s?.label||''
 box.className=s?.warn?'coverage needs':'coverage'
}
function requestBatchCopy(turn,list){
 // Explicit hotkey means "copy this exact list plus one long screenshot".
 // The native host rechecks ownership, clipboard sequence and file bytes.
 if(!turn.clean||!turn.files.length||seq!==turn.seq||skipped||
   list.length!==turn.files.length||turn.total!==list.length||
   pool.length!==turn.total||list.some(f=>!isPick(f.file)||f.entry.error||
    f.entry.copy||f.entry.manual||f.entry.userSet||!turn.files.includes(f.file))){
  resetArm()
  tip('材料已改变或部分文件不可用，请核对后再复制。')
  return
 }
 sendAutomatic(turn)
}
