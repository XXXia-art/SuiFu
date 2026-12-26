'use strict'
const $=id=>document.getElementById(id), port=$('port'),ink=$('ink'),image=$('chat'),ctx=ink.getContext('2d')
const W=724,H=1526,inkColor='#1c2437',paper='#f5f1e8',blue='#2563eb'
const files=[
 [256,406,'旧方案-A.png'],[658,808,'导轨座-B.png'],[956,1037,'验收要求.pdf'],[1288,1369,'用料清单.csv']
]
const binary=value=>Uint8Array.from(atob(value),c=>c.charCodeAt(0))
const atlas=binary(sample.numerals)
const reduce=matchMedia('(prefers-reduced-motion: reduce)')
const strong=matchMedia('(forced-colors: active)')
const s0=[16,108,25,108,35,108,43,108,47,108,49,111,51,115,62,140,65,149,72,151,76,142,109,48,112,38,118,32,128,32,206,32]
const s1=[30,94,36,100,42,106,48,112,52,116,56,120,60,124,82,146,86,150,90,150,94,146,178,48,181,44,184,41,188,36,188,36]
function root(t=0){
 const pts=s0.map((v,i)=>v+(s1[i]-v)*t)
 const chunk=n=>pts.splice(0,n).join(' ')
 return 'M'+chunk(2)+'C'+chunk(6)+'C'+chunk(6)+'L'+chunk(2)+'C'+chunk(6)+'L'+chunk(2)+'C'+chunk(6)+'L'+chunk(2)
}
const writing=[new Path2D(root()),...Array.from($('num').children,p=>new Path2D(p.getAttribute('d')))]
const clamp=(v,lo,hi)=>Math.max(lo,Math.min(hi,v))
let width,height,scale,hover=null,actualX=0,x=0,y=482,anchor=null,press=null,stage=0,version=0,run=false,motion=0,packed=[],last=null
let waitFlag=0,scrollLock=null
const position=n=>n*scale-port.scrollTop
const at=clientY=>clamp(Math.round((clientY-image.getBoundingClientRect().top)/scale),0,H)
function line(edge,moving,hint){
 if(edge<-.51||edge>height+.51)return
 const color=strong.matches?(moving?'#0060df':'#000000'):moving?blue:inkColor
 const w=(press&&moving?32:36),d=1
 const ox=moving?clamp(actualX-2,8,width-w-9):11
 const above=edge+w*.58>=height,oy=above?edge-w*.76:edge-w*32/220
 const stroke=strong.matches?2.7:1.45
 ctx.save()
 ctx.lineJoin=ctx.lineCap='round'
 for(const outline of [true,false]){
  ctx.strokeStyle=outline?paper:color
  ctx.lineWidth=stroke+(outline?2:0)
  ctx.beginPath()
  if(ox>12){ctx.moveTo(0,edge);ctx.lineTo(ox-4,edge)}
  ctx.moveTo(above?0:ox+w*.60,edge);ctx.lineTo(width,edge);ctx.stroke()
 }
 for(const a of [5,width-5]){
  ctx.fillStyle=paper;ctx.beginPath();ctx.arc(a,edge,4.3,0,Math.PI*2);ctx.fill()
  ctx.beginPath();ctx.arc(a,edge,3.2,0,Math.PI*2)
  if(moving){ctx.strokeStyle=color;ctx.stroke()}else{ctx.fillStyle=color;ctx.fill()}
 }
 ctx.save();ctx.translate(ox,oy);ctx.scale(w/220,w/220)
 for(const halo of [true,false])for(const [i,path] of writing.entries()){
   ctx.strokeStyle=halo?paper:color
   ctx.lineWidth=(halo?[28,25,18]:[10,9.5,6.5])[i];ctx.stroke(path)
 }
 ctx.restore()
 if(moving||Math.abs(edge-position(y))>34){
  ctx.font='15px "Noto Serif CJK SC","Songti SC",SimSun,serif'
  const tw=ctx.measureText(hint).width+11
  const tx=ox+w>width-tw-18?12:width-tw-12,ty=edge>=27?edge-26:edge+3
  ctx.fillStyle='#f5f1e8f8';ctx.beginPath();ctx.roundRect(tx,ty,tw,23,11.5);ctx.fill()
  ctx.fillStyle=color;ctx.textBaseline='middle';ctx.textAlign='center';ctx.fillText(hint,tx+tw/2,ty+12)
 }
 ctx.restore()
}
function draw(){
 if(!width)return
 ctx.clearRect(0,0,width,height)
 if(stage<0||stage>1)return
 if(anchor!==null){
  const t=position(anchor),end=position(y)
  const lo=clamp(Math.min(t,end),0,height),hi=clamp(Math.max(t,end),0,height)
  ctx.fillStyle='rgba(28,36,55,.157)';ctx.fillRect(0,0,width,lo);ctx.fillRect(0,hi,width,height-hi)
  line(t,false,'起')
  if(Math.abs(t-end)>1)line(end,true,t<0?'↑  止':t>height?'↓  止':'止')
  else if(Math.abs(actualX-11)>43){
    const size=36
    ctx.save();ctx.translate(clamp(actualX-2,8,width-45),end-size*32/220);ctx.scale(size/220,size/220)
    ctx.lineCap=ctx.lineJoin='round'
    for(const back of [true,false])for(const [i,path] of writing.entries()){
     ctx.strokeStyle=back?paper:blue;ctx.lineWidth=(back?[28,25,18]:[10,9.5,6.5])[i];ctx.stroke(path)
    }
    ctx.restore()
  }
 }else line(position(y),true,'起')
}
function glide(){
 motion=0
 actualX+=(x-actualX)*.26
 if(Math.abs(x-actualX)<.25||reduce.matches||press)actualX=x
 else motion=requestAnimationFrame(glide)
 draw()
}
function resize(){
 width=port.clientWidth;height=port.clientHeight;scale=image.getBoundingClientRect().height/H
 const ratio=Math.min(3,devicePixelRatio||1)
 ink.width=Math.round(width*ratio);ink.height=Math.round(height*ratio)
 ctx.setTransform(ratio,0,0,ratio,0,0)
 if(actualX<=0||actualX>width)actualX=x=width*.64
 if(hover!==null&&!run)y=at(hover)
 draw()
}
function go(n){
 stage=n;document.body.dataset.step=n
 for(const li of $('steps').children)li.classList.toggle('now',Number(li.dataset.i)===Math.max(0,n))
 port.classList.toggle('active',n===0||n===1)
 $('paste').hidden=n!==2||run
 $('play').hidden=n===2&&!run
 $('play').querySelector('path').setAttribute('d',run?'M7 7H17V17H7Z':'M8 5 19 12 8 19Z')
 $('play').querySelector('span').textContent=run?'停止播放':n===3?'再看一次':'播放示例'
 $('received').hidden=n!==3
 $('caption').textContent=n<0?'按快捷键或点一下唤出':'虚构对话'
 draw()
}
function reset(keep=false,off=false){
 version++;run=false;hover=null;press=null;anchor=null;packed=[];last=null
 hideNotice();$('export').removeAttribute('src');$('attachments').replaceChildren()
 if(!keep){port.scrollTop=Math.max(0,Math.round(482*scale-height*.37));scrollLock=port.scrollTop}
 y=keep?at(port.getBoundingClientRect().top+height*.45):482
 actualX=x=width*.64
 go(off?-1:0)
}
function hideNotice(){
 waitFlag++;$('status').hidden=true
}
const ease=x=>1-(1-clamp(x,0,1))**3
function notice(text,kind='done',duration=1450,focusX=x,focusY=position(y)){
 const el=$('status'),stamp=++waitFlag
 el.classList.toggle('warning',kind==='warn')
 el.querySelector('span').textContent=text
 el.hidden=false;el.style.opacity='1'
 const w=el.offsetWidth,h=el.offsetHeight
 el.style.left=clamp(focusX-w/2,6,width-w-6)+'px'
 el.style.top=clamp(focusY+12+h>height?focusY-12-h:focusY+12,6,height-h-6)+'px'
 const begin=performance.now()
 function show(t){
  if(stamp!==waitFlag)return
  const elapsed=t-begin
  const done=kind==='done'?(reduce.matches?1:ease(elapsed/235)):0
  $('rad').setAttribute('d',root(done))
  $('rad').setAttribute('stroke-width',10+8*done)
  $('num').style.opacity=1-done
  if(elapsed>=duration){el.hidden=true;return}
  if(!reduce.matches)el.style.opacity=Math.min(ease((elapsed+30)/110),ease((duration-elapsed)/230))
  requestAnimationFrame(show)
 }
 show(begin)
}
function exportImage(lo,hi,selected){
 const frame=document.createElement('canvas')
 frame.width=W+(selected.length?68:0);frame.height=hi-lo
 const g=frame.getContext('2d')
 g.drawImage(image,0,lo,W,hi-lo,0,0,W,hi-lo)
 if(selected.length){
  const strip=g.createImageData(68,hi-lo),px=strip.data
  const blend=(n,c,a)=>{for(let i=0;i<3;i++)px[n*4+i]=Math.floor((px[n*4+i]*(255-a)+c[i]*a+127)/255)}
  const navy=[28,36,55],accent=[37,99,235]
  for(let i=0;i<68*(hi-lo);i++){px.set([245,241,232,255],4*i);if(i%68===0)blend(i,navy,28)}
  selected.forEach(([from,to],k)=>{
    const mid=Math.floor((from+to)/2)-lo,base=clamp(mid-18,0,hi-lo-36)
    for(let i=0;i<17;i++){
     let index=mid*68+i
     px.set([245,241,232,255],4*index);blend(index,accent,225)
    }
    for(let i=-3;i<=3;i++)for(let j=-3;j<=3;j++){
     const dist=i*i+j*j
     if(dist<=8){
      const index=(mid+j)*68+16+i
      px.set([245,241,232,255],4*index);blend(index,accent,dist<=5?255:105)
     }
    }
    for(let i=0;i<2;i++)for(let yy=0;yy<36;yy++)for(let xx=0;xx<24;xx++){
     const digit=i===0?0:k+2,alpha=atlas[yy*240+digit*24+xx]
     if(alpha)blend((base+yy)*68+20+16*i+xx,navy,alpha)
    }
  })
  g.putImageData(strip,W,0)
 }
 return frame.toDataURL('image/png')
}
function pick(mark){
 if(stage<0||stage>=2||!scale)return
 y=clamp(Math.round(mark),0,H)
 hideNotice()
 if(anchor===null){anchor=y;go(1);return}
 const lo=Math.min(anchor,y),hi=Math.max(anchor,y)
 if(hi-lo<18){notice('两笔太近，请移到下一处空隙','warn',1800);return}
 const selected=files.filter(([u,v])=>u>=lo&&v<=hi)
 const crossed=files.some(([u,v])=>u<hi&&v>lo&&(u<lo||v>hi))
 if(crossed){
  if(files.some(([u,v])=>u<anchor&&v>anchor)){anchor=null;go(0)}
  notice('横线经过附件，请点在消息之间','warn',1850)
  return
 }
 last=[lo,hi];const shot=exportImage(lo,hi,selected)
 packed=[['01_聊天记录.png',shot],...selected.map(([a,b,n],i)=>[String(i+2).padStart(2,'0')+'_'+n,'data:application/octet-stream;base64,'+sample[n]])]
 $('export').src=shot
 $('total').textContent='1 张长图'+(selected.length?'  +  '+selected.length+' 份附件':'')
 go(2)
 notice(selected.length?'长图  +  '+selected.length+' 份附件':'仅长图')
}
function download(index){
 if(!packed[index])return
 const a=document.createElement('a')
 a.download=packed[index][0];a.href=packed[index][1];document.body.append(a);a.click();a.remove()
}
function receive(){
 if(stage!==2||!packed.length)return
 hideNotice()
 const list=$('attachments')
 list.replaceChildren()
 for(const [k,[name]] of packed.entries()){
   const btn=document.createElement('button')
   btn.innerHTML='<b></b><span></span><svg aria-hidden="true" viewBox="0 0 20 20"><path d="M10 2v11m-5-5 5 5 5-5M3 13v4h14v-4"/></svg>'
   btn.querySelector('b').textContent=name.slice(0,2);btn.querySelector('span').textContent=name.slice(3)
   btn.title='保存 '+name;btn.onclick=()=>download(k);list.append(btn)
 }
 go(3)
}
$('output').onclick=()=>download(0)
$('paste').onclick=receive
$('reset').onclick=()=>reset()
port.addEventListener('pointermove',e=>{
 if(run||press||stage<0||stage>=2||e.pointerType==='touch')return
 const r=port.getBoundingClientRect()
 hover=e.clientY;y=at(hover);x=e.clientX-r.left
 if(!motion)glide();else draw()
})
port.addEventListener('pointerdown',e=>{
 if(run||!e.isPrimary||e.button!==0)return
 if(stage<0){reset(true);return}
 if(stage>=2)return
 const r=port.getBoundingClientRect()
 press={id:e.pointerId,at:at(e.clientY),screen:e.clientY,scroll:port.scrollTop}
 actualX=x=e.clientX-r.left;y=press.at;port.setPointerCapture(e.pointerId);draw()
})
port.addEventListener('pointerup',e=>{
 const prev=press;press=null
 if(!prev||prev.id!==e.pointerId||Math.abs(prev.screen-e.clientY)>Math.max(32,height/7)||Math.abs(prev.scroll-port.scrollTop)>4)return
 hover=e.pointerType==='touch'?null:e.clientY
 pick(prev.at)
})
port.addEventListener('pointercancel',()=>press=null)
port.addEventListener('pointerleave',()=>hover=null)
port.addEventListener('scroll',()=>{
 if(!run&&!press&&stage>=0&&stage<2&&scrollLock!==port.scrollTop)y=at(hover??(port.getBoundingClientRect().top+height*.58))
 scrollLock=null
 draw()
},{passive:true})
port.addEventListener('contextmenu',e=>{e.preventDefault();reset(true,true)})
document.addEventListener('keydown',e=>{
 if(e.key==='Escape'){e.preventDefault();reset(true,true);return}
 if(e.ctrlKey&&e.altKey&&e.code==='KeyL'){e.preventDefault();reset(true);port.focus({preventScroll:true});return}
 if((e.metaKey||e.ctrlKey)&&e.code==='KeyV'){e.preventDefault();if(!run)receive();return}
 if(run||stage>=2||stage<0||e.target.tagName==='BUTTON')return
 if(e.key==='Enter'){e.preventDefault();pick(y);return}
 if(e.key==='ArrowUp'||e.key==='ArrowDown'){
   e.preventDefault();hover=null
   y=clamp(y+(e.key==='ArrowUp'?-1:1)*(e.shiftKey?32:2),0,H)
   if(position(y)<8||position(y)>height-8){port.scrollTop=y*scale-height/2;scrollLock=port.scrollTop}
   draw()
 }
})
window.addEventListener('resize',resize)
// Drive the exact same selection, rendering and paste simulation for the
// optional replay. No file reads, synthetic desktop input or clipboard access.
const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms))
async function play(){
 if(run){reset();return}
 reset()
 run=true;const ticket=version
 const good=()=>run&&version===ticket
 go(0)
 const tween=(ms,fn)=>new Promise(resolve=>{
  const start=performance.now()
  function frame(t){
    if(!good()){resolve();return}
    const p=reduce.matches?1:clamp((t-start)/ms,0,1)
    fn(p*p*(3-2*p));draw()
    if(p<1)requestAnimationFrame(frame)
    else resolve()
  }
  requestAnimationFrame(frame)
 })
 const from=Math.max(0,482*scale-height*.57),to=Math.max(0,1176*scale-height*.84)
 const initial=clamp(482-180,0,H)
 port.scrollTop=from;actualX=x=width*.63;y=initial
 await tween(880,t=>{actualX=x=width*(.63-.23*t);y=initial+(482-initial)*t})
 if(!good())return
 await pause(440);if(!good())return
 pick(482)
 await tween(500,t=>{actualX=x=width*(.40+.27*t);y=482+Math.min(120,height*.25/scale)*t})
 if(!good())return
 const old=y
 await tween(1700,t=>{
   port.scrollTop=from+t*(to-from)
   y=old+(1176-old)*t;actualX=x=width*(.67-.40*t)
 })
 if(!good())return
 await pause(920);if(!good())return
 pick(1176)
 await pause(1340);if(!good())return
 run=false;receive()
}
$('play').onclick=play
image.onload=()=>{
 resize();reset()
 document.documentElement.dataset.ready='true'
}
image.src='data:image/png;base64,'+sample['含清单订单.png']
