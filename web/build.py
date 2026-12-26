from pathlib import Path as P
import os
os.chdir(P(__file__).parent)
import base64,json,html,re
def b(data):return base64.b64encode(data).decode()
def b64(name):return b(P(name).read_bytes())
def read(x):return P('node_modules/'+x).read_text()
def short(x):return re.sub(r'//# sourceMappingURL=.*','',read(x))
def codewrap(x):return '<script>'+x.replace('</script','<\\/script')+'\n</script>'
def make():
 d='tesseract.js/dist/'
 core=short('tesseract.js-core/tesseract-core-lstm.wasm.js')
 worker=core+'\n;\n'+short(d+'worker.min.js').replace('t?t:t.data})).join("+")','t?t:t.code})).join("+")')
 assets={'model':{name:b64(f'node_modules/@tesseract.js-data/{name}/4.0.0_best_int/{name}.traineddata.gz') for name in ['chi_sim','eng']},'sample':{p.name:b(p.read_bytes()) for p in sorted(P('media').glob('*'))},'worker':b(worker.encode())}
 notice='Tesseract.js (6.0.1, worker.min.js modified for offline language initialization: select lang.code instead of lang.data) + tesseract.js-core + Tesseract trained data (chi_sim / eng, best_int) · Apache 2.0\nhttps://github.com/naptha/tesseract.js\nhttps://github.com/tesseract-ocr/tessdata_best\n'+read('tesseract.js-core/LICENSE')+'\n'+read(d+'worker.min.js.LICENSE.txt')+read(d+'tesseract.min.js.LICENSE.txt')+'\nfflate 0.8.2\n'+read('fflate/LICENSE')
 assets['formats']={k:v.split() for k,v in re.findall(r'public const string (\w+)="([^"]+)"',P('../source/Formats.cs').read_text())}
 assert set(assets['formats'])=={'Images','Documents','Packages','Drawings','Media'}
 scripts=codewrap(short(d+'tesseract.min.js'))+codewrap(read('fflate/umd/index.js'))+codewrap('const embedded='+json.dumps(assets,ensure_ascii=False)+';\n'+P('find.js').read_text())+codewrap(P('context.js').read_text())+codewrap(P('margin.js').read_text())+codewrap(P('receive.js').read_text())+codewrap(P('native.js').read_text())+codewrap(P('selection.js').read_text())+codewrap(P('app.js').read_text())
 out=P('base.html').read_text().replace('@@SCRIPTS@@',scripts).replace('@@NOTICE@@',html.escape(notice))
 P('../build/app.html').write_text(out)
 demo=P('line-demo.html').read_text()
 selected={name:assets['sample'][name] for name in ['含清单订单.png','旧方案-A.png','导轨座-B.png','验收要求.pdf','用料清单.csv']}
 demo=demo.replace('@@MATERIAL@@',json.dumps(selected,ensure_ascii=False)).replace('@@LICENSE@@',html.escape(read('fflate/LICENSE')))
 P('../build/line-demo.html').write_text(demo.replace('@@FFLATE@@',read('fflate/umd/index.js').replace('</script','<\\/script')))
if __name__=='__main__': make()
