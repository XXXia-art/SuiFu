"""The same bytes and UIA reports produced by the C# range test reach WebView.
No desktop session, WeChat account or system clipboard is used by this test."""
import base64, json, os, struct,io
from pathlib import Path
from zipfile import ZipFile
from PIL import Image
from playwright.sync_api import sync_playwright
from ui import site,url,media,bridge,check_not_overflow
from context_test import staged,packet
from verify import verify

def make_fixture(tag):
    root=Path('build')
    data=json.loads((root/(tag+'.json')).read_text())
    raw=(root/(tag+'.raw')).read_bytes()
    w,h=struct.unpack('<ii',raw[:8])
    shot=Image.frombytes('RGBA',(w,h),raw[8:],'raw','BGRA')
    with Image.open(media/'含清单订单.png') as original:
        assert original.crop((0,data['top'],w,data['bottom'])).convert('RGBA').tobytes()==shot.tobytes()
    name=root/(tag+'.png')
    shot.convert('RGB').save(name)
    return name,data['msg']
def run(browser):
    p=browser.new_page(viewport={'width':1264,'height':870})
    errors=[];files={}
    p.add_init_script(bridge(None))
    p.set_default_timeout(22000)
    p.on('pageerror',lambda e:errors.append(str(e)))
    def route(r):
        key,n=r.request.url.split('/')[-2:]
        r.fulfill(path=files[key][int(n)],content_type='application/octet-stream')
    p.route('**/line*/*',route)
    p.goto(url)
    assert p.is_visible('#captureLines') and 'Ctrl + Alt + L' in p.inner_text('#lineKeys')
    p.screenshot(path='build/line-home.png',full_page=True)
    # Cancelling a new request must not consume files or paste the previous batch.
    p.click('#captureLines')
    p.wait_for_function("()=>isCapturing&&requests.at(-1)==='captureLines'")
    p.evaluate("()=>sendToPage({type:'cancel',message:'本次选段已取消。'})")
    assert p.evaluate('!isCapturing && !ready && !autoActions.length')
    p.set_input_files('#filesPicker',media/'其他项目.pdf')
    def count():return p.evaluate('autoActions.length')
    def receive(tag,change=False):
        shot,msg=make_fixture(tag)
        if change:msg.update(autoCopy=False,warning=True,checkedAll=False,notice='剪贴板已更新。')
        files[tag]=[shot]+[media/name for name in msg['items'][1:]]
        p.click('#captureLines')
        p.wait_for_function("()=>isCapturing&&requests.at(-1)==='captureLines'")
        nc=count()
        p.evaluate("m=>sendToPage(m)",msg)
        names=staged(p)
        data=packet(p)
        if msg['autoCopy'] and p.is_checked('#auto'):
            p.wait_for_function("n=>autoActions.length===n&&!autoPosted",arg=nc+1)
            assert p.evaluate("autoActions.at(-1).names")==names
        else:
            assert count()==nc and not p.evaluate('armed||autoPosted')
        assert not any('其他项目' in n for n in names)
        verify(data,shot,len(data)>1)
        print('PASS',tag,names,'copies',count(),flush=True)
        return data
    main=receive('lineDown')
    assert [k for k,_ in main]==['01_聊天记录.png','02_导轨座-B.png','03_验收要求.pdf']
    assert p.evaluate("reportsByShot.get(shot).map(r=>r.box[1])")==[176,474]
    p.screenshot(path='build/line-result.png',full_page=True)
    with p.expect_download() as dl:p.click('#saveZip')
    dl.value.save_as('build/line-example.zip')
    with ZipFile('build/line-example.zip') as z:
        assert not z.testzip() and [(n,z.read(n)) for n in z.namelist()]==main
        Path('build/line-example.png').write_bytes(z.read(z.namelist()[0]))
    assert staged(p)==[n for n,_ in main] and count()==1
    for w in [1460,1250,1120,1024,880,801,780,680,393,320]:
        p.set_viewport_size({'width':w,'height':805});check_not_overflow(p)
    p.set_viewport_size({'width':1264,'height':930})
    assert receive('lineUp')==main
    assert receive('lineTurn')==main
    assert len(receive('lineShort'))==3
    assert len(receive('lineText'))==1
    assert len(receive('lineAll'))==5
    assert len(receive('lineCut'))==3
    assert '卡片' in p.inner_text('#captureNote') and count()==6
    assert receive('lineDown',change=True)==main and count()==6
    p.uncheck('#auto')
    assert receive('lineDown')==main and count()==6
    assert not errors,errors
    print('PASS. Same exported bytes in either direction. No stale candidate, extra text or re-copy. Split/changed/disabled withheld automatic copy.')
    p.close()
if __name__=='__main__':
    with sync_playwright() as pw:
        b=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:run(b)
        finally:b.close();site.shutdown()
