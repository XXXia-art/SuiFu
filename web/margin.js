// All labels are outside the capture. Do not paint on the message area, even
// when two attachments are closer together than the height of their labels.
function marginLayout(w,h,items){
 const dots=items.flatMap(f=>f.rows.map((row,k)=>({f,k,row,at:Math.min(h-1,Math.max(0,centerOf(row)))})))
 dots.sort((a,b)=>a.at-b.at||(a.row.x||0)-(b.row.x||0))
 const scale=Math.min(3.5,Math.max(.85,w/710))
 const lane=dots.length?Math.round(235*scale):0
 const header=dots.length>0&&h>=(dots.length*58+92)*scale&&dots[0].at>=100*scale
 const top=(header?90:8)*scale, bottom=8*scale
 const gap=Math.max(31*scale,Math.min(72*scale,(h-top-bottom)/Math.max(1,dots.length)))
 const annotated=Math.max(h,Math.ceil(top+bottom+gap*dots.length))
 const loose=items.filter(f=>!f.rows.length)
 const fs=Math.min(scale,Math.max(.67,(w+lane)/480))
 const height=annotated+(loose.length?Math.ceil((72+loose.length*36)*fs):0)
 // Carry each crowded run backward as well as forward. Lines never cross.
 let next=top+gap/2
 for(const d of dots){d.mid=Math.max(d.at,next);next=d.mid+gap}
 next=annotated-bottom-gap/2
 for(let i=dots.length-1;i>=0;i--){const d=dots[i];d.mid=Math.min(d.mid,next);next=d.mid-gap}
 return {w,h,scale,lane,height,header,gap,dots,loose,annotated,fs}
}
function fitMiddle(ctx,text,limit){
 if(ctx.measureText(text).width<=limit)return text
 const a=Array.from(text)
 for(let n=Math.min(48,a.length-1);n>1;n--){
  const right=Math.ceil(n*.56),s=a.slice(0,n-right).join('')+'…'+a.slice(-right).join('')
  if(ctx.measureText(s).width<=limit)return s
 }
 return '…'
}
function paintMargin(ctx,plan){
 const {w,h,lane,scale:s,height,header,gap,dots}=plan
 const font=(weight,size)=>weight+' '+size+'px "Microsoft YaHei UI","PingFang SC","Noto Sans CJK SC",sans-serif'
 ctx.save()
 ctx.translate(w,0)
 ctx.beginPath();ctx.rect(0,0,lane,height);ctx.clip()
 ctx.fillStyle='#f6f9f9';ctx.fillRect(0,0,lane,height)
 ctx.fillStyle='#d1dfde';ctx.fillRect(0,0,Math.max(1,s),height)
 ctx.scale(s,s);ctx.textBaseline='middle'
 const box=(x,y,width,hh,r,color,stroke)=>{
  ctx.fillStyle=color;ctx.beginPath();ctx.roundRect(x,y,width,hh,r);ctx.fill()
  if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=1;ctx.stroke()}
 }
 const text=(t,x,y,c,fontSpec)=>{ctx.fillStyle=c;ctx.font=fontSpec;ctx.fillText(t,x,y)}
 if(header){
  text('附件对照',21,29,'#123d36',font(700,19))
  text('编号对应文件名前两位',21,55,'#526d6a',font(400,13))
  ctx.fillStyle='#d5e1e0';ctx.fillRect(21,76,194,1)
 }
 const compact=gap/s<55
 const bh=Math.min(59,gap/s-5)
 for(const d of dots){
  const {f,k}=d, y=d.mid/s, yy=d.at/s
  const color=f.entry.pdf?'#9d4235':'#096352'
  ctx.lineWidth=1.6
  ctx.strokeStyle=color;ctx.beginPath();ctx.moveTo(2,yy);ctx.lineTo(9,yy);ctx.lineTo(19,y);ctx.lineTo(24,y);ctx.stroke()
  ctx.fillStyle=color;ctx.beginPath();ctx.moveTo(0,yy);ctx.lineTo(6,yy-4);ctx.lineTo(6,yy+4);ctx.closePath();ctx.fill()
  box(21,y-bh/2,201,bh,8,'#ffffff','#d5e3e1')
  const nh=compact?Math.min(27,bh-4):34
  box(30,y-nh/2,35,nh,6,color)
  ctx.textAlign='center'
  text(f.id,47.5,y+.25,'white',font(700,compact?14:17))
  ctx.textAlign='left'
  ctx.font=font(600,15)
  text(fitMiddle(ctx,f.name.slice(3),138),74,compact?y:y-10,'#183341',ctx.font)
  if(!compact){
   const kind=f.entry.copy?'剪贴板副本':labelType(f.file)
   text(kind+' · '+(k?'再次出现':size(f.file.size)),74,y+12,'#526a73',font(400,12.5))
  }
 }
 ctx.restore()
}
// Unassigned items sit below the original image. No arrow connects an
// unverified match to a chat message. No separate index is ever exported.
function paintUnplaced(ctx,plan){
 const {w,lane,height,annotated,fs,loose}=plan
 if(!loose.length)return
 const width=(w+lane)/fs
 ctx.save()
 ctx.translate(0,annotated);ctx.scale(fs,fs)
 ctx.fillStyle='#f4f7f8';ctx.fillRect(0,0,width,(height-annotated)/fs)
 ctx.fillStyle='#d2dfdf';ctx.fillRect(0,0,width,1.4)
 ctx.textBaseline='middle'
 const style=(weight,px)=>weight+' '+px+'px "Microsoft YaHei UI","Noto Sans CJK SC",sans-serif'
 ctx.fillStyle='#223e47';ctx.font=style(700,17)
 ctx.fillText(fitMiddle(ctx,'随附文件 · 消息位置未确认',width-36),18,21)
 ctx.fillStyle='#4c646d';ctx.font=style(400,13)
 ctx.fillText(fitMiddle(ctx,'以下编号仅用于找文件，请结合上方对话核对。',width-36),18,44)
 for(let i=0;i<loose.length;i++){
  const f=loose[i],y=77+i*36
  ctx.fillStyle='#465f6c';ctx.beginPath();ctx.roundRect(18,y-13,35,26,6);ctx.fill()
  ctx.textAlign='center';ctx.fillStyle='white';ctx.font=style(650,15)
  ctx.fillText(f.id,35.5,y)
  ctx.textAlign='left';ctx.fillStyle='#183341';ctx.font=style(550,15)
  ctx.fillText(fitMiddle(ctx,f.name.slice(3),width-82),65,y)
 }
 ctx.restore()
}
async function buildContextFile(items){
 const img=$('shot'),w=img.naturalWidth,h=img.naturalHeight
 const layout=marginLayout(w,h,items)
 if(layout.height>31000||(w+layout.lane)*layout.height>59000000)throw Error('size')
 const canvas=cv(w+layout.lane,layout.height)
 try{
  const ctx=canvas.getContext('2d')
  ctx.drawImage(img,0,0)
  if(layout.lane)paintMargin(ctx,layout)
  paintUnplaced(ctx,layout)
  const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/png'))
  if(!blob||!blob.size||blob.size>20*1024*1024)throw Error('size')
  return new File([blob],'01_聊天记录.png',{type:'image/png'})
 }finally{canvas.width=canvas.height=1}
}
// The file preview, ZIP, directory and WebView all use the very same blob.
// Regenerating a sheet invalidates the previous transfer before any async work.
let prepared=null,pending=0,compositionTimer=0
function readyOutput(){
 return !!(prepared&&ready&&shot&&!pendingAdd&&!busy&&!saving&&!isCapturing)
}
function allSelected(){return prepared?.files||[]}
function forgetOutput(){
 pending++
 clearTimeout(compositionTimer)
 if(prepared?.url)URL.revokeObjectURL(prepared.url)
 prepared=null
}
function currentKey(items,mark){
 return JSON.stringify([seq,mark,items.map(f=>[f.entry.key,f.rows.map(z=>[z.x,centerOf(z)])])])
}
function updateOutput(){
 const items=orderedFiles(),mark=$('numbered').checked&&items.length>0,key=currentKey(items,mark)
 const old=prepared?.key===key
 if(!old)forgetOutput()
 if(!shot||!ready||busy||saving||isCapturing){
  $('marginNote').textContent=''
  exportsUpdate();staging();return
 }
 const failed=pool.find(m=>isPick(m.file)&&m.error)
 if(failed){
  resetArm()
  if(prepared)forgetOutput()
  $('marginNote').textContent='多选的「'+failed.file.name+'」无法读取，请移除全部候选并重新粘贴，以免遗漏。'
  exportsUpdate();staging();return
 }
 if(old){exportsUpdate();staging();return}
 exportsUpdate();staging()
 const finish=(file,marked=mark)=>{
  prepared={key,marked,files:[{file,name:marked?'01_聊天记录.png':'01_聊天记录'+shot.name.slice(shot.name.lastIndexOf('.')).toLowerCase()},...items]}
  $('marginNote').textContent=''
  exportsUpdate();staging()
 }
 if(!mark){finish(shot);return}
 const unmapped=items.find(f=>!f.rows.length&&!isPick(f.file))
 if(unmapped){
  $('marginNote').textContent='「'+unmapped.file.name+'」尚未定位。点「标位置」对应到消息，或关闭长图编号。'
  return
 }
 const points=items.flatMap(f=>f.rows.map(z=>({f,z})))
 for(const {f,z} of points)for(const p of points)if(p.f!==f&&overlaps(p.z,z)){
  $('marginNote').textContent='附件 '+f.id+' 和 '+p.f.id+' 指向同一处。请取消多选或点「改位置」。'
  return
 }
 const token=pending
 $('marginNote').textContent='正在生成带编号的聊天长图…'
 compositionTimer=setTimeout(async()=>{
  try{
   const file=await buildContextFile(items)
   if(token===pending)finish(file)
  }catch(e){
   if(token!==pending)return
   if(items.length&&items.every(f=>isPick(f.file))){
    finish(shot,false)
    $('marginNote').textContent='本次无法加编号，已保留原长图和所选文件。'
    return
   }
   $('marginNote').textContent=(e.message==='size'?'编号图超过大小限制。':'无法生成编号图。')+'请分段截图，或关闭长图编号以保留原截图。'
  }
 },45)
}
