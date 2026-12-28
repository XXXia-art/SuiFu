// The demo and the WPF binary embed the exact same transparent Blender renders.
const leatherData=@@POUCH@@, leather={}
const materials=Promise.all(Object.entries(leatherData).map(([key,value])=>{
 const img=leather[key]=new Image()
 img.src='data:image/png;base64,'+value
 return img.decode()
}))
const swatch=(name,i)=>{
 if(!i)return 'chat'
 const ext=name.split('.').at(-1).toLowerCase()
 const map={sheet:'csv tsv xls xlsx ods',pdf:'pdf',image:'png webp bmp gif jpeg jpg',word:'doc docx rtf odt',
  audio:'mp3 wav m4a aac ogg flac',video:'mov mp4 m4v',slides:'ppt pptx odp',archive:'zip rar 7z',cad:'dwg dxf step stp stl obj igs iges 3mf blend sldprt sldasm fbx glb gltf 3dm skp'}
 return Object.keys(map).find(k=>map[k].split(' ').includes(ext))||'document'
}
function dimensions(mode,items=[],page=0,on=true){
 const load=mode==='loaded',small=mode==='idle'||mode==='sealed'
 const ids=load?[0,...items.map((_,i)=>i).slice(1+4*page,5+4*page)]:[]
 const n=ids.length,w=small?178:load?[0,164,244,324,420,532][n]:344,body=small?69:84
 const above=load?43:mode==='settings'?82:mode==='alert'?73:0
 const h=body+above,step=n===5?97:n===4?94:93
 const slots=ids.map((id,i)=>({kind:swatch(items[id],id),id,rise:id===0?43:31,
   name:items[id],left:(w-76-step*(n-1))/2+step*i}))
 const caption=load?'共 '+items.length+' 项':mode==='sealed'?'已复制':mode==='alert'?'请核对':
   mode==='idle'&&!on?'已暂停':''
 const stud=mode==='idle'?'plus':mode==='sealed'?'stud':load?'copy':'dismiss'
 return {mode,items,page,slots,w,h,body,above,caption,stud,small,pages:Math.max(1,Math.ceil((items.length-1)/4))}
}
const studioEase=t=>1-(1-Math.min(1,Math.max(0,t)))**3
const mixSize=(a,b,t)=>a+(b-a)*t
const shapeEase=(layout,t)=>studioEase(layout.mode==='sealed'?(t-.35)/.65:t*1.6)
function sheetGeometry(level,origin,opening){
 const expansion=studioEase(level)
 const distance=opening?1-origin.expansion:origin.expansion
 const rest=distance<1e-9?0:(opening?1-expansion:expansion)/distance
 const w=mixSize(opening?344:178,origin.w,rest),body=mixSize(opening?84:69,origin.body,rest)
 return {level,expansion,w:Math.min(532,Math.max(164,w)),body:Math.min(84,Math.max(69,body)),lift:111*level*level}
}
function paintPocket(canvas,layout,prior=layout,t=1,ratio=2,pressed=1,panel=null){
 const g=canvas.getContext('2d'),pix=Math.max(1,Math.min(4,ratio))
 if(canvas.width!==Math.round(590*pix)){
   canvas.width=Math.round(590*pix);canvas.height=Math.round(264*pix)
 }
 g.setTransform(canvas.width/590,0,0,canvas.height/264,0,0)
 g.clearRect(0,0,590,264);g.imageSmoothingEnabled=true;g.imageSmoothingQuality='high'
 const R=560,B=232,e=shapeEase(layout,t)
 const w=panel?.w??mixSize(prior.w,layout.w,e),h=panel?.body??mixSize(prior.body,layout.body,e)
 const x=R-w,y=B-h
 function shadow(color,blur,depth,callback){
    g.save();g.shadowColor=color;g.shadowBlur=blur*pix;g.shadowOffsetY=depth*pix;callback();g.restore()
 }
 function rounded(x,y,w,h,r,fill){
    g.beginPath();g.roundRect(x,y,w,h,r);g.fillStyle=fill;g.fill()
 }
 const pitch=(532-48+Math.PI*16.4+62.4)/72
 function layer(key){
    const material=leather[key],gap=Math.round((532-w*84/h)/pitch)
    const scale=w/(532-pitch*gap),cap=56*scale
    if(gap<1){g.drawImage(material,x,y,w,h);return}
    g.drawImage(material,0,0,56*4,84*4,x,y,cap+.3,h)
    const cut=(w-cap)/scale
    g.drawImage(material,(532-cut)*4,0,cut*4,84*4,x+cap,y,w-cap,h)
 }
 function cards(set,sinking=false){
    set.slots.forEach(({kind,id,left,rise},i)=>{
      const old=!sinking&&prior.mode==='loaded'&&prior.slots.find(v=>v.id===id&&v.kind===kind)
      const level=old?1:sinking?1-studioEase(t*1.74-i*.04):studioEase((t-.15-i*.065)*1.79)
      if(level<=0)return
      const px=old?x+mixSize(old.left,left,e):R-set.w+left,py=B-h-rise+(rise+33)*(1-level)-(sinking?0:Math.sin(level*Math.PI)*2.3)
      const obj=()=>g.drawImage(leather[kind],px,py,76,96)
      shadow('#3c1a0755',11,4,obj);shadow('#311a0c48',3,1,obj)
    })
 }
 const under=()=>rounded(x+3,y+7,w-6,h-7,22,'#0e1937')
 shadow('#67370a4a',22,11,under);shadow('#44200654',10,6,under);shadow('#180e03a6',4,2,under)
 const lid=layout.mode==='sealed'?studioEase((t-.63)/.37):prior.mode==='sealed'?1-studioEase(t*2):0
 if(lid<1){
    layer('back')
    g.save();g.beginPath();g.rect(x+6,0,w-12,y+h*.63);g.clip()
    if(panel?.level>0||layout.mode==='settings'||layout.mode==='alert'){
       const settings=layout.mode!=='alert'
       const py=panel?y+29-panel.lift:y-layout.above+(1-studioEase(t*1.28))*(layout.above+28)
       const ph=settings?131:layout.above+49
       const paper=g.createLinearGradient(0,py,0,py+ph)
       paper.addColorStop(0,settings?'#fff':'#fffefc');paper.addColorStop(1,settings?'#f3f4f8':'#f2ede6')
       const page=()=>rounded(x+17,py,w-34,ph,settings?17:14,paper)
       shadow('#351d0b38',15,4,page);shadow('#33190a41',3,1,page)
       g.strokeStyle='#fff';g.lineWidth=1.1;g.stroke()
    }else{
       const count=layout.mode==='loaded'?layout.slots.length-1:2
       for(let i=0;i<count;i++){
          const q=h/84,b=layout.mode==='loaded'?
            x+(layout.slots[i].left+layout.slots[i+1].left)/2+38:x+w*(i+1)/3
          shadow('#081439e5',5,1,()=>g.drawImage(leather.divider,b-6*q,y+14*q,12*q,26*q))
       }
       if(prior.mode==='loaded'&&layout.mode==='sealed'&&t<.7)cards(prior,true)
       if(layout.mode==='loaded')cards(layout)
    }
    const crease=g.createLinearGradient(0,y+.19*h,0,y+.4*h)
    crease.addColorStop(0,'#04163400');crease.addColorStop(1,'#07132e32')
    g.fillStyle=crease;g.fillRect(x+6,y+h*.19,w-12,h*.21);g.restore()
    layer('front')
 }
 if(lid>0){g.save();g.globalAlpha=lid;g.drawImage(leather.closed,x,y,w,h);g.restore()}
 const wasSmall=prior.small?1:0,nowSmall=layout.small?1:0
 const small=panel?1-panel.expansion:mixSize(wasSmall,nowSmall,e),cx=R-33+small*6,cy=B-30+small*5.5
 const diameter=(36-small*8)*pressed
 function metal(key,opacity){
   g.save();g.globalAlpha=opacity
   const coin=()=>g.drawImage(leather[key],cx-diameter/2,cy-diameter/2,diameter,diameter)
   shadow('#03051fad',6,3.1,coin);shadow('#0b072965',2,1.4,coin);g.restore()
 }
 if(panel){
   g.save();g.translate(cx,cy);g.rotate(Math.PI*panel.level/4);g.translate(-cx,-cy)
   metal('plus',1);g.restore()
 }else if(prior.stud!==layout.stud){
   const amount=studioEase(layout.mode==='sealed'?(t-.59)/.36:t*2.4)
   if(amount<1)metal(prior.stud,1-amount)
   if(amount>0)metal(layout.stud,amount)
 }else metal(layout.stud,1)
 if(layout.caption&&(!panel||panel.level<.08)){
    const narrow=layout.pages>1&&layout.w<300,size=layout.small?14:narrow?15:17
    g.save();g.globalAlpha=studioEase((t-(layout.mode==='sealed'?.55:.27))/.35)
    g.font='600 '+size+'px "Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC", system-ui, sans-serif'
    const bounds=g.measureText(layout.caption),baseline=B-(layout.small?24:30)+(bounds.actualBoundingBoxAscent-bounds.actualBoundingBoxDescent)/2
    const left=x+(layout.small||narrow?19:23)
    g.fillStyle='#04183c';g.fillText(layout.caption,left,baseline+1)
    g.fillStyle='#fff8ee';shadow('#010821bb',1,.6,()=>g.fillText(layout.caption,left,baseline))
    g.restore()
 }
}
