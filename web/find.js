const bytes=s=>{const z=atob(s),a=new Uint8Array(z.length);for(let i=0;i<z.length;i++)a[i]=z.charCodeAt(i);return a}
const sample=n=>new File([bytes(embedded.sample[n])],n,{type:n.endsWith('.pdf')?'application/pdf':n.endsWith('.csv')?'text/csv':'image/png'})
const cv=(w,h)=>{const c=document.createElement('canvas');c.width=w;c.height=h;return c}
let engine;
async function ocr(){
 if(!engine)engine=(async()=>{
   const workerPath=URL.createObjectURL(new Blob([bytes(embedded.worker)],{type:'text/javascript'}))
   const langs=['chi_sim','eng'].map(code=>({code,data:bytes(embedded.model[code])}))
   try{return await Tesseract.createWorker(langs,1,{workerPath,workerBlobURL:false,cacheMethod:'none',errorHandler:e=>console.warn(e)})}
   finally{URL.revokeObjectURL(workerPath)}
 })().catch(e=>{engine=null;throw e})
 return await engine
}
async function namesOf(img,onstep=()=>{}){
 const t=await ocr();await t.setParameters({tessedit_pageseg_mode:'11',user_defined_dpi:'220'})
 const scale=Math.min(2.3,1750/img.width),w=Math.round(img.width*scale),h=Math.ceil(img.height*scale)
 const lines=[]
 for(let y=0;y<h;y+=1870){
  const c=cv(w,Math.min(h-y,2048)),x=c.getContext('2d')
  x.fillStyle='white';x.fillRect(0,0,c.width,c.height);x.drawImage(img,0,-y,w,h);
  onstep(y/h)
  let data=(await t.recognize(c,{}, {text:true,blocks:true})).data
  for(let blk of data.blocks||[])for(let p of blk.paragraphs)for(let l of p.lines)lines.push({text:l.text.trim(),y:(l.bbox.y0+y)/scale,x:l.bbox.x0/scale,confidence:l.confidence})
  if(y+c.height>=h)break
 }
 return lines
}
function fileZones(img,colorIcons=false){
 const dim=Math.min(1,960/img.width,23000/img.height)
 const w=Math.round(img.width*dim),h=Math.round(img.height*dim),c=cv(w,h),ctx=c.getContext('2d')
 ctx.drawImage(img,0,0,w,h)
 const v=ctx.getImageData(0,0,w,h).data;
 const flags=new Uint8Array(w*h)
 for(let i=0;i<flags.length;i++){
  const r=v[4*i],g=v[4*i+1],b=v[4*i+2]
  if(r>148&&g<r*.72&&b<r*.79||
     colorIcons&&(g>116&&r<g*.65&&b<g*.92||b>145&&r<b*.70&&g<b*.91||r>170&&g<r*.86&&b<r*.5))flags[i]=1
 }
 const stack=new Int32Array(w*h)
 const res=[]
 for(let k=0;k<flags.length;k++)if(flags[k]){
  let pos=1,l=w,r=0,t=h,b=0,n=0;stack[0]=k;flags[k]=0;
  while(pos){let i=stack[--pos],x=i%w,y=Math.floor(i/w);n++
   l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y)
   for(let j of [i-1,i+1,i-w,i+w])if(flags[j]){flags[j]=0;stack[pos++]=j}
  }
  const dw=r+1-l,dh=b+1-t;
  if(dw<14||dh<14||dh>0.36*w||dw/dh<.50||dw/dh>1.42||n<dw*dh*.35)continue
  // In selection mode avoid scanning the avatar columns as file cards.
  if(colorIcons&&(r<w*.11||l>w*.89))continue
  const cy=(b+t)/2
  for(let side of [-1,1]){
   let x=side<0?Math.max(0,l-5.1*dh):r+1,rr=side<0?l:Math.min(w,r+5.1*dh)
   let y=Math.max(0,t-0.29*dh),yy=Math.min(h,cy+.13*dh)
   if((rr-x)<1.4*dh)continue
   let ink=0
   for(let i=Math.round(y);i<yy;i++)for(let j=Math.round(x);j<rr;j++){let p=(i*w+j)*4;if(v[p]<115&&v[p+1]<115&&v[p+2]<115&&Math.max(v[p],v[p+1],v[p+2])-Math.min(v[p],v[p+1],v[p+2])<29)ink++}
   if(ink<0.07*dh*dh)continue
   res.push({x:x/dim,y:y/dim,w:(rr-x)/dim,h:(yy-y)/dim,side})
  }
 }
 return res.slice(0,32)
}
// Extract neutral or tinted text, respecting light and dark message cards.
function cardText(img,z,px){
 const w=Math.round(z.w),h=Math.round(z.h),base=cv(w,h),ctx=base.getContext('2d')
 ctx.drawImage(img,Math.round(z.x),Math.round(z.y),w,h,0,0,w,h)
 const patch=ctx.getImageData(0,0,w,h),data=patch.data
 const grey=(p)=>.25*data[p]+.65*data[p+1]+.10*data[p+2]
 const near=[]
 for(let i=Math.round(w*.26);i<w*.82;i++)for(let j=Math.round(h*.20);j<h*.91;j++)near.push(grey((j*w+i)*4))
 near.sort((a,b)=>a-b)
 const bg=near[Math.floor(near.length*.57)]
 const dark=bg<130
 let left=w,right=0,top=h,bottom=0
 const ink=new Uint16Array(w)
 
 for(let i=0;i<w;i++){
  const col=[]
  for(let j=Math.floor(h*.18);j<h*.95;j++)col.push(grey((j*w+i)*4))
  col.sort((a,b)=>a-b)
  const g=col[Math.floor(col.length*(dark ? .22 : .77))]
  const exclude=Math.abs(bg-g)>51
  for(let j=0;j<h;j++){
   const k=4*(j*w+i)
   const gray=grey(k),diff=(dark?gray-g:g-gray)
   const a=exclude?255:Math.min(255,Math.max(0,255-(diff-9)*1.55))
   data[k]=data[k+1]=data[k+2]=a
   if(a<158){ink[i]++;left=Math.min(left,i);right=Math.max(right,i);top=Math.min(top,j);bottom=Math.max(bottom,j)}
  }
 }
 // An avatar just beyond the card can look like an initial letter.
 // Remove only a disconnected region separated from the filename by a wide gap.
 if(z.side===-1 && right-left>h){
  let gap=0
  for(let i=right;i>=left;i--) {
   if(ink[i]===0)gap++
   else {
    if(gap>h*.43 && right-i-gap>h && i-left<h*1.5){left=i+gap+1;break}
    gap=0
   }
  }
  top=h;bottom=0
  for(let j=0;j<h;j++)for(let i=left;i<=right;i++){
    if(data[(j*w+i)*4]<158){top=Math.min(j,top);bottom=Math.max(j,bottom)}
  }
 }
 ctx.putImageData(patch,0,0)
 if(right-left<20||bottom-top<5)return null
 const tw=right-left+1,th=bottom-top+1,f=Math.min(5,px/th)
 const c=cv(Math.round(tw*f)+40,Math.round(th*f)+40),x=c.getContext('2d')
 x.fillStyle='white';x.fillRect(0,0,c.width,c.height)
 x.imageSmoothingQuality='high';x.drawImage(base,left,top,tw,th,20,20,c.width-40,c.height-40)
 return {c,rect:{x:z.x+left-5,y:z.y+top-5,w:tw+10,h:th+10}}
}
function clearCard(img,z){
  const f=Math.min(4,105/z.h),c=cv(Math.round(z.w*f)+28,Math.round(z.h*f)+28)
  const x=c.getContext('2d');x.fillStyle='white';x.fillRect(0,0,c.width,c.height)
  x.drawImage(img,z.x,z.y,z.w,z.h,14,14,c.width-28,c.height-28)
  const val=x.getImageData(0,0,c.width,c.height)
  for(let j=0;j<val.data.length;j+=4){
   const a=val.data.subarray(j,j+3),r=Math.max(...a),p=Math.min(...a)
   a.fill(r-p>28?255:Math.max(0,Math.min(255,(r-45)*1.6)))
  }
  x.putImageData(val,0,0)
  return c
}
async function cards(img,zs=fileZones(img),selected=null){
 const out=[]
 const looksLikeName=text=>selected?selected.has(norm(text)):/\.pdf$/i.test(norm(text))
 if(!zs.length)return out
 const t=await ocr()
 await t.setParameters({tessedit_pageseg_mode:'7',user_defined_dpi:'220'})
 for(const z of zs){
  const trials=[]
  for(const px of [44,61,33]){
   const crop=cardText(img,z,px);if(!crop)break
   const d=(await t.recognize(crop.c)).data
   const one={...crop.rect,text:d.text.trim(),confidence:d.confidence}
   if(!looksLikeName(one.text))continue
   trials.push(one)
   if(one.confidence>90||trials.length>1&&one.confidence>=80&&norm(one.text)===norm(trials[0].text))break
  }
  if(!trials.length||Math.max(...trials.map(m=>m.confidence))<85){
   const v=(await t.recognize(clearCard(img,z))).data
   if(looksLikeName(v.text)){
    trials.push({x:z.x+z.w*.17,y:z.y+z.h*.22,w:z.w*.74,h:z.h*.76,text:v.text.trim(),confidence:v.confidence})
   }
  }
  if(!trials.length)continue
  const agree=trials.find(m=>trials.some(n=>n!==m&&norm(n.text)===norm(m.text)))
  const top=trials.sort((a,b)=>b.confidence-a.confidence)[0]
  const best=(agree&&top.confidence<agree.confidence+12)?agree:top
  if(agree)best.confidence=Math.max(best.confidence,57)
  out.push(best)
 }
 return out
}
function pixels(im,w,h){
 const x=cv(w,h).getContext('2d');x.fillStyle='#fff';x.fillRect(0,0,w,h);x.imageSmoothingQuality='high';x.drawImage(im,0,0,w,h);return x.getImageData(0,0,w,h).data
}
function searchArea(shot){
 const scale=Math.min(1,328/shot.width,13800/shot.height)
 const w=Math.round(shot.width*scale),h=Math.round(shot.height*scale)
 return {a:pixels(shot,w,h),w,h,scale}
}
// At coarse scales, check distinctive points before scoring the entire thumbnail.
function findThumb(area,im){
 const {a,w,h,scale}=area,aspect=im.height/im.width
 if(aspect>5||aspect<.18||im.width<38||im.height<38)return null
 const s=13,ref=pixels(im,s,s),pick=[],mean=[0,0,0]
 for(let p=0;p<ref.length;p+=4)for(let j=0;j<3;j++)mean[j]+=ref[p+j]/(s*s)
 let spread=0
 for(let y=0;y<s;y++)for(let x=0;x<s;x++){
  const k=(y*s+x)*4,r=ref[k],g=ref[k+1],b=ref[k+2]
  const d=(Math.abs(r-mean[0])+Math.abs(g-mean[1])+Math.abs(b-mean[2]))/3
  pick.push({u:(x+.5)/s,v:(y+.5)/s,r,g,b,d});spread+=d
 }
 spread/=s*s
 if(spread<7)return null
 pick.sort((a,b)=>b.d-a.d)
 const points=[]
 for(const q of pick)if(points.every(p=>Math.abs(p.u-q.u)+Math.abs(p.v-q.v)>.26))points.push(q)
 const samples=points.slice(0,15).concat(pick.filter(p=>!points.slice(0,15).includes(p)))
 const n=samples.length,go=new Int32Array(n),r=new Uint8Array(n),g=new Uint8Array(n),b=new Uint8Array(n)
 samples.forEach((q,i)=>{r[i]=q.r;g[i]=q.g;b[i]=q.b})
 let hits=[]
 const sizes=new Set()
 for(let v=Math.max(24,Math.floor(w*.085));v<Math.min(w*.955,h/aspect,760*scale);v*=1.07)sizes.add(Math.round(v))
 for(let tw of sizes){
  const th=Math.round(tw*aspect)
  if(th<16||th>=h)continue
  for(let i=0;i<n;i++)go[i]=4*(Math.floor(samples[i].u*tw)+w*Math.floor(samples[i].v*th))
  const step=Math.max(1,Math.round(Math.min(tw,th)*.037))
  let best=Infinity,xx,yy
  for(let y=0;y<=h-th;y+=step)for(let x=0;x<=w-tw;x+=step){
   let off=(y*w+x)*4,sum=0,i=0
   for(;i<n;i++){
    const p=off+go[i];sum+=Math.abs(a[p]-r[i])+Math.abs(a[p+1]-g[i])+Math.abs(a[p+2]-b[i])
    if((i===5&&sum>6*3*84)||(i===14&&sum>15*3*60)||sum>=best)break
   }
   if(i===n){best=sum;xx=x;yy=y}
  }
  if(best<Infinity)hits.push({e:best/(n*3),x:xx,y:yy,tw,th})
 }
 if(!hits.length)return null
 hits.sort((a,b)=>a.e-b.e)
 // Verify the promising regions with a larger grid and averaged colors.
 let result={e:Infinity}
 const z=25,refHi=pixels(im,z,z)
 for(let hit of hits.slice(0,4)){
  const {x,y,tw}=hit,rad=Math.max(2,Math.round(tw*.047)),ss=Math.max(1,Math.round(tw*.013))
  for(let ww=tw-rad;ww<=tw+rad;ww+=ss){
   let hh=Math.round(ww*aspect),dx=new Int32Array(z),dy=new Int32Array(z)
   for(let i=0;i<z;i++){dx[i]=Math.floor((i+.5)*ww/z);dy[i]=Math.floor((i+.5)*hh/z)*w}
   for(let y0=Math.max(0,y-rad);y0<=Math.min(h-hh,y+rad);y0+=ss)
   for(let x0=Math.max(0,x-rad);x0<=Math.min(w-ww,x+rad);x0+=ss){
    let sum=0
    for(let j=0;j<z;j++){
     for(let i=0;i<z;i++){
      const k=(j*z+i)*4,p=(y0*w+x0+dy[j]+dx[i])*4
      sum+=Math.abs(a[p]-refHi[k])+Math.abs(a[p+1]-refHi[k+1])+Math.abs(a[p+2]-refHi[k+2])
     }
     if(sum>=result.e*z*z*3)break
    }
    const e=sum/(z*z*3);if(e<result.e)result={e,x:x0/scale,y:y0/scale,width:ww/scale,height:hh/scale,spread}
   }
  }
 }
 if(result.e>Math.min(19,spread*.46)||result.width<64||result.height<38)return null
 // Reject low-contrast chat backgrounds that happen to have similar mean colors.
 const left=Math.round(result.x*scale),top=Math.round(result.y*scale),tw=Math.round(result.width*scale),th=Math.round(result.height*scale)
 let ab=0,aa=0,bb=0
 for(let y=0;y<z;y++)for(let x=0;x<z;x++){
  const p=(left+Math.floor((x+.5)*tw/z)+w*(top+Math.floor((y+.5)*th/z)))*4, q=(y*z+x)*4
  for(let j=0;j<3;j++){
   const m=a[p+j]-mean[j],v=refHi[q+j]-mean[j]
   ab+=m*v;aa+=m*m;bb+=v*v
  }
 }
 result.correlation=ab/Math.sqrt(aa*bb)
 return result.correlation>.77?result:null
}
function norm(name){return name.normalize('NFKC').replace(/\s+/g,'').toLowerCase()}
function matchFile(lines,name){
 const key=norm(name)
 return lines.find(l=>{
  let s=norm(l.text)
  return l.confidence>=54&&s===key
 })
}
function resolveConflicts(list){
 for(let m of list){m.conflict=false;m.selected=!!m.hit}
 for(let i=0;i<list.length;i++)for(let j=i+1;j<list.length;j++){
  const a=list[i],b=list[j]
  if(!a.hit||!b.hit)continue
  let same=norm(a.file.name)===norm(b.file.name)&&!(a.direct&&b.direct&&!overlaps(a.hit,b.hit))
  if(a.image&&b.image){
    const p=a.hit,q=b.hit
    same=same||Math.abs(p.y+p.height/2-q.y-q.height/2)<Math.min(p.height,q.height)*.5&&Math.abs(p.x+p.width/2-q.x-q.width/2)<Math.min(p.width,q.width)*.5
  }
  if(same){a.selected=b.selected=false;a.conflict=b.conflict=true}
 }
}
