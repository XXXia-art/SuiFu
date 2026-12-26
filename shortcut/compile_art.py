"""Compile the leather pocket icon and page numerals into Windows resources.
Run only to refresh the committed ICO and digit coverage masks. Standard builds
are offline and never need a browser, Node or system fonts beyond Windows."""
from pathlib import Path as P
import os,struct,base64,json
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
    # Render the same physical pieces as the desktop program. Leave the variable
    # count off the icon and give the slip extra room at tray sizes.
    art={f.stem:base64.b64encode(f.read_bytes()).decode() for f in sorted(P('shortcut/art').glob('*.png'))}
    p.add_script_tag(content=P('demo/leather.js').read_text().replace('@@POUCH@@',json.dumps(art)))
    p.evaluate("async()=>{await materials}")
    frames=[]
    for size in [16,20,24,32,40,48,64,128,256,512]:
        data=p.evaluate("""size=>{
          const src=document.createElement('canvas'),out=document.createElement('canvas')
          const item=dimensions('loaded',['chat.png'])
          item.w=136;item.slots[0].left=30;item.slots[0].rise=size<32?55:49
          item.stud='plus';item.caption=''
          paintPocket(src,item,item,1,4,size<48?1.22:1.07)
          out.width=out.height=size
          const c=out.getContext('2d')
          c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high'
          const dim=size<32?141:155
          c.drawImage(src,(560-68-dim/2)*4,(232-65-dim/2-2)*4,dim*4,dim*4,0,0,size,size)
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
