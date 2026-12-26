"""SuiFu 0.9 • parametric leather, nickel and folded paper.
Run with Blender 4.3 in background mode. Axes in design coordinates:
x right, y down, azimuth Z towards a long-lens orthographic camera.
See design/README.md for the layer and assembly conventions.
"""
from pathlib import Path
import argparse, os, sys, random, math
from math import cos, sin, pi, sqrt, exp, tau
import bpy
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
args=argparse.ArgumentParser()
args.add_argument('--out',default=str(root/'shortcut/art'))
args.add_argument('--scale',type=int,default=4)
args.add_argument('--samples',type=int,default=14)
args.add_argument('--blend',action='store_true')
args.add_argument('--no-render',action='store_true',help='Save only the .blend assembly or per-piece projects')
args.add_argument('--only',nargs='+',default=['front','back','divider','closed','plus','copy','stud','dismiss','chat','pdf','sheet','word','image','cad','document','archive','audio','video','slides'])
args.add_argument('--width',type=int,default=532)
args.add_argument('--denoise',action='store_true')
arg=args.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
out=Path(arg.out);out.mkdir(parents=True,exist_ok=True)
U=.04
def srgb(rgb):
    if isinstance(rgb,str):
        h=rgb.strip('#')
        v=[int(h[i:i+2],16)/255 for i in (0,2,4)]
        return tuple(c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4 for c in v)+(1,)
    return rgb
def point(p):return (U*p[0],-U*p[1],U*p[2])
def vec(p):return Vector(point(p))
def lerp(a,b,u):return a+u*(b-a)
def mix(p,q,u):return tuple(lerp(a,b,u) for a,b in zip(p,q))
def sample(n):return [k/n for k in range(n+1)]
def circle(cx,cy,rx,ry,start,end,n,first=True):
    return [(cx+rx*cos(lerp(start,end,k)),cy+ry*sin(lerp(start,end,k))) for k in sample(n)[0 if first else 1:]]
def bezier(p,a,b,q,n=16):return [mix(mix(mix(p,a,t),mix(a,b,t),t),mix(mix(a,b,t),mix(b,q,t),t),t) for t in sample(n)]
def reverse(p):return p[::-1]
def xyz(poly,z):return [(x,y,z) for x,y in poly]
def studio(w,h,kind='pocket',add_scene=False):
    global scene,camera
    if add_scene:
        bpy.context.window.scene=bpy.data.scenes.new('SuiFu')
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene;scene.name='SuiFu • Studio'
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU';scene.cycles.samples=arg.samples
    scene.cycles.max_bounces=3;scene.cycles.diffuse_bounces=1;scene.cycles.glossy_bounces=2
    scene.cycles.use_denoising=arg.denoise
    scene.cycles.use_adaptive_sampling=False
    scene.render.resolution_x=w*arg.scale;scene.render.resolution_y=h*arg.scale
    scene.render.resolution_percentage=100
    scene.render.film_transparent=True
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    scene.render.image_settings.color_depth='8'
    scene.render.image_settings.compression=85
    scene.view_settings.view_transform='Standard'
    scene.view_settings.look='None'
    scene.world=bpy.data.worlds.new("Daylight");scene.world.use_nodes=True
    world=scene.world.node_tree.nodes.get("Background")
    world.inputs['Color'].default_value=srgb('e1e9ff')
    world.inputs['Strength'].default_value=.42
    cam=bpy.data.cameras.new("Orthographic");camera=bpy.data.objects.new("Orthographic",cam)
    scene.collection.objects.link(camera);camera.location=point((w/2,h/2,850))
    cam.type='ORTHO';cam.ortho_scale=max(w,h)*U;cam.lens=150
    cam.clip_end=200
    scene.camera=camera
    def area(name,at,to,m,n,power,col='ffffff'):
        ob=bpy.data.lights.new(name,'AREA');ob.shape='RECTANGLE';ob.size=U*m;ob.size_y=U*n
        ob.color=srgb(col)[:3];ob.energy=power
        lamp=bpy.data.objects.new(name,ob);lamp.location=point(at)
        lamp.rotation_euler=(vec(to)-vec(at)).to_track_quat('-Z','Y').to_euler()
        scene.collection.objects.link(lamp)
        return lamp
    if kind=='metal':
        world.inputs['Color'].default_value=srgb('918b82');world.inputs['Strength'].default_value=.44
        area('North',(4,-35,58),(19,21,2),77,58,101,'fffcf6')
        area('Soft right',(83,8,2),(21,21,0),27,78,55,'fffbf5')
        area('Left strip',(-52,-15,4),(21,21,4),19,123,90,'e9ecfc')
        area('South',(92,108,2),(21,21,2),120,12,110,'fbf4e4')
    elif kind=='paper':
        world.inputs['Color'].default_value=srgb('fffdfc');world.inputs['Strength'].default_value=.595
        area('Key',(-48,-115,145),(40,44,1),134,104,234,'fff9f2')
        area('Fill',(166,20,85),(38,44,1),86,144,61,'fcfbff')
        area('Kicker',(29,-75,-14),(40,55,0),176,60,91,'fbfbff')
    else:
        # The softboxes travel with the two sides but keep a consistent
        # falloff over the centre so the long face can be cut at any stitch.
        m=w/2
        area('North strip',(m,-180,55),(m,46,0),w+380,96,(w+380)*1.7,'ecf3ff')
        area('Upper left',(-60,-150,210),(m,47,1),321,186,369,'f2f6ff')
        area('Long fill',(m+25,13,273),(m,44,0),w+120,200,(w+120)*.28,'f6f8ff')
        area('Right piping',(w+69,-34,6),(w-1,55,0),48,148,121,'d4dbff')
        area('Left piping',(-63,15,2),(0,55,0),43,138,117,'b4c9ff')
    scene.cycles.pixel_filter_type='BLACKMAN_HARRIS'
    scene.cycles.filter_width=1.15
def shader(name='Paper',col='f7f2ed',rough=.51,metal=0,shine=.38):
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    mat.diffuse_color=srgb(col)
    p=mat.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=srgb(col)
    p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    p.inputs['Specular IOR Level'].default_value=shine
    return mat
def graph(m):
    nt=m.node_tree
    p=nt.nodes.get('Principled BSDF')
    def node(k,x,y,**defaults):
        a=nt.nodes.new('ShaderNode'+k);a.location=(x,y)
        for key,val in defaults.items():a.inputs[key.replace('_',' ')].default_value=val
        return a
    def link(a,ao,b,bi):nt.links.new(a.outputs[ao],b.inputs[bi])
    return p,node,link
def leather(name='Cobalt • pebbled calfskin',base='05217b',light='0945b4',grain=1,gloss=.39):
    m=shader(name,base,gloss,0,.23)
    p,n,l=graph(m)
    p.inputs['Coat Weight'].default_value=.075
    p.inputs['Coat Roughness'].default_value=.46
    tc=n('TexCoord',-1600,65)
    # Natural, irregular polygonal cells, gently deformed, with tiny pores.
    t=n('VectorMath',-1410,0);t.operation='MULTIPLY';t.inputs[1].default_value=(1.04,1.38,1)
    l(tc,'Object',t,0)
    wobble=n('TexNoise',-1130,-170,Scale=7.3,Detail=3.7,Roughness=.63)
    l(t,0,wobble,'Vector')
    warp=n('VectorMath',-907,-170);warp.operation='SCALE';warp.inputs['Scale'].default_value=.192
    l(wobble,'Color',warp,0)
    add=n('VectorMath',-690,-204);add.operation='ADD';l(warp,0,add,0);l(t,0,add,1)
    v=n('TexVoronoi',-490,-342);v.voronoi_dimensions='2D';v.feature='DISTANCE_TO_EDGE'
    v.inputs['Scale'].default_value=8.3
    l(add,0,v,'Vector')
    rise=n('ValToRGB',-259,-404)
    r=rise.color_ramp;r.interpolation='EASE'
    r.elements[0].position=.0;r.elements[0].color=(.05,.05,.05,1)
    r.elements[1].position=.33;r.elements[1].color=(1,1,1,1)
    c=r.elements.new(.089);c.color=(.72,.72,.72,1)
    l(v,'Distance',rise,'Fac')
    rough=n('TexNoise',-850,350,Scale=21,Detail=4.8,Roughness=.71,Distortion=.24);l(t,0,rough,'Vector')
    noise=n('TexNoise',-895,110,Scale=78,Detail=2.9,Roughness=.7);l(t,0,noise,'Vector')
    a=n('Math',-411,98);a.operation='MULTIPLY_ADD';a.inputs[1].default_value=1.28
    l(rough,'Fac',a,0);l(noise,'Fac',a,2)
    b=n('Math',-32,-215);b.operation='ADD';l(a,0,b,0);l(rise,0,b,1)
    bump=n('Bump',170,-286,Strength=.83,Distance=.015*grain)
    l(b,0,bump,'Height');l(bump,'Normal',p,'Normal')
    c=n('MixRGB',-208,359)
    c.inputs[1].default_value=srgb(base);c.inputs[2].default_value=srgb(light)
    l(wobble,'Fac',c,0)
    height=n('SeparateXYZ',-160,659);l(tc,'Generated',height,0)
    grad=n('ValToRGB',35,702)
    grad.color_ramp.elements[0].color=(.38,.46,.64,1)
    grad.color_ramp.elements[1].color=(1.31,1.41,1.60,1)
    l(height,'Y',grad,'Fac')
    mul=n('MixRGB',293,689);mul.blend_type='MULTIPLY';mul.inputs[0].default_value=1.
    l(c,0,mul,1);l(grad,0,mul,2)
    tint=n('MixRGB',103,169);tint.inputs[1].default_value=(.69,.69,.71,1);tint.inputs[2].default_value=(1.09,1.09,1.09,1)
    l(rise,0,tint,0)
    mult=n('MixRGB',346,428);mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1.
    l(mul,0,mult,1);l(tint,0,mult,2);l(mult,0,p,'Base Color')
    geo=n('NewGeometry',-42,-850)
    up=n('SeparateXYZ',197,-860);l(geo,'Normal',up,0)
    glare=n('ValToRGB',390,-720);glare.color_ramp.interpolation='B_SPLINE'
    glare.color_ramp.elements[0].position=.06;glare.color_ramp.elements[0].color=(0,0,0,1)
    glare.color_ramp.elements[1].position=1;glare.color_ramp.elements[1].color=(.015,.055,.16,1)
    for pos,color in [(.38,(.085,.127,.28,1)),(.61,(.28,.38,.67,1))]:
        e=glare.color_ramp.elements.new(pos);e.color=color
    l(up,'Y',glare,'Fac')
    vein=n('MixRGB',462,-326);vein.blend_type='MULTIPLY';vein.inputs[0].default_value=.86
    l(glare,0,vein,1);l(rise,0,vein,2)
    ripple=n('SeparateXYZ',386,-110);l(bump,'Normal',ripple,0)
    bounce=n('Math',594,-180);bounce.operation='MULTIPLY';bounce.inputs[1].default_value=.24
    bounce.use_clamp=True;l(ripple,'Y',bounce,0)
    glint=n('MixRGB',717,-368);glint.blend_type='ADD';glint.inputs[2].default_value=(.3,.41,.64,1)
    l(bounce,0,glint,0);l(vein,0,glint,1)
    l(glint,0,p,'Emission Color')
    p.inputs['Emission Strength'].default_value=.12 if 'Interior' in name else .68
    p.location=(820,168);m.node_tree.nodes.get('Material Output').location=(1140,280)
    return m
def mesh(name,points,faces,mat,smooth=True):
    me=bpy.data.meshes.new(name)
    me.from_pydata([point(p) for p in points],[],faces);me.update()
    ob=bpy.data.objects.new(name,me);scene.collection.objects.link(ob)
    if mat:me.materials.append(mat)
    if smooth:me.polygons.foreach_set("use_smooth",[True]*len(me.polygons))
    return ob
def bands(name,rings,mat,cap=True,flip=False):
    n=len(rings[0]);verts=[];faces=[]
    assert all(len(r)==n for r in rings)
    for ring in rings:
        b=len(verts)
        if b:
            for i in range(n):
                j=(i+1)%n
                faces.append((b+i,b+j,b+j-n,b+i-n))
        verts.extend(ring)
    if cap:faces.append(tuple(reversed(range(len(verts)-n,len(verts)))))
    if flip:faces=[f[::-1] for f in faces]
    return mesh(name,verts,faces,mat)
def curve(name,points,r,mat,closed=False,res=3):
    cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.bevel_depth=r*U
    cu.bevel_resolution=res;cu.use_fill_caps=True;cu.resolution_u=6
    spl=cu.splines.new('POLY');spl.points.add(len(points)-1)
    for k,p in enumerate(points):spl.points[k].co=point(p)+(1,)
    spl.use_cyclic_u=closed
    ob=bpy.data.objects.new(name,cu);scene.collection.objects.link(ob)
    cu.materials.append(mat);return ob
def rrect(x,y,w,h,r,n=14):
    return sum([circle(a,b,r,r,start,start+pi/2,n) for a,b,start in
               [(x+w-r,y+r,-pi/2),(x+w-r,y+h-r,0),(x+r,y+h-r,pi/2),(x+r,y+r,pi)]],[])
def thread(route,level,n=None,length=8.35,weight=1,inner=False):
    navy=shader('Stitch • punched channel','020827',.72,0,.08)
    silk=shader('Saddler’s thread','387af6' if not inner else '1e48a7',.35,.07,.44)
    mode=shader('Saddler’s thread • highlight','4a84fd',.35,.15,.42)
    arr=[Vector(p) for p in route];s=[0.]
    for a,b in zip(arr,arr[1:]):s.append(s[-1]+(a-b).length)
    total=s[-1]
    if n is None:n=round(total/length)
    step=total/n
    def at(d):
        from bisect import bisect_right
        d=max(0,min(d,total))
        i=max(0,min(len(s)-2,bisect_right(s,d)-1))
        a,b=arr[i],arr[i+1]
        v=(b-a).normalized()
        return a+(d-s[i])*v,Vector((-v.y,v.x))
    # Each stitch dives under the neighbouring one and into its own awl hole.
    for idx,(mat,hole) in enumerate([(navy,True),(silk,False)]):
        vs=[];faces=[];around=10 if hole else 12
        for k in range(n+(1 if hole else 0)):
            for j,u in enumerate(sample(10)):
                d=k*step+((u-.5)*2.4*weight if hole else step*(.028+.944*u))
                a,b=at(d)
                lift=sin(pi*u)**.65
                radius=weight*(.065+(.91 if hole else .625)*lift**.7)
                mid=a+b*((0 if hole else .44*(u-.5))*weight)
                z=level+weight*((-.11 if hole else -.38)+(.17 if hole else 1.24)*lift)
                off=len(vs)
                for ii in range(around):
                    phi=ii*tau/around
                    p=mid+b*(radius*cos(phi))
                    vs.append((p.x,p.y,z+radius*sin(phi)*(.36 if hole else .88)))
                if j:
                    for ii in range(around):
                        a0=off+ii;an=off+(ii+1)%around
                        faces.append((a0-around,a0,an,an-around))
        mesh('Piercings' if hole else 'Individual waxed saddle stitches',vs,faces,mat)
def rimpath(w,d,sealed=False):
    # A raised, turned-in lip and the outside rounded corners.
    r=24-d;ty=(10 if sealed else 30.6)+.73*d
    a=[]
    for u in sample(32):
        x=d+(45-d)*u**1.75
        y=ty-13.6*(1-(1-(1-x/45)**2)**.414)
        if sealed:y=ty+(10-.17*d)*(1-u)**4
        a.append((x,y))
    a+= [(w-45,ty)]
    a+= [(w-x,y) for x,y in reversed(a[:32])]
    a+= [(w-d,56)]+circle(w-24,60,r,r,0,pi/2,26)
    a+=circle(24,60,r,r,pi/2,pi,26)+[(d,58)]
    return a
def front(w,sealed=False):
    calf=leather()
    rings=[]
    # Rolled turn, piping, compressed sewing channel, then the padded face.
    for d,z,lip in [(0,-1,-1),(.14,1,.7),(.42,2.2,1.92),(.83,3.16,3.2),(1.4,3.82,4.3),
                    (2.3,4.47,5.32),(3.52,4.98,5.67),(4.95,4.99,5.77),(5.98,4.76,5.87),
                    (6.82,4.23,5.92),(7.42,3.77,5.96),(7.66,3.73,5.99),(8,3.9,6.01),
                    (8.6,4.55,6.05),(9.5,5.11,6.08),(11.25,5.74,6.16),(14,6.13,6.29),(17,6.37,6.4),(19,6.41,6.41)]:
        ring=[]
        for ix,(x,y) in enumerate(rimpath(w,d,sealed)):
            t=min(1,max(0,(min(x,w-x)-d)/11)) if ix<66 else 0.
            ring.append((x,y,lerp(z,lip,t)))
        rings.append(ring)
    bands('Turned leather • front',rings,calf)
    sy=12.8 if sealed else 28.8
    route=[(7.6,sy)]+circle(24,60,16.4,16.4,pi,pi/2,32)+circle(w-24,60,16.4,16.4,pi/2,0,32)+[(w-7.6,sy)]
    groove=shader('Cobalt wax in recessed channel','040e3b',.6,0,.09)
    curve('Recessed welt',xyz(route,4.12),1.05,groove)
    thread(route,4.72)
def back(w):
    hide=leather('Interior • midnight blue','020d37','0b2572',.62,.55)
    calf=leather()
    def outline(d):
        a=bezier((d,25),(d,7+d*.3),(16+d,0+d),(48,0+d),50)
        return a+[(w-x,y) for x,y in reversed(a)]+[(w-d,54),(d,54)]
    obj=bands('Inner lining',[xyz(outline(d),z) for d,z in [(0,-2),(.5,-1.4),(1.9,-.9),(3,-1.6),(4,-3.2),(5.8,-6.5),
         (7.5,-7.6),(9,-7.98),(12,-8.24),(14,-8.4),(18,-8.7),(22,-8.84)]],hide)
    obj.data.materials.append(calf)
    for p in obj.data.polygons:
        if p.index<len(outline(0))*4:p.material_index=1
    path=outline(9)[1:-3]
    curve('Inseam',xyz(path,-7.94),.46,shader('Lining seam','040b24',.68))
    thread(path,-7.78,weight=.75,inner=True)
def divider():
    hide=leather('Rolled gusset','07153f','1d40a5',1,.48)
    def form(d):
        return bezier((2+d,26),(1+d,10),(1+d,-1+d),(5,d),18)+bezier((5,d),(11-d,3+d),(10-d,13),(10-d,26),18)[1:]
    bands('Gusset • rolled welt',[xyz(form(d),z) for d,z in [(0,.5),(.35,1.3),(.9,1.95),(1.8,2.51),(2.9,2.77),(3.4,2.8)]],hide)
def save(name):
    scene.render.filepath=str(out/(name+'.png'))
    if arg.blend:
        bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True)
    if not arg.no_render:bpy.ops.render.render(write_still=True)
def cover(w=216):
    size=w/216
    hide=leather('Wallet flap • cobalt','0e3292','275ecd')
    def edge(d):
        route=bezier((4+d,6),(6+d,22-d),(30,26-d),(67,32-d),30)
        route+=bezier(route[-1],(104,38-d),(143,47-d),(157,44-d),30)[1:]
        route+=bezier(route[-1],(186,38-d),(211-d,23-d),(212-d,6),30)[1:]
        return [(x*size,y) for x,y in route]
    def outline(d):
        b=edge(d)
        return [(x,y) for x,y in circle(10*size,6,6-d,5.9-d*.9,pi,pi*1.5,10)]+[(x,y) for x,y in circle(w-10*size,6,6-d,5.9-.9*d,-pi/2,0,10)]+b[::-1][1:-1]
    # A separate piece of leather and seam. Leaving it independent allows
    # an artist to animate the hinge with the metal hardware still in place.
    rings=[]
    for d,z in [(0,6.7),(.15,8.85),(.45,10.03),(.69,10.54),(1.2,11.31),(1.8,11.79),(2.4,12.05),(3,12.02),(3.72,11.70),(4.15,11.05),(4.55,11.01),(5.05,11.52),(5.7,11.96)]:
        rings.append(xyz(outline(d),z))
    bands('Closing flap',rings,hide)
    # An occluding welt under the flap gives an actual contact shadow.
    shade=shader('Flap • dark lining','050f32',.7,0,.04)
    curve('Fold undercut',xyz(edge(1.5),7.2),1.82,shade)
    route=edge(4.36)
    curve('Flap seam',xyz(route,11.19),.83,shader('Wax','06134b',.62,0,.06))
    thread(route,11.68,length=8.5,weight=.9)
def metal(name,color,rough,weight):
    m=shader(name,color,rough,weight,.37)
    p,n,l=graph(m)
    t=n('TexCoord',-1125,100);a=n('VectorMath',-879,66);a.operation='MULTIPLY'
    a.inputs[1].default_value=(1,2.35,1)
    l(t,'Object',a,0);noise=n('TexNoise',-624,-64,Scale=65,Detail=3.4,Roughness=.72)
    l(a,0,noise,'Vector')
    b=n('Bump',-268,-28,Distance=.0015,Strength=.46);l(noise,'Fac',b,'Height');l(b,'Normal',p,'Normal')
    return m
def button(kind):
    dark=metal('Outer seat • oxidized nickel','493f38',.39,.64)
    steel=metal('Brushed champagne silver','dbd6d0',.49,.64)
    rim=metal('Mirror bevel','dedad4',.3,.69)
    def turned(name,profile,mat):
        rings=[xyz(circle(20,20,r,r,0,tau,152)[:-1],z) for r,z in profile]
        bands(name,rings,mat)
    turned('Socket',[(19.82,-2),(19.83,-1.4),(19.76,-.65),(19.61,0),(19.38,.36),(19.,.51),(18.2,.68)],dark)
    turned('Rolled rim',[(19.33,.04),(19.3,.33),(19.23,.55),(19,.88),(18.68,1.13),(18.17,1.31),(17.85,1.32),(17.62,1.23),(17.36,.98),(17.18,.84),(16.7,.77)],rim)
    turned('Coin',[(17.55,.82),(17.37,1.18),(17.19,1.33),(16.86,1.6),(16.47,1.77),(15.85,1.99),(15.17,2.14),
          (14,2.33),(13,2.44),(11.,2.57),(9,2.7),(6,2.78),(3,2.86),(1,2.9)],steel)
    if kind=='stud':return
    graphite=shader('Stamped ink','202021',.61,.15,.14)
    shadow=shader('Cut • dark edge','231d1c',.66,.12,.16)
    white=shader('Cut • lower rim','fbf3e2',.33,.26,.35)
    if kind=='copy':
        front=rrect(16.65,14.97,12.67,15.68,2.57,10)
        back=[(16.65,25.14)]+circle(13.29,22.64,2.5,2.5,pi/2,pi,10)+circle(13.29,11.96,2.5,2.5,pi,1.5*pi,10)+circle(20.8,11.96,2.5,2.5,1.5*pi,2*pi,10)+[(23.30,14.9)]
        paths=[(back,False),(front,True)]
        stroke=1.08
    elif kind=='plus' or kind=='dismiss':
        if kind=='plus':paths=[([(12.6,20),(27.4,20)],False),([(20,12.6),(20,27.4)],False)]
        else:paths=[([(14.6,14.6),(25.4,25.4)],False),([(14.6,25.4),(25.4,14.6)],False)]
        stroke=1.68
    def stamp(poly,loop,r,offset,z,mat):
        path=[]
        for a,b in zip(poly,poly[1:]+([poly[0]] if loop else [])):
            length=math.dist(a,b)
            path.extend([mix(a,b,t) for t in sample(max(1,math.ceil(length/1.5)))[:-1]])
        if not loop:path.append(poly[-1])
        pp=[(x,y+offset,z-.00257*((x-20)**2+(y-20)**2)) for x,y in path]
        ob=curve('Die impression',pp,r,mat,loop,4);ob.visible_shadow=False
        if not loop:
            for q in (pp[0],pp[-1]):
                bpy.ops.mesh.primitive_uv_sphere_add(segments=18,ring_count=10,radius=r*U,location=point(q))
                tip=bpy.context.object;tip.name='Rounded cut';tip.data.materials.append(mat)
                tip.visible_shadow=False
    for points,loop in paths:
        for r,off,z,mat in [(stroke+.255,.35,2.91,white),(stroke+.17,-.13,3.07,shadow),(stroke,0,3.31,graphite)]:
            stamp(points,loop,r,off,z,mat)

def board(name,x,y,w,h,r,z,mat,bevel=.37,cut=0):
    def path(d):
        rad=max(.01,r-d)
        if cut:
            return [(x+w-cut-d*.46,y+d),(x+w-d,y+cut+d*.46)]+circle(x+w-r,y+h-r,rad,rad,0,pi/2,12)+circle(x+r,y+h-r,rad,rad,pi/2,pi,12)+circle(x+r,y+r,rad,rad,pi,1.5*pi,16)
        return rrect(x+d,y+d,w-2*d,h-2*d,rad)
    return bands(name,[xyz(path(bevel*f),z-hgt*bevel) for f,hgt in [(0,1.72),(.04,.82),(.17,.5),(.36,.24),(.68,.04),(1,0),(1.35,0)]],mat)
def paper(col='fff9f4',key='Warm cotton paper',fiber=.30):
    m=shader(key,col,.57,0,.28);p,n,l=graph(m)
    tc=n('TexCoord',-1000,100)
    noise=n('TexNoise',-772,-165,Scale=76,Detail=3,Roughness=.52);l(tc,'Object',noise,'Vector')
    relief=n('Bump',-443,-195,Strength=fiber,Distance=.0018)
    l(noise,'Fac',relief,'Height');l(relief,'Normal',p,'Normal')
    ab=n('SeparateXYZ',-811,276);l(tc,'Generated',ab,0)
    ramp=n('ValToRGB',-586,329);ramp.color_ramp.elements[0].color=(.9,.89,.9,1)
    ramp.color_ramp.elements[1].color=(1.08,1.08,1.08,1)
    l(ab,'Y',ramp,'Fac')
    mod=n('MixRGB',-229,311);mod.blend_type='MULTIPLY';mod.inputs[0].default_value=1
    mod.inputs[1].default_value=srgb(col);l(ramp,0,mod,2);l(mod,0,p,'Base Color')
    return m
def turned_corner(pale=False):
    m=paper('eeffe3' if pale else 'ffffff','Raised dog-ear')
    def ring(q,height):
        a=bezier((55.02+q,1.1+q),(55.7+q,3),(55.8+q,9),(55.7+q,16.95),14)
        a+=circle(59.8,16.95,4.1-q,4.1-q,pi,pi/2,15,False)
        a+=bezier(a[-1],(64,21-q),(71,21-q),(75.3-q,21.3-q),14)[1:]
        # A tight diagonal hinge with a softened, slightly lifted point.
        def z(x,y):
            return .72+max(0,(54.9-x+y)*.155)+height
        return [(x,y,z(x,y)) for x,y in a[::-1]]
    bands('Turned paper corner',[ring(d,h) for d,h in [(0,.01),(.05,.23),(.2,.37),(.44,.43),(.9,.46),(1.25,.47)]],m)
def word(stamp,x,y,width,mat):
    f=bpy.data.curves.new('Letterform','FONT')
    if Path('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf').is_file():
        f.font=bpy.data.fonts.load('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf')
    f.align_x='CENTER';f.align_y='CENTER';f.body=stamp;f.size=1
    ob=bpy.data.objects.new(stamp,f);scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    f.size=width*U/ob.dimensions.x
    f.extrude=.03*U;f.bevel_depth=.054*U;f.bevel_resolution=2
    f.materials.append(mat)
    bpy.context.view_layer.update()
    bottom=min(c[1] for c in ob.bound_box);top=max(c[1] for c in ob.bound_box)
    ob.location=vec((x,y,1.03))-Vector((0,(bottom+top)/2,0))
def bubble(x,y,w,h,mat,right=False):
    def shape(d):
        r=5.3-d
        k=circle(x+w-5.3,y+5.3,r,r,-pi/2,0,10)+circle(x+w-5.3,y+h-5.3,r,r,0,pi/2,10)
        k+=bezier((x+6,y+h-d),(x+2.7,y+h+1.95-d),(x+.6,y+h+2.1-d),(x-.7+d,y+h+2.12-d),9)
        k+=bezier(k[-1],(x+.4+d,y+h+.62-d),(x+1+d,y+h-.4-d),(x+1.37+d,y+h-1.65-d),6)[1:]
        k+=circle(x+5.3,y+h-5.3,r,r,pi*.764,pi,11)
        k+=circle(x+5.3,y+5.3,r,r,pi,pi*1.5,10)
        return [(x+w-(a-x),b) for a,b in k[::-1]] if right else k
    bands('Outgoing' if right else 'Incoming',[xyz(shape(d),z) for d,z in [(0,.01),(.08,.13),(.26,.25),(.54,.28)]],mat)
def landscape():
    """A procedural alpine enamel print. Never reads a customer's picture."""
    import numpy as np
    rng=np.random.default_rng(942)
    W,H=540,687
    y,x=np.mgrid[0:H,0:W].astype(float)/W
    def clamp(a):return np.clip(a,0,1)
    def noise(x,y,scale):
        ax=(x+3.)*scale;ay=(y+3.)*scale
        ix=ax.astype(int);iy=ay.astype(int);dx=ax-ix;dy=ay-iy
        dx=dx*dx*(3-2*dx);dy=dy*dy*(3-2*dy)
        seed=rng.random((1024,1024))
        def v(i,j):return seed[(iy+j)%1024,(ix+i)%1024]-.5
        return lerp(lerp(v(0,0),v(1,0),dx),lerp(v(0,1),v(1,1),dx),dy)
    def mountain_noise(x,y):
        return sum(noise(x,y,k)*p for k,p in [(9,.09),(28,.047),(60,.026),(105,.013),(230,.009),(477,.006)])
    def rgb(s):return np.array([int(s[j:j+2],16) for j in (0,2,4)],float)
    def tint(a,b,t):return lerp(rgb(a),rgb(b),clamp(t)[:,:,None])
    def paint(a,b,m):return lerp(a,b,clamp(m)[:,:,None])
    ripple=noise(x*.13,y,392)*.013+noise(x*.15,y,147)*.014
    v=np.where(y<.535,y,1.07-y+ripple)
    sky=tint('4997ef','ffe6cb',v*2.7)
    clouds=noise(x,4*v,8)*.37+noise(x,6*v,4)*.49
    sky=paint(sky,rgb('fff3e3'),clamp((clouds-.09)*2.2)*clamp((v-.08)*8))
    hdr=sky.copy()
    for layer,(ridge,low,high) in enumerate([
        ([.32,.36,.30,.33,.275,.34,.375,.302,.335,.26,.32],'77859d','b7bbc7'),
        ([.36,.318,.355,.294,.371,.402,.34,.312,.357,.331,.38],'384f70','7f8798'),
        ([.48,.427,.392,.435,.396,.336,.302,.38,.412,.385,.453],'142f4d','536683')]):
        base=np.interp(x,np.linspace(0,1,len(ridge)),ridge)
        err=mountain_noise(x+.36*v,v)
        peak=base+err*.52
        slope=np.gradient(peak,axis=1)*145
        light=clamp(.25+(slope+err)*1.42+mountain_noise(x-.54*v,1.3*v)*8)
        face=tint(low,high,light)
        rock=noise(x-v*.28,v,135)
        snow=clamp((.354-v)*38+err*21+light*2.5+rock*.91-1.15)
        face=paint(face,tint('a3b2cb','fff2d1',light),snow)
        hdr=paint(hdr,face,(v-peak)*600)
    for i in range(3):
        woods=.51-np.abs(.5-x)**1.4*(.41-.13*i)-.025*(2-i)+.02*np.sin(13*x+i)
        edge=woods+mountain_noise(x,v)*.34+noise(x,0*x,346)*.028
        texture=noise(x,2*v,44)+noise(x,v,224)
        color=tint('152f2b','6c7130',texture*.44+(.42-.081*i))
        color=paint(color,tint('966220','ecd24d',.54+texture*.8),clamp((v-.44)*11+texture*.52)*clamp(4*x-.9))
        hdr=paint(hdr,color,clamp((v-edge)*330))
    hdr=paint(hdr,rgb('c39f58'),clamp((v-.529)*200))
    reflection=hdr*np.array([.69,.80,.91])+np.array([1,13,20])+ripple[:,:,None]*450
    hdr=paint(hdr,reflection,(y-.534)*1600.)
    hdr=np.clip(hdr/255,0,1)
    linear=np.where(hdr<.04045,hdr/12.92,((hdr+.055)/1.055)**2.4)
    rgba=np.concatenate([linear[::-1],np.ones((H,W,1))],axis=2).astype(np.float32)
    img=bpy.data.images.new('Summit and reflection',width=W,height=H,alpha=True,float_buffer=True)
    img.colorspace_settings.name='Non-Color'
    img.pixels.foreach_set(rgba.ravel());img.update();img.pack()
    m=shader('Alpine lake • illustration','000000',.6,0,.04)
    p,n,l=graph(m)
    c=n('TexCoord',-720,325);art=n('TexImage',-462,322);art.image=img
    l(c,'Generated',art,0);l(art,0,p,'Emission Color');p.inputs['Emission Strength'].default_value=1
    return m
def card(kind):
    sheet=kind=='sheet'
    folded=kind not in ('image','chat')
    board('Message slip' if not folded else 'Document',.16,.16,75.68,95.68,9.7,0,paper('e7ffdc' if sheet else 'fffdfb'),1.12,21.1 if folded else 0)
    if kind=='chat':
        dull=shader('Neutral bubble','cdcac9',.64,0,.2)
        leaf=shader('Chat green','93d85d',.56,0,.22)
        bubble(9.3,9.6,42.9,16.3,dull)
        bubble(23.7,32.25,42.86,16.17,leaf,True)
        bubble(9.3,54.7,36.6,16,dull)
        return
    if kind=='image':
        board('Landscape print',2.35,2.35,71.3,90.7,7.64,.39,landscape(),.24)
        return
    if sheet:
        grid=shader('Ledger • ruling','a3cf91',.61,0,.25)
        board('Ledger • head',7.4,7.4,54.7,15.5,2.9,.44,shader('Ledger • leaf','abd98a',.6,0,.18),.23)
        for i in range(4):
            board('Column',7.4+i*19.89,20,1.48,60,.33,.33,grid,.18)
        for i in range(7):
            board('Row',7.4,21.3+9.36*i,61.2,1.48,.33,.48,grid,.18)
    else:
        color,stamp,width,textWidth={
            'pdf':('e82d12','PDF',36.6,26.75),'word':('1858c4','W',26.9,15.83),
            'document':('67788a','TXT',35.4,25.6),'slides':('f67628','P',26.8,11.8),
            'archive':('be8b48','ZIP',34.9,23.4),'audio':('bd4f82','♫',26.8,11.8),
            'video':('60519f','▶',26.8,11.4),'cad':('1476ab','3D',30.2,19.7)
        }[kind]
        lines=shader('Printed lines','d2cfce',.61,0,.21)
        for y in [39.15,47.96,56.78,65.59,74.4]:
            board('Baseline',11.0,y,54.0,3.25,1.58,.15,lines,.19)
        board('Embossed badge',10.6,11.9,width,20.1,3.7,.90,shader('Ink • '+kind,color,.45,0,.31),.6)
        white=shader('White ink','ffffff',.42,0,.27);p,n,l=graph(white)
        p.inputs['Emission Color'].default_value=(1,1,1,1)
        p.inputs['Emission Strength'].default_value=.22
        word(stamp,10.6+width/2,21.9,textWidth,white)
    turned_corner(sheet)

def draw(layer):
    w=arg.width
    if layer in ('front','back'):
        studio(w,84)
        (front if layer=='front' else back)(w)
    elif layer=='divider':
        studio(12,26);divider()
    elif layer=='closed':
        studio(216,84);back(216);front(216,True);cover()
    elif layer in ('copy','plus','stud','dismiss'):
        studio(40,40,'metal');button(layer)
    elif layer in 'chat image pdf sheet word slides audio video cad archive document'.split():
        studio(76,96,'paper');card(layer)
    else:
        return False
    save(layer);return True
if __name__=='__main__':
    for piece in arg.only:
        if not draw(piece):raise RuntimeError('Invalid piece '+piece)
