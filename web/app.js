const $=id=>document.getElementById(id)
const make=(tag,cls,txt='')=>{const v=document.createElement(tag);v.className=cls;v.textContent=txt;return v}
let shot=null,pool=[],objects=[],isSample=true,seq=0,ready=false,saving=false,skipped='',note='',findings=[],busy=false
const shotType=f=>/\.(png|jpe?g|webp)$/i.test(f.name)
const isPDF=f=>/\.pdf$/i.test(f.name)
const size=n=>n>=1048576?(n/1048576).toFixed(1)+' MB':Math.ceil(n/1024)+' KB'
const status=(msg,bad=false)=>{$('status').textContent=msg;$('status').className=bad?'fill problem':'fill'}
const pause=()=>new Promise(r=>setTimeout(r,8))
const defaults=desktop?'复制后在 GPT 按 Ctrl + V，或按住拖出按钮移到输入框。请核对文件数量。':'打开导出目录，按 Ctrl + A 全选，一次拖进 GPT 输入框。使用 ZIP 请先解压。发送前核对附件数量。'
const defaultGuide=$('guide').textContent,defaultSol=$('solution').querySelector('p').textContent
const folderOK=window.isSecureContext&&typeof showDirectoryPicker==='function'
$('saveDir').hidden=!folderOK
if(!folderOK)$('saveZip').className='primary'
function addURL(f){let url=URL.createObjectURL(isPDF(f)?f.slice(0,f.size,'application/pdf'):f);objects.push(url);return url}
function forget(){for(let url of objects)URL.revokeObjectURL(url);objects=[]}
function tip(s){$('out').textContent=s}
function view(f,url,context=false){
 $('viewer').classList.toggle('context',context)
 $('full').classList.remove('zoomed')
 $('full').onclick=context?()=>$('full').classList.toggle('zoomed'):null
 if(!isPDF(f)&&!imageType(f)){
  $('full').hidden=true;$('notice').hidden=false;$('pdfView').hidden=true;$('viewTitle').textContent=f.name
  $('notice').textContent=labelType(f)+'  ·  '+size(f.size)+'\n\n文件将原样附带。请确认目标 AI 可以接收这种格式。随附不执行或解压文件。'
  $('viewer').showModal();return
 }
 if(isPDF(f)){
  if(!desktop){window.open(url,'_blank','noopener,noreferrer');return}
  $('full').hidden=true;$('notice').hidden=true;$('pdfView').hidden=false;$('viewTitle').textContent=f.name;$('pdfView').src=url;$('viewer').showModal();return
 }
 $('viewTitle').textContent=context?f.name+(prepared?.marked&&f===prepared.files[0].file?'　·　按图中编号查看附件':'　·　原始长图'):f.name
 $('full').src=url;$('full').hidden=false;$('notice').hidden=true;$('viewer').showModal()
 $('viewer').scrollTop=0;$('viewer').scrollLeft=0
}
function exportsUpdate(){
 const list=allSelected(),n=pool.filter(x=>x.selected).length
 $('count').textContent=shot?'聊天长图 1 张 + 附件 '+n+' 份':'尚未选择聊天截图'
 $('size').textContent=list.length?size(list.reduce((v,z)=>v+z.file.size,0)):''
 $('pasteFiles').disabled=!!pendingAdd||saving||busy||!shot||!ready||isSample||isCapturing
 $('numbered').disabled=saving||busy||isCapturing||!!pendingAdd||(!desktop&&(!shot||!n))
 $('viewOutput').disabled=$('saveZip').disabled=$('saveDir').disabled=!readyOutput()
 if(shot){
  const dim=$('shot').naturalWidth+' × '+$('shot').naturalHeight+' px'
  $('imageInfo').textContent=dim+'　·　'+(n&&$('numbered').checked?'保留聊天，已定位的编号放在右侧，未定位的列在图尾。':'保留原截图，包含聊天中的缩略图和文件卡片。')
 }
}
function marker(m,z,id,i){
 const sw=$('shot').naturalWidth,sh=$('shot').naturalHeight
 const ax=Math.max(0,(z.x||0)-2),ay=Math.max(0,z.y-2),aw=Math.min(sw-ax,rowWidth(z)+4),ah=Math.min(sh-ay,rowHeight(z)+4)
 const mark=make('button','mark'+((ax+aw)/sw>.88?' east':'')+(m.pdf?' doc':'')+(z.point?' pin':''))
 mark.style.cssText='left:'+ax/sw*100+'%;top:'+ay/sh*100+'%;width:'+aw/sw*100+'%;height:'+ah/sh*100+'%'
 mark.title='调整位置 · '+id+' '+m.file.name
 mark.setAttribute('aria-label',mark.title)
 mark.dataset.point=m.key+'-'+i
 mark.append(make('span','',id));mark.onclick=()=>beginPlacement(m,'move',i)
 $('marks').append(mark)
}
function render(){
 stopPlacement()
 $('marks').replaceChildren();$('selected').replaceChildren();$('other').replaceChildren()
 const sorted=pool.slice().sort(inOrder)
 const ids=new Map(orderedFiles().map(f=>[f.entry,f.id]))
 let other=0
 for(let m of sorted){
  const row=make('div','file'),label=make('label',''),check=make('input','')
  check.type='checkbox';check.checked=m.selected;check.disabled=busy||saving||!!m.error
  check.setAttribute('aria-label','带上 '+m.file.name)
  check.onchange=()=>{
   if(check.checked&&shot&&!m.hit&&!isPick(m.file)&&$('numbered').checked){check.checked=false;beginPlacement(m);return}
   markEdited();m.selected=check.checked;m.userSet=true;tip(defaults)
   if(!$('status').classList.contains('problem'))status('已手动调整，当前带上 '+pool.filter(x=>x.selected).length+' 份附件。')
   render();document.querySelector('input[data-key="'+m.key+'"]')?.focus({preventScroll:true})
  }
  check.dataset.key=m.key;check.id='pick-'+m.key
  label.append(check)
  if(!m.image||m.error||m.noPreview)label.append(make('div','icon '+(m.pdf?'pdf':''),m.error?'?':labelType(m.file)))
  else {const img=make('img','icon');img.src=m.url;img.alt='';label.append(img)}
  const content=make('div','name'),line=make('div','nameLine'),name=make('b','',m.file.name)
  if(m.selected&&shot){
   const btn=make('button','jump'+(m.pdf?' doc':''),ids.get(m))
   btn.title=m.hit?'回到这条消息':'在长图中标位置'
   btn.setAttribute('aria-label',btn.title+' '+m.file.name)
   btn.onclick=()=>m.hit?showRow(m):beginPlacement(m)
   line.append(btn)
  }
  name.onclick=()=>{if(!check.disabled)check.click()};name.style.cursor='pointer'
  line.append(name)
  let reason=m.copy?'仅剪贴板副本':m.manual?'手动定位':m.disputed?'位置待核对':m.conflict?'需人工区分':m.direct?sourceAnchors.get(m.file)?.manual?'手动补入':isSample?'示例消息位置':'微信消息位置':m.hit?!m.image?'同名，需确认版本':'缩略图相似':m.selected?'手动加入':'没有匹配'
  if(m.repeats?.length)reason+=' · '+(1+m.repeats.length)+' 处'
  if(!m.hit&&!m.selected&&!m.copy&&!m.disputed&&ingest.has(m.file))reason='本轮补入，请核对'
  if(isPick(m.file)&&!m.manual)reason=m.hit?(m.image?'多选 · 缩略图相似':'多选 · 文件名匹配'):m.selected?'多选 · 保留，位置待确认':'多选 · 已取消'
  if(m.deferPlacement&&!m.manual)reason=m.selected?'多选 · 原样附带':'多选 · 已取消'
  if(m.noPreview)reason='多选 · 图片无法预览，请核对文件'
  if(m.error)reason=m.error
  if(!shot)reason='等待截图'
  content.append(line,make('small','meta'+(m.conflict||m.error||m.copy?' warn':''),reason+' · '+(m.dim||'')+size(m.file.size)))
  if(m.conflict)content.append(make('div','small warn',m.file.webkitRelativePath||'候选 '+(m.key+1)+' · '+new Date(m.file.lastModified).toLocaleString('zh-CN')))
  row.append(label,content)
  if(!m.error&&!busy){
   const ops=make('div','fileOps'),btn=make('button','preview',m.pdf?'打开':m.image?'预览':'详情')
   btn.onclick=()=>view(m.file,m.url);if(!m.noPreview)ops.append(btn)
   if(shot&&!saving){
    const place=make('button','place'+(m.hit?'':' wanted'),m.hit?'改位置':'标位置')
    place.title=m.hit?'调整它在长图中的位置':'在截图上指出位置并加入此文件'
    place.onclick=()=>beginPlacement(m);ops.append(place)
   }
   row.append(ops)
  }
  if(m.hit||m.selected||ingest.has(m.file)||m.conflict)$('selected').append(row);else{$('other').append(row);other++}
  if(m.hit&&m.selected&&shot)positions(m).forEach((z,i)=>marker(m,z,ids.get(m),i))
 }
 $('pool').textContent=pool.length?'本地候选 '+pool.length+' 份':'可拖入图片、文档和其他原件'
 $('extra').hidden=other===0;$('extraLabel').textContent='未匹配的文件（'+other+'），可手动标位置'
 $('clearFiles').hidden=!pool.length
 renderReports();refreshPickedSummary();updateOutput()
}
function changeView(asSample){
 isSample=asSample
 $('mode').textContent=asSample?'虚构订单　/　导轨座':'本地材料　/　仅当前页面'
 $('own').textContent=asSample?'试自己的截图':'回到示例'
 $('solution').hidden=$('question').hidden=!asSample;$('solution').open=false
 $('guide').textContent=asSample?defaultGuide:'粘贴聊天长图，选择订单原件。点附件编号回到对应消息，需要时点「改位置」。预览导出图，确认后将长图和原件一起拖入 GPT。换客户时先清空。'
 if(desktop&&!asSample)$('guide').textContent='按 Ctrl + Alt + L，在微信消息区点起点、滚动后点终点。两条横线都放在消息之间。看到「已复制」后，在 AI 输入框按 Ctrl + V。也可先多选复制附件，用 Ctrl + Alt + B 框选，按 F8 完成。已有截图时可点「粘贴附件」。'
 if(!asSample)$('cases').value='own'
}
async function start(pic,files,asSample=false){
 if(saving)return
 pendingAdd=null
 if(pic&&pic===shot)markEdited()
 else {resetArm();autoPosted=0;copiedKey=null;lastAutoKey=''}
 if(!pic||!ingest.has(pic))setNotice('')
 if($('viewer').open)$('viewer').close()
 adoptPending(pic,files)
 rememberChoices(pic,files)
 const id=++seq;ready=false;busy=false;note='';findings=[];skipped='';shot=null;pool=[];forget()
 $('extra').open=false;$('bar').hidden=true;$('shot').removeAttribute('src');$('frame').hidden=true;$('empty').hidden=false;$('dropShot').scrollTop=0;$('imageInfo').textContent='支持 PNG、JPG、WebP。选区请包含完整的缩略图和文件名。'
 changeView(asSample);tip(defaults);render()
 const accepted=Array.from(files).filter(f=>f.size>0&&attachable(f)&&f.size<=maxBytes(f)&&!(!pickedFor.has(f)&&pic&&pic.name===f.name&&pic.size===f.size&&pic.lastModified===f.lastModified))
 if(accepted.length>30||accepted.reduce((q,f)=>q+f.size,0)>100*1024*1024){skipped='候选超过 30 份或 100 MB，请改选小一点的项目文件夹。';accepted.length=0}
 else if(accepted.length!==files.length)skipped='已跳过 '+(files.length-accepted.length)+' 份重复截图、格式不符、空白或过大的文件。'
 pool=accepted.map((file,key)=>({file,key,image:imageType(file),pdf:isPDF(file),url:addURL(file),selected:false,copy:!pickedFor.has(file)&&ingest.has(file)&&file.name.startsWith('剪贴板副本-')}))
 if(!pic){render();return status((desktop?(pool.length?'已加入 '+pool.length+' 份候选。回到聊天窗口，按快捷键框选。':'两条横线之间的聊天会保留。完成后，程序会尝试取回这一段的图片和文件。'):'请先粘贴或拖入聊天截图。')+skipped,!!skipped)}
 if(!shotType(pic)||pic.size>20*1024*1024||!pic.size){render();return status('需选择 20 MB 以内的 PNG、JPG 或 WebP 聊天截图。',true)}
 busy=true;render();status('正在读取聊天截图…')
 try{
  const img=$('shot');img.src=addURL(pic);await img.decode()
  if(id!==seq)return
  if(img.naturalWidth*img.naturalHeight>43000000||img.naturalHeight>29000||img.naturalWidth>12000)throw new Error('large')
  shot=pic;$('frame').hidden=false;$('empty').hidden=true;$('frame').style.width=Math.min(720,img.naturalWidth)+'px'
  $('imageInfo').textContent=img.naturalWidth+' × '+img.naturalHeight+' px　·　聊天消息原样保留。'
  img.onclick=e=>placement?pickPosition(e):view(pic,img.src,true)
 }catch(e){if(id!==seq)return;busy=false;render();return status(e.message==='large'?'截图太大，请分段后重新选择。':'无法读取这张截图，请改用 PNG 或 JPG。',true)}
 if(!pool.length){busy=false;ready=true;render();return status(skipped||'长图已保留。在微信多选复制附件，回到这里按 Ctrl + V，单张图片也可以。',!!skipped)}
 // In raw mode a host-validated selection needs no pixel search, OCR or
 // recompression. Keep the order provided by Windows and all original bytes.
 if(!$('numbered').checked&&pool.every(m=>isPick(m.file)&&validatedPicks.has(m.file))){
  for(const m of pool){m.selected=true;m.deferPlacement=true}
  restoreChoices()
  busy=false;ready=true;render()
  status('保留原始长图和已勾选的附件，未进行消息定位。')
  return
 }
 $('bar').hidden=false
 let warning=false
 try{
  const captured=await createImageBitmap(shot)
  if(id!==seq){captured.close();return}
  try{
   const area=searchArea(captured),images=pool.filter(m=>m.image)
   let index=0
   for(let m of images){
    if(id!==seq)return
    status('正在核对缩略图　'+(++index)+' / '+images.length)
    await pause();if(id!==seq)return
    try{
     const orig=await createImageBitmap(m.file)
     try{
      if(id!==seq)return
      m.dim=orig.width+' × '+orig.height+' · '
      m.hit=findThumb(area,orig)
     }finally{orig.close()}
    }catch{if(isPick(m.file)&&validatedPicks.has(m.file))m.noPreview=true;else m.error='图片读取失败'}
   }
   if(id!==seq)return
   status('正在核对消息中的文件名…')
   await pause();if(id!==seq)return
   const docs=pool.filter(m=>!m.image)
   let lines=[],zonesUnclear=false
   try{
    // File membership is known for an explicit batch. Read only plausible
    // filename strips, never run full-chat OCR to decide which files to bring.
    const batch=pool.length>0&&pool.every(m=>isPick(m.file))
    const names=batch?new Set(docs.map(m=>norm(m.file.name))):null
    const zones=batch&&!names.size?[]:fileZones(captured,batch)
    if(zones.length){
     lines=await cards(captured,zones,names)
     zonesUnclear=!batch&&!lines.length
    }
    if(id!==seq)return
    if(!batch&&docs.some(m=>!sourceAnchors.has(m.file)&&(!m.pdf||!lines.some(l=>/\.pdf$/i.test(norm(l.text)))))&&captured.height<=8500){
     lines.push(...await namesOf(captured,v=>{if(seq===id)status('查找文件名… '+Math.round(v*100)+'%')}))
    }
   }catch{note='文件名识别未完成，请手动核对文档。';warning=true}
   if(id!==seq)return
   for(const m of docs){
    try{
     const h=await m.file.slice(0,1024).text()
     if(m.pdf&&!h.includes('%PDF-')){m.error='无效的 PDF';continue}
     const row=sourceAnchors.get(m.file)
     const candidateLines=row?.pic===shot?lines.filter(l=>row.boxes.some(b=>centerOf(l)>=b[1]-5&&centerOf(l)<=b[1]+b[3]+5)):lines
     m.hit=matchFile(candidateLines,m.file.name)
    }catch{m.error='文件读取失败'}
   }
   if(id!==seq)return
   findings=lines.filter(l=>/\.pdf$/i.test(norm(l.text)))
   if(zonesUnclear&&!findings.length){note='截图里可能有未识别的 PDF，请核对候选。';warning=true}
   if(findings.some(l=>!docs.some(m=>(m.hit||sourceAnchors.has(m.file))&&norm(m.file.name)===norm(l.text)))){note='有 PDF 未匹配，请核对文件名或补充原件。';warning=true}
   for(const m of pool)if(!m.error)reconcileRows(m,lines)
   resolveConflicts(pool.filter(m=>!m.copy))
   for(const m of pool)if(m.disputed){m.selected=false;m.conflict=true}
   // Windows or WeChat may append a collision suffix to a second download.
   // Do not silently pick the first of two possible versions.
   const groupName=n=>norm(n).replace(/\(\d+\)(?=\.[^.]+$)/,'')
   for(const a of docs.filter(d=>d.hit||d.choices)){
    const group=docs.filter(b=>!b.error&&groupName(a.file.name)===groupName(b.file.name))
    if(group.length>1&&!group.every(b=>b.direct&&!b.disputed))for(const b of group){b.conflict=true;b.selected=false}
   }
   const dup=pool.filter(m=>m.copy)
   if(dup.length){for(const m of dup)m.selected=false;warning=true;note+='微信仅提供了剪贴板副本，未自动勾选，请补入原件或手动确认。'}
   keepPicks()
   const conflicts=pool.some(m=>m.conflict)
   if(conflicts){note='同名文件或位置有冲突，已取消勾选。请核对版本，必要时点击「标位置」。'+note;warning=true}
   if(pool.some(m=>ingest.has(m.file)&&!isPick(m.file)&&!m.error&&!m.copy&&!m.hit)){
    note+=' 有本轮补入的附件未能关联，请逐份核对后勾选。';warning=true
   }
   if(pool.some(m=>m.error)){note+=' 部分候选无法读取。';warning=true}
   restoreChoices()
   const count=pool.filter(x=>x.selected).length
   let msg=note||(count?(choices.size?'已保留手动调整，共选中 ':'自动选中 ')+count+' 份。请核对聊天位置和附件版本。':'没有找到可靠匹配。请检查截图，必要时手动加入原件。')
   status(msg+skipped,warning||!!skipped||!count)
  }finally{captured.close()}
 }catch{if(id===seq){keepPicks();restoreChoices();status('位置识别未完成，请对照长图检查附件。',true)}}
 finally{if(id===seq){busy=false;ready=true;$('bar').hidden=true;render()}}
}
function example(what){
 if(what==='own')return start(null,[])
 const sol=$('solution').querySelector('p')
 sol.textContent=what==='long'?'共有 A、B 两张图纸。聊天指明第一张作废，使用 B 版的 94.25 mm。验收要求为 ±0.08 mm。这段没有约定交期。':defaultSol
 if(what==='revision'||what==='mixed')sol.textContent='最先发的圆孔版（02）作废，客户改用长槽版（03）。最终交期为 6 月 27 日 17:30，中心距 94.25 mm，验收偏差见 04 的 ±0.08 mm。'
 if(what==='mixed')sol.textContent+=' 用料清单 05 给出 6061-T6，2 套，每套 2 件。报价按 4 件算，只需交付 1 份三维文件。'
 if(what==='missing'||what==='image')sol.textContent='聊天约定 6 月 27 日 17:30，B 版图纸标注 94.25 mm。没有随附 PDF，无法确定公差。'
 if(what==='file')sol.textContent='聊天约定 6 月 27 日 17:30，验收公差 ±0.08 mm。没有图纸，无法得知孔距。'
 if(what==='none')sol.textContent='聊天约定 6 月 27 日 17:30。未附图纸和 PDF，孔距与公差都无法确认。'
 if(what==='dup')sol.textContent='有两份同名验收文件。需打开核对版本号，手动勾选与 B 版图纸对应的要求，不要使用 A 版。'+defaultSol
 const sn=({mixed:'含清单订单.png',revision:'订单改版.png',long:'多屏对话.png',image:'仅图片.png',file:'仅文件.png',none:'无附件.png'})[what]||'聊天记录.png'
 const candidates=['旧方案-A.png','其他项目.pdf','导轨座-B.png'].map(sample)
 if(what!=='missing')candidates.push(sample('验收要求.pdf'))
 if(what==='dup')candidates.push(new File([sample('其他项目.pdf')],'验收要求.pdf',{type:'application/pdf'}))
 if(what==='revision')candidates.reverse()
 const shotFile=sample(sn)
 if(what==='mixed'){
  // Reproduce the same evidence that the desktop host sends for file cards.
  // A built-in example never arms the automatic clipboard command.
  const source=['用料清单.csv','验收要求.pdf','导轨座-B.png','旧方案-A.png'].map(sample)
  const boxes=[[80,1288,268,81],[80,956,268,81],[80,658,231,150],[80,256,231,150]]
  source.forEach((f,i)=>sourceAnchors.set(f,{pic:shotFile,boxes:[boxes[i]]}))
  reportsByShot.set(shotFile,source.map((file,i)=>({name:file.name,file,image:imageType(file),box:boxes[i]})).reverse())
  $('cases').value=what;return start(shotFile,source,true)
 }
 $('cases').value=what;return start(shotFile,candidates,true)
}
function acceptShot(f){if(f)start(f,isSample?[]:pool.map(x=>x.file).filter(x=>!ingest.has(x)))}
function acceptFiles(fs,replace=false){if(fs.length)start(isSample?null:shot,[...(isSample?[]:pool.map(m=>m.file).filter(f=>!replace||ingest.has(f))),...fs])}
$('cases').onchange=e=>example(e.target.value)
$('own').onclick=()=>{if(isSample){start(null,[]);$('shotPicker').click()}else example('all')}
$('clear').onclick=()=>{readingOrder++;isCapturing=false;return start(null,[])}
$('clearFiles').onclick=()=>start(shot,[],isSample)
$('pickShot').onclick=()=>$('shotPicker').click()
$('pickFiles').onclick=()=>$('filesPicker').click()
$('folder').onclick=()=>$('dirPicker').click()
$('shotPicker').onchange=e=>{acceptShot(e.target.files[0]);e.target.value=''}
for(const id of ['filesPicker','dirPicker'])$(id).onchange=e=>{acceptFiles([...e.target.files],id==='dirPicker');e.target.value=''}
document.addEventListener('paste',pasteBatch)
for(const id of ['left','right']){
 const node=$(id)
 node.ondragover=e=>{e.preventDefault();node.classList.add('over')}
 node.ondragleave=()=>node.classList.remove('over')
 node.ondrop=e=>{e.preventDefault();node.classList.remove('over');const files=[...e.dataTransfer.files]
 if(id==='left'){if(files.length!==1||!shotType(files[0]))return status('左侧请放一张聊天截图，候选文件拖到右侧。',true);acceptShot(files[0])}
 else acceptFiles(files)}
}
for(const event of ['dragover','drop'])window.addEventListener(event,e=>e.preventDefault())
const noticeText=$('notice').textContent
$('license').onclick=()=>{$('notice').textContent=noticeText;$('viewTitle').textContent='开源组件与许可';$('notice').hidden=false;$('full').hidden=true;$('viewer').showModal()}
$('close').onclick=()=>$('viewer').close()
$('viewer').onclose=()=>{$('viewer').classList.remove('context');$('full').removeAttribute('src');$('pdfView').removeAttribute('src');$('pdfView').hidden=true}
function exportLock(v){
 saving=v;for(let id of ['cases','own','clear','pickShot','folder','pickFiles','clearFiles'])$(id).disabled=v
 render()
}
async function exportFiles(zip){
 if(!readyOutput())return
 const list=allSelected()
 exportLock(true);let dirName='',done=0
 try{
  if(!zip){
   let base=await showDirectoryPicker({mode:'readwrite'})
   dirName='随附-'+new Date().toISOString().replace(/\D/g,'').slice(0,14)+'-'+crypto.getRandomValues(new Uint16Array(1))[0]
   try{await base.getDirectoryHandle(dirName);throw Error('duplicate')}catch(e){if(e.name!=='NotFoundError')throw e}
   const dir=await base.getDirectoryHandle(dirName,{create:true})
   for(let f of list){
    const handle=await dir.getFileHandle(f.name,{create:true})
    const wr=await handle.createWritable()
    try{await wr.write(f.file);await wr.close()}catch(e){try{await wr.abort()}catch{}throw e}
    done++
   }
   tip('已写入「'+dirName+'」共 '+list.length+' 份。打开该文件夹，按 Ctrl + A 全选后一起拖进 GPT。')
  }else{
   const map={}
   for(let f of list)map[f.name]=new Uint8Array(await f.file.arrayBuffer())
   const data=fflate.zipSync(map,{level:0})
   const url=URL.createObjectURL(new Blob([data],{type:'application/zip'}))
   const a=make('a','');a.href=url;a.download='随附-'+list.length+'份文件.zip';document.body.append(a);a.click();a.remove()
   setTimeout(()=>URL.revokeObjectURL(url),60000)
   tip('已生成 '+list.length+' 份文件的 ZIP。请先解压，进入文件夹按 Ctrl + A，再把所有文件一起拖入 GPT。')
  }
 }catch(e){tip(e.name==='AbortError'?'已取消。':(done?'仅写入 '+done+' 份，请检查输出目录。':'')+'导出失败，请确认文件仍在原位置，或改用下载 ZIP。')}
 finally{exportLock(false)}
}
$('saveZip').onclick=()=>exportFiles(true)
$('saveDir').onclick=()=>exportFiles(false)
$('demo').onclick=()=>example('all')
initFiles()
initContext()
initDesktop()
$('aboutDesk').hidden=!desktop
if(desktop)start(null,[]);else example('revision')
