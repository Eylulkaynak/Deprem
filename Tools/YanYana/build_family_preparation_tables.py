"""Build the inspection props and date labels, folding blanket, family map, and their UI icons."""
import math
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/YanYana/Art'


def labels():
    from PIL import Image, ImageDraw, ImageFont
    image = Image.new('RGB', (1024, 512), '#f5e7cb')
    draw = ImageDraw.Draw(image)
    font_path = ROOT / 'Assets/Fonts/StoryPlayful/Lexend-Bold.ttf'
    for index, (year, color) in enumerate([('2025', '#385d69'), ('2028', '#385d69'),
                                           ('2025', '#774836'), ('2028', '#774836')]):
        x, y = (index % 2)*512, (index//2)*256
        draw.rounded_rectangle((x+7,y+7,x+504,y+248), radius=22, outline=color, width=6)
        draw.text((x+256,y+71), 'TETT', font=ImageFont.truetype(str(font_path),48), fill=color, anchor='mm')
        draw.text((x+256,y+159), '09/'+year, font=ImageFont.truetype(str(font_path),98), fill='#1b3540', anchor='mm')
    image.save(ART / 'Textures/FamilySupplyDates.png')


if '--labels' in sys.argv:
    labels()
    sys.exit(0)

import bpy
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_family_packing_kit import Part, TAU, render_icon


def shape(p, points, z, tile):
    # A thin closed print is visible on either side after a fold or an FBX winding conversion.
    top=[p.point((x,y,z),tile) for x,y in points]
    bottom=[p.point((x,y,z-.00035),tile) for x,y in points]
    p.face(tuple(top),False);p.face(tuple(reversed(bottom)),False)
    p.join(bottom+bottom[:1],top+top[:1])


def strip(p, a, b, width, height, tile):
    dx,dy=b[0]-a[0],b[1]-a[1]
    size=math.hypot(dx,dy)
    nx,ny=-dy*width/(2*size),dx*width/(2*size)
    shape(p,[(a[0]-nx,a[1]-ny),(b[0]-nx,b[1]-ny),(b[0]+nx,b[1]+ny),(a[0]+nx,a[1]+ny)],height,tile)


def panels():
    for near in (False, True):
        for left in (True, False):
            name=('Near' if near else 'Far')+('Left' if left else 'Right')
            p=Part('Quilt'+name)
            # Each quarter meets its neighbours at the hinge. Outside hems and fringe wrap with the cloth.
            p.plate((0,0,-.004),.360,.320,.008,.005,'navy','blanket',.0018)
            corners=[(-.176,-.156),(.176,-.156),(.176,.156),(-.176,.156)]
            p.face(tuple(p.point((x,y,-.0044),'blanket',.5+x/.36,.5+y/.32) for x,y in reversed(corners)),False)
            sx,sy=(-1 if left else 1),(-1 if near else 1)
            for z in (.0045,-.0045):
                for dist,width,tile in [(.015,.019,'navy'),(.031,.005,'cream'),(.043,.006,'sage')]:
                    x=sx*(.18-dist); y=sy*(.16-dist)
                    strip(p,(x,-.16),(x,.16),width,z,tile)
                    strip(p,(-.18,y),(.18,y),width,z,tile)
                for j in range(13):
                    x=-.165+j*.026
                    strip(p,(x,sy*.145),(x+.012,sy*.145),.0025,z+math.copysign(.0003,z),'linen')
                # Small woven diamonds sit on both sides of the folded quarters.
                for x,y in [(-.078,-.060),(.06,.065)]:
                    points=[(x,y-.013),(x+.009,y),(x,y+.013),(x-.009,y)]
                    shape(p,points,z,'sage')
            for j in range(16):
                x=-.163+j*.021
                p.tube([(x,sy*.157,-.0002),(x+.001,sy*.168,-.001),(x-.002,sy*.176,-.003)],.0015,'linen',6)
            p.finish(0)
    for name,diamond,source in [('RoundPull',False,True),('RoundMate',False,False),
                                ('DiamondPull',True,True),('DiamondMate',True,False)]:
        p=Part(name)
        p.plate((0,0,0),.067,.066,.006,.014,'navy','coral' if source else 'spruce')
        if diamond: points=[(0,.019),(.020,0),(0,-.019),(-.020,0),(0,.019)]
        else: points=[(.017*math.cos(TAU*j/32),.017*math.sin(TAU*j/32)) for j in range(33)]
        p.tube([(x,y,.0072) for x,y in points],.0028,'cream',7)
        if source:
            for x in (-.017,-.006,.006,.017):
                p.tube([(x,-.031,.002),(x,-.039,.003)],.0015,'web',6)
        p.finish(0)
    # The short embroidered arrow is attached to the active target, so only one direction appears at a time.
    p=Part('FoldArrow')
    pts=[(-.062,-.006),(.015,-.006),(.005,-.018),(.014,-.025),(.041,0),(.014,.025),(.005,.018),(.015,.006),(-.062,.006)]
    shape(p,pts,.001,'navy')
    p.finish(0)


def inspection_mat():
    p=Part('InspectionMat')
    p.plate((0,0,-.009),.89,.94,.012,.046,'leather','linen')
    for sx in (-1,1):
        for j in range(27):
            y=-.425+j*.032
            strip(p,(sx*.429,y),(sx*.429,y+.016),.0026,.0038,'web')
    for sy in (-1,1):
        for j in range(26):
            x=-.402+j*.032
            strip(p,(x,sy*.449),(x+.016,sy*.449),.0026,.0038,'web')
    p.finish(0)
    p=Part('PackingPocket')
    p.plate((0,0,0),.330,.188,.009,.027,'leather','web')
    p.plate((0,.010,.009),.309,.152,.007,.018,'navy','gusset')
    rim=[(-.153,.061),(-.112,.050),(-.073,.036),(-.036,.028),(0,.025),(.036,.028),(.073,.036),(.112,.050),(.153,.061)]
    front=[(-.153,-.057),(-.135,-.082),(.135,-.082),(.153,-.057)]+list(reversed(rim))
    shape(p,front,.021,'canvas')
    p.tube([(x,y,.0212) for x,y in rim],.003,'web',8)
    for j in range(15):
        x=-.134+j*.018
        strip(p,(x,-.071),(x+.010,-.071),.0026,.0222,'cream')
    p.plate((.164,.022,.006),.028,.038,.006,.004,'leather','strap')
    p.tube([(-.021,-.014,.023),(-.021,-.001,.023),(-.014,.005,.023),(.014,.005,.023),(.021,-.001,.023),(.021,-.014,.023)],.0028,'cream')
    p.plate((0,-.025,.022),.062,.031,.002,.006,'cream','cream')
    strip(p,(-.017,-.025),(.017,-.025),.003,.025,'canvas')
    p.finish(0)


def closures():
    for name,opened in [('BottleSeal',False),('OpenBottleLip',True),('LooseBottleCap',False)]:
        p=Part(name)
        if name=='LooseBottleCap':
            profile=[(.027,0,'navy'),(.029,.002,'navy'),(.029,.019,'navy'),(.028,.021,'navy'),
                     (.023,.021,'cream'),(.022,.017,'silver'),(.021,.006,'navy'),(.001,.005,'ink')]
        elif opened:
            profile=[(.024,-.012,'glass'),(.025,-.006,'glass'),(.025,.004,'cream'),(.020,.005,'cream'),
                     (.018,.002,'gusset'),(.017,.0002,'ink'),(.001,.0002,'ink')]
        else:
            profile=[(.026,-.006,'glass'),(.028,-.004,'canvas'),(.028,.002,'canvas'),(.026,.003,'cream')]
        rows=[]
        for radius,height,tile in profile:
            rows.append([p.point((radius*math.cos(TAU*j/48),radius*math.sin(TAU*j/48),height),tile,.30,.50) for j in range(49)])
        for a,b in zip(rows,rows[1:]): p.join(a,b)
        if name=='LooseBottleCap' or opened: p.face(tuple(rows[-1][:-1]),False)
        if name=='LooseBottleCap':
            for j in range(20):
                x,y=.029*math.cos(TAU*j/20),.029*math.sin(TAU*j/20)
                p.tube([(x,y,.003),(x,y,.018)],.0008,'navy',5)
        elif not opened:
            for j in range(8):
                x,y=.0278*math.cos(TAU*j/8),.0278*math.sin(TAU*j/8)
                p.tube([(x,y,-.004),(x,y,.005)],.0013,'cream',6)
        p.finish(0)


def biscuits(opened):
    p=Part('OpenedBiscuit' if opened else 'SealedBiscuit')
    # The same wheat print as the packing kit wraps across a pillow-shaped foil sachet.
    ys=[-.0375,-.033,-.024,-.012,0,.012,.024,.033,.0375]
    ends=[.054,.063,.052,.068,.050,.061,.048,.060,.054] if opened else [.070]*len(ys)
    rows=[]
    for j,y in enumerate(ys):
        crown=math.sin(math.pi*j/(len(ys)-1))**.50
        rr=[]
        for i,x in enumerate([-.071,-.063,-.045,-.02,.013,.036,ends[j]]):
            u=(x+.077)/.154
            arch=.76 if i in (0,6) else 1
            z=.024+.0155*crown*arch
            if opened and i==6:z+=.003 if j%2 else -.003
            rr.append(p.point((x,y,z),'wrapper',u,(y+.0375)/.075))
        rows.append(rr)
    for lower,upper in zip(rows,rows[1:]):p.join(lower,upper)
    outline=[*rows[0],*[r[-1] for r in rows[1:]],*reversed(rows[-1][:-1]),*[r[0] for r in reversed(rows[1:-1])]]
    edge=[p.verts[i] for i in outline]
    back=[p.point((x*.985,y*.99,.002),'leather') for x,y,z in edge]
    p.join(outline+outline[:1],back+back[:1]);p.face(tuple(reversed(back)),False)
    # Pressed ends have real ridged folds and a saw-toothed cut.
    for side in ((-1,) if opened else (-1,1)):
        rim=[(side*(.081 if j%2 else .075),-.035+.070*j/14) for j in range(15)]
        crimp=[(side*.066,-.035),*rim,(side*.066,.035)]
        shape(p,crimp,.016,'web')
        for j in range(7):
            y=-.031+j*.009
            p.tube([(side*.068,y,.0165),(side*.076,y,.0165)],.0009,'leather',5)
    if opened:
        p.plate((.062,0,.009),.044,.054,.012,.006,'wool','amber')
        for x,y in [(.070,-.015),(.076,.003),(.068,.014)]:
            p.ellipsoid((x,y,.0215),(.002,.002,.0006),'leather')
        zig=[(ends[j],ys[j],p.verts[rows[j][-1]][2]) for j in range(len(ys))]
        p.tube(zig,.0017,'linen',6)
        flap=[(x-.016,y,z+.003+(.009 if j%2 else .003)) for j,(x,y,z) in enumerate(zig)]
        p.join([p.point(a,'linen') for a in zig],[p.point(a,'cream') for a in flap])
        p.tube(flap,.0011,'leather',6)
    p.finish(0)


def route_board():
    p=Part('FamilyRouteBoard')
    blocked={1,4,8}
    p.plate((.22,.33,-.007),.741,.962,.017,.043,'leather','linen')
    for i in range(12):
        x,y=(i%3)*.22,(i//3)*.22
        if i in blocked:
            p.plate((x,y,.009),.198,.198,.006,.022,'leather','strap')
            for d in (-.062,-.023,.016,.055):
                strip(p,(x+d-.012,y-.079),(x+d+.004,y-.061),.004,.017,'leather')
            # Low gables and a painted door leave the next street visible at a child's eye level.
            w,d,h=.105,.080,.040
            p.plate((x,y+.010,.016),w,d,h,.008,'cream','linen')
            for side in (-1,1):
                roof=[(x-.059,y+.01+side*.050,.054),(x+.059,y+.01+side*.050,.054),
                      (x+.059,y+.010,.081),(x-.059,y+.010,.081)]
                a=[p.point(v,'coral') for v in roof]
                b=[p.point((vx,vy,vz-.0025),'leather') for vx,vy,vz in roof]
                p.face(tuple(a),False);p.face(tuple(reversed(b)),False);p.join(a+a[:1],b+b[:1])
            for end in (-1,1):
                p.face(tuple(p.point((x+end*.058,y+yy,z),'leather') for yy,z in [(-.04,.054),(.060,.054),(.01,.081)]),False)
            p.plate((x-.025,y-.031,.019),.016,.002,.025,.001,'spruce')
            p.plate((x+.021,y-.031,.032),.021,.002,.013,.001,'navy')
            continue
        p.plate((x,y,.009),.201,.201,.005,.024,'sage','sage' if i==11 else 'cream')
        for dx,dy in [(0,1),(1,0)]:
            nx,ny=i%3+dx,i//3+dy
            if nx>=3 or ny>=4 or ny*3+nx in blocked: continue
            end=(x+dx*.22,y+dy*.22)
            strip(p,(x,y),end,.065,.017,'gusset')
            for tick in (.033,.089,.145):
                strip(p,(x+dx*tick,y+dy*tick),(x+dx*(tick+.023),y+dy*(tick+.023)),.0035,.018,'cream')
        # Neighbouring streets share the same ink at their junctions.
        p.plate((x,y,.016),.065,.065,.002,.017,'gusset','gusset')
    # A home printed at the start and a small olive tree beside the last landing.
    p.plate((-.047,-.052,.017),.056,.043,.022,.005,'cream','wrapper')
    shape(p,[(-.085,-.059),(-.046,-.029),(-.008,-.059)],.041,'wrapper')
    p.plate((.504,.719,.018),.056,.053,.008,.022,'spruce','sage')
    p.tube([(.505,.718,.02),(.505,.718,.070),(.512,.717,.087)],.007,'leather',10)
    for x,y,z,r in [(.489,.718,.086,.026),(.516,.728,.099,.030),(.529,.707,.081,.023)]:
        p.ellipsoid((x,y,z),(r,r*.82,r*.86),'spruce' if x<.5 else 'sage')
    for sx in (-1,1):
        for sy in (-1,1):
            a=(.44+sx*.061,.66+sy*.060); b=(.44+sx*.038,.66+sy*.037)
            strip(p,a,b,.006,.021,'cream')
            strip(p,b,(b[0]+sx*.015,b[1]),.005,.021,'cream')
            strip(p,b,(b[0],b[1]+sy*.015),.005,.021,'cream')
    p.finish(1)
    t=Part('FamilyPawn')
    t.plate((0,0,-.044),.103,.095,.018,.033,'leather','web')
    t.plate((0,0,-.027),.090,.080,.009,.029,'navy','canvas')
    for x,y,z,size in [(-.017,.006,-.003,1),(.016,-.009,-.010,.80)]:
        t.ellipsoid((x,y,z),(.013*size,.012*size,.021*size),'cream')
        t.ellipsoid((x,y,z+.022*size),(.013*size,.013*size,.013*size),'web')
    t.finish(2)
    step=Part('WalkHere')
    for x,y in [(-.010,-.004),(.010,.005)]:
        step.plate((x,y,.0008),.012,.019,.0018,.005,'cream','cream')
        step.plate((x,y-.014,.0008),.010,.006,.0018,.002,'cream','cream')
    step.finish(3)


panels()
inspection_mat()
closures()
biscuits(False)
biscuits(True)
route_board()
parts={o.name:o for o in bpy.context.scene.objects if o.type=='MESH'}
for obj in parts.values(): obj.location=(0,0,0)
for near in (True,False):
    for left in (True,False):
        parts['Quilt'+('Near' if near else 'Far')+('Left' if left else 'Right')].location=((-1 if left else 1)*.18,(-1 if near else 1)*.16,0)
parts['FamilyRouteBoard'].location=(1.15,0,0)
parts['FamilyPawn'].location=(1.15,0,.065)
parts['WalkHere'].location=(1.15,.22,.019)
parts['InspectionMat'].location=(-1.12,0,0)
parts['PackingPocket'].location=(-1.12,-.34,.005)
parts['SealedBiscuit'].location=(-.80,.48,0)
parts['OpenedBiscuit'].location=(-1.13,.48,0)
for j,name in enumerate(('RoundPull','RoundMate','DiamondPull','DiamondMate','FoldArrow')):
    parts[name].location=(j*.12-.23,-.52,.005)
source=ROOT/'ArtDirection/YanYana/Props/FamilyPreparationTables.blend'
bpy.ops.wm.save_as_mainfile(filepath=str(source))
target=ART/'Models/FamilyPreparationTables.fbx'
temp=target.with_name('.FamilyPreparationTables.export.fbx')
bpy.ops.export_scene.fbx(filepath=str(temp),object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',add_leaf_bones=False,path_mode='AUTO')
temp.replace(target)
render_icon({parts['FamilyPawn'],parts['FamilyRouteBoard']},Vector((1.37,.33,.025)),(.23,-.57,1.2),1.06,'FamilyRouteIcon.png')
render_icon({parts['SealedBiscuit']},parts['SealedBiscuit'].location+Vector((0,0,.020)),(.25,-.50,1.2),.182,'FamilyFoodIcon.png')
with bpy.data.libraries.load(str(source.with_name('FamilyPackingKit.blend'))) as (src,dest):
    dest.objects=['Water','Blanket']
for obj in dest.objects:
    bpy.context.scene.collection.objects.link(obj)
    obj.location=(0,0,0)
    aim,angle,extent={'Water':((0,0,.04),(.36,-.25,1),.29),
                      'Blanket':((0,0,.02),(.30,-.55,1),.205)}[obj.name]
    render_icon({obj},Vector(aim),angle,extent,'Family'+obj.name+'Icon.png')
