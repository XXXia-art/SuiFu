"""Windows batch fixture -> WebView -> clipboard/drop receiver. No real WeChat."""
from pathlib import Path
from zipfile import ZipFile
from io import BytesIO
import json,os,time
from PIL import Image
from playwright.sync_api import sync_playwright
from ui import site,url,media,bridge,check_not_overflow
from context_test import packet,staged
from one_step import verify_receive
from verify import verify

def paste(p,files,with_text=True):
    # Mimic a clipboard with actual File objects, optionally with text as well.
    p.set_input_files('#testPaste',files)
    p.evaluate("""withText=>{
      const data=new DataTransfer()
      if(withText)data.setData('text/plain','这段文字不该产生单独的聊天文本文件')
      for(const file of $('testPaste').files)data.items.add(file)
      document.dispatchEvent(new ClipboardEvent('paste',{clipboardData:data,bubbles:true,cancelable:true}))
    }""",with_text)

def inspect_footer(pkg,name):
    with Image.open(media/name) as original,Image.open(BytesIO(pkg[0][1])) as out:
        assert out.width==original.width and out.height>original.height
        assert out.crop((0,0,*original.size)).convert('RGBA').tobytes()==original.convert('RGBA').tobytes()
        assert len(set(out.crop((0,original.height,out.width,out.height)).tobytes()))>30

def run(b):
    p=b.new_page(viewport={'width':1290,'height':930})
    errors=[];fixtures={}
    p.on('pageerror',lambda e:errors.append(str(e)))
    p.add_init_script(bridge(None))
    p.goto(url)
    p.set_default_timeout(24000)
    p.evaluate("""document.body.insertAdjacentHTML('beforeend','<input type=file id=testPaste multiple hidden>')""")
    def offer(route):
        key,idx=route.request.url.split('/')[-2:]
        route.fulfill(path=media/fixtures[key][int(idx)],content_type='application/octet-stream')
    p.route('**/bulk*/*',offer)
    def push(key,files,source,names=None,can_copy=True):
        with Image.open(media/source) as img:w,h=img.size
        msg=dict(type='shot',id=key,items=['聊天截图.png',*(names or files)],selectionCount=len(files),
                 frames=1,width=w,height=h,anchors=[],reports=[],checkedAll=can_copy,autoCopy=can_copy,
                 warning=not can_copy,notice='' if can_copy else '剪贴板已更新，请手动复制。')
        return send(msg,[source]+files)
    Actions=lambda:p.evaluate("autoActions.length")
    def send(msg,files):
        key=msg['id']
        fixtures[key]=files
        n=Actions();begin=time.monotonic()
        p.click('#captureSelection')
        p.wait_for_function("()=>isCapturing && requests.at(-1)==='captureSelection'")
        p.evaluate('m=>sendToPage(m)',msg)
        names=staged(p)
        if msg['autoCopy']:
            p.wait_for_function('n=>autoActions.length===n && !autoPosted',arg=n+1)
            assert p.evaluate("autoActions.at(-1).names")==names
            assert p.evaluate("autoActions.at(-1).id")==key
        else:
            assert not p.evaluate('armed||autoPosted') and Actions()==n
        print('Batch',key,round(time.monotonic()-begin,2),names,p.inner_text('#batchSummary'),flush=True)
        return names
    def fixture(key):
        data=json.loads(Path('build/'+key+'.json').read_text())
        return send(data['msg'],[data['source']]+data['msg']['items'][1:])
    # A stale candidate and the optional per-message retrieval feature must
    # have no influence on the explicit batch.
    p.set_input_files('#filesPicker',media/'其他项目.pdf')
    p.uncheck('#auto')
    full=['01_聊天记录.png','02_旧方案-A.png','03_导轨座-B.png','04_验收要求.pdf','05_用料清单.csv']
    assert fixture('bulkOrder')==full
    mixed=packet(p)
    verify(mixed,'含清单订单.png')
    assert p.evaluate("pool.length===4&&pool.every(m=>isPick(m.file)&&m.selected)")
    assert not p.locator('#batchSummary').is_hidden()
    p.screenshot(path='build/bulkPreview.png',full_page=True)
    with p.expect_download() as pick:p.click('#saveZip')
    pick.value.save_as('build/bulkExample.zip')
    with ZipFile('build/bulkExample.zip') as z:
        assert not z.testzip() and [(f,z.read(f)) for f in z.namelist()]==mixed
        Path('build/bulkExample.png').write_bytes(z.read(full[0]))
    assert staged(p)==full and Actions()==1
    for w in [1280,970,780,680,393,320]:
        p.set_viewport_size({'width':w,'height':780})
        check_not_overflow(p)
    p.set_viewport_size({'width':1290,'height':930})
    verify_receive(b,mixed)
    assert fixture('bulkSingle')==['01_聊天记录.png','02_导轨座-B.png']
    verify(packet(p))
    # Same filename with different bytes, and identical file repeated. No
    # message position is known, so numbering goes in an appendix only.
    loose=['导轨座-B.png','旧方案-A.png','导轨座-B.png']
    prefix=['01_聊天记录.png','02_图纸.png','03_图纸.png','04_图纸.png']
    assert push('bulkDuplicate',loose,'无附件.png',['图纸.png']*3)==prefix
    data=packet(p)
    assert [v for _,v in data[1:]]==[(media/f).read_bytes() for f in loose]
    assert p.locator('.mark').count()==0 and '3 份未定位' in p.inner_text('#batchSummary')
    inspect_footer(data,'无附件.png')
    p.locator('#selected input').last.uncheck()
    assert len(staged(p))==3
    p.locator('#selected input').last.check()
    assert staged(p)==prefix and packet(p)==data and Actions()==3
    p.uncheck('#numbered');assert staged(p)==prefix
    assert packet(p)[0][1]==(media/'无附件.png').read_bytes()
    p.check('#numbered');assert staged(p)==prefix
    assert push('bulkConflict',['验收要求.pdf','其他项目.pdf'],'聊天记录.png',['验收要求.pdf']*2)==['01_聊天记录.png','02_验收要求.pdf','03_验收要求.pdf']
    assert p.locator('.mark').count()==0
    inspect_footer(packet(p),'聊天记录.png')
    assert push('bulkChanged',['导轨座-B.png'],'聊天记录.png',can_copy=False)==['01_聊天记录.png','02_导轨座-B.png']
    assert Actions()==4 and '已更新' in p.inner_text('#captureNote')
    p.click('#fileCopy')
    assert p.evaluate('checkActions.at(-1)[1]')==staged(p)
    print('PASS conflict, unplaced, edited selection, raw fallback, no stale auto-copy',flush=True)
    # A single pasted image is the screenshot only when no real shot exists.
    p.click('#clear')
    paste(p,[media/'订单改版.png'],False)
    assert staged(p)==['01_聊天记录.png']
    verify(packet(p),'订单改版.png',False)
    paste(p,[media/'导轨座-B.png'],False)
    assert staged(p)==['01_聊天记录.png','02_导轨座-B.png']
    verify(packet(p),'订单改版.png')
    paste(p,[media/'验收要求.pdf',media/'旧方案-A.png'])
    assert staged(p)==full[:-1]
    verify(packet(p),'订单改版.png')
    assert p.evaluate("shot.name==='订单改版.png' && pickedSummary().label.includes('3 / 3')")
    p.click('#fileCopy')
    assert p.evaluate('checkActions.at(-1)[1]')==full[:-1]
    old=packet(p)
    paste(p,[dict(name='额外.csv',mimeType='text/csv',buffer=b'test'),dict(name='bad.exe',mimeType='application/octet-stream',buffer=b'wrong type')])
    assert '未加入任何文件' in p.inner_text('#captureNote') and old==packet(p)
    p.set_input_files('#shotPicker',media/'无附件.png')
    assert staged(p)==['01_聊天记录.png']
    verify(packet(p),'无附件.png',False)
    p.click('#clear')
    paste(p,[media/'验收要求.pdf',media/'旧方案-A.png',media/'导轨座-B.png'])
    assert p.evaluate('!shot&&pool.length===3')
    p.set_input_files('#shotPicker',media/'订单改版.png')
    assert staged(p)==full[:-1]
    verify(packet(p),'订单改版.png')
    # The native append action reads the Windows file list without relying on
    # Chromium to expose all selected files in a browser paste event.
    p.set_input_files('#shotPicker',media/'订单改版.png')
    assert staged(p)==['01_聊天记录.png']
    def request():
        p.click('#pasteFiles')
        assert p.locator('#fileCopy').is_disabled() and p.locator('#pasteFiles').is_disabled()
        return p.evaluate("window.appendRequest")
    def respond(req,key,files):
        fixtures[key]=files
        p.evaluate('m=>sendToPage(m)',dict(type='append',id=key,request=req,items=files))
    respond(request(),'bulkPaste',['验收要求.pdf','旧方案-A.png','导轨座-B.png'])
    assert staged(p)==full[:-1]
    verify(packet(p),'订单改版.png')
    previous=packet(p)
    p.evaluate('m=>sendToPage(m)',dict(type='append',request=request(),error='文件未下载'))
    assert staged(p)==full[:-1] and previous==packet(p)
    assert '文件未下载' in p.inner_text('#captureNote')
    pending=request()
    p.click('#clear')
    p.set_input_files('#shotPicker',media/'仅图片.png')
    assert staged(p)==['01_聊天记录.png']
    respond(pending,'bulkStale',['验收要求.pdf'])
    assert staged(p)==['01_聊天记录.png'] and p.evaluate('!pendingAdd && !pool.length')
    verify(packet(p),'仅图片.png',False)
    # Even an accepted extension must not silently lose a corrupt part of a paste.
    paste(p,[dict(name='a.csv',mimeType='text/csv',buffer=b'a,b'),dict(name='损坏.pdf',mimeType='application/pdf',buffer=b'invalid')])
    p.wait_for_function("()=>ready&&!busy&&!!pool.find(m=>m.error)")
    assert p.locator('#fileCopy').is_disabled() and p.locator('#saveZip').is_disabled()
    assert '损坏.pdf' in p.inner_text('#marginNote')
    p.click('#clearFiles')
    assert staged(p)==['01_聊天记录.png']
    paste(p,[media/'仅图片.png'],False)
    assert staged(p)==['01_聊天记录.png','02_仅图片.png']
    assert packet(p)[1][1]==(media/'仅图片.png').read_bytes()
    assert Actions()==4 and not errors,errors
    assert not p.evaluate('isCapturing||autoPosted||armed')
    # A user can request a raw shot before capturing. No image matching
    # or filename OCR is necessary for host-validated FileDrop entries.
    p.click('#clear')
    p.uncheck('#numbered')
    p.evaluate("""()=>{
      window.saveSearch=searchArea
      window.hadSearch=false
      searchArea=im=>{window.hadSearch=true;return window.saveSearch(im)}
    }""")
    assert fixture('bulkOrder')==['01_聊天记录.png','02_用料清单.csv','03_验收要求.pdf','04_导轨座-B.png','05_旧方案-A.png']
    verify(packet(p),'含清单订单.png',False)
    assert not p.evaluate('hadSearch') and p.evaluate("pool.every(m=>m.deferPlacement)")
    assert '原始长图' in p.inner_text('#batchSummary') and Actions()==5
    p.check('#numbered')
    assert staged(p)==full and p.evaluate('hadSearch') and Actions()==5
    verify(packet(p),'含清单订单.png')
    assert errors==[],errors
    print('PASS raw batch bypassed OCR, chat and files byte-identical. Re-enabling labels did not copy again.',flush=True)
    print('PASS shot first, files first, single image, no text, supported and rejected files, no carry-over.',flush=True)
    p.close()
if __name__=='__main__':
    with sync_playwright() as pw:
        b=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:run(b)
        finally:b.close();site.shutdown()
