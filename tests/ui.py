"""Offline browser test for the desktop interface and its protocol.
The .NET host is substituted here. This does not claim to operate Windows or WeChat."""
from playwright.sync_api import sync_playwright
import os,sys,json,io,base64
from pathlib import Path
from zipfile import ZipFile
from verify import verify
from functools import partial
from http.server import SimpleHTTPRequestHandler,ThreadingHTTPServer
from threading import Thread
BASE=Path(__file__).resolve().parents[1];os.chdir(BASE)
site=ThreadingHTTPServer(('127.0.0.1',0),partial(SimpleHTTPRequestHandler,directory=str(BASE/'build')))
Thread(target=site.serve_forever,daemon=True).start()
url=f'http://127.0.0.1:{site.server_port}/app.html'
media=BASE/'web'/'media'
def check_not_overflow(page):
 assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+2')
def state(page):
 return page.evaluate('({status:$("status").innerText,seq, busy,ready,desktop,confirmed,transferToken,all:allSelected().map(m=>m.file.name),native:window.sentFiles?.map(m=>m.name)})')
def done(page):
 page.locator('#fileCopy:enabled').wait_for(timeout=65000)
 res=state(page)
 assert res['confirmed']>0 and res['confirmed']==res['transferToken'] and res['ready'] and len(res['all'])==len(res['native']),res
 print(res,flush=True)
 return res
def bridge(path):
 return """(() => {
 window.chrome=window.chrome||{};window.requests=[]
 window.sentFiles=[];window.checkActions=[];window.opts=[];window.autoActions=[]
 let receiver
 window.sendToPage=data=>receiver({data})
 window.chrome.webview={
   addEventListener:(ev,f)=>{receiver=f},
   postMessage:m=>{
    if(m.cmd==="hello")queueMicrotask(()=>sendToPage({type:'hello',hot:true,bulkHot:true,lineHot:true}))
    if(m.cmd==="option")window.opts.push(m.on)
    if(m.cmd==="capture"||m.cmd==="captureSelection"||m.cmd==="captureLines"){window.requests.push(m.cmd);sendToPage({type:'starting'})}
    if(m.cmd==='appendSelection')window.appendRequest=m.request
    if(m.cmd==="invalidate"){sentFiles=[];window.stage=null}
    if(m.cmd==="begin"){sentFiles=[];window.stage=m}
    if(m.cmd==="item"){if(m.key!==stage.key)throw Error("key mismatch");sentFiles.push({name:m.name,declared:m.size,data:''})}
    if(m.cmd==="bytes"){sentFiles.at(-1).data+=atob(m.chunk)}
    if(m.cmd==="seal"){
     if(stage.count!==sentFiles.length||!sentFiles.every(f=>f.declared===f.data.length))throw Error('wrong byte lengths')
     setTimeout(()=>sendToPage({type:"ready",key:m.key,count:sentFiles.length}),5)
    }
    if(m.cmd==='autoCopy'){
     if(!stage||m.key!==stage.key)throw Error("stale automatic copy")
     autoActions.push({id:m.id,names:sentFiles.map(f=>f.name)})
     setTimeout(()=>sendToPage({type:'autoResult',ok:true,key:m.key,message:'模拟已复制长图和 '+(sentFiles.length-1)+' 份附件。请在 AI 输入框核对 '+sentFiles.length+' 份文件。'}),5)
    }
    if(['copy','drag','folder'].includes(m.cmd)){
     if(!stage||m.key!==stage.key)throw Error("stale")
     window.checkActions.push([m.cmd,sentFiles.map(f=>f.name)])
     setTimeout(()=>sendToPage({type:'tip',message:'测试完毕'}),4)
    }
   }
 }
})()"""
def native_test(browser):
 page=browser.new_page(viewport={'width':1250,'height':875})
 errors=[];requests=[]
 page.on('console',lambda m: print(m.type,m.text[:125]) if m.type=='error' else None)
 page.on('pageerror',lambda e:(errors.append(str(e)),print('JSERR',e,flush=True)))
 page.on('request',lambda req: requests.append(req.url[:125]))
 page.add_init_script(bridge(None))
 page.set_default_timeout(22000)
 page.goto(url)
 assert page.evaluate('desktop && !ready && $("cases").value==="own"')
 page.screenshot(path='build/welcome.png',full_page=True);check_not_overflow(page)
 page.click('#demo')
 out=done(page)
 assert out['native']==['01_聊天记录.png','02_导轨座-B.png','03_验收要求.pdf']
 page.screenshot(path='build/desk.png',full_page=True)
 def match_original():
  data=page.evaluate('sentFiles.map(f=>[f.name,btoa(f.data)])')
  verify([(n,base64.b64decode(b)) for n,b in data])
 match_original()
 page.click('#viewOutput')
 assert page.locator('#viewer.context').is_visible()
 assert page.evaluate("$('full').src===prepared.url")
 page.click('#close')
 page.locator('#selected .preview').first.click()
 assert page.locator('#viewer').is_visible()
 page.click('#close')
 page.locator('#selected .preview').last.click()
 assert page.locator('#viewer #pdfView').is_visible()
 page.click('#close')
 page.click('#fileCopy')
 page.locator('#selected input').first.uncheck()
 minus=done(page)
 assert minus['native']==['01_聊天记录.png','02_验收要求.pdf']
 match_original()
 page.click('#fileCopy')
 page.locator('#fileDrag').dispatch_event('mousedown',{'button':0})
 page.click('#fileOpen')
 a=page.evaluate('checkActions')
 assert [x[0] for x in a]==['copy','copy','drag','folder'] and [len(x[1]) for x in a]==[3,2,2,2]
 page.locator('#clear').click()
 assert not page.evaluate('sentFiles.length')
 page.locator('#auto').check();page.locator('#capture').click()
 assert page.evaluate("opts.at(-1)===true && isCapturing && $('auto').checked")
 page.evaluate("sendToPage({type:'cancel',message:'已取消'})")
 assert not page.evaluate('isCapturing')
 files=['聊天记录.png','导轨座-B.png','验收要求.pdf','其他项目.pdf']
 def fixtures(route):
  i=int(route.request.url.split('/')[-1])
  route.fulfill(path=str(media/files[i]),content_type='application/octet-stream')
 page.route('**/demoart/*',fixtures)
 def simulate(choices):
  page.click('#capture')
  page.evaluate("""a=>{sendToPage({type:'shot',id:'demoart',width:700,height:804,frames:6,items:a,notice:'',warning:false})}""",choices)
  return done(page)
 assert len(simulate(files)['native'])==3
 match_original()
 d=simulate(['聊天记录.png','剪贴板副本-01.png','验收要求.pdf'])
 assert d['native']==['01_聊天记录.png','02_验收要求.pdf']
 assert '副本' in d['status']
 assert len(simulate(['聊天记录.png'])['native'])==1
 page.set_input_files('#filesPicker',[media/x for x in files[1:]])
 assert len(done(page)['native'])==3
 assert len(simulate(['聊天记录.png'])['native'])==3
 page.select_option('#cases','long')
 assert len(done(page)['native'])==4
 page.select_option('#cases','dup')
 assert len(done(page)['native'])==2
 for width in [1060,830,680]:
  page.set_viewport_size({'width':width,'height':751});check_not_overflow(page)
  page.screenshot(path=f'build/desk{width}.png',full_page=True)
 external=[r for r in requests if not r.startswith(('blob:',url.split('app.html')[0],'data:','chrome://resources/','chrome-extension://mhjfbmdgcfjbbpaeojofohoefgiehjai/'))]
 print('external',external,'errors',errors)
 assert not external and not errors
 page.close()
def offline(browser):
 page=browser.new_page()
 page.goto(url)
 page.locator('#saveZip:enabled').wait_for(timeout=45000)
 assert page.evaluate('!desktop && allSelected().length===4')
 page.select_option('#cases','all')
 page.locator('#saveZip:enabled').wait_for(timeout=45000)
 assert page.evaluate('!desktop && allSelected().length===3')
 with page.expect_download() as task:page.click('#saveZip')
 task.value.save_as('build/web.zip')
 with ZipFile('build/web.zip') as z:
  assert len(z.namelist())==3
  verify([(name,z.read(name)) for name in z.namelist()])
  (BASE/'build'/'single-sample.png').write_bytes(z.read('01_聊天记录.png'))
 print('Offline export OK')
 page.close()
if __name__=='__main__':
 with sync_playwright() as p:
  browser=p.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
  try:native_test(browser);offline(browser)
  finally:browser.close();site.shutdown()
