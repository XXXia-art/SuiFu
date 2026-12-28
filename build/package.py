"""Reproducible portable and complete source archives. No network or upload."""
from pathlib import Path as P
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import os,shutil,hashlib,struct,zlib
os.chdir(P(__file__).resolve().parents[1])
out=P(os.environ.get('OUTPUT_DIR','deliver'));out.mkdir(parents=True,exist_ok=True)
prefix='SuiFu-0.9.2.1-'
def pack(name,files):
 path=out/(prefix+name)
 with ZipFile(path,'w') as z:
  for key,src in sorted(files.items()):
   info=ZipInfo(key,(2026,12,28,0,0,0))
   info.create_system=0;info.external_attr=32
   # Some Info-ZIP readers treat DOS-hosted names as OEM even when the
   # language encoding bit is set. Mirror UTF-8 in the Unicode Path field.
   if not key.isascii():
    utf8=key.encode('utf-8')
    info.extra=struct.pack('<HHBI',0x7075,5+len(utf8),1,zlib.crc32(utf8))+utf8
   z.writestr(info,P(src).read_bytes(),compress_type=ZIP_DEFLATED,compresslevel=8)
 with ZipFile(path) as z:
  assert z.testzip() is None and len(z.namelist())==len(files)
 print(path,len(files),path.stat().st_size)
exe=P('build/bin/SuiFu.exe')
guide=P('使用说明.txt')
assert guide.read_bytes()==('\ufeff'+P('build/guide.txt').read_text(encoding='utf-8').replace('\n','\r\n')).encode()
raw=exe.read_bytes()
assert raw[:2]==b'MZ' and b'WebView2' not in raw and b'ShortcutPort' in raw and b'Microsoft.Web' not in raw
assert P('shortcut/Island.xaml').read_bytes() in raw and b'NotifyIcon' in raw and b'BatchKey' not in raw
layers=list(P('shortcut/art').glob('*.png'))
assert len(layers)==19 and all(p.read_bytes() in raw for p in layers)
assert b'SurfaceCheck' not in raw and b'PocketBatch' in raw and b'PocketArt' in raw
assert b'VisualCards' in raw and b'ReadPopup' in raw and b'ScreenText' in raw
pack('Windows-x64.zip',{'SuiFu.exe':exe,'使用说明.txt':guide})
source={}
for pattern in ['.gitignore','.gitattributes','README.md','使用说明.txt','build_sdk.py','docs/*.md','docs/*.png','docs/*.webm','docs/*.webp','docs/*.mp4','许可/*.txt',
    'source/*.cs','source/app.manifest','design/*.py','design/*.md','shortcut/art/*.png','shortcut/*.cs','shortcut/*.xaml','shortcut/*.py','shortcut/*.ico','shortcut/*.bin','shortcut/*.svg','shortcut/app.manifest',
    'demo/*.py','demo/*.css','demo/*.js','demo/*.html','web/*.js','web/*.json','web/base.html','web/line-demo.html','web/build.py','web/media/*',
    'tests/*.py','tests/*.cs','tests/*.csproj','tests/订单记录.png','build/guide.txt','build/logo.ico','build/*.csproj',
    'build/icon.py','build/vectors.py','build/package.py','build/checkdrop.py']:
 for p in sorted(P('.').glob(pattern)):
  if p.is_file():source[p.as_posix()]=p
pack('Source.zip',source)
for origin,target in [('docs/preview.png','Preview.png'),('docs/pocket.png','Pocket.png'),('docs/sizes.png','Sizes.png'),
                    ('docs/details.png','Details.png'),('docs/native-settings.png','Settings.png'),('docs/icon.png','Icon.png'),
                    ('docs/studio.png','Studio.png'),('docs/selected.png','Selected.png'),('build/pocket.html','Pocket.html'),
                    ('build/gesture.html','Gesture.html'),('build/gesture.mp4','Motion.mp4'),('build/SuiFu-0.9-Pocket.blend','Pocket.blend'),
                    ('build/artwork/final/model-three.png','Model.png')]:
 if P(origin).is_file():shutil.copyfile(origin,out/(prefix+target))
example=P('build/quiet-example')
if example.is_dir():
 names=['01_聊天记录.png','02_导轨座-B.png','03_验收要求.pdf']
 for n in names[1:]:assert (example/n).read_bytes()==P('web/media',n[3:]).read_bytes()
 pack('Selected.zip',{n:example/n for n in names})
(out/(prefix+'SHA256.txt')).write_text(''.join(hashlib.sha256(p.read_bytes()).hexdigest()+'  '+p.name+'\n'
 for p in sorted(out.glob(prefix+'*')) if p.is_file() and not p.name.endswith('SHA256.txt')),encoding='utf-8')
