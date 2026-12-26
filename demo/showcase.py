"""Render the working offline demo. These are preview images, not Windows captures."""
from pathlib import Path
import os,sys
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'tests'))
from ui import url,site
from playwright.sync_api import sync_playwright

def render(browser):
    page=browser.new_page(viewport={'width':1140,'height':810},reduced_motion='reduce',device_scale_factor=2)
    page.goto(url.replace('app.html','gesture.html'))
    page.wait_for_function("()=>document.documentElement.dataset.ready")
    page.evaluate("document.fonts.ready")
    page.mouse.move(40,90)
    page.screenshot(path='docs/preview.png')
    page.evaluate('expand(true)')
    page.screenshot(path='docs/settings.png')
    page.set_viewport_size({'width':632,'height':478})
    page.add_style_tag(content="""
      body{min-height:100vh;overflow:hidden;display:block}
      main{visibility:hidden;position:fixed}
      #wall svg{filter:blur(9px);transform:scale(1.11);opacity:.86}
      #wall{background:#eedde5}
      #wall:after{content:'';position:absolute;inset:-2px;background:
        radial-gradient(ellipse at 2% 32%,#eaf1ff90,transparent 69%),
        radial-gradient(ellipse at 98% 8%,#ffeada9e,transparent 66%)}
      #island{box-shadow:0 10px 22px -2px #2f23533b,0 3px 6px #301a521b,inset 0 0 1px #fff1}
    """)
    page.evaluate("""()=>{
      const clone=(top)=>{
        const x=shell.cloneNode(true)
        x.setAttribute('aria-hidden','true');x.inert=true;x.style.top=top+'px'
        document.body.appendChild(x)
      }
      expand(false);clone(53)
      expand(true);clone(148)
      expand(false);report('已复制长图和 2 份附件','done')
      shell.style.top='374px'
    }""")
    page.screenshot(path='docs/island.png')
    page.close()
if __name__=='__main__':
    with sync_playwright() as pw:
        browser=pw.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:render(browser)
        finally:browser.close();site.shutdown()
