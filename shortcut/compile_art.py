"""Compile the owner's vector cursor and page numerals into Windows resources.
Run only to refresh the committed ICO and digit coverage masks. Standard builds
are offline and never need a browser, Node or system fonts beyond Windows."""
from pathlib import Path as P
import os,struct,base64,re
from playwright.sync_api import sync_playwright
os.chdir(P(__file__).resolve().parents[1])
svg=P('shortcut/sqrt3.svg').read_text()
shape=re.findall('path d="([^"]+)"',svg)
with sync_playwright() as pw:
    b=pw.chromium.launch(executable_path=os.getenv("CHROMIUM_PATH","/usr/bin/chromium"),args=['--no-sandbox'])
    p=b.new_page()
    masks=p.evaluate("""()=>{
      let box=document.createElement('canvas');box.width=240;box.height=36
      const c=box.getContext('2d');c.textAlign='center';c.textBaseline='alphabetic'
      c.font='30px "Liberation Serif", "Times New Roman", serif'
      for(let i=0;i<10;i++)c.fillText(String(i),24*i+12,28)
      return btoa(String.fromCharCode(...c.getImageData(0,0,240,36).data.filter((_,i)=>i%4===3)))
    }""")
    glyphs=base64.b64decode(masks)
    assert len(glyphs)==8640 and max(glyphs)>230
    P('shortcut/numerals.bin').write_bytes(glyphs)
    frames=[]
    for size in [16,20,24,32,40,48,64,128,256,512]:
        data=p.evaluate("""([size,paths])=>{
         const raw=document.createElement('canvas')
         const n=raw.width=raw.height=1024,g=raw.getContext('2d')
         g.scale(n/512,n/512)
         const superellipse=(off)=>{
           const r=256-off,p=new Path2D(),f=x=>Math.sign(x)*Math.pow(Math.abs(x),.44)
           for(let i=0;i<=512;i++){
             const a=i/512*2*Math.PI,x=256+r*f(Math.cos(a)),y=256+r*f(Math.sin(a))
             if(i===0)p.moveTo(x,y);else p.lineTo(x,y)
           }
           p.closePath();return p
         }
         const layer=(x,y,r,c)=>{
           const d=g.createRadialGradient(x,y,0,x,y,r)
           d.addColorStop(0,c);d.addColorStop(1,c.slice(0,7)+'00')
           g.fillStyle=d;g.fillRect(0,0,512,512)
         }
         const body=superellipse(21)
         g.fillStyle='#e4ddcf';g.shadowColor='#3e32203d';g.shadowOffsetY=15;g.shadowBlur=24;g.fill(body)
         g.shadowBlur=g.shadowOffsetY=0;g.shadowColor='transparent';g.save();g.clip(body)
         const bg=g.createLinearGradient(85,28,276,502)
         bg.addColorStop(0,'#fffdf6');bg.addColorStop(.48,'#f5f1e8');bg.addColorStop(1,'#e9e6dd')
         g.fillStyle=bg;g.fillRect(0,0,512,512)
         layer(64,72,395,'#e4ba713d');layer(431,454,374,'#83acdf51');layer(318,111,251,'#ffffffde')
         g.lineWidth=9;g.strokeStyle='#a188572a';g.stroke(body)
         g.lineWidth=3;g.strokeStyle='#ffffffb5';g.stroke(superellipse(27))
         const b=size<=24
         g.save();const w=b?401:369;g.translate(256-w/2,b?70:74);g.scale(w/220,w/220)
         g.lineJoin='round';g.lineCap='round'
         g.shadowColor='#44361926';g.shadowBlur=6;g.shadowOffsetY=5
         for(let i=0;i<paths.length;i++){
           g.strokeStyle='#1c2437';g.lineWidth=(b?[14,12.8,8.8]:[11.6,10.7,7.2])[i];g.stroke(new Path2D(paths[i]))
         }
         g.restore()
         g.lineCap='round';g.strokeStyle='#255ee5';g.fillStyle='#255ee5'
         g.lineWidth=b?19:11
         g.beginPath();g.moveTo(104,382);g.lineTo(408,382);g.stroke()
         for(const x of [104,408]){
           g.beginPath();g.arc(x,382,b?15:12,0,Math.PI*2)
           if(x===408&&!b){g.fillStyle='#f5f1e8';g.fill();g.lineWidth=7;g.stroke()}
           else g.fill()
         }
         g.restore()
         let out=document.createElement('canvas');out.width=out.height=size
         const ctx=out.getContext('2d');ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='high'
         ctx.drawImage(raw,0,0,size,size)
         return out.toDataURL().split(',')[1]
        }""",[size,shape])
        png=base64.b64decode(data)
        if size==512:P('build/stamp.png').write_bytes(png)
        else:frames.append((size,png))
    b.close()
idx=struct.pack('<HHH',0,1,len(frames));data=b''
for size,frame in frames:
    idx+=struct.pack('<BBBBHHII',size%256,size%256,0,0,1,32,len(frame),6+16*len(frames)+len(data))
    data+=frame
P('shortcut/SuiFu.ico').write_bytes(idx+data)
