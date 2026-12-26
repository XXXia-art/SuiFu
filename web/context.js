// Keep one ordered list for the review UI, the PNG margin and every output route.
// Use message position whenever known, otherwise keep the selected list order.
const sourceAnchors=new WeakMap()
const code=i=>String(i).padStart(2,'0')
const rowHeight=z=>z.height||z.h||Math.max(20,$('shot').naturalWidth*.045)
const rowWidth=z=>z.width||z.w||$('shot').naturalWidth*.45
const centerOf=z=>z?z.y+rowHeight(z)/2:Infinity
const positions=m=>m.hit?[m.hit,...(m.repeats||[])]:[]
const inOrder=(a,b)=>centerOf(a.hit)-centerOf(b.hit)||(a.hit?.x||0)-(b.hit?.x||0)||a.key-b.key
const overlaps=(a,b)=>Math.abs(centerOf(a)-centerOf(b))<Math.min(rowHeight(a),rowHeight(b))*.48 &&
    Math.abs(a.x+rowWidth(a)/2-b.x-rowWidth(b)/2)<Math.max(rowWidth(a),rowWidth(b))*.53
function orderedFiles(){
 const chosen=pool.filter(m=>m.selected).sort(inOrder)
 return chosen.map((entry,i)=>{
  const id=code(i+2)
  const base=entry.file.name.replace(/[\\/:*?"<>|\u0000-\u001f\u202a-\u202e\u2066-\u2069]/g,'_')
  const name=id+'_'+(base.length>135?base.slice(0,72)+'…'+base.slice(-61):base)
  return {file:entry.file,name,id,entry,rows:positions(entry)}
 })
}
// Accept only coordinates attached to this exact capture, never the next order.
// Repeated messages referencing identical bytes can share a single file number.
function reconcileRows(m,lines){
 const source=sourceAnchors.get(m.file)
 const w=$('shot').naturalWidth,h=$('shot').naturalHeight
 const rows=[]
 if(source&&source.pic===shot){
  for(const box of source.boxes||[]){
   if(!Array.isArray(box)||box.length!==4||!box.every(Number.isInteger))continue
   const [x,y,width,height]=box
   if(x<0||y<0||width<12||height<12||x+width>w||y+height>h)continue
   const hit={x,y,width,height}
   if(!rows.some(r=>overlaps(r,hit)))rows.push(hit)
  }
 }
 if(rows.length){
  rows.sort((a,b)=>a.y-b.y||a.x-b.x)
  if(m.hit){
   const i=rows.findIndex(z=>centerOf(m.hit)>=z.y-6&&centerOf(m.hit)<=z.y+z.height+6)
   if(i!==-1)rows[i]=m.hit
   else m.disputed=true
  }
  m.hit=rows[0];m.repeats=rows.slice(1);m.direct=true
 }else if(!m.image&&m.hit){
  const others=lines.filter(z=>norm(z.text)===norm(m.file.name)&&!overlaps(z,m.hit))
  if(others.length){m.choices=[m.hit,...others];m.hit=null;m.disputed=true}
 }
}
function pinRows(m,rows){
 rows.sort((a,b)=>centerOf(a)-centerOf(b)||a.x-b.x)
 m.hit=rows[0]||null
 m.repeats=rows.slice(1)
 m.manual=true;m.userSet=true
 m.selected=!!m.hit
}
// Rebuilding the candidate pool must not undo a decision for this screenshot.
// A fresh capture gets a new map, even if filenames or dimensions coincide.
let choices=new Map(),placement=null
function rememberChoices(pic,files){
 if(!pic||pic!==shot||!files.length){choices.clear();return}
 const kept=new Set(files)
 for(const f of choices.keys())if(!kept.has(f))choices.delete(f)
 for(const m of pool)if(kept.has(m.file)&&m.userSet)
   choices.set(m.file,{selected:m.selected,manual:m.manual,rows:positions(m),conflict:m.conflict})
}
function restoreChoices(){
 for(const m of pool){
  const prior=choices.get(m.file)
  if(!prior||m.error)continue
  if(prior.manual)pinRows(m,prior.rows.slice())
  if(m.conflict&&!prior.conflict&&prior.selected&&!prior.manual)continue
  m.userSet=true;m.selected=prior.selected
 }
}
function showRow(m,index=0){
 const hit=positions(m)[index]
 if(!hit)return
 const img=$('shot'), scroller=$('dropShot')
 scroller.scrollTop=Math.max(0,centerOf(hit)*img.clientHeight/img.naturalHeight-scroller.clientHeight/2+14)
 if(scroller.getBoundingClientRect().bottom>innerHeight||scroller.getBoundingClientRect().top<0)
  $('left').scrollIntoView({block:'center'})
 const el=$('marks').querySelector('[data-point="'+m.key+'-'+index+'"]')
 if(el){el.classList.remove('pulse');void el.offsetHeight;el.classList.add('pulse')}
}
function stopPlacement(){
 placement=null
 $('placeBar').hidden=true
 $('frame').classList.remove('placing')
 $('dropShot').removeAttribute('tabindex')
}
function beginPlacement(m,action='move',index=0){
 if(!shot||busy||saving||m.error)return
 const current=m.hit?index:0
 resetArm()
 placement={m,action,index:current}
 $('placeBar').hidden=false
 $('pinText').textContent='在图中点选「'+m.file.name+'」对应的消息'
 $('pinAgain').hidden=!m.hit||action==='add'||positions(m).length>=12
 $('pinRemove').hidden=positions(m).length<2||action==='add'
 $('frame').classList.add('placing')
 $('dropShot').tabIndex=0;$('dropShot').focus({preventScroll:true})
 if(m.hit&&action!=='add')showRow(m,index)
 $('left').scrollIntoView({block:'nearest'})
}
function finishPlacement(rows){
 if(!placement)return
 const m=placement.m
 markEdited();pinRows(m,rows)
 stopPlacement()
 tip(defaults);render()
 status('已按你标的位置更新附件顺序。请预览导出长图，确认对应关系。')
 if(m.hit)showRow(m)
}
function pickPosition(e){
 if(!placement)return
 const {m,action,index}=placement,img=$('shot'),r=img.getBoundingClientRect()
 const x=(e.clientX-r.left)*img.naturalWidth/r.width,y=(e.clientY-r.top)*img.naturalHeight/r.height
 if(x<0||y<0||x>img.naturalWidth||y>img.naturalHeight)return
 const rad=Math.min(16,img.naturalWidth/30,img.naturalHeight/12)
 const hit={x:Math.max(0,x-rad),y:Math.max(0,y-rad),width:2*rad,height:2*rad,point:true}
 const rows=positions(m)
 if(action==='add')rows.push(hit)
 else rows[index]=hit
 if(rows.some(a=>a!==hit&&overlaps(a,hit))){
  $('pinText').textContent='这条消息已经标过了。请点另一处，或取消。';return
 }
 finishPlacement(rows)
}
function initContext(){
 $('pinCancel').onclick=stopPlacement
 $('pinAgain').onclick=()=>{
  if(!placement)return
  placement.action='add'
  $('pinText').textContent='点选「'+placement.m.file.name+'」再次出现的位置'
  $('pinAgain').hidden=$('pinRemove').hidden=true
 }
 $('pinRemove').onclick=()=>{if(placement)finishPlacement(positions(placement.m).filter((_,i)=>i!==placement.index))}
 document.addEventListener('keydown',e=>{if(e.key==='Escape'&&placement&&!$('viewer').open)stopPlacement()})
 $('numbered').onchange=()=>{
  markEdited();stopPlacement();tip(defaults)
  if($('numbered').checked&&shot&&pool.some(m=>m.deferPlacement)){
   start(shot,pool.map(m=>m.file));return
  }
  render()
 }
 $('viewOutput').onclick=()=>{
  if(!readyOutput())return
  const top=prepared.files[0]
  if(!prepared.url)prepared.url=URL.createObjectURL(top.file)
  view(top.file,prepared.url,true)
 }
}
