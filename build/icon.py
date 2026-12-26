from PIL import Image,ImageDraw
im=Image.new('RGBA',(432,432))
d=ImageDraw.Draw(im);d.rounded_rectangle((4,4,428,428),118,fill='#126353')
def path(pts):
 pts=[(12*x,12*y) for x,y in pts]
 d.line(pts,'white',27,joint='curve')
 for x,y in pts:d.ellipse((x-13,y-13,x+13,y+13),fill='white')
for y,w in [(10,10),(16,6),(22,2)]:path([(9,y),(9+w,y)])
path([(19,23),(25.5,16.5),(26,15),(25,13.5),(23.5,13.2),(22,14),(15,21),(14.3,23),(14.8,25),(16.2,26.8),(19,27.4),(21.4,26.5),(29,19)])
im.save('build/logo.ico',sizes=[(k,k) for k in (16,20,24,32,40,48,64,128,256)])
