from pathlib import Path
import json,base64
base=Path('web/media')
s=lambda x:base64.b64encode((base/x).read_bytes()).decode('ascii')
vals={'chat':s('聊天记录.png'),'ref':s('导轨座-B.png'),'pdf':s('验收要求.pdf'),'old':s('旧方案-A.png'),'list':s('用料清单.csv'),'revision':s('订单改版.png'),'mixed':s('含清单订单.png')}
page='''<!doctype html>
<html lang="zh-CN">
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data: blob:; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>随附 · 本地收件测试</title>
<style>
*{box-sizing:border-box}body{margin:0 auto;width:min(1280px,94%);font:15px/1.7 "Microsoft YaHei UI","Noto Sans CJK SC",sans-serif;color:#183543;background:#f3f6f7;padding:24px 0}
header{display:flex;align-items:center;justify-content:space-between}
h1{font-size:23px;margin:0}h2{font-size:17px;margin:0 0 10px}
.badge{color:#126353;font-weight:600}main{display:grid;grid-template-columns:minmax(0,700px) minmax(330px,1fr);gap:22px;margin-top:18px;align-items:start}
section{background:#fff;border-radius:14px;padding:20px;border:1px solid #d8e3e7}p{margin:9px 0;font-size:14px}
.drop{padding:28px 14px;outline:2px dashed #68ad9e;background:#eef9f7;text-align:center;border-radius:8px;margin:16px 1px;font-size:15px;cursor:pointer}
.drop:focus,.over{outline:3px solid #146452}.area{height:min(55vh,500px);overflow:auto;background:#ededed;scrollbar-width:none;outline:2px solid #489d88;outline-offset:3px;margin:12px auto 10px;max-width:700px}
.area img{display:block;width:100%;pointer-events:none;user-select:none}.area::-webkit-scrollbar{display:none}
code{background:#edf2f2;padding:3px 6px;color:#12564d;border-radius:5px;font:14px Consolas,monospace}
small{color:#5a6c79}button{cursor:pointer;color:#136857;background:#fff;border:1px solid #bad9d1;font:inherit;padding:6px 14px;border-radius:8px}
#files li{word-break:break-all;font-size:14px;padding:5px 0}ul{padding-left:21px}
#result{padding:8px 13px;background:#f3f6f8;color:#4f6471;border-radius:7px;font-size:14px}
#result.ok{color:#10604d;background:#e0f5ee}#result.care{color:#8b4e1e;background:#fff3df}
ol{padding-left:1.5em;margin:8px 0}li{margin-bottom:5px;font-size:14px}
@media(max-width:830px){main{grid-template-columns:1fr}section{padding:15px}header{flex-wrap:wrap}h1{font-size:20px}}
</style>
<header><h1>随附　/　试一次多文件粘贴</h1><small class="badge">仅在此页检查，不会上传</small></header>
<main><section><h2>模拟聊天</h2><p>想试滚动截图时，在「练习原件」中只复制导轨座-B.png 和验收要求.pdf，回到这里按 <code>Ctrl + Alt + B</code>。只框绿框内部，慢慢向上滚到第一条，再按 <code>F8</code>。</p><div id="chat" class="area"><img id="preview" alt="示例聊天" draggable="false"></div><small>这是虚构订单。此页不在微信里，完成后请手动点「全部复制（3）」。浏览器缩放可能会改变截图像素。</small></section>
<section><h2>本地接收区</h2><ol><li>打开随附，选择「练习聊天长图.png」，在「练习原件」文件夹里全选并复制，再回到随附点「粘贴附件」。</li><li>点「全部复制（5）」。也可直接使用内置的「图纸、PDF 和用料清单」示例。</li><li>回到本页按 <code>Ctrl + V</code>，或用随附的「按住拖出」把文件拖到下方。</li></ol>
<div id="drop" class="drop" tabindex="0"><b>一次粘贴或拖入整批文件</b><br><small>聊天长图、图纸、验收 PDF、用料清单（可选）</small></div>
<div id="result" role="status">等待粘贴或拖入…</div><ul id="files"></ul>
<p><button id="reset">清空接收区</button></p>
<small>可检查「图纸和 PDF」「中途换图纸」「图纸、PDF 和用料清单」三个练习。逐字节比对原件，另查聊天区域像素。重新截取或缩放的长图请人工检查。此页验证浏览器能接收哪些文件，GPT 的上传结果请在其输入框确认。</small></section></main>
<script>
const orig=@@DATA@@
const $=id=>document.getElementById(id)
$('preview').onload=()=>$('chat').scrollTop=$('chat').scrollHeight
$('preview').src='data:image/png;base64,'+orig.chat
let seq=0
function eq(data,key){let bin=atob(orig[key]);return data.length===bin.length&&data.every((b,i)=>b===bin.charCodeAt(i))}
async function includesChat(file,source){
 const base=new Image()
 base.src='data:image/png;base64,'+orig[source]
 try{await base.decode()}catch{return false}
 const w=base.naturalWidth,h=base.naturalHeight
 if(!w||!h)return false
 let pic
 try{
  const raw=await file.slice(0,24).arrayBuffer(),v=new DataView(raw)
  if(v.getUint32(16)<w||v.getUint32(16)>w*2||v.getUint32(20)<h||v.getUint32(20)>2*h)return false
  pic=await createImageBitmap(file)
  const c=document.createElement('canvas')
  c.width=w;c.height=h
  const ctx=c.getContext('2d',{willReadFrequently:true})
  ctx.drawImage(base,0,0)
  const ref=ctx.getImageData(0,0,w,h).data
  ctx.clearRect(0,0,w,h);ctx.drawImage(pic,0,0)
  const pixels=ctx.getImageData(0,0,w,h).data
  return ref.every((v,i)=>v===pixels[i])
 }catch{return false}finally{pic?.close()}
}
async function inspect(files,how){
 const token=++seq
 const counts={chat:0,ref:0,pdf:0,old:0,list:0}
 const labels={ref:'B 版图纸',pdf:'验收 PDF',old:'旧版图纸',list:'用料清单'}
 const source=files.length===5?'mixed':files.length===4?'revision':'chat'
 const want=source==='mixed'?['chat','old','ref','pdf','list']:source==='revision'?['chat','old','ref','pdf']:['chat','ref','pdf']
 let order=true,match=false
 $('files').replaceChildren()
 const result=$('result');result.className=''
 if(!files.length){result.textContent='没有读到文件，请尝试用拖出按钮。';result.className='care';return}
 if(files.length>10){result.textContent='仅用于小批量练习材料。';return}
 for(const f of files){
  let tip='未识别为示例原件',key=''
  if(f.size<21000000){
   const data=new Uint8Array(await f.arrayBuffer());if(token!==seq)return
   key=Object.keys(labels).find(k=>eq(data,k))
   if(key)tip=labels[key]+'逐字节一致'
   else if(f.name.startsWith('01_聊天')&&data[0]===137&&data[1]===80&&data[2]===78&&data[3]===71){
    key='chat'
    match=eq(data,source)||await includesChat(f,source)
    tip=match?'聊天区像素与内置示例一致':'长图像素与示例不同，请人工检查'
   }
  }
  if(token!==seq)return
  if(key){
   counts[key]++
   const i=want.indexOf(key)
   if(i<0||!f.name.startsWith(String(i+1).padStart(2,'0')+'_')){order=false;tip+='，编号待核对'}
  }
  const li=document.createElement('li');li.textContent=f.name+' · '+tip;$('files').append(li)
 }
 const n=want.length-1
 const assets=order&&files.length===want.length&&want.every(k=>counts[k]===1)
 result.className=assets&&(match||source==='chat')?'ok':'care'
 result.textContent=how+'收到 '+files.length+' 份。'+(assets?(match?'聊天区像素一致，'+n+' 份原件和编号正确。':n+' 份附件与原件一致，请核对长图。'):'与练习材料不符，请检查数量和编号，或改用拖入。')
}
document.addEventListener('paste',e=>{e.preventDefault();inspect([...e.clipboardData.files],'从剪贴板')})
document.addEventListener('dragover',e=>{e.preventDefault();$('drop').classList.add('over')})
document.addEventListener('dragleave',()=>$('drop').classList.remove('over'))
document.addEventListener('drop',e=>{e.preventDefault();$('drop').classList.remove('over');inspect([...e.dataTransfer.files],'拖入时')})
$('reset').onclick=()=>{seq++;$('files').replaceChildren();$('result').className='';$('result').textContent='等待粘贴或拖入…'}
</script></html>'''
Path('build/receive.html').write_text(page.replace('@@DATA@@',json.dumps(vals)))
