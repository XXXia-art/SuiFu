// Local practice only. Never read the OS clipboard, enumerate files or send data.
const shell=$('island'),button=$('power'),prefs=$('preferences'),head=$('head'),stud=$('stud')
const defaultKey=['Ctrl','Alt','L'],isStudio=()=>document.body.dataset.scene==='studio'
const exampleItems=['聊天记录.png','客户需求.pdf','用料清单.xlsx','参考图.jpg','说明.docx','图纸.step','零件.zip','清单.txt','汇报.pptx','演示.mp4','语音.mp3']
let active=true,binding=defaultKey,listening=false,tray=false,closed=false,hold=null,skipClick=false,triggered=false
let view=dimensions('idle'),scaleUI=1,anchorUI=null,frame=0,pressed=1,shown=[],sheetNo=0,lastCase='3',assetsReady=false
let panel=null,sheetSpeed=0
function validChord(keys){
 if(!Array.isArray(keys)||keys.length<2||keys.length>4)return false
 const vk=keys.at(-1),f=/^F([1-9]|1[0-2])$/.test(vk)
 return (f||/^[A-Z0-9]$/.test(vk))&&(/^(Ctrl Alt|Ctrl Shift|Alt Shift|Ctrl Alt Shift)$/.test(keys.slice(0,-1).join(' '))||f&&keys.length===2&&/^(Ctrl|Alt)$/.test(keys[0]))
}
try{
 const state=JSON.parse(localStorage.getItem('suifu.preview.09'))
 if(state&&validChord(state.keys)&&typeof state.on==='boolean'){binding=state.keys;active=state.on}
}catch{}
function saveDemo(){
 try{localStorage.setItem('suifu.preview.09',JSON.stringify({on:active,keys:binding}))}catch{}
}
function caps(el){
 el.replaceChildren(...binding.map(label=>{const k=document.createElement('kbd');k.textContent=label;return k}))
}
function note(message='',alert=false){
 $('tip').textContent=message
 $('tip').hidden=!message
 $('tip').classList.toggle('alert',alert)
}
function syncKeys(){
 listening=false;$('edit').classList.remove('listening')
 caps($('edit'));caps($('shortcut'))
 $('shortcut').prepend('在微信按 ');$('shortcut').append(' 唤出横线')
 describe($('edit'),'录入新的快捷键，当前 '+binding.join(' + '))
 $('defaults').hidden=binding.join()===defaultKey.join()
 head.title=binding.join(' + ')+'  ·  点袋身设置，拖动可移动'
 note()
}
function syncIsland(){
 const off=!active||closed,reporting=!$('status').hidden
 shell.hidden=!reporting&&(tray||closed)
 $('tray').hidden=!shell.hidden
 $('tray').textContent=closed?'重新打开随附':'显示随附'
 const hide=!isStudio()&&!reporting&&(stage===1||run||stage===0&&triggered)
 shell.classList.toggle('asleep',hide);shell.inert=hide
 shell.classList.toggle('paused',!active)
 button.setAttribute('aria-checked',String(active));button.title=active?'暂停快捷键':'启用快捷键'
 $('caption').textContent=closed?'已退出演示':!active?'快捷键已暂停':stage<0?'按快捷键或点一下唤出':'虚构对话'
 $('play').disabled=off;$('reset').disabled=off
 const here=$('steps').querySelector('.now')
 if(here&&(off||stage<0))here.lastChild.textContent=closed?'重新打开随附继续练习':!active?'开启快捷键继续练习':'点一下唤出横线'
 else if(here&&stage===0)here.lastChild.textContent='在消息之间点一下'
 $('sceneSwitch').querySelector('span').textContent=isStudio()?'微信选段演示':'文件袋'
}
function constrain(previous=view,t=1){
 const {w,h}=view
 let right,bottom
 if(isStudio()){
    const screen=$('display').getBoundingClientRect()
    const e=shapeEase(view,t),actualW=panel?.w??mixSize(previous.w,w,e)
    const actualH=panel?panel.body+82*panel.level**2:mixSize(previous.h,h,e)
    scaleUI=Math.min(2.45,(screen.width-58)/actualW,(screen.height-58)/actualH,(innerWidth-44)/Math.min(324,actualW+64))
    scaleUI=Math.max(.47,scaleUI)
    right=screen.left+(screen.width+actualW*scaleUI)/2
    bottom=screen.top+(screen.height+actualH*scaleUI)/2-4
 }else{
    const wide=panel?.w??w,tall=panel?panel.body+82*panel.level**2:h
    scaleUI=Math.min(1,(innerWidth-22)/wide,(innerHeight-30)/tall)
    const where=anchorUI||[innerWidth-(innerWidth<540?17:32),innerWidth<540?102:110]
    right=clamp(where[0],wide*scaleUI+9,innerWidth-9)
    bottom=clamp(where[1],tall*scaleUI+12,innerHeight-20)
 }
 Object.assign(shell.style,{width:w+'px',height:h+'px',top:Math.round(bottom-h)+'px',left:Math.round(right-w)+'px',transform:'scale('+scaleUI+')'})
}
function redraw(){
 if(assetsReady)paintPocket($('art'),view,view,1,Math.ceil(Math.min(4,devicePixelRatio*scaleUI*1.3)),pressed,panel)
}
function placeSheet(){
 const tools=$('toolTabs')
 shell.classList.toggle('retracting',!!panel&&prefs.hidden)
 prefs.inert=tools.inert=prefs.hidden
 if(!panel){
   for(const el of [prefs,tools])el.style.transform=el.style.opacity=el.style.clipPath=''
   return
 }
 const dx=344-panel.w
 prefs.style.transform='translate('+dx+'px,'+(84-panel.body+111-panel.lift)+'px)'
 prefs.style.clipPath='inset(-2px -6px '+Math.max(0,107-panel.lift)+'px)'
 prefs.style.opacity=clamp((panel.level-.5)*3,0,1)
 tools.style.transform='translate('+dx+'px,'+(84-panel.body)+'px)'
 tools.style.opacity=clamp((panel.expansion-.71)*4.5,0,1)
}
function animateFrom(previous,smooth){
 cancelAnimationFrame(frame)
 if(!assetsReady)return
 const motion=smooth&&!reduce.matches&&!document.body.classList.contains('film')
 const opening=view.mode==='settings',closing=previous.mode==='settings'&&view.mode==='idle'
 if(motion&&(opening&&previous.mode!=='settings'||closing)){
   const goal=opening?1:0,omega=Math.PI*2/.24
   const origin=panel??{level:1-goal,expansion:1-goal,w:previous.w,body:previous.body}
   panel=origin
   let last=performance.now()
   function move(now){
     const dt=Math.max(0,(now-last)/1000),offset=panel.level-goal
     const k=sheetSpeed+omega*offset,decay=Math.exp(-omega*dt)
     last=now;sheetSpeed=(sheetSpeed-k*omega*dt)*decay
     const level=goal+(offset+k*dt)*decay
     if(reduce.matches||Math.abs(level-goal)<.0007&&Math.abs(sheetSpeed)<.025){
       panel=null;sheetSpeed=0
     }else{
       panel=sheetGeometry(level,origin,opening);frame=requestAnimationFrame(move)
     }
     placeSheet();constrain();redraw()
   }
   move(last);return
 }
 panel=null;sheetSpeed=0;placeSheet();constrain()
 if(!motion||opening){redraw();return}
 let start
 const length=view.mode==='loaded'?460:330
 const ratio=Math.ceil(Math.min(4,devicePixelRatio*scaleUI*1.3))
 if(isStudio())constrain(previous,0)
 function animate(now){
   start??=now
   const u=Math.min(1,(now-start)/length)
   if(isStudio())constrain(previous,u)
   paintPocket($('art'),view,previous,u,ratio,pressed)
   if(u<1)frame=requestAnimationFrame(animate)
 }
 frame=requestAnimationFrame(animate)
}
function describe(el,text){el.title=text;el.setAttribute('aria-label',text)}
function setCase(key,title){
 for(const pick of $('cases').querySelectorAll('button'))pick.setAttribute('aria-pressed',String(key===pick.dataset.case))
 $('studioNote').textContent=title
}
function present(mode,smooth=true){
 const previous=view
 const open=mode==='settings',load=mode==='loaded',sealed=mode==='sealed',alert=mode==='alert'
 if(!open&&listening)syncKeys()
 view=dimensions(mode,shown,sheetNo,active)
 const many=load&&view.pages>1
 shell.dataset.mode=mode
 shell.classList.toggle('small',view.small);shell.classList.toggle('reporting',load||sealed||alert)
 shell.classList.toggle('expanded',open)
 prefs.hidden=$('toolTabs').hidden=!open
 head.setAttribute('aria-expanded',String(open))
 $('warn').hidden=!alert
 $('slots').replaceChildren(...view.slots.map(slot=>{
    const place=document.createElement('span')
    place.title=slot.name;place.setAttribute('aria-label',slot.name);place.setAttribute('role','img');place.dataset.kind=slot.kind
    Object.assign(place.style,{left:slot.left+'px',width:'76px',height:slot.rise+30+'px',bottom:'54px'})
    return place
 }))
 $('pager').hidden=!many
 if(many){$('prev').disabled=sheetNo===0;$('next').disabled=sheetNo+1===view.pages;$('pg').textContent=(sheetNo+1)+' / '+view.pages}
 const status=$('status')
 status.hidden=!load&&!sealed&&!alert
 if(!alert)status.textContent=load?(shown.length>1?'已复制长图和 '+(shown.length-1)+' 份附件':'已复制长图'):sealed?'已复制':''
 status.classList.toggle('warning',alert)
 describe(head,open?'收起设置':load?'合上文件袋，右键设置':sealed?'查看本次文件':'点袋身设置，拖动可移动')
 describe(stud,open?'收起设置':alert?'收起提示':load?'再次复制全部 '+shown.length+' 项':sealed?'查看本次文件':active?'在微信中选段':'启用快捷键')
 if(isStudio()){
   if(load)setCase(String(shown.length),many?'用左右箭头查看附件，点金属扣模拟复制全部 '+shown.length+' 项。':'点右侧金属扣，试试复制和合盖。')
   if(mode==='idle')setCase('empty',active?'点加号装入示例文件，点袋身打开设置。':'快捷键已暂停，点袋身打开设置。')
   if(sealed)setCase('sealed','点一下袋扣，重新查看这批文件。')
   if(open)setCase('settings','点按键录入新组合，按 Esc 取消。')
 }
 if(smooth&&!reduce.matches&&!document.body.classList.contains('film')){
   for(const part of [$('warn'),$('pager')])if(!part.hidden){
     part.getAnimations().forEach(a=>a.cancel())
     part.animate([{opacity:0},{opacity:0,offset:.54},{opacity:1}],{duration:320})
   }
 }
 syncIsland();constrain();animateFrom(previous,smooth)
}
function expand(value){
 if(value){
    if(!prefs.hidden)return
    waitFlag++;present('settings')
 }else if(!prefs.hidden){waitFlag++;present('idle')}
}
function hideNotice(){
 waitFlag++
 if(!prefs.hidden||view.mode!=='idle'||view.caption!==(active?'':'已暂停'))present('idle')
 else if(document.body.dataset.step)syncIsland()
}
function seal(){
 waitFlag++;present('sealed')
 if(!isStudio())later(1850,hideNotice)
}
function later(duration,fn){
 const stamp=++waitFlag
 function tick(){
    if(stamp!==waitFlag)return
    if(shell.matches(':hover')&&!run&&$('warn').hidden){setTimeout(tick,520);return}
    fn()
 }
 setTimeout(tick,duration)
}
function report(text,kind){
 waitFlag++
 if(kind==='warn'){
    $('warn').querySelector('span').textContent=text
    $('status').textContent=text;present('alert')
 }else{
    shown=packed.map(f=>f[0]);sheetNo=0
    if(shown.length)present('loaded')
 }
}
function notice(text,kind='done',duration=3200){
 report(text,kind)
 later(duration,kind==='warn'?hideNotice:seal)
}
function record(){
 if(listening){syncKeys();return}
 expand(true);listening=true
 $('edit').textContent='请按组合键';$('edit').classList.add('listening')
 $('defaults').hidden=true;note()
 describe($('edit'),'请按组合键，按 Esc 取消');$('edit').focus({preventScroll:true})
}
function pageBy(delta){
 if(view.mode!=='loaded'||sheetNo+delta<0||sheetNo+delta>=view.pages)return
 sheetNo+=delta;present('loaded')
 if(!isStudio())later(6000,seal)
}
function studioCase(key,animate=true){
 if(!isStudio())return
 waitFlag++;closed=false;tray=false
 if(key==='empty'){shown=[];sheetNo=0;present('idle',animate);return}
 if(key==='settings'){present('settings',animate);return}
 if(key==='sealed'){if(!shown.length)shown=exampleItems.slice(0,3);present('sealed',animate);return}
 shown=exampleItems.slice(0,Number(key));lastCase=key;sheetNo=0;present('loaded',animate)
}
function switchScene(next){
 waitFlag++;version++;run=false;triggered=false;hold=null;anchorUI=null;tray=false;closed=false
 document.body.dataset.scene=next
 reset();resize()
 if(isStudio())studioCase('3')
 else{shown=[];present('idle',false);reset()}
}
function shortcutInput(e){
 if(e.key==='Escape'&&(!prefs.hidden||listening)){
  e.preventDefault()
  if(listening)syncKeys();else expand(false)
  return true
 }
 if((e.key==='ArrowRight'||e.key==='ArrowLeft')&&view.mode==='loaded'&&view.pages>1){
    e.preventDefault();pageBy(e.key==='ArrowRight'?1:-1);return true
 }
 const code=e.code.replace(/^(Key|Digit)/,'')
 const keys=[e.ctrlKey&&'Ctrl',e.altKey&&'Alt',e.shiftKey&&'Shift',code].filter(Boolean)
 if(listening){
  e.preventDefault()
  if(e.repeat||/^(Control|Alt|Shift|Meta)/.test(code))return true
  if(e.metaKey||!validChord(keys)){note('试试 Ctrl + Alt 加字母、数字或 F 键',true);return true}
  binding=keys;syncKeys();constrain();saveDemo();return true
 }
 if(active&&!closed&&!e.metaKey&&keys.join()===binding.join()){
  e.preventDefault()
  if(!e.repeat){
   if(isStudio())switchScene('wechat')
   const cancel=stage===1||stage===0&&triggered
   expand(false);triggered=!cancel
   reset(true,cancel);port.focus({preventScroll:true})
  }
  return true
 }
 if(isStudio()){
    if(e.key==='Escape')studioCase('empty')
    return true
 }
 return false
}
head.onclick=()=>{
 if(skipClick){skipClick=false;return}
 if(view.mode==='loaded')seal()
 else if(view.mode==='sealed'){waitFlag++;present('loaded');if(!isStudio())later(3200,seal)}
 else expand(prefs.hidden)
}
head.onpointerdown=e=>{
 if(e.button!==0)return
 skipClick=false
 if(isStudio())return
 const r=shell.getBoundingClientRect()
 hold=[e.clientX,e.clientY,r.right,r.bottom];head.setPointerCapture(e.pointerId)
}
head.onpointermove=e=>{
 if(!hold)return
 const dx=e.clientX-hold[0],dy=e.clientY-hold[1]
 if(!skipClick&&Math.hypot(dx,dy)<5)return
 skipClick=true;anchorUI=[hold[2]+dx,hold[3]+dy];constrain()
}
head.onpointercancel=head.onpointerup=()=>{hold=null}
stud.onpointerdown=()=>{pressed=.924;redraw()}
stud.onpointerenter=()=>{pressed=1.045;redraw()}
stud.onpointerleave=stud.onpointercancel=stud.onpointerup=()=>{pressed=1;redraw()}
stud.onclick=()=>{
 switch(view.mode){
 case 'alert':hideNotice();break
 case 'settings':expand(false);break
 case 'loaded':seal();break
 case 'sealed':waitFlag++;present('loaded');if(!isStudio())later(3200,seal);break
 case 'idle':
   if(!active)expand(true)
   else if(isStudio())studioCase(lastCase)
   else{triggered=true;reset(true);port.focus({preventScroll:true})}
   break
 }
}
$('prev').onclick=()=>pageBy(-1);$('next').onclick=()=>pageBy(1)
shell.onwheel=e=>{if(view.pages>1&&view.mode==='loaded'){e.preventDefault();pageBy(e.deltaY>0?1:-1)}}
shell.oncontextmenu=e=>{e.preventDefault();expand(true)}
$('edit').onclick=record
button.onclick=()=>{
 active=!active;triggered=false;syncKeys();saveDemo()
 if(!isStudio()){reset(true,false,true);present('settings',false)}
 else syncIsland()
}
$('defaults').onclick=()=>{binding=defaultKey;syncKeys();saveDemo();$('edit').focus({preventScroll:true})}
$('minimize').onclick=()=>{expand(false);tray=true;syncIsland();if(isStudio())setCase('','已收起。点上方的“显示随附”返回。')}
$('quit').onclick=()=>{expand(false);closed=true;reset(true,true);if(isStudio())setCase('','已退出演示。点上方按钮重新打开。')}
$('tray').onclick=()=>{tray=false;closed=false;triggered=false;present('idle');draw()}
document.addEventListener('pointerdown',e=>{if(!shell.contains(e.target)&&!isStudio())expand(false)},true)
addEventListener('resize',()=>{constrain();redraw()})
addEventListener('blur',()=>{if(!isStudio())expand(false)})
for(const el of $('cases').children)el.onclick=()=>studioCase(el.dataset.case)
$('sceneSwitch').onclick=()=>switchScene(isStudio()?'wechat':'studio')
syncKeys()
materials.then(()=>{assetsReady=true;present('idle',false)})
