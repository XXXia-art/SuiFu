"""Compose the actual WPF inspection output into the two reference layouts."""
from pathlib import Path
import sys,os,base64
from playwright.sync_api import sync_playwright
base=Path(__file__).resolve().parents[1]
src=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else base/'build/surface'
docs=base/'docs'
def url(key):
    return 'data:image/png;base64,'+base64.b64encode((src/(key+'.png')).read_bytes()).decode()
def layer(key,right,bottom,z):
    return f'<img alt="{key}" src="{url(key)}" style="position:absolute;left:{right-560*z}px;top:{bottom-232*z}px;width:{590*z}px">'
head='''<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<style>
 html,body{height:100%;width:100%}body{margin:0;background:radial-gradient(ellipse at 53% 50%,#fff2c9,#fff5d5 76%,#fff7dc);color:#0d224b;font:600 34px/1.4 "Noto Sans CJK SC","Segoe UI",sans-serif;-webkit-font-smoothing:antialiased;overflow:hidden}
 img{pointer-events:none}
 header{margin:19px 36px 0;display:flex;justify-content:space-between;padding:0 8px 19px;font-size:36px;line-height:1.35;border-bottom:2px solid #cfbea7;letter-spacing:.02em}
 span{position:absolute;left:44px;letter-spacing:.032em}
 small{font-size:.78em;margin-right:24px;font-family:Arial,sans-serif;letter-spacing:.02em;font-weight:600}
 </style>'''
def board(title,items):
    return (head+'<style>body{background:radial-gradient(ellipse at 45% 60%,#fff6e5,#fffaf1)}</style><header><b>随附  /  SuiFu</b><b>'+title+'</b></header>'+
        ''.join(f'<span style="top:{y}px"><small>{n+1:02}</small>{label}</span>'+layer(key,1421,d,z)
        for n,(key,label,y,d,z) in enumerate(items)))
def draw(page,name,html):
    page.set_content(html)
    page.evaluate('document.fonts.ready')
    assert page.evaluate('Array.from(document.images).every(i=>i.complete&&i.naturalWidth===1770)')
    page.screenshot(path=docs/(name+'.png'))
with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
    page=browser.new_page(viewport={'width':1536,'height':1024},device_scale_factor=1)
    draw(page,'pocket',head+layer('items-3-1',1173,529,2.5)+layer('idle',682,842,2.4)+layer('sealed',1285,842,2.4))
    draw(page,'sizes',board('伸缩文件袋',[
        ('items-1-1','仅长图',212,372,1.92),('items-3-1','两个附件',490,657,1.96),('items-5-1','四个附件',781,955,2.02)]))
    draw(page,'details',board('纸卡与翻页',[
        ('items-11-2','第二页',211,369,1.9),('items-31-8','最后一页',480,649,1.9),('warning','提示',781,949,1.65)]))
    draw(page,'native-settings',head+layer('settings',1164,739,2.3))
    browser.close()
