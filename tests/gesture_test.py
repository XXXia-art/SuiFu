"""The offline demo is self-contained. The receipt is simulated without OS clipboard access."""
from ui import site,url,media,check_not_overflow
from playwright.sync_api import sync_playwright
from pathlib import Path
from PIL import Image
from io import BytesIO
import os,base64
demo=url.replace('app.html','gesture.html')
def run(browser):
    errors=[];remote=[]
    def create(mobile=False,reduced=False):
        p=browser.new_page(viewport={'width':390 if mobile else 1320,'height':844 if mobile else 1030},has_touch=mobile,reduced_motion='reduce' if reduced else 'no-preference')
        p.on('pageerror',lambda e:errors.append(str(e)))
        p.on('request',lambda r:remote.append(r.url[:110]) if not r.url.startswith(('data:','blob:')) and r.url!=demo else None)
        p.set_default_timeout(11000)
        p.goto(demo)
        p.wait_for_function("()=>document.documentElement.dataset.ready&&image.naturalWidth===724")
        p.evaluate('new Promise(requestAnimationFrame)')
        return p
    def pos(p,num,at=.26):
        return p.evaluate("([n,at])=>{const r=image.getBoundingClientRect();return [r.left+r.width*at,r.top+n*r.height/H]}",[num,at])
    def move(p,n):
        p.evaluate("n=>{port.scrollTop=n*scale;scrollLock=port.scrollTop}",n)
        p.evaluate('new Promise(requestAnimationFrame)')
    def review(p,a,b,files,strict=False):
        p.wait_for_function('()=>stage===3&&$("export").naturalWidth>0')
        lo,hi=p.evaluate('last')
        assert abs(lo-a)<3 and abs(hi-b)<3,(lo,hi,a,b)
        names=p.evaluate('packed.map(t=>t[0])')
        assert names==['01_聊天记录.png']+files,names
        content=base64.b64decode(p.evaluate('packed[0][1].split(",")[1]'))
        with Image.open(BytesIO(content)) as frame,Image.open(media/'含清单订单.png') as orig:
            assert frame.size==((792 if files else 724),hi-lo)
            assert frame.crop((0,0,724,hi-lo)).convert('RGB').tobytes()==orig.crop((0,lo,724,hi)).convert('RGB').tobytes()
            if strict:
                with Image.open('build/quiet-example/01_聊天记录.png') as screenshot:
                    assert frame.size==screenshot.size and frame.convert('RGB').tobytes()==screenshot.convert('RGB').tobytes()
        for i,name in enumerate(names):
            with p.expect_download() as done:p.locator('#attachments button').nth(i).click()
            f=done.value
            assert f.suggested_filename==name
            assert f.path().read_bytes()==(content if not i else (media/name[3:]).read_bytes())
        print('PASS',lo,hi,names,'native and demo pixel match' if strict else 'chat and originals intact',flush=True)
    p=create()
    assert p.evaluate('y===482&&stage===0')
    p.mouse.move(*pos(p,482,.18));p.mouse.down();p.mouse.move(*pos(p,485,.8),steps=7);p.mouse.up()
    assert p.evaluate('stage===1')
    p.mouse.wheel(0,315);p.wait_for_function('()=>port.scrollTop>316')
    p.mouse.move(*pos(p,1176,.24),steps=7);p.mouse.click(*pos(p,1176,.24))
    assert p.evaluate('stage===2&&packed.length===3')
    p.keyboard.press('Control+v')
    wanted=['02_导轨座-B.png','03_验收要求.pdf']
    review(p,482,1176,wanted)
    p.keyboard.press('Escape')
    assert p.evaluate('stage===-1&&!packed.length&&!anchor')
    p.keyboard.press('Control+Alt+l')
    p.mouse.click(*pos(p,1176))
    p.mouse.wheel(0,-370);p.wait_for_function('()=>port.scrollTop<270')
    p.mouse.click(*pos(p,482))
    p.click('#paste')
    review(p,482,1176,wanted)
    p.click('#reset')
    move(p,0)
    p.mouse.click(*pos(p,48));p.mouse.click(*pos(p,49))
    assert p.evaluate('stage===1&&$("status").classList.contains("warning")')
    p.mouse.click(*pos(p,290))
    assert p.evaluate('stage===1&&packed.length===0')
    p.mouse.click(*pos(p,250))
    p.click('#paste')
    review(p,48,250,[])
    p.click('#reset');p.mouse.click(*pos(p,482));p.mouse.click(*pos(p,485),button='right')
    assert p.evaluate('stage===-1')
    p.click('#play');p.wait_for_function('()=>run&&stage===1')
    p.keyboard.press('Escape');assert p.evaluate('stage===-1&&!run&&!packed.length')
    p.click('#play');p.wait_for_function('()=>!run&&stage===3',timeout=17000)
    review(p,482,1176,wanted,True)
    p.click('#reset')
    for w in (1750,1320,1130,935,883,812,731,728,600,430,390,365,320):
        p.set_viewport_size({'width':w,'height':846});check_not_overflow(p)
    p.close()
    t=create(True,True)
    move(t,0)
    t.touchscreen.tap(*pos(t,225))
    assert t.evaluate('stage===1')
    cdp=t.context.new_cdp_session(t)
    def touch(kind,y=None):
        cdp.send('Input.dispatchTouchEvent',{'type':kind,'touchPoints':[] if y==None else [{'x':180,'y':y}]})
    # Native kinetic scrolling can continue well after touchEnd. Wait
    # for the scrollend event before testing the next independent gesture.
    t.evaluate("()=>{window.panEnded=false;port.addEventListener('scrollend',()=>window.panEnded=true,{once:true})}")
    touch('touchStart',610)
    for i in range(1,10):
        touch('touchMove',610-17*i);t.evaluate('new Promise(requestAnimationFrame)')
    touch('touchEnd')
    t.wait_for_function('()=>port.scrollTop>20&&window.panEnded')
    assert t.evaluate('stage===1&&!packed.length')
    t.tap('#reset');move(t,0)
    t.touchscreen.tap(*pos(t,224));t.touchscreen.tap(*pos(t,425))
    t.click('#paste');review(t,224,425,['02_旧方案-A.png'])
    t.click('#play');t.wait_for_function('()=>stage===3&&!run',timeout=13000)
    review(t,482,1176,wanted,True);check_not_overflow(t)
    t.screenshot(path='build/phone.png')
    t.close()
    assert not errors and not remote,(errors,remote)
    print('PASS no outgoing requests, mouse, wheel, stroke, touch, replay, reduced motion, cancel and narrow screens.')
if __name__=='__main__':
    with sync_playwright() as pw:
        b=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:run(b)
        finally:b.close();site.shutdown()
