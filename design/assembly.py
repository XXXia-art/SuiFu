"""Generate a portable .blend with five independent, fully modelled states.
Run from the repository root with the same Blender flags as atelier.py.
--only accepts the scene names three, one, five, empty and sealed.
"""
import os,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import bpy
from mathutils import Vector
import atelier as a

def collection(name):
    c=bpy.data.collections.new(name)
    a.scene.collection.children.link(c)
    return c

def move(obj,own):
    for old in list(obj.users_collection):old.objects.unlink(obj)
    own.objects.link(obj)

def part(name,where,construct,scale=1,owner=None):
    own=owner if owner is not None else collection(name)
    group=bpy.data.objects.new(name,None)
    group.empty_display_type='PLAIN_AXES';group.empty_display_size=.24
    own.objects.link(group)
    existing=set(a.scene.objects)
    construct()
    for child in set(a.scene.objects)-existing:
        move(child,own)
        child.parent=group
    group.location=a.point(where);group.scale=(scale,)*3
    return group

def label(text,w,h):
    choices=[Path(os.getenv('SUIFU_CJK','')),Path('/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc'),
             Path('C:/Windows/Fonts/msyhbd.ttc'),Path('/System/Library/Fonts/PingFang.ttc')]
    font=next((p for p in choices if p.is_file()),None)
    if not font:raise RuntimeError('Set SUIFU_CJK to the path of a Chinese font first')
    f=bpy.data.curves.new('Letterpress','FONT')
    f.font=bpy.data.fonts.load(str(font),check_existing=True)
    f.body=text;f.align_x='CENTER';f.align_y='CENTER'
    f.size=1;f.space_character=1.025
    ob=bpy.data.objects.new('Ivory • '+text,f);a.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    f.size=a.U*w/ob.dimensions.x
    f.extrude=.28*a.U;f.bevel_depth=.095*a.U;f.bevel_resolution=2
    f.materials.append(a.shader('Porcelain • inlaid lettering','fff7e6',.52,.12,.32))
    bpy.context.view_layer.update()
    bottom=min(c[1] for c in ob.bound_box);top=max(c[1] for c in ob.bound_box)
    ob.location=Vector((0,-(bottom+top)/2,0))
    ob.scale.y=h*a.U/ob.dimensions.y

def outlines():
    # No font installation or external file paths needed when opening this file.
    bpy.context.view_layer.update()
    for ob in list(a.scene.objects):
        if ob.type!='FONT':continue
        curve=ob.data
        mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        new=bpy.data.objects.new(ob.name+' • contours',mesh)
        for col in ob.users_collection:col.objects.link(new)
        new.parent=ob.parent;new.matrix_basis=ob.matrix_basis.copy()
        bpy.data.objects.remove(ob,do_unlink=True)
        if not curve.users:bpy.data.curves.remove(curve)
    for f in list(bpy.data.fonts):
        if not f.users and f.filepath and f.filepath!='<builtin>':bpy.data.fonts.remove(f)

def background(w,y):
    # A camera-only warm matte with a short-range contact shadow.
    m=a.shader('Parchment','fff2ce')
    p,n,link=a.graph(m)
    occ=n('AmbientOcclusion',-720,70,Distance=a.U*56)
    occ.samples=12;occ.only_local=False
    # Bias the contact toward the lower edge to agree with the top key light.
    normal=n('CombineXYZ',-953,125,Y=.35,Z=.93675)
    link(normal,0,occ,'Normal')
    ramp=n('ValToRGB',-440,70)
    for el,val,col in zip(ramp.color_ramp.elements,[0,1],['573011','fff3ce']):
        el.position=val;el.color=a.srgb(col)
    ramp.color_ramp.elements.new(.59).color=a.srgb('d6b887')
    ramp.color_ramp.interpolation='EASE'
    link(occ,'AO',ramp,'Fac')
    light=n('Emission',-160,70,Strength=1)
    link(ramp,'Color',light,'Color');link(light,0,m.node_tree.nodes.get('Material Output'),0)
    m.node_tree.nodes.remove(p)
    m.cycles.emission_sampling='NONE'
    ob=a.mesh('Seamless cream backdrop',[(w/2+x,y+b,-18.5) for x,b in [(-610,400),(610,400),(610,-400),(-610,-400)]],[(0,1,2,3)],m,False)
    ob.visible_diffuse=False;ob.visible_glossy=False;ob.visible_shadow=False
    move(ob,collection('90 · 奶油底纸 / Background'))

def assemble(name,n,title,first):
    small=n==0;closed=name=='sealed'
    w={0:216,1:164,3:324,5:532}[n]
    a.studio(w,84,add_scene=not first)
    s=a.scene;s.name=title
    s.cycles.use_adaptive_sampling=True;s.cycles.adaptive_threshold=.011;s.cycles.adaptive_min_samples=min(a.arg.samples,40)
    s.world.node_tree.nodes['Background'].inputs['Color'].default_value=a.srgb('fffdfa')
    sceneHeight=164 if small else 212
    sceneWidth=w+max(74,round(w*.24));y=42 if small else 20
    a.camera.location=a.point((w/2,y+5,850))
    a.camera.data.ortho_scale=a.U*sceneWidth
    s.render.resolution_x=sceneWidth*a.arg.scale;s.render.resolution_y=sceneHeight*a.arg.scale
    s.render.filepath='//SuiFu-'+name+'.png'
    s['SuiFu']='随附 • v0.9  /  Switch scene to change file count. F12 renders the camera.'
    studio=collection('00 · 摄影棚 / Studio')
    for ob in list(s.objects):move(ob,studio)
    for light in studio.objects:
        if light.name.startswith(('Long fill','Upper left')):
            light.data.color=a.srgb('fff8ef')[:3]
    part('10 · 里衬 / Lining',(0,0,-5.4),lambda:a.back(w))
    part('20 · 皮面 / Leather',(0,0,0),lambda:a.front(w,closed))
    if closed:part('25 · 袋盖 / Flap',(0,0,0),lambda:a.cover(w))
    else:
        step=97 if n==5 else 93
        x=(w-(n-1)*step-76)/2
        div=collection('30 · 隔层 / Dividers') if n!=1 else None
        for i in range(n-1 if n else 2):
            mid=x+i*step+38+step/2 if n else w*(i+1)/3
            part('Gusset '+str(i+1),(mid-6,14,-.5),a.divider,owner=div)
        for i,k in enumerate(('chat','pdf','sheet','image','word')[:n]):
            part(f'{40+i} · '+('消息','便携文档','表格','照片','文稿')[i]+' / '+k.title(),
                 (x+i*step,-43 if i==0 else -31,-1.7),lambda:a.card(k))
    hardware='stud' if closed else 'plus' if small else 'copy'
    scale=.86 if small else .90
    hardware_root=part('50 · 金属扣 / '+hardware.title(),(w-33-20*scale,54-20*scale,9.05 if closed else 8.25),
         lambda:a.button(hardware),scale)
    if n or closed:
        text='已复制' if small else '共 '+str(n)+' 项'
        part('60 · 件数 / Lettering',(49,55 if small else 54,6.76),lambda:label(text,50,16.0))
    # A nearby softbox gives the curved nickel a highlight without bleaching
    # the paper or spilling onto the leather.
    glint=bpy.data.lights.new('Silver • softbox','AREA')
    glint.shape='RECTANGLE';glint.size=a.U*68;glint.size_y=a.U*44
    glint.color=a.srgb('fff8ec')[:3];glint.energy=58;glint.cycles.max_bounces=0
    glint.diffuse_factor=0
    box=bpy.data.objects.new('Silver • softbox',glint)
    box.location=a.vec((w-45,16,86))
    box.rotation_euler=(a.vec((w-33,54,8))-box.location).to_track_quat('-Z','Y').to_euler()
    studio.objects.link(box)
    box.light_linking.receiver_collection=hardware_root.users_collection[0]
    background(w,y)
    outlines()
    return s

dest=a.out.resolve()
if dest==(a.root/'shortcut/art').resolve():dest=a.root/'build/artwork'
dest.mkdir(parents=True,exist_ok=True)
sets=[('three',3,'01 · 长图与两个附件'),('one',1,'02 · 仅长图'),('five',5,'03 · 长图与四个附件'),
      ('empty',0,'04 · 空袋'),('sealed',0,'05 · 已复制')]
chosen=[spec for spec in sets if spec[0] in a.arg.only] if '--only' in sys.argv else sets
if not chosen:raise ValueError('Use --only three one five empty sealed')
scenes=[(k,assemble(k,n,title,i==0)) for i,(k,n,title) in enumerate(chosen)]
bpy.context.window.scene=scenes[0][1]
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            v=area.spaces.active;v.shading.type='SOLID';v.shading.color_type='MATERIAL'
            v.shading.light='STUDIO';v.shading.show_cavity=True
            v.overlay.show_overlays=False
            v.region_3d.view_perspective='CAMERA'
            v.region_3d.view_camera_zoom=6
for obj in bpy.context.selected_objects:obj.select_set(False)
bpy.context.view_layer.objects.active=None
# Blender keeps a reference from the evaluated font mesh until the next
# dependency-graph update. All visible letters have already become geometry.
bpy.context.view_layer.update()
assert all(obj.type!='FONT' for obj in bpy.data.objects)
for f in list(bpy.data.fonts):
    if f.filepath and f.filepath!='<builtin>':bpy.data.fonts.remove(f,do_unlink=True)
assert not bpy.utils.blend_paths(packed=False),bpy.utils.blend_paths(packed=False)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(dest/'SuiFu-0.9-Pocket.blend'),compress=True,relative_remap=False)
for key,scene in ([] if a.arg.no_render else scenes):
    bpy.context.window.scene=scene
    scene.render.filepath=str(dest/('model-'+key+'.png'))
    bpy.ops.render.render(write_still=True)
