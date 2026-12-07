"""Editable, metre-scaled preparation props. No gameplay objects or colliders are exported."""
import bpy, math, pathlib, importlib.util
from mathutils import Vector
spec=importlib.util.spec_from_file_location('art',pathlib.Path(__file__).with_name('build_original_art.py'))
a=importlib.util.module_from_spec(spec);spec.loader.exec_module(a)

# Unity-facing coordinates; the FBX handedness conversion mirrors X.
def p(v): return (-v[0],-v[2],v[1])
def box(n,v,s,m,b=.02): return a.box(n,p(v),(s[0],s[2],s[1]),m,b)
def line(n,vs,r,m): return a.curve(n,[p(v) for v in vs],r,m)
def tube(n,start,end,r,m,endr=None): return a.tube(n,p(start),p(end),r,m,radius_end=endr,vertices=48)
def ball(n,v,s,m): return a.sphere(n,p(v),(s[0],s[2],s[1]),m,segments=32,rings=20)
def rr(w,d,r,y=0):
    result=[]
    for cx,cz,start in [(w/2-r,d/2-r,0),(-w/2+r,d/2-r,90),(-w/2+r,-d/2+r,180),(w/2-r,-d/2+r,270)]:
        for i in range(9):
            t=math.radians(start+i*90/8)
            result.append((cx+r*math.cos(t),y,cz+r*math.sin(t)))
    return result
def shell(n,rings,m,close=False):
    verts=[p(v) for ring in rings for v in ring]; count=len(rings[0]); faces=[]
    for row in range(len(rings)-1):
        for i in range(count):
            j=(i+1)%count; k=row*count
            faces.append((k+i,k+j,k+j+count,k+i+count))
    if close:
        faces.append(tuple(reversed(range(count))));faces.append(tuple(range((len(rings)-1)*count,len(rings)*count)))
    mesh=bpy.data.meshes.new(n);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(n,mesh);bpy.context.collection.objects.link(obj);a.finish(obj,n,m)
    bpy.context.view_layer.objects.active=obj;obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT');obj.select_set(False)
    return obj
def loop(n,w,d,r,y,thick,m):
    points=rr(w,d,r,y);return line(n,points+[points[0]],thick,m)
def stitches(w,d,r,y):
    points=rr(w,d,r,y)
    for i,v in enumerate(points):
        nxt=points[(i+1)%len(points)]
        for t in (.15,.55):
            q=tuple(v[k]+(nxt[k]-v[k])*t for k in range(3));end=tuple(v[k]+(nxt[k]-v[k])*(t+.18) for k in range(3))
            tube('Stitch',q,end,.00065,'sand')
def export(name):
    # One renderer per authored part; small details do not each create a draw call.
    bpy.ops.object.select_all(action='DESELECT')
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in objects:
        bpy.context.view_layer.objects.active=o;o.select_set(True)
        for modifier in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=modifier.name)
        o.select_set(False)
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join()
    bpy.context.object.name='Crafted'+name
    a.export('Crafted'+name,'Props')
    print('CRAFTED '+name,flush=True)

# Soft clamshell backpack around the existing 5 by 6 packing grid.
a.reset()
shell('FabricGusset',[rr(.55,.65,.065,-.060),rr(.59,.70,.073,.005),rr(.585,.70,.065,.047),rr(.558,.676,.047,.075),rr(.502,.602,.014,.071),rr(.492,.592,.012,.012)],'teal')
box('PaddedBottom',(0,-.030,0),(.559,.058,.660),'tealDark',.027)
box('Lining',(0,.002,0),(.505,.024,.605),'cream',.011)
for x in (-.1425,-.0475,.0475,.1425):line('LiningSeam',[(x,.0165,-.285),(x,.0165,.285)],.0012,'sand')
for z in (-.190,-.095,0,.095,.190):line('LiningSeam',[(-.2375,.0165,z),(.2375,.0165,z)],.0012,'sand')
loop('PaddedRim',.552,.672,.045,.076,.006,'tealDark')
loop('ZipperTape',.571,.690,.053,.063,.0036,'navy')
stitches(.572,.691,.054,.044)
# Folded fabric cover has a curved silhouette and an attached pocket, not a rigid side board.
shell('FoldedLid',[[(x+.33,y,z) for x,y,z in rr(.12,.61,.048,.005)],[(x+.335,y,z) for x,y,z in rr(.15,.615,.05,.030)],[(x+.32,y,z) for x,y,z in rr(.10,.60,.045,.055)]],'teal',True)
for side in (-1,1):
    x=side*.125
    # Flat webbing follows an arched strip with rounded width edges.
    points=[(x,-.026,-.24),(x,-.048,-.37),(x+.015,-.052,-.48),(x+.055,-.052,-.50),(x+.068,-.048,-.40),(x+.066,-.026,-.25)]
    ribbon=[]
    for width in (-.017,.017):ribbon.append([(q[0]+width,q[1],q[2]) for q in points])
    vertices=[p(q) for strip in ribbon for q in strip];faces=[(i,i+1,i+7,i+6) for i in range(5)]
    mesh=bpy.data.meshes.new('WovenStrap');mesh.from_pydata(vertices,[],faces);mesh.update();o=bpy.data.objects.new('WovenStrap',mesh);bpy.context.collection.objects.link(o);a.finish(o,'WovenStrap','tealDark')
    mod=o.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.005
    line('StrapSeam',[(q[0]-.012,q[1]+.003,q[2]) for q in points],.0009,'teal')
line('SoftCarryLoop',[(-.072,.025,.328),(-.070,.026,.385),(0,.028,.405),(.070,.026,.385),(.072,.025,.328)],.009,'tealDark')
box('WovenBrandTab',(0,.078,.329),(.063,.003,.018),'cream',.002)
export('PackingBag')

# The tuning surface keeps its existing real knob and moving frequency needle.
a.reset()
shell('RadioHousing',[rr(.36,.235,.030,-.066),rr(.385,.245,.034,-.040),rr(.383,.244,.034,.013),rr(.364,.231,.025,.024)],'coral',True)
box('FrontFascia',(0,.026,0),(.354,.006,.220),'cream',.022)
box('SpeakerInset',(-.076,.032,-.025),(.181,.006,.157),'navy',.018)
for ix in range(15):
    for iz in range(12):
        x=-.153+ix*.011;z=-.089+iz*.0115
        if abs(x+.076)>.072 and abs(z+.025)>.058:continue
        a.sphere('GrillePerforation',p((x,.037,z)),(.0017,.0017,.0007),'black',segments=10,rings=6)
box('DialRecess',(.094,.032,-.016),(.100,.006,.115),'tealDark',.018)
box('FrequencyWindow',(0,.033,.090),(.314,.006,.041),'navy',.007)
for i in range(21):box('FineFrequencyTick',(-.140+i*.014,.038,.090),(.0009,.001,.022 if i%5==0 else .010),'cream',.0003)
line('CarryHandle',[(-.103,-.008,.116),(-.103,-.008,.171),(-.081,-.008,.185),(.081,-.008,.185),(.103,-.008,.171),(.103,-.008,.116)],.007,'navy')
tube('AerialFoot',(-.155,.003,.111),(-.171,.006,.146),.008,'navy')
tube('AerialLower',(-.171,.006,.140),(-.197,.016,.288),.0038,'metal')
tube('AerialUpper',(-.197,.016,.288),(-.219,.023,.414),.0025,'metal')
ball('AerialCap',(-.219,.023,.414),(.0036,.0036,.0036),'metal')
export('RadioBody')
# Retract the aerial in the packed view while keeping the same housing and controls.
mesh=bpy.context.object.data
metal_vertices={index for face in mesh.polygons if mesh.materials[face.material_index].name.startswith('YY_metal') for index in face.vertices}
for index in metal_vertices:
    v=mesh.vertices[index];z=-v.co.y
    if z>.14:v.co.y=-(.14+(z-.14)*.22)
export('RadioPackedBody')
a.reset()
tube('DialBase',(0,-.014,0),(0,-.007,0),.047,'tealDark')
tube('Dial',(0,-.007,0),(0,.012,0),.040,'cream')
for i in range(48):
    t=i*math.tau/48
    tube('Knurl',(.040*math.cos(t),-.004,.040*math.sin(t)),(.040*math.cos(t),.006,.040*math.sin(t)),.00065,'sand')
box('DialIndex',(0,.013,.025),(.003,.002,.018),'coral',.0008)
export('RadioDial')

# Battery access is a real open channel; the cap is a separate draggable model.
a.reset()
shell('LowerGrip',[rr(.138,.292,.045,-.036),rr(.145,.290,.040,-.015),rr(.143,.289,.033,.006),rr(.119,.255,.016,.006),rr(.116,.252,.014,-.019)],'tealDark')
box('BatteryChannelFloor',(0,-.023,-.015),(.118,.012,.256),'navy',.005)
for x in (-.066,.066):
    box('GripShoulder',(x,.026,-.016),(.021,.052,.247),'teal',.010)
    for z in (-.10,-.08,-.06,-.04,-.02,0,.02,.04,.06):
        box('RubberGripRib',(x+math.copysign(.009,x),.004,z),(.004,.038,.007),'navy',.002)
box('RoundedTail',(0,.012,-.139),(.137,.061,.041),'tealDark',.019)
box('RearRubberFoot',(0,-.039,-.104),(.108,.012,.044),'navy',.006)
line('WristLoop',[(-.035,-.013,-.153),(-.032,-.023,-.190),(.004,-.023,-.208),(.034,-.023,-.177),(.031,-.013,-.152)],.0025,'navy')
export('FlashlightGrip')
a.reset()
tube('LampNeck',(0,0,-.055),(0,0,-.021),.055,'tealDark')
tube('LampHead',(0,0,-.026),(0,0,.025),.067,'mustard',.075)
tube('LensBezel',(0,0,.022),(0,0,.047),.076,'navy')
tube('MetalReflector',(0,0,.047),(0,0,.049),.064,'metal')
tube('LensGlass',(0,0,.049),(0,0,.051),.056,'glass')
tube('Emitter',(0,0,.051),(0,0,.052),.017,'white')
for z in (-.010,.004):tube('HeadRing',(0,0,z),(0,0,z+.004),.071,'mustard')
export('FlashlightHead')
a.reset()
shell('BatteryLid',[rr(.129,.246,.024,-.009),rr(.133,.250,.027,0),rr(.124,.241,.024,.008)],'teal',True)
for z in (-.035,-.02,-.005):box('ThumbGrip',(0,.008,z),(.066,.0015,.0035),'tealDark',.0006)
box('BatteryLidCatch',(0,.002,-.125),(.034,.006,.009),'navy',.002)
export('FlashlightLid')
a.reset()
box('SwitchRubber',(0,0,0),(.038,.018,.062),'navy',.008)
box('SwitchButton',(0,.007,0),(.030,.014,.048),'coral',.006)
for z in (-.009,0,.009):box('SwitchRib',(0,.014,z),(.019,.0015,.002),'terracotta',.0005)
export('FlashlightSwitch')
a.reset()
tube('NegativeCap',(0,0,-.056),(0,0,-.051),.014,'metal')
tube('CellBody',(0,0,-.051),(0,0,.052),.014,'mustard')
tube('CellSleeve',(0,0,-.038),(0,0,.022),.0143,'navy')
tube('PositiveShoulder',(0,0,.049),(0,0,.055),.014,'metal')
tube('PositiveTerminal',(0,0,.055),(0,0,.061),.006,'metal')
box('PlusHorizontal',(0,.0146,.036),(.012,.0004,.002),'navy',.0001)
box('PlusVertical',(0,.0146,.036),(.002,.0004,.012),'navy',.0001)
box('BatteryBand',(0,.0148,-.010),(.016,.0004,.008),'cream',.0001)
export('Battery')

for back in (False, True):
    a.reset()
    shell('SoftBackpack',[rr(.39,.57,.10,.007),rr(.462,.66,.11,.032),rr(.48,.676,.105,.10),rr(.46,.651,.09,.181),rr(.432,.628,.078,.211),rr(.40,.588,.07,.218)],'teal',True)
    loop('GussetStitch',.469,.663,.101,.12,.0018,'tealDark')
    line('Handle',[(-.069,.077,.319),(-.063,.075,.377),(0,.075,.387),(.063,.075,.377),(.069,.077,.319)],.009,'tealDark')
    if back:
        for side in (-1,1):
            x=side*.14
            box('PaddedShoulderStrap',(x,.225,.027),(.058,.030,.43),'tealDark',.014)
            for edge in (-1,1):line('StrapEdge',[(x+edge*.022,.241,-.163),(x+edge*.022,.242,.10),(x+edge*.020,.236,.228)],.0012,'cream')
    else:
        box('FrontPocket',(0,.228,-.122),(.316,.052,.228),'coral',.024)
        line('PocketTopSeam',[(-.132,.257,-.028),(0,.258,-.017),(.132,.257,-.028)],.0018,'cream')
        box('WovenBadge',(0,.256,-.125),(.059,.002,.030),'cream',.003)
        path=[(-.205,.221,-.16),(-.205,.221,.06),(-.18,.221,.22),(0,.221,.28),(.18,.221,.22),(.205,.221,.06),(.205,.221,-.16)]
        line('ZipperTape',path,.005,'navy');line('ZipperCoil',[(x,y+.004,z) for x,y,z in path],.0021,'metal')
        for side in (-1,1):
            for i in range(24):box('FineZipTooth',(side*.205,.228,-.150+i*.009),(.009,.002,.003),'metal',.0008)
    export('BagBack' if back else 'BagFront')
a.reset()
box('ZipperSlider',(0,-.003,0),(.030,.012,.047),'metal',.004)
line('ZipperPull',[(-.010,.006,-.009),(-.011,.007,-.040),(0,.009,-.048),(.011,.007,-.040),(.010,.006,-.009)],.003,'navy')
export('BagZipper')
