"""Inject a WeChat-like capture at the WebView boundary, no real UI automation."""
from ui import site,url,media,bridge,check_not_overflow,state
from context_test import staged,packet
from verify import verify
from playwright.sync_api import sync_playwright
import os,json
from pathlib import Path
from zipfile import ZipFile
def verify_receive(b,mixed):
 # Exercise both browser event routes without touching the system clipboard.
 q=b.new_page()
 q.goto(url.replace('app.html','receive.html'))
 q.evaluate("document.body.insertAdjacentHTML('beforeend','<input type=file multiple hidden>')")
 def event(method,files,expected):
  q.click('#reset')
  q.set_input_files('input',[dict(name=name,buffer=data,mimeType='application/octet-stream') for name,data in files])
  q.evaluate('''method=>{
   const dt=new DataTransfer()
   for(const f of document.querySelector('input').files)dt.items.add(f)
   document.dispatchEvent(method==='paste'?new ClipboardEvent(method,{clipboardData:dt,bubbles:true,cancelable:true}):new DragEvent(method,{dataTransfer:dt,bubbles:true,cancelable:true}))
  }''',method)
  q.locator('#result.ok,#result.care').wait_for()
  assert q.locator('#result.'+expected).count(),q.inner_text('#result')
  print(method,q.inner_text('#result'))
 event('paste',mixed,'ok')
 event('drop',list(reversed(mixed)),'ok')
 q.screenshot(path='build/received5.png',full_page=True)
 event('drop',mixed[:-1],'care')
 event('paste',[mixed[0],mixed[2],mixed[2],*mixed[3:]],'care')
 event('paste',[*mixed[:-1],(mixed[-1][0],mixed[-1][1]+b' ')],'care')
 q.close()
TRUTH=['旧方案-A.png','导轨座-B.png','验收要求.pdf','用料清单.csv']
BOXES=[[80,256,231,150],[80,658,231,150],[80,956,268,81],[80,1288,268,81]]
def run(b):
 p=b.new_page(viewport={'width':1290,'height':930})
 errors=[]
 p.on('pageerror',lambda e:errors.append(str(e)))
 p.add_init_script(bridge(None))
 p.goto(url)
 p.set_default_timeout(18000)
 assert p.is_checked('#auto')
 fixture={}
 def offer(route):
  capture,idx=route.request.url.split('/')[-2:]
  route.fulfill(path=media/fixture[capture][int(idx)],content_type='application/octet-stream')
 p.route('**/proof*/*',offer)
 def capture(tag,n=3,missing=-1,partial=False,bitmap=False,unsafe=False,allow=True,delay=False):
  source='含清单订单.png' if n==4 else '订单改版.png'
  rows=[];fs=[source];anchors=[[]];lookup=[source]
  for k in reversed(range(n)):
   skipped=k==missing
   name=TRUTH[k]
   issue='微信未提供文件，可能未下载或已过期' if skipped else None
   if bitmap and k==0:issue='只有位图副本，请核对'
   if not skipped:
    fs.append('剪贴板副本-01.png' if bitmap and k==0 else name)
    anchors.append([BOXES[k]]);lookup.append(name)
   rows.insert(0,dict(name=name if k>=2 else None,image=k<2,box=BOXES[k],method='另存为' if not issue else '',
                     issue=issue,idx=len(fs)-1 if not skipped else -1))
  id='proof'+str(tag)
  fixture[id]=lookup
  msg=dict(type='shot',id=id,width=724,height=1526 if n==4 else 1257,items=fs,frames=9,anchors=anchors,reports=rows,
           notice='回看中止' if partial else '',warning=partial,autoCopy=allow,checkedAll=not partial)
  if unsafe:msg['reports'][0]['box']=[-1,0,42,62]
  if tag=='mixed' and Path('build/provider.json').is_file():
   msg=json.loads(Path('build/provider.json').read_text())
   fixture[msg['id']]=msg['items']
   assert sorted(msg['items'][1:])==sorted(TRUTH) and msg['items'][1:]!=TRUTH,msg['items']
   print('Loaded C# replay export',msg['items'],flush=True)
  p.click('#capture')
  p.evaluate("msg=>{sendToPage(msg)}",msg)
  if delay:return
  value=staged(p)
  print(tag,value,p.inner_text('#status')[:60],p.inner_text('#checks')[:48],flush=True)
  return value
 def actions():
  return p.evaluate('autoActions.length')
 def names(n):
  return ['01_聊天记录.png']+[f'{i:02d}_'+name for i,name in enumerate(TRUTH[:n],2)]
 def receipt(n):
  p.wait_for_function("n=>autoActions.length===n && !autoPosted",arg=n,timeout=3500)
  assert '已复制' in p.inner_text('#captureNote')
 assert capture('clean')==names(3)
 receipt(1)
 assert p.evaluate('autoActions[0].names')==names(3) and p.locator('.issueRow').count()==0
 verify(packet(p),'订单改版.png')
 p.locator('#selected input').first.uncheck()
 assert len(staged(p))==3 and '调整' in p.inner_text('#captureNote')
 p.locator('#selected input').first.check()
 assert staged(p)==names(3) and actions()==1
 p.uncheck('#auto')
 assert capture('unchecked')==names(3) and actions()==1
 p.check('#auto')
 assert capture('partial',partial=True)==names(3) and actions()==1
 assert capture('malformed',unsafe=True)==names(3) and actions()==1
 assert capture('expired',missing=2)==names(2)
 assert actions()==1 and p.locator('.issueRow').count()==1 and p.locator('.missingMark').count()==1
 p.click('.issueRow .ghost');assert p.evaluate("$('dropShot').scrollTop>0")
 p.screenshot(path='build/missing.png',full_page=True)
 with p.expect_file_chooser() as choice:p.click('.supply')
 choice.value.set_files(media/'验收要求.pdf')
 p.wait_for_function("()=>pool.length===3&&!busy")
 assert staged(p)==names(3)
 assert actions()==1 and p.locator('.issueRow').count()==0
 verify(packet(p),'订单改版.png')
 p.click('#fileCopy')
 assert p.evaluate("checkActions.at(-1)[1]")==names(3)
 assert capture('bitmap',bitmap=True)==['01_聊天记录.png','02_导轨座-B.png','03_验收要求.pdf']
 assert actions()==1 and '位图副本' in p.inner_text('#checks')
 # A new order must not accidentally include the previous manually supplied file.
 assert capture('mixed',n=4)==names(4)
 receipt(2)
 assert p.evaluate('autoActions[1].names')==names(4)
 verify(packet(p),'含清单订单.png')
 mixed=packet(p)
 p.screenshot(path='build/mixed-proof.png',full_page=True)
 p.locator('#selected .preview').last.click()
 assert p.locator('#notice').is_visible() and 'CSV' in p.inner_text('#notice')
 p.click('#close')
 p.select_option('#cases','mixed')
 assert staged(p)==names(4) and actions()==2
 assert packet(p)==mixed
 p.screenshot(path='build/mixed-preview.png',full_page=True)
 with p.expect_download() as pick:p.click('#saveZip')
 pick.value.save_as('build/mixed.zip')
 with ZipFile('build/mixed.zip') as z:
  assert not z.testzip()
  assert [(f,z.read(f)) for f in z.namelist()]==mixed
  Path('build/mixed.png').write_bytes(z.read('01_聊天记录.png'))
 assert actions()==2
 for w in [1280,1024,840,685,393,320]:
  p.set_viewport_size({'width':w,'height':783})
  check_not_overflow(p)
 verify_receive(b,mixed)
 assert errors==[],errors
 print('PASS. Single auto-copy per verified capture only. Verified bytes for both PNGs, PDF, CSV and all chat pixels.')
 p.close()
if __name__=='__main__':
 with sync_playwright() as pw:
  b=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
  try:run(b)
  finally:b.close();site.shutdown()
