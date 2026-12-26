"""Render sample interactions without an OS clipboard, network or customer data."""
from pathlib import Path
import os
from playwright.sync_api import sync_playwright
os.chdir(Path(__file__).resolve().parents[1])

def render(browser):
    page=browser.new_page(viewport={'width':1240,'height':850},reduced_motion='reduce',device_scale_factor=1.5)
    page.context.set_offline(True)
    page.set_content(Path('build/pocket.html').read_text(encoding='utf-8'))
    page.wait_for_function("()=>document.documentElement.dataset.ready")
    page.evaluate("document.fonts.ready")
    page.mouse.move(40,92)
    page.screenshot(path='docs/studio.png')
    page.click('#sceneSwitch')
    page.mouse.move(40,92)
    page.screenshot(path='docs/preview.png')
    page.click('#head')
    page.mouse.move(40,92)
    page.screenshot(path='docs/settings.png')
    page.close()

if __name__=='__main__':
    with sync_playwright() as pw:
        browser=pw.chromium.launch(executable_path=os.getenv('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:render(browser)
        finally:browser.close()
