import os,sys,zipfile,hashlib,shutil
from pathlib import Path as P
os.chdir(P(__file__).resolve().parents[1])
out=P(os.environ.get('OUTPUT_DIR','deliver'));out.mkdir(parents=True,exist_ok=True)
prefix='SuiFu-0.6'
def pack(name,files):
 zpath=out/name
 with zipfile.ZipFile(zpath,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  for name,file in files.items():
   data=file if isinstance(file,bytes) else P(file).read_bytes()
   z.writestr(name,data)
 with zipfile.ZipFile(zpath) as z:
  assert not z.testzip()
  print(zpath,len(z.namelist()),zpath.stat().st_size)
 return zpath
def txt(f):return ('\ufeff'+P(f).read_text().replace('\n','\r\n')).encode()
notice='''Tesseract.js 6.0.1 and Tesseract.js core. The bundled worker has been modified to use language codes when initializing offline trained data.\nhttps://github.com/naptha/tesseract.js\nhttps://github.com/naptha/tesseract.js-core\nTesseract tessdata_best (chi_sim / eng)\nhttps://github.com/tesseract-ocr/tessdata_best\n'''
for n in ['tesseract.js-core/LICENSE','tesseract.js/dist/worker.min.js.LICENSE.txt','tesseract.js/dist/tesseract.min.js.LICENSE.txt','fflate/LICENSE']:
 notice+='\n'+n+'\n'+P('web/node_modules',n).read_text()
docs={'使用说明.txt':txt('build/guide.txt'),'许可/前端组件.txt':notice.encode()}
bins={p.name:p for p in P('build/bin').iterdir() if p.suffix in ('.dll','.exe')}
docs.update({'许可/'+p.name:p for p in P('build/bin').glob('*.txt')})
bins.update(docs)
bins.update({'两线选段演示.html':'build/line-demo.html','本地收件测试.html':'build/receive.html','离线网页版.html':'build/app.html'})
for n in ['导轨座-B.png','旧方案-A.png','验收要求.pdf','用料清单.csv']:bins['练习原件/'+n]=P('web/media')/n
bins['练习聊天长图.png']=P('web/media/含清单订单.png')
main=pack(prefix+'-Windows-x64.zip',bins)
src=docs.copy()
for n in ['.gitignore','.gitattributes','docs/*.png','source/*.cs','source/app.manifest','web/*.js','web/*.json','web/base.html','web/line-demo.html','web/build.py','web/media/*','tests/*.py','tests/*.cs','tests/*.csproj','tests/订单记录.png','README.md','build_sdk.py','build/guide.txt','build/logo.ico','build/*.csproj','build/icon.py','build/vectors.py','build/package.py','build/checkdrop.py']:
 for q in P('.').glob(n):src[q.as_posix()]=q
repo=pack(prefix+'-Source.zip',src)
for f,n in [('two-lines.png','Preview.png'),('line-demo.html','Lines.html'),('line-example.png','Selected.png'),('line-example.zip','Selected.zip'),('app.html','Offline.html'),('bulkExample.png','Example.png'),('bulkExample.zip','Example.zip'),('receive.html','Receive.html')]:
 shutil.copyfile('build/'+f,out/(prefix+'-'+n))
