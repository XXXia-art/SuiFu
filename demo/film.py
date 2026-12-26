"""Render a silent demonstration using the same layered art as the preview.
The three numbered cases share an anchor, scale and lighting.
"""
from pathlib import Path
import os,base64,subprocess,sys
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
os.chdir(root)

setup="""()=>{
 const output=document.createElement('canvas'), layer=document.createElement('canvas')
 const w=output.width=1536,h=output.height=1024,g=output.getContext('2d',{alpha:false})
 const configs=['idle',1,3,5,'sealed','idle'].map(k=>Number.isInteger(k)?dimensions('loaded',exampleItems.slice(0,k)):dimensions(k))
 const anchors=[0,1.24,3.96,6.58,9.43,12.54]
 const labels=[['01','仅长图','保留聊天里的上下文'],['02','两个附件','长图、PDF 和表格'],['03','四个附件','原件按出现顺序排列']]
 const family='"Microsoft YaHei UI","PingFang SC","Noto Sans CJK SC",sans-serif'
 const wall=g.createRadialGradient(820,508,30,812,509,1005)
 wall.addColorStop(0,'#fff1c7');wall.addColorStop(1,'#fff8e9')
 g.imageSmoothingEnabled=true;g.imageSmoothingQuality='high'
 function words(s,x,y,size,color,weight=650,align='left'){
    g.font=weight+' '+size+'px '+family
    g.textAlign=align;g.fillStyle=color;g.fillText(s,x,y)
 }
 const navy='#0d244c'
 const smooth=u=>{const p=clamp(u,0,1);return p*p*p*(10-15*p+6*p*p)}
 const stretch=(a,b,v)=>smooth((v-a)/(b-a))
 window.sampleFrame=(t,proof=false)=>{
   g.fillStyle=wall;g.fillRect(0,0,w,h)
   words('随附  /  SuiFu',62,76,38,navy)
   words('伸缩文件袋',1474,76,38,navy,650,'right')
   g.fillStyle='#d0bda3';g.fillRect(54,106,1428,2)
   let scene=0
   for(let i=1;i<anchors.length;i++)if(t>=anchors[i])scene=i
   const layout=configs[scene],old=configs[Math.max(0,scene-1)]
   const dt=t-anchors[scene],u=scene===0?1:clamp(dt/(scene===4?.74:scene===5?.52:.85),0,1)
   const focus=stretch(1.01,2.24,t)*(1-stretch(9.68,10.78,t))
   const zoom=mixSize(3.62,1.998,focus)
   const right=mixSize(768+178*zoom*.5,1432,focus)
   const bottom=mixSize(621,670,focus)
   const press=1-.09*(stretch(1.01,1.185,t)-stretch(1.185,1.38,t))
   paintPocket(layer,layout,old,u,4,press)
   g.drawImage(layer,right-560*zoom,bottom-232*zoom,590*zoom,264*zoom)
   for(let i=0;i<3;i++){
      const [num,title,note]=labels[i],start=anchors[i+1],end=anchors[i+2]
      const fade=stretch(start+.22,start+.79,t)*(1-stretch(end-.25,end+.10,t))
      if(!fade)continue
      g.save();g.globalAlpha=fade;g.translate(74,(1-fade)*14)
      words(num,0,506,32,navy,600)
      words(title,63,506,47,navy)
      words(note,0,564,26,'#38445d',480)
      g.restore()
   }
   const intro=1-stretch(.91,1.30,t)+stretch(12.73,13.41,t)
   const outro=stretch(10.15,10.87,t)*(1-stretch(12.21,12.61,t))
   g.save()
   if(intro>0){
      g.globalAlpha=intro;words('在微信里点两处，选一段聊天',768,791,31,navy,550,'center')
   }else if(outro>0){
      g.globalAlpha=outro;words('到 AI 对话框按 Ctrl + V，一次粘贴',768,791,31,navy,550,'center')
   }
   g.restore()
   return (proof?output.toDataURL():output.toDataURL('image/jpeg',.98)).split(',')[1]
 }
}"""

def make(page,proofs=False):
    page.context.set_offline(True)
    page.set_content(Path('build/pocket.html').read_text(encoding='utf-8'))
    page.wait_for_function('()=>document.documentElement.dataset.ready')
    page.evaluate(setup)
    if proofs:
        target=Path('build/artwork');target.mkdir(exist_ok=True)
        for i,t in enumerate([0,2.72,5.44,8.53,11.98]):
            out=page.evaluate('t=>sampleFrame(t,true)',t)
            (target/('film-'+str(i)+'.png')).write_bytes(base64.b64decode(out))
        return
    fps=30
    cmd=['ffmpeg','-loglevel','error','-nostdin','-y','-f','image2pipe','-framerate',str(fps),'-vcodec','mjpeg',
         '-i','-','-an','-c:v','libx264','-pix_fmt','yuv420p','-crf','16','-preset','fast','-threads','3',
         '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
         '-vf','scale=in_color_matrix=bt601:out_color_matrix=bt709:in_range=full:out_range=limited',
         '-movflags','+faststart','build/gesture.mp4']
    # Reuse the exact same image bytes while still to avoid artificial shimmer.
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as proc:
        previous=None
        for frame in range(414):
            t=frame/fps
            for a,b in [(0,.88),(2.28,3.69),(4.86,6.31),(7.49,9.15),(10.92,12.18),(13.43,13.80)]:
                if a<t<b:t=a
            if t!=previous:
                data=base64.b64decode(page.evaluate('t=>sampleFrame(t)',t))
                previous=t
            proc.stdin.write(data)
        proc.stdin.close()
        if proc.wait():raise RuntimeError('Video encoding failed')
if __name__=='__main__':
    with sync_playwright() as pw:
        browser=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:
            make(browser.new_page(viewport={'width':1280,'height':860},reduced_motion='reduce'),'--proofs' in sys.argv)
        finally:browser.close()
