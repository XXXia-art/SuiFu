"""Coverage for attachment identity, order, late output and manual correction."""
from ui import site, url, media, bridge, check_not_overflow
from verify import verify
from playwright.sync_api import sync_playwright
from pathlib import Path
from zipfile import ZipFile
import base64,os
root=Path(__file__).resolve().parents[1]
def staged(page):
    page.locator('#fileCopy:enabled').wait_for(timeout=32000)
    return page.evaluate("sentFiles.map(f=>f.name)")
def packet(page):
    return [(name,base64.b64decode(encoded)) for name,encoded in page.evaluate("sentFiles.map(f=>[f.name,btoa(f.data)])")]
def point(page,x,y):
    # Click an actual, scaled point in the scrolling chat pane.
    x,y=page.evaluate("""([x,y])=>{
        const e=$('shot'), box=$('dropShot')
        box.scrollTop=Math.max(0,y*e.clientHeight/e.naturalHeight-box.clientHeight/2+14)
        const rect=e.getBoundingClientRect()
        return [rect.x+rect.width*x/e.naturalWidth,rect.y+rect.height*y/e.naturalHeight]
    }""",[x,y])
    page.mouse.click(x,y)
    assert page.locator('#placeBar').is_hidden()
def run(b):
    page=b.new_page(viewport={'width':1240,'height':884})
    errors=[]
    page.add_init_script(bridge(None))
    page.on('pageerror',lambda x:errors.append(str(x)))
    page.goto(url)
    page.select_option('#cases','revision')
    expected=['01_聊天记录.png','02_旧方案-A.png','03_导轨座-B.png','04_验收要求.pdf']
    assert staged(page)==expected
    initial=packet(page)
    verify(initial,'订单改版.png')
    assert page.evaluate("pool[0].file.name==='验收要求.pdf'")
    centers=page.evaluate("orderedFiles().map(f=>centerOf(f.rows[0]))")
    for val,(a,z) in zip(centers,[(256,406),(658,808),(956,1037)]):
        assert a<val<z,(val,a,z)
    print('Three attachment labels on the right rows despite reversed input order.',flush=True)
    page.screenshot(path='build/revision.png',full_page=True)
    page.locator('#selected .jump').last.click()
    assert page.evaluate("$('dropShot').scrollTop>0")
    # The raw setting keeps the source screenshot itself, not a new encoding.
    page.uncheck('#numbered');assert staged(page)==expected
    verify(packet(page),'订单改版.png',False)
    page.check('#numbered');assert staged(page)==expected
    assert packet(page)==initial
    with page.expect_download() as d:page.click('#saveZip')
    d.value.save_as('build/example.zip')
    with ZipFile('build/example.zip') as z:
        assert [(f,z.read(f)) for f in z.namelist()]==initial
        Path('build/example.png').write_bytes(z.read(expected[0]))
    print('Marked clipboard batch and ZIP identical. Raw screenshot preserved on opt-out.',flush=True)
    # Manually change order, add a reference to one file, then undo it.
    page.locator('#selected .place').last.click()
    point(page,190,134)
    assert staged(page)==['01_聊天记录.png','02_验收要求.pdf','03_旧方案-A.png','04_导轨座-B.png']
    page.locator('#selected .place').first.click();page.click('#pinAgain')
    point(page,139,982)
    assert len(staged(page))==4
    assert page.locator('.mark.doc').all_text_contents()==['02','02']
    page.locator('.mark.doc').first.click();page.click('#pinRemove')
    assert staged(page)==expected
    assert page.locator('.mark.doc').all_text_contents()==['04']
    page.locator('#selected .place').first.click();page.keyboard.press('Escape')
    assert page.locator('#placeBar').is_hidden() and staged(page)==expected
    # Many edits in the same tick must publish only the last selection.
    page.evaluate("""()=>{for(let i=0;i<7;i++)$('selected').querySelector('input').click()}""")
    assert staged(page)==['01_聊天记录.png','02_导轨座-B.png','03_验收要求.pdf']
    assert len(page.locator('.mark').all())==2
    verify(packet(page),'订单改版.png')
    print('Manual correction, re-order, repeat, removal, escape, fast edits passed.',flush=True)
    # Two files competing for the very same card require resolution in numbered mode.
    page.select_option('#cases','dup')
    assert len(staged(page))==2
    for loc in page.locator('#selected .file:has(.pdf) input').all():loc.check()
    assert page.locator('#fileCopy').is_disabled() and page.locator('#saveZip').is_disabled()
    assert '同一处' in page.inner_text('#marginNote')
    page.locator('#selected .file:has(.pdf) input').last.uncheck()
    assert len(staged(page))==3
    print('Contested card suppressed until user disambiguation.',flush=True)
    page.click('#clear')
    page.set_input_files('#shotPicker',media/'聊天记录.png')
    assert len(staged(page))==1
    page.set_input_files('#filesPicker',[media/'其他项目.pdf',media/'导轨座-B.png'])
    assert len(staged(page))==2
    page.locator('#selected input').uncheck()
    assert len(staged(page))==1
    page.click('#extraLabel');page.locator('#other .place').click()
    point(page,128,455)
    assert staged(page)==['01_聊天记录.png','02_其他项目.pdf']
    page.set_input_files('#filesPicker',media/'旧方案-A.png')
    assert staged(page)==['01_聊天记录.png','02_其他项目.pdf']
    assert page.locator('.mark.doc.pin').count()==1
    print('Adding candidates retains explicit exclusions and corrections.',flush=True)
    page.click('#clear')
    files=['聊天记录.png','导轨座-B.png','验收要求.pdf']
    def fixture(route):
        i=int(route.request.url.split('/')[-1])
        route.fulfill(path=str(media/files[i]),content_type='application/octet-stream')
    page.route('**/rowfixture/*',fixture)
    def incoming(boxes):
        page.click('#capture')
        page.evaluate("""args=>{sendToPage({type:'shot',id:'rowfixture',width:700,height:804,frames:6,
                         items:args[0],notice:'',anchors:args[1],warning:false})}""",[files,boxes])
    incoming([[],[[74,258,230,149],[74,259,230,149],[78,592,228,79]],[[68,424,300,88]]])
    assert len(staged(page))==3
    assert page.locator('.mark').all_text_contents()==['02','02','03']
    assert page.evaluate('pool.every(m=>m.direct)')
    verify(packet(page))
    incoming([[],[[75,6,231,50]],[[0,-24,90,80],[60,600,300,500]]])
    assert staged(page)==['01_聊天记录.png','02_验收要求.pdf']
    assert page.evaluate('pool[0].disputed===true&&!pool[1].direct')
    print('Simulated message rectangles, deduplication, stale/invalid coordinates verified.',flush=True)
    page.select_option('#cases','none')
    assert staged(page)==['01_聊天记录.png']
    verify(packet(page),'无附件.png',False)
    for w in [1280,1024,820,680,393,340]:
        page.set_viewport_size({'width':w,'height':760})
        check_not_overflow(page)
    page.click('#clear')
    assert not page.evaluate('prepared||sentFiles.length||choices.size||placement')
    assert not errors,errors
    print('Plain chat, clear and responsive layout passed.',flush=True)
    page.close()
if __name__=='__main__':
 with sync_playwright() as p:
    b=p.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
    try:run(b)
    finally:b.close();site.shutdown()
