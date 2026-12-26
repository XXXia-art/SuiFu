'use strict'
const $=id=>document.getElementById(id), port=$('port'),ink=$('ink'),image=$('chat'),ctx=ink.getContext('2d')
const W=724,H=1526
const files=[
 [256,406,'旧方案-A.png'],[658,808,'导轨座-B.png'],[956,1037,'验收要求.pdf'],[1288,1369,'用料清单.csv']
]
const binary=value=>Uint8Array.from(atob(value),c=>c.charCodeAt(0))
const atlas=binary(sample.numerals)
const reduce=matchMedia('(prefers-reduced-motion: reduce)')
const strong=matchMedia('(forced-colors: active)')
const clamp=(v,lo,hi)=>Math.max(lo,Math.min(hi,v))
let width,height,scale,hover=null,y=482,anchor=null,press=null,stage=0,version=0,run=false,packed=[],last=null
let waitFlag=0,scrollLock=null
const position=n=>n*scale-port.scrollTop
const at=clientY=>clamp(Math.round((clientY-image.getBoundingClientRect().top)/scale),0,H)
function line(edge,moving){
 if(edge<-.51||edge>height+.51)return
 const color=strong.matches?(moving?'#0060df':'#000'):moving?'#0a84ff':'#2ebcac'
 ctx.save()
 ctx.lineWidth=strong.matches?3:1.45
 ctx.strokeStyle=color
 ctx.beginPath();ctx.moveTo(9,edge);ctx.lineTo(width-9,edge);ctx.stroke()
 for(const a of [9,width-9]){
  ctx.fillStyle='#fff';ctx.beginPath();ctx.arc(a,edge,4.4,0,Math.PI*2);ctx.fill()
  ctx.fillStyle=color;ctx.beginPath();ctx.arc(a,edge,3.4,0,Math.PI*2);ctx.fill()
  if(moving){ctx.fillStyle='#fff';ctx.beginPath();ctx.arc(a,edge,1.65,0,Math.PI*2);ctx.fill()}
 }
 ctx.restore()
}
function draw(){
 if(!width)return
 ctx.clearRect(0,0,width,height)
 if(stage<0||stage>1||!active||closed)return
 if(anchor!==null)line(position(anchor),false)
 if(anchor===null||Math.abs(position(anchor)-position(y))>1)line(position(y),true)
}
function resize(){
 width=port.clientWidth;height=port.clientHeight;scale=image.getBoundingClientRect().height/H
 const ratio=Math.min(3,devicePixelRatio||1)
 ink.width=Math.round(width*ratio);ink.height=Math.round(height*ratio)
 ctx.setTransform(ratio,0,0,ratio,0,0)
 if(hover!==null&&!run)y=at(hover)
 draw()
}
function go(n){
 stage=n;document.body.dataset.step=n
 if(stage!==0)triggered=false
 for(const li of $('steps').children)li.classList.toggle('now',Number(li.dataset.i)===Math.max(0,n))
 port.classList.toggle('active',n===0||n===1)
 $('paste').hidden=n!==2||run
 $('play').hidden=n===2&&!run
 $('play').querySelector('path').setAttribute('d',run?'M7 7H17V17H7Z':'M8 5 19 12 8 19Z')
 $('play').querySelector('span').textContent=run?'停止播放':n===3?'再看一次':'播放示例'
 $('received').hidden=n!==3
 syncIsland()
 draw()
}
function reset(keep=false,off=false){
 version++;run=false;hover=null;press=null;anchor=null;packed=[];last=null
 hideNotice();$('export').removeAttribute('src');$('attachments').replaceChildren()
 if(!keep){port.scrollTop=Math.max(0,Math.round(482*scale-height*.37));scrollLock=port.scrollTop}
 y=keep?at(port.getBoundingClientRect().top+height*.45):482
 go(off||!active||closed?-1:0)
}
function hideNotice(){
 waitFlag++;$('status').hidden=true;shell.classList.remove('reporting')
 if(document.body.dataset.step)syncIsland()
}
const ease=x=>1-(1-clamp(x,0,1))**3
function report(text,kind){
 const el=$('status')
 el.classList.toggle('warning',kind==='warn')
 el.querySelector('path').setAttribute('d',kind==='warn'?'M12 2a10 10 0 1 0 .01 0M12 7v6m0 4v.1':'m4 12 5 5L20 6')
 el.querySelector('span').textContent=text
 shell.hidden=false;el.hidden=false;el.style.opacity='1';expand(false)
 shell.classList.add('reporting')
 shell.style.setProperty('--notice',Math.max(150,Math.ceil(el.querySelector('span').scrollWidth)+70)+'px')
 constrain();syncIsland()
}
function notice(text,kind='done',duration=1900){
 const stamp=++waitFlag
 report(text,kind)
 const begin=performance.now()
 function show(t){
  if(stamp!==waitFlag)return
  const elapsed=t-begin
  if(elapsed>=duration){hideNotice();return}
  if(!reduce.matches)$('status').style.opacity=Math.min(ease((elapsed+12)/155),ease((duration-elapsed)/160))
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
 if(hi-lo<18){notice('两条线太近，请移到下一处空隙','warn',1800);return}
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
 notice(selected.length?'已复制长图和 '+selected.length+' 份附件':'已复制长图')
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
 if(hover===e.clientY)return
 hover=e.clientY;y=at(hover);draw()
})
port.addEventListener('pointerdown',e=>{
 if(run||!active||closed||!e.isPrimary||e.button!==0)return
 expand(false)
 if(stage<0){reset(true);return}
 if(stage>=2)return
 press={id:e.pointerId,at:at(e.clientY),screen:e.clientY,scroll:port.scrollTop}
 y=press.at;port.setPointerCapture(e.pointerId);draw()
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
 if(shortcutInput(e))return
 if(e.key==='Escape'){e.preventDefault();reset(true,true);return}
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
 if(!active||closed)return
 if(run){reset();return}
 expand(false)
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
 port.scrollTop=from;y=initial
 await tween(880,t=>{y=initial+(482-initial)*t})
 if(!good())return
 await pause(440);if(!good())return
 pick(482)
 await tween(500,t=>{y=482+Math.min(120,height*.25/scale)*t})
 if(!good())return
 const old=y
 await tween(1700,t=>{
   port.scrollTop=from+t*(to-from)
   y=old+(1176-old)*t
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
