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
    port.scrollTop=Math.max(0,482*scale-height*.485)
    go(-1);$('caption').textContent='虚构对话'
    window.startPosition=port.scrollTop
    window.endPosition=Math.round(Math.min(image.clientHeight-height,1176*scale-height*.82))
 }
 if(t<4){
   const level=ease(tween(.55,1.0))*(1-ease(tween(3.25,3.7)))
   const reveal=ease(tween(.68,1.01))*(1-tween(3.22,3.39))
   if(t>.55&&t<3.70&&prefs.hidden)expand(true)
   if(t>1.62&&t<2.82&&!listening)record()
   if(t>2.82&&listening)syncKeys()
   if(t>=3.7&&!prefs.hidden)expand(false)
   shell.style.width=(150+166*level)+'px'
   shell.style.height=(44+128*level)+'px'
   prefs.style.opacity=$('state').style.opacity=reveal
   head.style.background=t>.34&&t<.66||t>3.14&&t<3.32?'#ffffff16':'transparent'
   $('edit').style.boxShadow=t>1.42&&t<1.66?'inset 0 0 0 1px #60e5c5':'none'
   return
 }
 t-=4
 if(!window.startedDemo){
   window.startedDemo=true
   shell.style.removeProperty('height');shell.style.removeProperty('width')
   prefs.style.removeProperty('opacity');$('state').style.removeProperty('opacity')
   $('steps').querySelector('li').lastChild.textContent='在消息之间点一下'
 }
 document.querySelector('footer span+span').classList.toggle('hit',t>.46&&t<1.06)
 if(t>=.65&&t<2.38){
    if(stage<0){run=true;triggered=true;go(0)}
    const p=tween(.7,1.95)
    y=342+140*p
    press=t>2.2&&t<2.36?{}:null
    draw()
 }
 if(t>=2.38&&t<6.18){
    if(stage===0){press=null;pick(482)}
    let s=tween(2.52,3.09),scroll=tween(3.15,5.15),finish=tween(4.77,5.43)
    port.scrollTop=startPosition+(endPosition-startPosition)*scroll
    let page=482+132*s+(endPosition-startPosition)*scroll/scale
    y=page+(1176-page)*finish
    press=t>6&&t<6.16?{}:null
    draw()
 }
 if(t>=6.18&&t<7.94){
   if(stage===1){press=null;pick(1176);hideNotice();report('已复制长图和 2 份附件','done')}
   const badge=$('status')
   shell.style.width=(150+(parseFloat(shell.style.getPropertyValue('--notice'))-150)*ease(tween(6.18,6.50))*(1-ease(tween(7.67,7.93))))+'px'
   badge.hidden=false
   badge.style.opacity=Math.min(tween(6.18,6.30),1-tween(7.43,7.83))
   $('steps').classList.toggle('hit',t>7.47&&t<7.94)
 }
 if(t>=7.94){
    if(stage===2){shell.style.removeProperty('width');run=false;$('steps').classList.remove('hit');receive()}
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
    for i in range(435):
        t=i/fps
        holds=[(0,.32),(.38,.54),(1.04,1.4),(1.46,1.6),(1.68,2.78),(2.87,3.12),(3.72,4.45),(4.49,4.64),(5.96,6.2),(6.40,6.50),(7.1,7.14),(9.47,9.99),(10.02,10.15),(10.53,11.41),(12.39,15)]
        still=next((index for index,(a,b) in enumerate(holds) if a<=t<=b),None)
        if still is None or still!=previous:
            p.evaluate(scene,t)
            if t>=12.26:p.evaluate("document.querySelector('#export').decode()")
            frame=p.screenshot(type='png')
        previous=still
        if i in [0,39,63,172,214,244,288,320,344,391]:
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
        p=b.new_page(viewport={'width':1280,'height':920})
        errors=[]
        p.on('pageerror',lambda e:errors.append(str(e)))
        try:record(p)
        finally:b.close();site.shutdown()
        assert not errors,errors
