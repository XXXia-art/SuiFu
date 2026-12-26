// This offline rehearsal keeps only the switch and binding, separate from
// Windows. No real global shortcut, clipboard operations or chat data.
const shell=$('island'),button=$('power'),prefs=$('preferences'),head=$('head')
const defaultKey=['Ctrl','Alt','L']
let active=true,binding=defaultKey,listening=false,tray=false,closed=false,hold=null,skipClick=false,triggered=false
function validChord(keys){
 if(!Array.isArray(keys)||keys.length<2||keys.length>4)return false
 const vk=keys.at(-1),f=/^F([1-9]|1[0-2])$/.test(vk)
 return (f||/^[A-Z0-9]$/.test(vk))&&(/^(Ctrl Alt|Ctrl Shift|Alt Shift|Ctrl Alt Shift)$/.test(keys.slice(0,-1).join(' '))||f&&keys.length===2&&/^(Ctrl|Alt)$/.test(keys[0]))
}
try{
 const state=JSON.parse(localStorage.getItem('suifu.preview.08'))
 if(state&&validChord(state.keys)&&typeof state.on==='boolean'){binding=state.keys;active=state.on}
}catch{}
function saveDemo(){
 try{localStorage.setItem('suifu.preview.08',JSON.stringify({on:active,keys:binding}))}catch{}
}
function caps(el){
 el.replaceChildren(...binding.map(label=>{const k=document.createElement('kbd');k.textContent=label;return k}))
}
function syncIsland(){
 const off=!active||closed
 const reporting=!$('status').hidden
 shell.hidden=!reporting&&(tray||closed)
 $('tray').hidden=!shell.hidden
 $('tray').textContent=closed?'重新打开随附':'显示随附'
 const hide=!reporting&&(stage===1||run||stage===0&&triggered)
 shell.classList.toggle('asleep',hide)
 shell.inert=hide
 shell.classList.toggle('paused',!active)
 $('state').textContent=active?'已启用':'已暂停'
 button.setAttribute('aria-checked',String(active))
 button.title=active?'暂停快捷键':'启用快捷键'
 $('caption').textContent=closed?'已退出演示':!active?'快捷键已暂停':stage<0?'按快捷键或点一下唤出':'虚构对话'
 $('play').disabled=off
 $('reset').disabled=off
 if(off||stage<0)$('steps').querySelector('.now').lastChild.textContent=closed?'重新打开随附继续练习':!active?'打开胶囊开关继续练习':'点一下唤出横线'
 else if(stage===0)$('steps').querySelector('.now').lastChild.textContent='在消息之间点一下'
}
function note(message='',alert=false){
 $('tip').textContent=message||'有附件时自动一起复制'
 $('tip').classList.toggle('alert',alert)
}
function syncKeys(){
 listening=false;$('edit').classList.remove('listening')
 caps($('edit'));caps($('shortcut'))
 $('shortcut').prepend('在微信按 ');$('shortcut').append(' 唤出横线')
 head.title=binding.join(' + ')+'  ·  点按设置，拖动可移动'
 note()
}
function constrain(){
 if(!shell.style.top)return
 const wide=shell.classList.contains('expanded')?316:shell.classList.contains('reporting')?parseFloat(shell.style.getPropertyValue('--notice')):150
 const w=Math.min(innerWidth*.96,wide)
 shell.style.left=clamp(parseFloat(shell.style.left),w/2+4,innerWidth-w/2-4)+'px'
 shell.style.top=clamp(parseFloat(shell.style.top),4,innerHeight-178)+'px'
}
function expand(value){
 if(!value&&listening)syncKeys()
 head.setAttribute('aria-expanded',String(value))
 head.title=value?'收起设置，拖动可移动':binding.join(' + ')+'  ·  点按设置，拖动可移动'
 shell.classList.toggle('expanded',value);prefs.hidden=!value
 constrain()
}
function record(){
 if(listening){syncKeys();return}
 expand(true);listening=true
 $('edit').textContent='请按组合键';$('edit').classList.add('listening')
 note('例如 Ctrl + Alt + L，按 Esc 取消');$('edit').focus({preventScroll:true})
}
function shortcutInput(e){
 if(e.key==='Escape'&&(!prefs.hidden||listening)){
  e.preventDefault()
  if(listening)syncKeys();else expand(false)
  return true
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
   const cancel=stage===1||stage===0&&triggered
   expand(false);triggered=!cancel
   reset(true,cancel);port.focus({preventScroll:true})
  }
  return true
 }
 return false
}
head.onclick=()=>{if(skipClick){skipClick=false;return}expand(prefs.hidden)}
head.onpointerdown=e=>{
 if(e.button!==0)return
 skipClick=false
 const r=shell.getBoundingClientRect()
 hold=[e.clientX,e.clientY,r.left+r.width/2,r.top];head.setPointerCapture(e.pointerId)
}
head.onpointermove=e=>{
 if(!hold)return
 const dx=e.clientX-hold[0],dy=e.clientY-hold[1]
 if(!skipClick&&Math.hypot(dx,dy)<5)return
 skipClick=true;shell.style.left=hold[2]+dx+'px';shell.style.top=hold[3]+dy+'px';constrain()
}
head.onpointercancel=head.onpointerup=()=>{hold=null}
$('edit').onclick=record
button.onclick=()=>{
 active=!active;triggered=false;syncKeys();saveDemo();reset(true)
}
$('defaults').onclick=()=>{binding=defaultKey;syncKeys();saveDemo()}
$('minimize').onclick=()=>{expand(false);tray=true;syncIsland()}
$('quit').onclick=()=>{expand(false);closed=true;reset(true,true)}
$('tray').onclick=()=>{tray=false;closed=false;triggered=false;syncIsland();draw()}
document.addEventListener('pointerdown',e=>{if(!shell.contains(e.target))expand(false)},true)
addEventListener('resize',constrain)
addEventListener('blur',()=>expand(false))
syncKeys()
