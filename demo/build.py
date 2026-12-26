"""Compile the stand-alone interaction sample, separate from the EXE."""
from pathlib import Path as P
import base64,json,os
os.chdir(P(__file__).resolve().parents[1])
def b64(path):return base64.b64encode(P(path).read_bytes()).decode()
files={n:b64('web/media/'+n) for n in ['导轨座-B.png','旧方案-A.png','验收要求.pdf','用料清单.csv','含清单订单.png']}
files['numerals']=b64('shortcut/numerals.bin')
s=P('demo/index.html').read_text().replace('@@DATA@@',json.dumps(files,ensure_ascii=False))
art={p.stem:b64(p) for p in sorted(P('shortcut/art').glob('*.png'))}
engine=P('demo/leather.js').read_text().replace('@@POUCH@@',json.dumps(art))
controller=engine+'\n'+P('demo/interaction.js').read_text()+'\n'+P('demo/island.js').read_text()+'\nreadyPreview()'
s=s.replace('@@STYLE@@',P('demo/style.css').read_text()).replace('@@CONTROLLER@@',controller)
for scene,target in [('studio','pocket'),('wechat','gesture')]:
 P('build/'+target+'.html').write_text(s.replace('@@SCENE@@',scene),encoding='utf-8')
