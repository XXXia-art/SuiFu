// All labels are outside the capture. Do not paint on the message area, even
// when two attachments are closer together than the height of their labels.
function marginLayout(w,h,items){
 const dots=items.flatMap(f=>f.rows.map((row,k)=>({f,k,row,at:Math.min(h-1,Math.max(0,centerOf(row)))})))
 dots.sort((a,b)=>a.at-b.at||(a.row.x||0)-(b.row.x||0))
 const scale=Math.min(3.5,Math.max(.85,w/710))
 const lane=Math.round(235*scale)
 const header=h>=(dots.length*58+92)*scale&&dots[0].at>=100*scale
 const top=(header?90:8)*scale, bottom=8*scale
 const gap=Math.max(31*scale,Math.min(72*scale,(h-top-bottom)/dots.length))
 const height=Math.max(h,Math.ceil(top+bottom+gap*dots.length))
 // Carry each crowded run backward as well as forward. Lines never cross.
 let next=top+gap/2
 for(const d of dots){d.mid=Math.max(d.at,next);next=d.mid+gap}
 next=height-bottom-gap/2
 for(let i=dots.length-1;i>=0;i--){const d=dots[i];d.mid=Math.min(d.mid,next);next=d.mid-gap}
 return {w,h,scale,lane,height,header,gap,dots}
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
async function buildContextFile(items){
 const img=$('shot'),w=img.naturalWidth,h=img.naturalHeight
 const layout=marginLayout(w,h,items)
 if(layout.height>31000||(w+layout.lane)*layout.height>59000000)throw Error('size')
 const canvas=cv(w+layout.lane,layout.height)
 try{
  const ctx=canvas.getContext('2d')
  ctx.drawImage(img,0,0)
  paintMargin(ctx,layout)
  const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/png'))
  if(!blob||!blob.size||blob.size>20*1024*1024)throw Error('size')
  return new File([blob],'01_聊天记录.png',{type:'image/png'})
 }finally{canvas.width=canvas.height=1}
}
// The file preview, ZIP, directory and WebView all use the very same blob.
// Regenerating a sheet invalidates the previous transfer before any async work.
let prepared=null,pending=0,compositionTimer=0
function readyOutput(){
 return !!(prepared&&ready&&shot&&!busy&&!saving&&!isCapturing)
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
 if(old){exportsUpdate();staging();return}
 exportsUpdate();staging()
 const finish=file=>{
  prepared={key,marked:mark,files:[{file,name:mark?'01_聊天记录.png':'01_聊天记录'+shot.name.slice(shot.name.lastIndexOf('.')).toLowerCase()},...items]}
  $('marginNote').textContent=''
  exportsUpdate();staging()
 }
 if(!mark){finish(shot);return}
 const unmapped=items.find(f=>!f.rows.length)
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
   $('marginNote').textContent=(e.message==='size'?'编号图超过大小限制。':'无法生成编号图。')+'请分段截图，或关闭长图编号以保留原截图。'
  }
 },45)
}
