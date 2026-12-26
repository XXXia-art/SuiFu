"""Compile the two-line island icon and page numerals into Windows resources.
Run only to refresh the committed ICO and digit coverage masks. Standard builds
are offline and never need a browser, Node or system fonts beyond Windows."""
from pathlib import Path as P
import os,struct,base64
from playwright.sync_api import sync_playwright
os.chdir(P(__file__).resolve().parents[1])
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
        data=p.evaluate("""size=>{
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
         g.fillStyle='#0f1013';g.shadowColor='#070b2340';g.shadowOffsetY=13;g.shadowBlur=21;g.fill(body)
         g.shadowBlur=g.shadowOffsetY=0;g.shadowColor='transparent';g.save();g.clip(body)
         const bg=g.createLinearGradient(95,24,280,488)
         bg.addColorStop(0,'#303237');bg.addColorStop(.66,'#101114');bg.addColorStop(1,'#070709')
         g.fillStyle=bg;g.fillRect(0,0,512,512)
         layer(64,40,350,'#dae6ff10');layer(450,485,320,'#869dff0f')
         g.lineWidth=10;g.strokeStyle='#ffffff1f';g.stroke(body)
         g.lineWidth=2;g.strokeStyle='#ffffff26';g.stroke(superellipse(27))
         const b=size<=24
         g.lineCap='round'
         function line(y,x1,x2,c,dot,ring){
           g.fillStyle=g.strokeStyle=c;g.lineWidth=b?37:30
           g.beginPath();g.moveTo(x1,y);g.lineTo(x2,y);g.stroke()
           g.beginPath();g.arc(dot,y,ring?38:51,0,Math.PI*2)
           if(ring){g.lineWidth=b?32:26;g.stroke()}else g.fill()
         }
         line(186,141,402,'#60e5c5',150,false)
         line(326,110,322,'#9daaff',362,true)
         g.restore()
         let out=document.createElement('canvas');out.width=out.height=size
         const ctx=out.getContext('2d');ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='high'
         ctx.drawImage(raw,0,0,size,size)
         return out.toDataURL().split(',')[1]
        }""",size)
        png=base64.b64decode(data)
        if size==512:P('docs/icon.png').write_bytes(png)
        else:frames.append((size,png))
    b.close()
idx=struct.pack('<HHH',0,1,len(frames));data=b''
for size,frame in frames:
    idx+=struct.pack('<BBBBHHII',size%256,size%256,0,0,1,32,len(frame),6+16*len(frames)+len(data))
    data+=frame
P('shortcut/SuiFu.ico').write_bytes(idx+data)
