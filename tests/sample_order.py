"""Optional: reproduce the fictional revision chat in Chromium."""
from pathlib import Path
from base64 import b64encode
from playwright.sync_api import sync_playwright
import os,sys,json
mixed="--mixed" in sys.argv
root=Path(__file__).resolve().parents[1]
media=root/'web'/'media'
def diagram(file):
    return '<img alt="参考图" src="data:image/png;base64,'+b64encode((media/file).read_bytes()).decode()+'">'
html="""<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<style>
*{box-sizing:border-box}body{margin:0;background:#ededed;color:#202122;font:18px/1.52 "Microsoft YaHei UI","Noto Sans CJK SC",sans-serif;padding:4px 24px 28px}
time{display:block;text-align:center;margin:17px 0;color:#838687;font-size:15px}
article{display:flex;align-items:flex-start;gap:14px;margin-top:19px}
b{width:42px;height:42px;flex:none;border-radius:5px;color:white;background:#3d5872;display:grid;place-content:center;font:500 17px "Noto Sans CJK SC"}
span{background:white;border-radius:6px;max-width:501px;padding:9px 14px}
.me{flex-direction:row-reverse}.me span{background:#9fe67a}.me b{background:#157864}
img{display:block;width:231px;border-radius:5px}
.doc{min-width:268px;display:flex;gap:24px;justify-content:space-between;padding:14px 16px}
i{font:bold 14px/50px system-ui;text-align:center;color:white;width:45px;height:50px;background:#da4746;border-radius:4px}
small{display:block;font-size:14px;color:#777;margin-top:4px}
</style><body>"""
rows=[
 ('time','6 月 23 日　10:12'),
 ('林','上次那个导轨座，这次还想请你帮忙建个模。'),
 ('我','可以，把这次的图纸和交期发我吧。'),
 ('林','先按这张做，周五下班前给我就行。'),
 ('林',diagram('旧方案-A.png')),
 ('我','中间这个圆孔也按上次的尺寸吗？'),
 ('time','6 月 23 日　10:29'),
 ('林','等一下，刚才发的是旧图，那张作废。'),
 ('林','下面这张才是最终版，中间改成长槽了。'),
 ('林',diagram('导轨座-B.png')),
 ('我','收到。左右两个安装孔的中心距按新图标注，公差呢？'),
 ('林','公差看这个文件。'),
 ('林','<span class="doc"><section>验收要求.pdf<small>180 KB</small></section><i>PDF</i></span>'),
 ('林','交期也改了，6 月 27 日下午五点半前给我。'),
 ('我','好，按第二张图做，验收按你刚发的 PDF。'),
 ('林','对，辛苦了。')]
if mixed:
 rows[-1:]=[
  ('time','6 月 23 日　10:43'),
  ('林','我把材料和数量也列好了，报价按这个来。'),
  ('林','<span class="doc"><section>用料清单.csv<small>小于 1 KB</small></section><i style="background:#178564">CSV</i></span>'),
  ('我','确认一下，清单是两套，一共四件，对吗？'),
  ('林','对。报价按这四件算，三维文件只需要交一份。')]
 (media/'用料清单.csv').write_text('零件,版本,材质,套数,每套件数,表面处理\n导轨座,B,6061-T6,2,2,本色阳极氧化\n',encoding='utf-8-sig')
for role,msg in rows:
 if role=='time':html+='<time>'+msg+'</time>';continue
 cell=msg if msg.startswith('<') else '<span>'+msg+'</span>'
 html+='<article class="'+('me' if role=='我' else '')+'"><b>'+role+'</b>'+cell+'</article>'
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
 pg=b.new_page(viewport={'width':724,'height':650})
 pg.set_content(html+'</body></html>')
 pg.evaluate('document.fonts.ready')
 pg.screenshot(path=media/('含清单订单.png' if mixed else '订单改版.png'),full_page=True)
 print(pg.evaluate('({width:document.body.offsetWidth,height:document.body.scrollHeight})'))
 print(pg.locator('article img,article .doc').evaluate_all('els=>els.map(e=>[e.offsetLeft,e.offsetTop,e.offsetWidth,e.offsetHeight])'))
 print(pg.locator('article img,article .doc').evaluate_all('els=>els.map(e=>[e.offsetTop,e.offsetHeight])'))
 b.close()
