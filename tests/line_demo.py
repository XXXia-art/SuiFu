"""Exercise the standalone two-line sample via mouse, wheel, touch and keyboard."""
import os
from zipfile import ZipFile
from pathlib import Path
from io import BytesIO
from PIL import Image
from playwright.sync_api import sync_playwright
from ui import site,url,media,check_not_overflow
folder=Path('build')
demo=url.replace('app.html','line-demo.html')
def run(b):
    errors=[];unexpected=[]
    def openpage(mobile=False):
        p=b.new_page(viewport={'width':390 if mobile else 1200,'height':844 if mobile else 1070},has_touch=mobile)
        p.on('pageerror',lambda err:errors.append(str(err)))
        p.on('request',lambda r:unexpected.append(r.url[:100]) if not (r.url==demo or r.url.startswith(('blob:','data:'))) else None)
        p.set_default_timeout(8000)
        p.goto(demo)
        p.locator('#pointer:visible').wait_for()
        return p
    def pos(p,y,x=.58):
        return p.evaluate("""([y,x])=>{
          const r=board.getBoundingClientRect()
          return [r.left+x*r.width,r.top+r.height*y/H]
        }""",[y,x])
    def complete(p,first,last,expected):
        p.locator('#actions:visible').wait_for()
        p.wait_for_function("()=>$('outImg').naturalHeight>0")
        actual=p.evaluate('[start,y]')
        assert all(abs(c-d)<=2 for c,d in zip(actual,[first,last])),actual
        lo,hi=sorted(actual)
        assert p.evaluate("batch.map(f=>f.name)")==['01_聊天记录.png']+expected
        with p.expect_download() as get:p.click('#save')
        zpath=folder/'lines-download.zip'
        get.value.save_as(zpath)
        with ZipFile(zpath) as z:
            assert z.testzip() is None and z.namelist()==['01_聊天记录.png']+expected
            for f in expected:assert z.read(f)==(media/f[3:]).read_bytes(),f
            shot=z.read(z.namelist()[0])
            with Image.open(media/'含清单订单.png') as raw, Image.open(BytesIO(shot)) as out:
                assert out.size==(raw.width,hi-lo)
                assert raw.crop((0,lo,raw.width,hi)).convert('RGBA').tobytes()==out.convert('RGBA').tobytes()
        with p.expect_download() as get:p.click('#png')
        assert Path(get.value.path()).read_bytes()==shot
        print('PASS',actual,expected,'preserved PNG pixels and attachment bytes')
        return shot
    p=openpage()
    p.click('#preset');p.locator('#actions:visible').wait_for()
    p.wait_for_function("()=>$('outImg').naturalHeight>0")
    p.wait_for_function("()=>port.scrollTop>120")
    p.screenshot(path=folder/'two-lines.png')
    wanted=['02_导轨座-B.png','03_验收要求.pdf']
    crop=complete(p,482,1176,wanted)
    p.click('#enlarge')
    assert p.locator('#viewer #full').is_visible()
    p.keyboard.press('Escape')
    assert p.locator('#viewer').is_hidden()
    p.click('#restart')
    # Horizontal drag, actual viewport scrolling, then single click.
    p.wait_for_function('()=>port.scrollTop===0')
    p.mouse.move(*pos(p,482,.22));p.mouse.down();p.mouse.move(*pos(p,484,.72),steps=8);p.mouse.up()
    assert p.evaluate('start!==null&&!finished')
    p.mouse.wheel(0,610);p.wait_for_function("()=>port.scrollTop>500")
    p.mouse.click(*pos(p,1176))
    complete(p,482,1176,wanted)
    p.keyboard.press('Escape')
    assert p.evaluate('start===null&&!finished&&!batch.length')
    p.mouse.click(*pos(p,1176))
    p.mouse.wheel(0,-655);p.wait_for_function("()=>port.scrollTop===0")
    p.mouse.click(*pos(p,482))
    complete(p,1176,482,wanted)
    p.click('#restart')
    p.mouse.click(*pos(p,195));p.mouse.click(*pos(p,196))
    assert not p.evaluate('finished') and '太近' in p.inner_text('#flow')
    p.mouse.click(*pos(p,332))
    assert p.locator('#tip.warn').is_visible()
    complete(p,195,332,[])
    p.click('#restart')
    p.mouse.click(*pos(p,91))
    p.mouse.click(*pos(p,250),button='right')
    assert p.evaluate('start===null')
    p.keyboard.press('Control+Alt+l')
    p.keyboard.press('Enter');p.keyboard.press('Shift+ArrowDown');p.keyboard.press('Enter')
    p.locator('#actions:visible').wait_for()
    assert p.evaluate("Math.abs(start-y)===32")
    for w in [1440,1140,980,790,755,600,412,390,320]:
        p.set_viewport_size({'width':w,'height':800});check_not_overflow(p)
    p.close()
    t=openpage(True)
    a=pos(t,226);d=pos(t,425)
    t.touchscreen.tap(*a);assert t.evaluate('start!==null&&!finished')
    # Use a real Chromium touch gesture. A vertical pan inside the board
    # must move the conversation without committing a second mark.
    client=t.context.new_cdp_session(t)
    def finger(kind,y=None):
        pts=[] if y is None else [{'x':180, 'y':y}]
        client.send('Input.dispatchTouchEvent',{'type':kind,'touchPoints':pts})
    # Native kinetic scrolling can continue well after touchEnd. Wait
    # for the scrollend event before testing the next independent gesture.
    t.evaluate("()=>{window.panEnded=false;port.addEventListener('scrollend',()=>window.panEnded=true,{once:true})}")
    finger('touchStart',605)
    for i in range(1,11):
        finger('touchMove',605-i*17)
        t.evaluate('new Promise(requestAnimationFrame)')
    finger('touchEnd')
    t.wait_for_function("()=>port.scrollTop>25&&window.panEnded")
    assert t.evaluate('start!==null&&!finished'), 'Scroll committed the end line'
    t.tap('#restart')
    t.wait_for_function('()=>port.scrollTop===0')
    t.touchscreen.tap(*a);assert t.evaluate('start!==null&&!finished')
    t.touchscreen.tap(*d);t.locator('#actions:visible').wait_for()
    check_not_overflow(t)
    complete(t,226,425,['02_旧方案-A.png'])
    t.close()
    assert not errors and not unexpected,(errors,unexpected)
    print('PASS isolated offline demo, click/drag/wheel, reverse, cancellation, keyboard, touch, split card and responsive widths.')
if __name__=='__main__':
    with sync_playwright() as pw:
        browser=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:run(browser)
        finally:browser.close();site.shutdown()
