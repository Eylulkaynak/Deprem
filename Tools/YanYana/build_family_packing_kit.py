"""Editable models for the family packing table. Run paint_packing_fabric.py, then this in Blender."""
import math
import sys
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from paint_packing_fabric import ATLAS, NAMES, ROOT, SUPPLIES

TAU=math.tau
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
material=bpy.data.materials.new('YY_FamilyPackingPrint')
material.use_nodes=True
paint=material.node_tree.nodes.new('ShaderNodeTexImage')
paint.image=bpy.data.images.load(str(ATLAS));paint.image.pack()
shader=material.node_tree.nodes.get('Principled BSDF')
shader.inputs['Roughness'].default_value=.79
material.node_tree.links.new(paint.outputs['Color'],shader.inputs['Base Color'])

def rounded(w,d,r,n=8):
    r=min(r,w*.485,d*.485)
    result=[]
    for x,y,a in [(w/2-r,d/2-r,0),(-w/2+r,d/2-r,90),(-w/2+r,-d/2+r,180),(w/2-r,-d/2+r,270)]:
        for j in range(n+1):
            t=math.radians(a+90*j/n)
            result.append((x+r*math.cos(t),y+r*math.sin(t)))
    return result

class Part:
    def __init__(self,name):
        self.name=name; self.verts=[]; self.faces=[]; self.uv=[]; self.shade=[]

    def point(self,p,tile,u=.5,v=.5):
        i=NAMES.index(tile)
        self.verts.append(tuple(p))
        self.uv.append(((i%8+.014+.972*u)/8,(i//8+.014+.972*v)/8))
        return len(self.verts)-1

    def face(self,vertices,smooth=True):
        self.faces.append(vertices);self.shade.append(smooth)

    def join(self,a,b):
        for j in range(len(a)-1):self.face((a[j],a[j+1],b[j+1],b[j]))

    def plate(self,c,w,d,h,r,wall,top=None,bevel=None):
        x,y,z=c; top=top or wall;b=min(h*.23,w*.09,d*.09) if bevel is None else bevel
        previous=None
        for inset,height in [(b,z),(b*.26,z+b*.28),(0,z+b),(0,z+h-b),(b*.26,z+h-b*.28),(b,z+h)]:
            outline=rounded(w-inset*2,d-inset*2,max(.0002,r-inset))
            row=[self.point((x+a,y+bb,height),wall,j/len(outline),(height-z)/h) for j,(a,bb) in enumerate(outline+[outline[0]])]
            if previous:self.join(previous,row)
            previous=row
        self.face(tuple(self.point((x+a,y+bb,z+h),top,a/w+.5,bb/d+.5) for a,bb in outline),False)
        self.face(tuple(self.point((x+a,y+bb,z),wall) for a,bb in reversed(rounded(w-2*b,d-2*b,max(.0002,r-b)))),False)

    def ellipsoid(self,c,rad,tile,tilt=0):
        x,y,z=c;rx,ry,rz=rad;prev=None
        for i in range(13):
            t=math.pi*i/12;row=[]
            for j in range(25):
                a=TAU*j/24;xx=rx*math.sin(t)*math.cos(a);yy=ry*math.sin(t)*math.sin(a)
                row.append(self.point((x+xx*math.cos(tilt)-yy*math.sin(tilt),y+yy*math.cos(tilt)+xx*math.sin(tilt),z+rz*math.cos(t)),tile,j/24,1-i/12))
            if prev:self.join(prev,row)
            prev=row

    def tube(self,points,r,tile,sides=9):
        ps=[Vector(p) for p in points];prev=None
        for i,p in enumerate(ps):
            tangent=(ps[min(i+1,len(ps)-1)]-ps[max(i-1,0)]).normalized()
            normal=tangent.cross(Vector((0,0,1)) if abs(tangent.z)<.95 else Vector((0,1,0))).normalized()
            side=tangent.cross(normal).normalized()
            row=[self.point(p+r*(normal*math.cos(TAU*j/sides)+side*math.sin(TAU*j/sides)),tile,i/(len(ps)-1),j/sides) for j in range(sides+1)]
            if prev:self.join(prev,row)
            prev=row
        self.face(tuple(reversed(prev[:-1])),False)

    def cord(self,x,y,z,w,d,r,tile):
        self.tube([(x+w*math.cos(TAU*j/40),y+d*math.sin(TAU*j/40),z) for j in range(41)],r,tile)

    def case(self,levels):
        for lower,upper in zip(levels,levels[1:]):
            rows=[]
            for level,v in [(lower,0),(upper,1)]:
                w,d,r,h,_=level; outline=bag_edge(w,d,r,h)
                rows.append([self.point(point,lower[4],j/len(outline),v) for j,point in enumerate(outline+[outline[0]])])
            self.join(*rows)

    def barrel(self,rings,steps=32):
        # Long axis runs away from the player. Each band has an independent UV island.
        for (y0,r0,z0,t),(y1,r1,z1,_) in zip(rings,rings[1:]):
            rows=[]
            for y,r,z,v in [(y0,r0,z0,0),(y1,r1,z1,1)]:
                rows.append([self.point((r*math.sin(TAU*(j/steps-.5)),y,z+r*math.cos(TAU*(j/steps-.5))),t,j/steps,v) for j in range(steps+1)])
            self.join(*rows)
        for y,r,z,t in [rings[0],rings[-1]]:
            self.face(tuple(self.point((r*math.sin(TAU*j/steps),y,z+r*math.cos(TAU*j/steps)),t,.5+.48*math.sin(TAU*j/steps),.5+.48*math.cos(TAU*j/steps)) for j in range(steps)),False)

    def decal(self,c,w,d,t):
        x,y,z=c;self.face(tuple(self.point((x+a*w,y+b*d,z),t,a+.5,b+.5) for a,b in [(-.5,-.5),(.5,-.5),(.5,.5),(-.5,.5)]),False)

    def finish(self,slot):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.verts,[],self.faces);mesh.materials.append(material)
        layer=mesh.uv_layers.new(name='Packing print')
        for p,s in zip(mesh.polygons,self.shade):
            p.use_smooth=s
            for i in p.loop_indices:layer.data[i].uv=self.uv[mesh.loops[i].vertex_index]
        bm=bmesh.new();bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000003)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh);bm.free();mesh.update()
        obj=bpy.data.objects.new(self.name,mesh);bpy.context.collection.objects.link(obj)
        obj.location=(slot%4*.9,slot//4*1.05,0)

def rim(p,w,d,r,h,thick,tile):
    pts=[(x,y,h) for x,y in rounded(w,d,r)];p.tube(pts+[pts[0]],thick,tile)

def bag_edge(w,d,r,h):
    points=[]
    for x,y in rounded(w,d,r,20):
        u=x/(w*.5);v=y/(d*.5)
        swell=math.exp(-((h-.001)/.052)**2)
        x+=(1-u*u*.21)*u**5*.012*swell*math.cos(v*3.2)
        y+=(1-v*v*.18)*v**5*.012*swell*math.cos(u*3.7)
        sag=max(0,min(1,(h+.02)/.07))*.008*((1-u*u)*v**4+.8*(1-v*v)*u**4)
        points.append((x,y,h-sag))
    return points

def front_pocket(p):
    def surface(u,v):
        x=u*(.167-.013*(2*v-1)**2)
        y=-.342-.030*(1-u*u)-.025*(1-v)+.014*u*u
        z=-.046+.100*v-.008*u*u*(1-v)
        return x,y,z
    rows=[]
    for j in range(9):
        v=j/8;rows.append([p.point(surface(i/10-1,v),'canvas',i/20,v) for i in range(21)])
    for a,b in zip(rows,rows[1:]):p.join(a,b)
    perimeter=[surface(-1,j/8) for j in range(8,-1,-1)]+[surface(i/10-1,0) for i in range(1,21)]+[surface(1,j/8) for j in range(1,9)]
    p.tube(perimeter,.004,'gusset')
    for j in range(18):
        a=-.92+j*.104;p.tube([surface(a,.105),surface(a+.052,.105)],.0008,'web',5)
    top=[surface(i/10-1,1) for i in range(21)]
    p.tube(top,.0045,'web')
    for u in (-1,1):
        p.tube([surface(u,.05),surface(u,.55),(u*.154,-.328,.047)],.003,'leather')
    # Project the tree badge directly to the bulging canvas, including its corners.
    rows=[]
    for j in range(5):
        row=[]
        for i in range(9):
            x,y,z=surface((i/8-.5)*.72,.20+j/4*.65)
            row.append(p.point((x,y-.0013,z),'patch',i/8,j/4))
        rows.append(row)
    for a,b in zip(rows,rows[1:]):p.join(a,b)

def handle(p,x,y,z,w,h):
    pts=[(x+w*.5*math.cos(math.pi*j/24),y-h*math.sin(math.pi*j/24),z+.010*math.sin(math.pi*j/24)) for j in range(25)]
    p.tube(pts,.009,'web',12)
    p.tube([(a,b,c+.006) for a,b,c in pts],.002,'cream',6)

def open_bag():
    p=Part('OpenBag')
    p.case([(.50,.61,.083,-.060,'leather'),(.558,.66,.075,-.044,'leather'),(.58,.68,.067,-.019,'gusset'),
            (.582,.685,.061,.022,'canvas'),(.567,.676,.05,.056,'canvas'),(.549,.657,.045,.071,'gusset'),
            (.514,.619,.026,.067,'gusset'),(.488,.585,.012,.018,'linen')])
    p.plate((0,0,-.05),.50,.61,.066,.036,'gusset','linen')
    p.plate((0,0,.011),.475,.57,.007,.006,'linen','lining',.001)
    for w,d,r,h,radius,t in [(.547,.653,.045,.071,.0045,'gusset'),(.571,.677,.055,.047,.0025,'brass'),(.58,.685,.063,-.023,.003,'leather')]:
        edge=bag_edge(w,d,r,h);p.tube(edge+[edge[0]],radius,t)
    front_pocket(p)
    # The opened front pocket stays outside the playable lining.
    p.plate((.285,.006,-.043),.104,.435,.061,.041,'leather','canvas')
    p.plate((.294,.012,.017),.080,.180,.005,.025,'gusset','canvas')
    p.decal((.295,.012,.023),.060,.080,'patch')
    for x in (-.115,.115):
        p.plate((x,.325,.008),.039,.059,.012,.009,'leather','web')
    handle(p,0,.337,.012,.23,-.045)
    p.plate((0,-.327,.048),.095,.036,.011,.009,'web','strap')
    p.finish(0)

def closed_bag():
    p=Part('ClosedBag')
    p.plate((0,0,0),.44,.61,.074,.09,'leather','leather')
    p.plate((0,0,.032),.465,.638,.149,.102,'gusset','canvas')
    p.plate((0,0,.101),.467,.648,.125,.078,'canvas','canvas')
    rim(p,.454,.631,.087,.16,.0038,'brass')
    p.plate((0,-.074,.212),.306,.229,.04,.048,'gusset','canvas')
    p.plate((0,-.009,.248),.285,.019,.009,.006,'brass','zip')
    p.plate((0,-.097,.251),.107,.074,.004,.008,'web','patch')
    for x in (-.168,.168):p.plate((x,.056,.221),.023,.355,.009,.004,'web','strap')
    # This U follows the seven existing, interactive zipper stops on the table.
    track=[(.205,.16),(.205,-.06),(.18,-.22),(0,-.28),(-.18,-.22),(-.205,-.06),(-.205,.16)]
    p.tube([(x,y,.227) for x,y in track],.0045,'ink')
    p.tube([(x,y,.232) for x,y in track],.0021,'brass')
    handle(p,0,.304,.056,.19,-.069)
    p.finish(1)

def water(opened=False):
    p=Part('WaterOpen' if opened else 'Water')
    rings=[(-.124,.027),(-.119,.039),(-.11,.041),(-.107,.038),(-.097,.041),(-.081,.040),(-.076,.038),
           (-.064,.039),(-.058,.038),(-.055,.039),(.021,.039),(.027,.039),(.038,.037),(.048,.039),(.060,.037),(.071,.032),(.084,.019),(.091,.016),(.102,.018),(.103,.021),(.122,.021),(.125,.017)]
    bands=[(y,r,.042,'watermark' if i==9 else 'navy' if i>=18 else 'cream' if i==17 else 'water' if i<15 else 'glass') for i,(y,r) in enumerate(rings)]
    if opened:
        p.barrel(bands[:18]+[(.104,.017,.042,'glass'),(.1045,.013,.042,'ink')])
        p.finish(13);return
    p.barrel(bands)
    for j in range(12):
        a=TAU*j/12;x=.021*math.sin(a);z=.042+.021*math.cos(a)
        p.tube([(x,.104,z),(x,.120,z)],.00085,'navy',5)
    p.finish(2)

def radio():
    p=Part('Radio')
    p.plate((0,-.004,0),.243,.140,.048,.023,'leather','navy')
    p.plate((0,-.004,.031),.236,.134,.027,.019,'navy','cream')
    p.plate((-.041,-.017,.057),.123,.070,.004,.012,'gusset','grille')
    p.plate((0,.039,.057),.204,.019,.004,.004,'brass','tuner')
    p.ellipsoid((.075,-.013,.059),(.024,.024,.008),'web')
    p.tube([(.075,-.013,.067),(.087,-.002,.065)],.0019,'ink')
    p.tube([(-.074,.062,.027),(-.071,.083,.029),(-.058,.088,.030),(.060,.088,.030),(.073,.083,.029),(.074,.062,.027)],.0042,'leather')
    p.tube([(-.1,.06,.038),(-.115,.085,.043)],.0026,'silver')
    p.finish(3)

def torch():
    p=Part('Flashlight')
    p.barrel([(y,r,.034,t) for y,r,t in [(-.084,.022,'leather'),(-.078,.025,'canvas'),(-.070,.024,'gusset'),(-.063,.022,'canvas'),(.02,.023,'gusset'),(.031,.025,'amber'),(.040,.031,'amber'),(.048,.039,'amber'),(.065,.039,'gusset'),(.071,.033,'cream'),(.072,.029,'glass')]])
    for y in [-.053,-.043,-.033,-.023]:p.barrel([(y,.023,.034,'gusset'),(y+.002,.023,.034,'gusset')],24)
    p.plate((0,.012,.055),.021,.025,.005,.005,'ink','coral')
    p.cord(0,-.089,.020,.015,.015,.0024,'web');p.finish(4)

def aid():
    p=Part('FirstAid')
    p.plate((0,0,0),.167,.111,.041,.023,'leather','coral')
    rim(p,.164,.109,.022,.022,.002,'brass')
    p.plate((0,-.001,.030),.160,.105,.018,.019,'coral','medicine')
    p.tube([(-.039,.05,.022),(-.035,.071,.024),(-.026,.077,.025),(.026,.077,.025),(.035,.071,.024),(.039,.05,.022)],.005,'web')
    p.finish(5)

def blanket():
    p=Part('Blanket')
    for i in range(3):
        p.plate(((-1)**i*.0017,(-1)**i*.002,.011*i),.164-i*.003,.131-i*.002,.018,.016,'navy' if i==0 else 'sage','blanket')
    p.plate((-.035,0,.038),.025,.130,.005,.005,'web','strap')
    p.plate((-.035,-.040,.043),.027,.023,.004,.004,'leather','brass')
    for j in range(13):p.tube([(-.070+j*.011,.061,.032),(-.068+j*.011,.074,.025)],.0019,'linen')
    p.finish(6)

def food(opened=False):
    p=Part('FoodOpen' if opened else 'Food')
    p.plate((-.011 if opened else 0,0,0),.13 if opened else .151,.075,.040,.015,'wrapper','wrapper',.009)
    for x in ((-.076,) if opened else (-.076,.076)):
        p.plate((x,0,.003),.010,.074,.010,.002,'web','web')
        for j in range(8):p.tube([(x-.003,-.030+j*.008,.013),(x+.003,-.030+j*.008,.013)],.0008,'leather',5)
    if opened:
        p.plate((.057,0,.003),.018,.067,.014,.003,'ink')
        p.plate((.064,-.005,.009),.036,.047,.011,.006,'web','amber')
        for y in (-.014,.002):p.ellipsoid((.07,y,.020),(.0024,.0024,.0009),'leather')
        edge=[(.041,-.035,.024),(.053,-.023,.042),(.042,-.012,.030),(.062,-.003,.048),(.044,.009,.034),(.056,.021,.043),(.041,.033,.025)]
        back=[(.032,y,.024) for x,y,z in edge]
        p.join([p.point(v,'wrapper') for v in back],[p.point(v,'linen') for v in edge])
    p.finish(14 if opened else 7)

def card():
    p=Part('FamilyCard')
    # The family photograph sits in the window of a folded canvas card case.
    p.plate((0,0,0),.084,.058,.019,.008,'gusset','canvas')
    p.plate((0,0,.016),.081,.056,.007,.005,'linen','linen')
    p.plate((0,-.0005,.022),.084,.059,.012,.006,'canvas','canvas')
    p.plate((0,0,.034),.075,.049,.003,.003,'leather','idcard')
    p.plate((-.038,-.010,.031),.005,.015,.005,.002,'web')
    p.finish(8)

def whistle():
    p=Part('Whistle')
    p.ellipsoid((-.009,.006,.016),(.026,.026,.016),'amber')
    p.plate((-.009,-.019,.006),.030,.042,.020,.008,'amber','amber')
    p.plate((-.009,-.006,.029),.021,.014,.0018,.002,'ink')
    p.plate((-.009,-.037,.012),.026,.005,.006,.001,'leather')
    p.cord(.018,.021,.014,.009,.007,.002,'brass')
    p.tube([(.025,.025,.013),(.037,.028,.010),(.044,.018,.006),(.043,-.003,.006),(.036,-.017,.007),(.031,-.014,.008),(.030,.009,.009),(.025,.023,.013)],.002,'canvas')
    p.finish(9)

def fox():
    p=Part('ComfortFox')
    p.ellipsoid((.018,-.038,.022),(.017,.039,.014),'fox',-.45)
    p.ellipsoid((.031,-.065,.023),(.010,.013,.011),'cream',-.45)
    p.ellipsoid((0,-.018,.024),(.028,.039,.022),'wool')
    for x in (-.019,.019):p.ellipsoid((x,-.052,.018),(.011,.017,.011),'leather')
    for x in (-.030,.030):p.ellipsoid((x,-.007,.024),(.009,.020,.009),'fox',.40 if x<0 else -.40)
    p.ellipsoid((0,.026,.039),(.035,.030,.025),'fox')
    for side in (-1,1):
        x=side*.025
        vertices=[(x-side*.015,.042,.038),(x+side*.008,.041,.039),(x+side*.010,.068,.059),(x,.047,.058)]
        idx=[p.point(v,'fox') for v in vertices]
        for f in [(0,1,2),(0,2,3),(1,3,2),(0,3,1)]:p.face(tuple(idx[i] for i in f),False)
        p.face(tuple(p.point(v,'leather') for v in [(x-side*.005,.045,.052),(x+side*.006,.061,.0585),(x,.048,.0585)]),False)
        p.ellipsoid((side*.012,.017,.058),(.015,.011,.0065),'cream',side*.38)
        p.ellipsoid((side*.016,.028,.061),(.0037,.0036,.0030),'ink')
    p.ellipsoid((0,.013,.065),(.005,.004,.0034),'ink')
    p.ellipsoid((0,.002,.039),(.026,.007,.008),'canvas')
    p.finish(10)

def mat_and_pull():
    p=Part('SortingCloth')
    p.plate((0,0,0),.856,.824,.009,.034,'leather','linen')
    for x in (-.412,.412):p.tube([(x,-.379,.0095),(x,.379,.0095)],.0019,'web')
    for y in (-.398,.398):p.tube([(-.39,y,.0095),(.39,y,.0095)],.0019,'web')
    p.finish(11)
    p=Part('ClosePull');p.cord(0,.027,.011,.017,.019,.004,'brass')
    p.plate((0,-.012,.004),.051,.062,.010,.009,'leather','strap')
    p.decal((0,-.013,.0145),.029,.030,'patch');p.finish(12)

def build_packing_kit():
    for construct in [open_bag,closed_bag,water,radio,torch,aid,blanket,food,card,whistle,fox,mat_and_pull]:
        construct()
    water(True);food(True)
    for i,key in enumerate(SUPPLIES):
        stamp=Part('Stamp'+key);stamp.decal((0,0,0),.17,.17,'Stamp'+key);stamp.finish(15+i)
    for free in (True,False):
        mark=Part('FreeCells' if free else 'BusyCells');colour='canvas' if free else 'coral'
        for x in (-1,1):
            for y in (-1,1):
                mark.plate((x*.36,y*.477,0),.257,.039,.0016,.008,colour)
                mark.plate((x*.477,y*.36,0),.039,.257,.0016,.008,colour)
        if free:
            mark.tube([(-.12,-.36,.002),(-.047,-.425,.002),(.10,-.29,.002)],.016,colour)
        else:
            mark.tube([(-.11,-.43,.002),(.09,-.27,.002)],.016,colour)
            mark.tube([(-.11,-.27,.002),(.09,-.43,.002)],.016,colour)
        mark.finish(24 if free else 25)
    source=ROOT/'ArtDirection/YanYana/Props/FamilyPackingKit.blend'
    target=ROOT/'Assets/YanYana/Art/Models/FamilyPackingKit.fbx'
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    temporary=target.with_name('.FamilyPackingKit.export.fbx')
    bpy.ops.export_scene.fbx(filepath=str(temporary),object_types={'MESH'},bake_anim=False,
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,path_mode='AUTO')
    temporary.replace(target)

    bag=bpy.data.objects['ClosedBag']
    render_icon({bag},bag.location+Vector((0,.015,.108)),(.48,-.48,1.55),.78,'FamilyPackingIcon.png')


def render_icon(objects,aim,view,extent,filename):
    scene=bpy.context.scene
    for prop in scene.objects:
        prop.hide_render=prop not in objects
    camera_data=bpy.data.cameras.new('Packing icon')
    camera=bpy.data.objects.new('Packing icon',camera_data)
    scene.collection.objects.link(camera)
    camera.location=aim+Vector(view)
    camera.rotation_euler=(aim-camera.location).to_track_quat('-Z','Y').to_euler()
    camera_data.type='ORTHO';camera_data.ortho_scale=extent;scene.camera=camera
    scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.use_denoising=True
    world=bpy.data.worlds.new('Packing icon daylight');scene.world=world;world.use_nodes=True
    world.node_tree.nodes.get('Background').inputs[0].default_value=(.80,.87,.93,1)
    world.node_tree.nodes.get('Background').inputs[1].default_value=.85
    lamp=bpy.data.lights.new('Softbox','AREA');lamp.energy=70;lamp.shape='DISK';lamp.size=1.2
    light=bpy.data.objects.new('Softbox',lamp);scene.collection.objects.link(light)
    light.location=aim+Vector((-.55,-.6,1.65));light.rotation_euler=(aim-light.location).to_track_quat('-Z','Y').to_euler()
    scene.render.film_transparent=True;scene.render.resolution_x=scene.render.resolution_y=192
    scene.render.resolution_percentage=100;scene.render.image_settings.color_mode='RGBA'
    scene.view_settings.view_transform='Standard'
    scene.render.filepath=str(ROOT/'Assets/YanYana/Art/Textures'/filename)
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    build_packing_kit()
