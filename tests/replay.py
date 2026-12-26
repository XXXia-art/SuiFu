import struct,os,io,subprocess
from pathlib import Path
from verify import verify
from playwright.sync_api import sync_playwright
from PIL import Image
from threading import Thread
from functools import partial
from http.server import SimpleHTTPRequestHandler,ThreadingHTTPServer
from zipfile import ZipFile
base=Path(__file__).resolve().parents[1];os.chdir(base)
files=Path('web/media')
site=ThreadingHTTPServer(('127.0.0.1',0),partial(SimpleHTTPRequestHandler,directory='build'))
Thread(target=site.serve_forever,daemon=True).start()
url=f'http://127.0.0.1:{site.server_port}/'
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
 a=b.new_page();a.goto(url+'app.html');a.locator('#saveZip:enabled').wait_for()
 good=[]
 for scale,width,height in [(1,1366,768),(1.25,1200,820),(1.5,1024,745)]:
  print('Test',scale,width,height)
  page=b.new_page(viewport={'width':width,'height':height},device_scale_factor=scale)
  page.goto(url+'receive.html')
  chat=page.locator('#chat')
  page.screenshot(path=f'build/drop-{scale}.png',full_page=True)
  assert chat.evaluate('e=>e.scrollTop')>0
  frames=[]
  for i in range(10):
   data=chat.screenshot()
   im=Image.open(io.BytesIO(data)).convert('RGBA')
   fname='build/view-'+str(i)+'.raw';frames.append(fname)
   Path(fname).write_bytes(struct.pack('<ii',*im.size)+im.tobytes('raw','BGRA'))
   print('scroll',chat.evaluate('e=>e.scrollTop'),im.size)
   if chat.evaluate('e=>e.scrollTop')<1:break
   chat.evaluate('e=>e.scrollTop-=122')
  out='build/stitched.raw'
  subprocess.run(['dotnet','tests/bin/Release/net8.0/Checks.dll','--replay',out,*frames],check=True)
  blob=Path(out).read_bytes();w,h=struct.unpack('<ii',blob[:8])
  fname=f'build/stitched-{scale}.png'
  Image.frombytes('RGBA',(w,h),blob[8:],'raw','BGRA').save(fname)
  a.click('#clear');a.set_input_files('#shotPicker',fname)
  a.locator('#saveZip:enabled').wait_for()
  a.set_input_files('#filesPicker',[files/f for f in ['导轨座-B.png','验收要求.pdf','其他项目.pdf','旧方案-A.png']])
  a.locator('#saveZip:enabled').wait_for(timeout=40000)
  print('state',a.evaluate('({picked:allSelected().map(m=>m.file.name),lines:findings})'))
  with a.expect_download() as download:a.click('#saveZip')
  download.value.save_as('build/test-drop.zip')
  with ZipFile('build/test-drop.zip') as z:
   verify([(n,z.read(n)) for n in z.namelist()],fname)
   data=[{'name':f,'buffer':z.read(f),'mimeType':'application/pdf' if f.endswith('pdf') else 'image/png'} for f in z.namelist()]
  page.evaluate("() => {let input=document.createElement('input');input.type='file';input.multiple=true;document.body.append(input)}")
  page.set_input_files('input',data)
  for kind in ['drop','paste']:
   page.click('#reset')
   page.evaluate("""kind=>{let d=new DataTransfer();for(let file of document.querySelector('input').files)d.items.add(file);
   document.dispatchEvent(kind==='drop'?new DragEvent('drop',{dataTransfer:d,bubbles:true,cancelable:true}):new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))}""",kind)
   page.locator('#result.ok,#result.care').wait_for()
   print(kind,page.locator('#result').inner_text())
  if page.locator('#result.ok').count():good.append(scale)
  page.screenshot(path=f'build/testdrop-{scale}.png',full_page=True)
  page.close()
 b.close()
site.shutdown()
print('OK',good)
assert len(good)==3
