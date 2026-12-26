"""Record the offline sample. No machine, user or WeChat data are recorded."""
from pathlib import Path
import os,sys,subprocess
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'tests'))
from ui import url,site
from playwright.sync_api import sync_playwright

# Animation targets exact source rows on the same 724 x 1526 simulated conversation.
scene="""t=>{
 const tween=(a,b)=>{let s=clamp((t-a)/(b-a),0,1);return s*s*(3-2*s)}
 if(t<.001){
    document.body.classList.add('film')
    document.querySelector('footer span').textContent='交互样片　·　桌面版没有主窗口'
    run=true;port.scrollTop=Math.max(0,482*scale-height*.485)
    go(-1);document.querySelector('#caption').textContent='虚构对话'
    window.startPosition=port.scrollTop
    window.endPosition=Math.round(421*scale)
 }
 document.querySelector('footer span+span').classList.toggle('hit',t>.46&&t<1.06)
 if(t>=.65&&t<2.38){
    if(stage<0)go(0)
    const p=tween(.7,1.95)
    y=342+140*p;actualX=x=width*(.735-.355*p)
    press=t>2.2&&t<2.36?{}:null
    draw()
 }
 if(t>=2.38&&t<6.18){
    if(stage===0){press=null;pick(482)}
    let s=tween(2.52,3.09),scroll=tween(3.15,5.15),finish=tween(4.77,5.43)
    port.scrollTop=startPosition+(endPosition-startPosition)*scroll
    let page=482+132*s+(endPosition-startPosition)*scroll/scale
    y=page+(1176-page)*finish;actualX=x=width*(.38+.27*s-.41*scroll)
    press=t>6&&t<6.16?{}:null
    draw()
 }
 if(t>=6.18&&t<7.94){
   if(stage===1){press=null;pick(1176);hideNotice()}
   const badge=$('status')
   badge.hidden=false
   const k=ease((t-6.18)/.24)
   $('rad').setAttribute('d',root(k));$('rad').setAttribute('stroke-width',10+8*k);$('num').style.opacity=1-k
   badge.style.opacity=Math.min(tween(6.18,6.30),1-tween(7.43,7.83))
   $('steps').classList.toggle('hit',t>7.47&&t<7.94)
 }
 if(t>=7.94){
    if(stage===2){run=false;$('steps').classList.remove('hit');receive()}
    let n=tween(7.94,8.25)
    $('received').style.opacity=n
    $('received').style.transform='translateY('+(1-n)*10+'px)'
 }
}"""
def record(p):
    p.goto(url.replace('app.html','gesture.html'))
    p.wait_for_function('()=>document.documentElement.dataset.ready')
    p.evaluate("document.fonts.ready")
    video=root/'build/gesture.mp4'
    fps=30
    encoder=subprocess.Popen(['ffmpeg','-loglevel','error','-y','-f','image2pipe','-framerate',str(fps),'-vcodec','png','-i','pipe:0','-an','-pix_fmt','yuv420p','-c:v','libx264','-preset','veryfast','-crf','15','-movflags','+faststart','-threads','3',str(video)],stdin=subprocess.PIPE)
    previous=None
    for i in range(315):
        t=i/fps
        still=next((index for index,(a,b) in enumerate([(0,.45),(.49,.64),(1.96,2.2),(2.40,2.50),(3.1,3.14),(5.47,5.99),(6.02,6.15),(6.53,7.41),(8.39,11)]) if a<=t<=b),None)
        if still is None or still!=previous:
            p.evaluate(scene,t)
            if t>=8.26:p.evaluate("document.querySelector('#export').decode()")
            frame=p.screenshot(type='png')
        previous=still
        if i in [0,52,94,124,168,191,214,271]:
            (root/f'build/shot-{i}.png').write_bytes(frame)
        encoder.stdin.write(frame)
        if i%60==0:print('frame',i,flush=True)
    encoder.stdin.close()
    assert encoder.wait()==0
    assert p.evaluate('stage===3&&packed.length===3')
    print('Recorded',video.stat().st_size,'bytes')
if __name__=='__main__':
    with sync_playwright() as pw:
        b=pw.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        p=b.new_page(viewport={'width':1360,'height':1032})
        errors=[]
        p.on('pageerror',lambda e:errors.append(str(e)))
        try:record(p)
        finally:b.close();site.shutdown()
        assert not errors,errors
