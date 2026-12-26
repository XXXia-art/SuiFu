// UIA evidence is scoped to a single screenshot. Merely changing a manual
// selection must never request a second write to the Windows clipboard.
const reportsByShot=new WeakMap()
let armed=null,autoPosted=0,lastAutoKey='',readingOrder=0
const extensions=embedded.formats
const suffix=f=>f.name.split('.').pop().toLowerCase()
const imageType=f=>extensions.Images.includes(suffix(f))
const attachable=f=>Object.values(extensions).some(group=>group.includes(suffix(f)))
const maxBytes=f=>(imageType(f)?20:100)*1024*1024
const labelType=f=>imageType(f)?'图片':suffix(f).toUpperCase()
function resetArm(){
 if(armed)post({cmd:'disarm',id:armed.id})
 armed=null
}
function cleanBoxes(boxes,w,h){
 return Array.isArray(boxes)?boxes.filter(b=>Array.isArray(b)&&b.length===4&&b.every(Number.isInteger)&&
  b[0]>=0&&b[1]>=0&&b[2]>=12&&b[3]>=12&&b[0]+b[2]<=w&&b[1]+b[3]<=h):[]
}
let copiedKey=null
function markEdited(){
 resetArm()
 if(autoPosted||copiedKey!==null){
  autoPosted=0;lastAutoKey='';copiedKey=null
  setNotice('已调整这批材料。请核对后再点「全部复制」，再到 AI 输入框粘贴。',true)
 }
}
function saveReports(shotFile,fs,msg){
 const rows=(msg.reports||[]).filter(r=>Array.isArray(r.box)&&r.box.length===4&&r.box.every(Number.isInteger)&&
  r.box[0]>=0&&r.box[1]>=0&&r.box[2]>0&&r.box[3]>0&&r.box[0]+r.box[2]<=msg.width&&r.box[1]+r.box[3]<=msg.height)
 const reports=rows.map(row=>({...row,file:row.idx>0?fs[row.idx]:null}))
 reportsByShot.set(shotFile,reports)
 return reports
}
function copiedReceipt(msg){
 if(msg.key!==lastAutoKey||msg.key!==String(confirmed))return
 autoPosted=0
 setNotice(msg.message,!msg.ok)
 if(msg.ok){
  copiedKey=prepared?.key
  if(pickedSummary()){
   const unlocated=unplacedPicks().length
   status('已合并 1 张聊天长图和 '+orderedFiles().length+' 份多选附件。'+(unlocated?'有 '+unlocated+' 份暂未定位，已一并带上。':'请在 AI 输入框核对数量。'),!!unlocated)
  }else if(allSelected().length===1)status('已复制一张聊天长图。未识别到附件，请检查是否需要补入原件。')
  else status('微信取件完成。'+(prepared?.marked?'长图右侧编号对应同号附件。':'长图保留了原有缩略图和文件卡片。'))
  tip('已放到剪贴板。请在 AI 输入框核对附件数量，照片和文档都可点开检查。')
 }else tip(msg.message)
}
function maybeCopy(){
 if(!armed||armed.shot!==shot||!readyOutput())return
 const turn=armed
 const list=orderedFiles()
 if(turn.total>0)return requestBatchCopy(turn,list)
 if(turn.lines&&turn.clean&&$('auto').checked&&seq===turn.seq&&
    !note&&!skipped&&!findings.length&&!turn.rows.length&&!turn.files.length&&!pool.length&&
    !list.length&&allSelected().length===1&&allSelected()[0].file===turn.shot)return sendAutomatic(turn)
 if(!$('auto').checked||!turn.clean||seq!==turn.seq||note||skipped||findings.some(l=>!list.some(f=>norm(f.file.name)===norm(l.text)))||
   !turn.rows.length||!turn.rows.every(r=>r.file&&!r.issue&&covered(r)?.file===r.file)||
   list.length!==turn.files.length||
   !list.every(f=>turn.files.includes(f.file)&&f.entry.direct&&!f.entry.error&&!f.entry.conflict&&!f.entry.copy&&!f.entry.manual&&!f.entry.userSet)){
    resetArm()
    if(turn.clean)tip('需要核对附件。当前没有自动复制，请检查后点「全部复制」。')
    return
 }
 sendAutomatic(turn)
}
function sendAutomatic(turn){
 armed=null
 lastAutoKey=String(confirmed)
 autoPosted=confirmed
 tip('正在把整张长图和附件放进同一批剪贴板文件…')
 post({cmd:'autoCopy',id:turn.id,key:lastAutoKey})
}
function reportHit(r){
 return {x:r.box[0],y:r.box[1],width:r.box[2],height:r.box[3]}
}
const voiceTypes=['mp3','wav','m4a','aac','flac','ogg'],videoTypes=['mp4','mov','m4v']
function acceptsReport(r,f){
 return !!(r.image?imageType(f):r.video?videoTypes.includes(suffix(f)):r.voice?voiceTypes.includes(suffix(f)):!r.name||norm(r.name)===norm(f.name))
}
function covered(r){
 const hit=reportHit(r)
 return pool.find(m=>m.selected&&!m.copy&&!m.error&&positions(m).some(z=>centerOf(z)>=hit.y-4&&centerOf(z)<=hit.y+hit.height+4)&&
   (r.file===m.file||acceptsReport(r,m.file)&&(r.image||r.video||r.voice||r.name)))
}
function showAt(r){
 const img=$('shot'),scroll=$('dropShot')
 scroll.scrollTop=Math.max(0,centerOf(reportHit(r))*img.clientHeight/img.naturalHeight-scroll.clientHeight/2+14)
 $('left').scrollIntoView({block:'nearest'})
}
function replaceMissing(report){
 const base=shot
 const input=document.createElement('input')
 input.type='file'
 const types=report.image?extensions.Images:report.video?videoTypes:report.voice?voiceTypes:null
 input.accept=types?types.map(e=>'.'+e).join(','):$('filesPicker').accept
 input.onchange=async()=>{
  const file=input.files?.[0]
  if(!base||!file||base!==shot||saving||busy)return
  if(!attachable(file)||file.size>maxBytes(file)||!file.size||types&&!acceptsReport(report,file)){
    status('格式或大小不支持，请选择对应的原件。',true);return
  }
  if(!report.image&&report.name&&file.name.toLowerCase()!==report.name.toLowerCase()){
    status('文件名与消息不一致，请核对。若原件已改名，可拖入右侧并手动标位置。',true);return
  }
  markEdited()
  const others=pool.filter(m=>!(m.copy&&m.file===report.file)).map(m=>m.file)
  if(others.length>=30||others.reduce((v,f)=>v+f.size,file.size)>100*1024*1024){
    status('本批文件过多，请先移除无关候选。',true);return
  }
  ingest.add(file)
  sourceAnchors.set(file,{pic:base,boxes:[report.box],manual:true})
  report.file=file
  await start(base,[...others,file])
 }
 input.click()
}
function renderReports(){
 const checks=$('checks');checks.replaceChildren();checks.hidden=true
 const rows=reportsByShot.get(shot)||[]
 if(!rows.length||!ready||busy)return
 const open=rows.filter(r=>!covered(r))
 checks.hidden=false
 const label=make('div','coverage'+(open.length?' needs':''),'识别到 '+rows.length+' 条附件消息，'+(open.length?open.length+' 条待核对':'均已对应到文件'))
 checks.append(label)
 for(const r of open){
  const row=make('div','issueRow'),info=make('div','')
  const title=r.name||(r.image?'图片':r.video?'视频':r.voice?'语音':'文件')+' · 第 '+(rows.indexOf(r)+1)+' 处'
  info.append(make('b','',title),make('small','',r.issue||'尚未选中，或对应位置有变'))
  row.append(info)
  const locate=make('button','ghost','定位');locate.onclick=()=>showAt(r);row.append(locate)
  const attach=make('button','supply','补原件');attach.onclick=()=>replaceMissing(r);row.append(attach)
  checks.append(row)
  const z=reportHit(r),sw=$('shot').naturalWidth,sh=$('shot').naturalHeight
  const mark=make('div','missingMark')
  mark.style.cssText='left:'+z.x/sw*100+'%;top:'+z.y/sh*100+'%;width:'+z.width/sw*100+'%;height:'+z.height/sh*100+'%'
  $('marks').append(mark)
 }
}
function initFiles(){
 $('filesPicker').accept=Object.values(extensions).flat().map(e=>'.'+e).join(',')
 $('formatList').textContent=Object.values(extensions).flat().join('、').toUpperCase()
}
