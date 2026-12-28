"""Verify the leather UI, embedded desktop art and local practice flow."""
from pathlib import Path
import os,re,xml.etree.ElementTree as ET
from playwright.sync_api import sync_playwright
from ui import site,url,check_not_overflow

def native():
    markup=Path('shortcut/Island.xaml').read_text()
    source=Path('shortcut/Island.cs').read_text()
    root=ET.fromstring(markup)
    def local(k):return k.split('}')[-1]
    names={v:local(e.tag) for e in root.iter() for k,v in e.attrib.items() if local(k)=='Name'}
    for cls,key in re.findall(r'Part<([^>]+)>\("([^"]+)"\)',source):
        assert key in names and (cls=='FrameworkElement' or cls.endswith(names[key])),(cls,key)
    assert names['Knob']=='Ellipse'
    assert root.attrib['ShowActivated']=='False' and root.attrib['ShowInTaskbar']=='False'
    assert names['Stud']=='Button' and names['Settings']=='Grid' and names['Cards']=='Canvas'
    assert names['Pager']=='StackPanel' and 'AllowsTransparency="True"' in markup
    assert 'BodyWidth=small?178:' in Path('shortcut/PocketArt.cs').read_text()
    exe=Path('build/bin/SuiFu.exe').read_bytes()
    layers=list(Path('shortcut/art').glob('*.png'))
    assert len(layers)==19 and all(p.read_bytes() in exe for p in layers)
    assert '查看上次复制' in source and 'port.CopyAgain(' in source
    assert '核对待复制的 PDF' in source and 'PickReferences(' in source and '核对 PDF' in source
    assert 'Ctrl + Alt + B' not in Path('shortcut/Port.cs').read_text()
    assert 'Penmanship' not in Path('source/LineOverlay.cs').read_text()
    print('PASS named native controls, templates, initial size and non-activating Windows surface.')

def run(browser):
    p=browser.new_page(viewport={'width':1280,'height':832},reduced_motion='reduce')
    p.set_default_timeout(7200)
    fail=[];external=[];demo=url.replace('app.html','pocket.html')
    p.on('pageerror',lambda e:fail.append(str(e)))
    p.on('request',lambda r:external.append(r.url[:60]) if not r.url.startswith(('data:','blob:')) and r.url!=demo else None)
    def ready():p.wait_for_function('()=>document.documentElement.dataset.ready')
    def verify(expression): assert p.evaluate(expression),expression
    p.goto(demo);ready()
    verify('isStudio()&&active&&prefs.hidden&&shell.offsetWidth===324&&view.caption==="共 3 项"')
    def choose(case):p.click('[data-case="'+str(case)+'"]')
    for case,width in [(1,164),(3,324),(5,532),(11,532)]:
        choose(case)
        assert p.evaluate('[view.w,view.caption,view.slots.length]')==[width,'共 '+str(case)+' 项',min(case,5)]
        verify('view.slots[0].kind==="chat"&&view.slots[0].id===0')
    assert p.evaluate('view.slots.map(s=>s.kind)')==['chat','pdf','sheet','image','word']
    verify('view.pages===3&&$("prev").disabled&&!$("next").disabled')
    p.click('#next')
    assert p.evaluate('view.slots.map(s=>s.kind)')==['chat','cad','archive','document','slides']
    p.keyboard.press('ArrowRight')
    assert p.evaluate('view.slots.map(s=>s.kind)')==['chat','video','audio']
    verify('$("next").disabled&&view.caption==="共 11 项"&&shell.offsetWidth===324')
    p.click('#prev');verify('sheetNo===1')
    p.click('#stud');verify('view.mode==="sealed"&&view.caption==="已复制"')
    p.click('#stud');verify('view.mode==="loaded"&&shown.length===11&&sheetNo===1')
    choose('empty');verify('view.stud==="plus"&&shell.offsetWidth===178&&shell.offsetHeight===69')
    p.click('#stud');verify('view.caption==="共 11 项"&&sheetNo===0')
    p.click('#head',button='right')
    verify('!prefs.hidden&&shell.offsetHeight===166')
    verify('$("tip").hidden&&!$("tip").textContent&&$("defaults").hidden&&$("edit").childElementCount===3')
    p.click('#stud');p.click('#sceneSwitch')
    verify('!isStudio()&&stage===0&&prefs.hidden&&shell.offsetWidth===178')
    p.click('#stud');verify('stage===0&&shell.inert')
    p.keyboard.press('Escape');verify('stage===-1&&!shell.inert')
    p.click('#head');p.click('#power');verify('!active&&stage===-1')
    p.keyboard.press('Control+Alt+l');verify('stage===-1')
    p.reload();ready();verify('!active&&stage===-1')
    p.click('#sceneSwitch');p.click('#stud');verify('!prefs.hidden')
    p.click('#power');verify('active&&!prefs.hidden&&shell.offsetHeight===166')
    p.click('#edit');p.keyboard.press('Control+c')
    verify("listening&&!$('tip').hidden&&$('tip').classList.contains('alert')")
    p.keyboard.press('Escape');verify('!listening&&binding.join()==="Ctrl,Alt,L"')
    verify('$("tip").hidden&&$("defaults").hidden')
    p.click('#edit');p.keyboard.press('Control+Shift+q')
    verify('!listening&&binding.join()==="Ctrl,Shift,Q"')
    p.reload();ready();verify('active&&binding.join()==="Ctrl,Shift,Q"');p.click('#sceneSwitch')
    p.keyboard.press('Escape');p.keyboard.press('Control+Alt+l');verify('stage===-1')
    p.keyboard.press('Control+Shift+q');verify('stage===0&&shell.inert')
    p.keyboard.press('Control+Shift+q');verify('stage===-1&&!shell.inert')
    p.click('#head');verify('!$("defaults").hidden');p.click('#defaults');verify('binding.join()==="Ctrl,Alt,L"&&$("defaults").hidden')
    p.click('#minimize');verify('tray&&shell.hidden')
    p.click('#tray');p.click('#head');p.click('#quit');verify('closed&&stage===-1')
    p.click('#tray');verify('!closed&&!shell.hidden')
    box=p.locator('#head').bounding_box()
    p.mouse.move(box['x']+26,box['y']+14);p.mouse.down()
    p.mouse.move(138,152,steps=6);p.mouse.up()
    verify('prefs.hidden&&shell.getBoundingClientRect().left<130')
    p.click('#head');verify('shell.getBoundingClientRect().left>=0&&!prefs.hidden')
    p.click('#edit');p.keyboard.press('Control+Shift+Alt+F12')
    verify('binding.length===4&&$("edit").offsetWidth<185')
    verify('prefs.querySelector(".row span").getBoundingClientRect().right+4<$("edit").getBoundingClientRect().left')
    for w in [1600,1200,734,520,390,320]:
        p.set_viewport_size({'width':w,'height':846})
        p.evaluate('new Promise(requestAnimationFrame)')
        check_not_overflow(p)
        verify('shell.getBoundingClientRect().right<=innerWidth&&shell.getBoundingClientRect().left>=0')
    p.set_viewport_size({'width':1280,'height':832})
    p.click('#defaults');p.click('#stud');p.click('#reset')
    # A horizontal pointer move on the same row cannot change a single pixel.
    r=p.locator('#port').bounding_box()
    p.mouse.move(r['x']+65,r['y']+128);before=p.evaluate('ink.toDataURL()')
    p.mouse.move(r['x']+535,r['y']+128,steps=10)
    assert p.evaluate('ink.toDataURL()')==before
    p.evaluate('()=>{anchorUI=null;constrain()}')
    anchor=p.locator('#island').bounding_box()
    p.evaluate('()=>{pick(482);pick(1176)}')
    box=p.locator('#island').bounding_box()
    assert box['width']==324 and box['x']+box['width']==anchor['x']+anchor['width']
    verify("packed.length===3&&!shell.hidden&&shell.classList.contains('reporting')&&$('status').innerText.includes('2 份附件')")
    verify("!$('status').closest('main')&&$('status').scrollWidth<shell.offsetWidth+2")
    p.mouse.move(1,1)
    p.wait_for_function('()=>view.mode==="sealed"')
    p.wait_for_function('()=>!shell.classList.contains("reporting")&&shell.offsetWidth===178')
    p.keyboard.press('Control+v');verify('stage===3')
    p.click('#reset');p.evaluate('()=>{pick(20);pick(247)}')
    verify("packed.length===1&&$('status').innerText==='已复制长图'")
    p.click('#sceneSwitch')
    for w,h in [(1440,800),(936,715),(762,394),(520,784),(390,844),(360,660),(320,560)]:
        p.set_viewport_size({'width':w,'height':h})
        for c in ['empty',1,5,11,'settings','sealed']:
            choose(c)
            check_not_overflow(p)
            verify('shell.getBoundingClientRect().right<=innerWidth&&shell.getBoundingClientRect().left>=0')
            verify('shell.getBoundingClientRect().bottom<$("cases").getBoundingClientRect().top')
    p.close()
    p=browser.new_page(viewport={'width':390,'height':700},has_touch=True)
    p.on('pageerror',lambda e:fail.append(str(e)))
    p.context.set_offline(True)
    p.set_content(Path('build/pocket.html').read_text(encoding='utf-8'));ready()
    p.tap('[data-case="5"]');p.wait_for_timeout(550)
    p.tap('#stud');p.wait_for_timeout(435)
    verify('view.mode==="sealed"&&Math.abs(shell.getBoundingClientRect().left+shell.getBoundingClientRect().right-innerWidth)<2')
    p.tap('#stud');p.wait_for_timeout(550);verify('view.caption==="共 5 项"')
    # Switching to settings from a wide, loaded bag must not flash a narrow
    # idle bag. Interrupt both directions before the spring has settled.
    verify("""(()=>{const width=view.w; expand(true);
                return panel.w===width && !prefs.hidden && !prefs.inert})()""")
    p.evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))')
    verify("""(()=>{const current=panel?.level??1; expand(false);
                const closing=panel.level===current&&prefs.inert; expand(true);
                return closing&&panel.level===current&&!prefs.inert})()""")
    p.wait_for_function('()=>!panel&&view.mode==="settings"')
    p.tap('#power');verify('!active&&$("power").getAttribute("aria-checked")==="false"')
    p.tap('#power');verify('active&&!prefs.hidden')
    p.tap('#stud');p.wait_for_function('()=>!panel&&prefs.hidden&&!shell.classList.contains("retracting")')
    p.close()
    assert not fail and not external,(fail,external)
    print('PASS 19 materials, bag positions, paging, seal, offline HTML, touch, switch, persistence, key edits, tray, quit, drag, widths, no horizontal animation and in-island receipts.')
if __name__=='__main__':
    native()
    with sync_playwright() as pw:
        b=pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH','/usr/bin/chromium'),args=['--no-sandbox'])
        try:run(b)
        finally:b.close();site.shutdown()
