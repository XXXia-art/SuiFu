from PIL import Image
import struct
for id,path in enumerate(['web/media/多屏对话.png','tests/订单记录.png','web/media/含清单订单.png']):
 im=Image.open(path).convert('RGBA')
 with open('build/case%d.raw'%id,'wb') as fp:
  fp.write(struct.pack('<ii',*im.size))
  fp.write(im.tobytes('raw','BGRA'))
