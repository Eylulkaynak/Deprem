"""Author the aid-desk props in metres. Run with Blender --background --factory-startup --python."""
from math import cos, sin, pi
from pathlib import Path
import struct
import sys
import zlib

import bpy


OUT = Path(__file__).resolve().parents[2] / "Assets/Story/Art/AidDesk"
OUT.mkdir(parents=True, exist_ok=True)
# One shared swatch texture, one mesh and one material per exported prop.
COLORS = {
    "ceramic": "73BEBC", "lagoon": "438F96", "deep": "315E6B", "foam": "D7EBDA",
    "ochre": "E1AB65", "linen": "FAE7BF", "coral": "D97756", "tomato": "BB584B",
    "leaf": "67947A", "metal": "B6C9C3", "brushed": "91A9AA", "cavity": "43595F",
    "denim": "64849D", "weft": "54718C", "wool": "85A6B0", "clay": "C78E69",
    "plum": "666486", "iris": "938BAD", "light": "EACD83", "enamel": "88B9A6",
    "rim": "5F978A", "wood": "C89663", "edge": "9E714E", "grain": "B48357",
    "canvas": "EDE1C7", "seam": "D6C8A8",
    "sea": "448983", "crest": "2F686D", "mint": "B9D8B9", "piping": "E9B466",
    "petal": "DB805B", "ivory": "F9E7BD",
    "navy_case": "263B50", "blue_case": "477E95", "apricot": "EAB64E",
    "wool_gold": "EFC36B", "wool_shadow": "BB8849",
}
SWATCHES = list(COLORS)


def write_palette():
    size = 128
    pixels = []
    for y in range(size):
        row = bytearray([0])
        for x in range(size):
            idx = ((size - 1 - y) // 16) * 8 + x // 16
            row.extend(bytes.fromhex(COLORS[SWATCHES[min(idx, len(SWATCHES) - 1)]]))
        pixels.append(row)
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    header = struct.pack(">2I5B", size, size, 8, 2, 0, 0, 0)
    (OUT / "DeskPaint.png").write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
        + chunk(b"IDAT", zlib.compress(b"".join(pixels))) + chunk(b"IEND", b""))


def pigment(key):
    mat = bpy.data.materials.get(key)
    if not mat:
        mat = bpy.data.materials.new(key)
        mat.diffuse_color = [int(COLORS[key][i:i+2], 16) / 255 for i in (0, 2, 4)] + [1]
    return mat


def finish(obj, name, color, smooth=True):
    obj.name = name
    obj.data.materials.clear()
    obj.data.materials.append(pigment(color))
    for face in obj.data.polygons:
        face.use_smooth = smooth
    return obj


def geometry(name, verts, faces, color, smooth=True):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, name, color, smooth)


def bevel(obj, width, segments=3):
    mod = obj.modifiers.new("Soft machined edges", "BEVEL")
    mod.width, mod.segments = width, segments
    mod.harden_normals = True
    weighted = obj.modifiers.new("Face normals", "WEIGHTED_NORMAL")
    weighted.keep_sharp = True
    return obj


def box(name, loc, sizes, color, radius):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.dimensions = sizes
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return bevel(finish(obj, name, color, False), radius, 4)


def lathe(name, rings, color, depth=1.0, count=40):
    verts = [(r * cos(i*2*pi/count), depth*r*sin(i*2*pi/count), z)
             for z, r in rings for i in range(count)]
    faces = [tuple(reversed(range(count)))]
    for row in range(len(rings)-1):
        for i in range(count):
            a, b = row*count+i, row*count+(i+1)%count
            faces.append((a,b,b+count,a+count))
    faces.append(tuple(range((len(rings)-1)*count, len(rings)*count)))
    obj = geometry(name, verts, faces, color)
    obj.data.polygons[0].use_smooth = obj.data.polygons[-1].use_smooth = False
    return obj


def stroke(name, points, width, color, loop=False):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions, curve.resolution_u = "3D", 7
    curve.bevel_depth, curve.bevel_resolution = width, 3
    curve.use_fill_caps = True
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points)-1)
    for point, xyz in zip(spline.bezier_points, points):
        point.co = xyz
        point.handle_left_type = point.handle_right_type = "AUTO"
    spline.use_cyclic_u = loop
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    curve.materials.append(pigment(color))
    return obj


def medallion(name, outline, radius, depth, height, color, side, center_x=0):
    """A printed emblem following an elliptical wall, triangulated toward its centre."""
    def project(x, z):
        x += center_x
        return (x, side*(depth*radius*(1-(x/radius)**2)**.5+.0018), height+z)
    mid = tuple(sum(p[i] for p in outline)/len(outline) for i in (0,1))
    verts = [project(*mid)] + [project(*p) for p in outline]
    faces = [(0,1+i,1+(i+1)%len(outline)) for i in range(len(outline))]
    if side == 1:
        faces = [tuple(reversed(f)) for f in faces]
    return geometry(name, verts, faces, color)


def oval(rx, ry, n=32):
    return [(rx*cos(i*2*pi/n),ry*sin(i*2*pi/n)) for i in range(n)]


def flask():
    lathe("Enamel flask", [(0,.115),(.013,.14),(.036,.153),(.23,.158),(.31,.154),
        (.355,.145),(.394,.121),(.426,.083),(.44,.066),(.475,.065)], "ceramic", .83)
    lathe("Protective foot", [(.008,.137),(.017,.148),(.045,.154),(.052,.151)], "lagoon", .83)
    lathe("Cup collar", [(.44,.068),(.45,.074),(.464,.074)], "ochre")
    lathe("Ribbed cup lid", [(.458,.071),(.466,.079),(.504,.081),(.517,.074),(.52,.064)], "deep")
    for i in range(20):
        a = i*2*pi/20
        stroke("Grip rib", [(.080*cos(a),.080*sin(a),.472),(.079*cos(a),.079*sin(a),.499)], .0021, "lagoon")
    stroke("Woven carry loop", [(.082,0,.474),(.14,.009,.531),(.204,.018,.502),
        (.219,.017,.424),(.175,.005,.359),(.141,0,.397),(.154,0,.431)], .012, "ochre")
    for side in (-1,1):
        medallion("Maker's lozenge", oval(.054,.065), .158,.83,.22,"foam",side)
        drop = [(0,-.039),(.016,-.034),(.025,-.019),(.024,-.005),(.013,.013),
                (.002,.042),(-.012,.021),(-.024,.001),(-.025,-.019),(-.017,-.032)]
        medallion("Water drop",drop,.161,.83,.22,"lagoon",side)


def food_tin():
    lathe("Steel body",[(0,.144),(.008,.161),(.024,.161),(.036,.155),(.26,.155),(.275,.161),(.284,.155)],"brushed")
    lathe("Printed paper",[(.033,.156),(.038,.158),(.246,.158),(.252,.156)],"linen")
    lathe("Tomato-red label band",[(.042,.1585),(.080,.1585)],"coral")
    lathe("Label top keyline",[(.230,.1584),(.239,.1584)],"ochre")
    for side in (-1,1):
        medallion("Tomato",oval(.065,.048),.159,1,.145,"tomato",side)
        leaves = [(-.037,0),(-.013,.005),(-.023,.024),(-.003,.011),(.005,.035),
                  (.010,.014),(.035,.023),(.017,.003),(.034,-.007),(.006,-.005),(-.016,-.014),(-.009,-.003)]
        medallion("Tomato calyx",list(reversed(leaves)),.161,1,.184,"leaf",side)
    lathe("Lid well",[(.264,.146),(.268,.150),(.273,.144),(.270,.130)],"metal")
    lathe("Rolled upper rim",[(.263,.157),(.268,.164),(.279,.164),(.284,.16),(.283,.151),(.278,.149)],"metal")
    stroke("Pressed lid groove",[(.116*cos(i*pi/6),.116*sin(i*pi/6),.273) for i in range(12)],.0028,"brushed",True)
    stroke("Easy-open pull ring",[(-.038,.003,.282),(-.044,-.036,.288),(-.032,-.068,.294),
        (.022,-.074,.294),(.041,-.048,.289),(.037,.007,.282),(0,.028,.278)],.009,"brushed",True)
    pin = lathe("Ring rivet",[(.274,.014),(.279,.016),(.284,.012)],"metal")
    pin.location.y = .024


TURNS = 2.45*2*pi
ROLL_PHASE = 1.1


def roll_band(name, start, end, offset, color):
    count=48
    verts=[]
    for x in (start,end):
        for i in range(count):
            a=TURNS+ROLL_PHASE-i*2*pi/count
            radius=.014+.116*(1-i*2*pi/count/TURNS)+.04+offset
            verts.append((x,radius*cos(a),.159+radius*.94*sin(a)))
    return geometry(name, verts, [(i+count,(i+1)%count+count,(i+1)%count,i) for i in range(count)],color)


def blanket():
    # Build an actual spiral of cloth. Both end faces show the cut edge of each turn.
    steps=128
    verts=[]
    for i in range(steps+1):
        a=i*TURNS/steps+ROLL_PHASE
        r=.014+.116*i/steps
        for x,thickness in ((-.292,0),(.292,0),(.292,.04),(-.292,.04)):
            verts.append((x,(r+thickness)*cos(a),.159+(r+thickness)*.94*sin(a)))
    faces=[]
    for i in range(steps):
        for k in range(4):
            a=i*4+k; b=i*4+(k+1)%4
            faces.append((a,b,b+4,a+4))
    faces.extend([(3,2,1,0),tuple(range(4*steps,4*steps+4))])
    roll=geometry("Rolled picnic wool",verts,faces,"denim")
    roll.data.materials.append(pigment("wool"))
    roll.data.materials.append(pigment("weft"))
    for i in range(steps):
        for k in (1,3):
            roll.data.polygons[i*4+k].material_index=1
        if i%19 in (5,6,7,12):
            roll.data.polygons[i*4+2].material_index=2
    # Bands conform to the cloth itself so the weave and hems follow the spiral.
    for x,w,key in [(-.26,.012,"linen"),(-.235,.005,"wool"),(-.173,.038,"clay"),
                    (.115,.016,"wool"),(.173,.038,"clay"),(.228,.008,"linen"),(.251,.012,"linen")]:
        shell=[]
        for i in range(steps+1):
            a=i*TURNS/steps+ROLL_PHASE
            r=.055+.116*i/steps
            shell.extend([(u,r*cos(a),.159+r*.94*sin(a)) for u in (x-w/2,x+w/2)])
        geometry("Woven stripe",shell,[(2*i+2,2*i+3,2*i+1,2*i) for i in range(steps)],key)
    for x in (-.173,.173):
        roll_band("Canvas keeper",x-.020,x+.020,.002,"clay")
        for dx in (-.015,.015):
            roll_band("Keeper stitching",x+dx-.0016,x+dx+.0016,.003,"linen")
    hem=[]
    a=TURNS+ROLL_PHASE
    for x in (-.292,.292):
        hem.extend([(x,.16*cos(a),.159+.16*.94*sin(a)),(x,-.155,.038),(x,-.187,.021),(x,-.230,.018)])
    flap=geometry("Turned-down blanket hem",hem,[(0,1,5,4),(1,2,6,5),(2,3,7,6)],"denim")
    thickness=flap.modifiers.new("Wool thickness","SOLIDIFY")
    thickness.thickness=.013
    bevel(flap,.003)
    for i in range(20):
        x=-.276+i*.029
        stroke("Bound fringe",[(x,-.226,.018),(x+.003,-.241,.014),(x+.006,-.251,.008)],.0036,"linen")


def top_mark(name, points, z, color):
    # Triangulate a concave maker's mark with Blender's polygon tessellator on export.
    return geometry(name,[(x,y,z) for x,y in points],[tuple(range(len(points)))],color,False)


def charger():
    box("Rubber bumper",(0,0,.060),(.332,.452,.12),"navy_case",.049)
    box("Soft enamel case",(0,0,.077),(.318,.437,.104),"blue_case",.043)
    box("Charge gauge",(-.067,-.135,.13),(.111,.026,.009),"navy_case",.011)
    for i in range(3):
        box("Gauge segment",(-.100+i*.031,-.135,.135),(.020,.013,.004),"light",.005)
    box("Battery symbol",(0,.022,.130),(.210,.113,.004),"foam",.015)
    box("Battery symbol terminal",(.109,.022,.130),(.025,.043,.004),"foam",.006)
    box("Battery symbol inset",(0,.022,.133),(.184,.088,.004),"navy_case",.010)
    for x in (-.057,0,.057):
        box("Battery charge bar",(x,.022,.136),(.043,.062,.004),"apricot",.005)
    box("USB port surround",(-.045,-.224,.060),(.103,.012,.039),"brushed",.008)
    box("Recessed USB port",(-.045,-.231,.060),(.082,.005,.023),"cavity",.007)
    box("USB tongue",(-.044,-.235,.055),(.057,.003,.005),"linen",.002)
    stroke("Short charging lead",[(.102,.206,.054),(.175,.246,.064),(.221,.211,.056),
           (.228,.082,.034),(.222,-.018,.040),(.206,-.074,.042)],.013,"apricot")
    box("USB-C overmould",(.205,-.092,.044),(.059,.072,.041),"navy_case",.013)
    box("USB-C tip",(.205,-.144,.044),(.038,.033,.018),"metal",.005)


def rounded_loop(w, d, r, n=7):
    pts=[]
    for corner,(x,y) in enumerate(((w/2-r,d/2-r),(-w/2+r,d/2-r),(-w/2+r,-d/2+r),(w/2-r,-d/2+r))):
        for j in range(n):
            a=(corner+j/(n-1))*pi/2
            pts.append((x+r*cos(a),y+r*sin(a)))
    return pts


def water_print():
    drop=[(0,.022),(-.011,.005),(-.013,-.002),(-.009,-.012),(0,-.016),(.009,-.012),(.013,-.002),(.011,.005)]
    for side in (-1,1):
        medallion("Water drop",drop,.060,1,.121,"foam" if side == -1 else "lagoon",side)


def food_print():
    # A paper sleeve fitted to the original 15 × 7 × 22 cm adventure snack pouch.
    outline = rounded_loop(.152, .0725, .016)
    n = len(outline)
    for label, low, high, color in (("Paper band", .058, .163, "linen"),
                                    ("Bottom keyline", .052, .056, "tomato")):
        verts = [(x,y,z) for z in (low,high) for x,y in outline]
        geometry(label, verts, [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)], color)
    apple = [(0,.017),(-.015,.024),(-.031,.017),(-.033,.001),(-.025,-.019),
             (-.012,-.027),(0,-.023),(.012,-.027),(.025,-.019),(.033,.001),(.031,.017),(.015,.024)]
    leaf = [(0,0),(.007,.015),(.025,.019),(.022,.009),(.012,.002)]
    for side in (-1,1):
        for label, shape, z, color in (("Apple",apple,.108,"tomato"), ("Leaf",leaf,.132,"leaf")):
            points = [(x,side*.0373,z+dz) for x,dz in shape]
            area = sum(x*shape[(i+1)%len(shape)][1] - dz*shape[(i+1)%len(shape)][0] for i,(x,dz) in enumerate(shape))
            indices = tuple(range(len(points)))
            geometry(label,points,[indices if area*side < 0 else indices[::-1]],color,False)


def blanket_print():
    # Woven band on the top fold of the original 29 × 17 × 12 cm blanket.
    n = 32
    for fold in range(4):
        verts = []
        mid = .019 + fold * .024
        for dz, spread in ((-.008,-.001),(-.004,.0025),(0,.0045),(.005,.003),(.009,-.001)):
            for x,y in rounded_loop(.291+2*spread,.173+2*spread,.017,n//4):
                ripple = .0023*sin(x*51+fold) + .0015*sin(y*77+fold)
                verts.append((x,y,mid+dz+ripple))
        faces=[(row*n+i,row*n+(i+1)%n,(row+1)*n+(i+1)%n,(row+1)*n+i) for row in range(4) for i in range(n)]
        layer=geometry("Soft folded edge",verts,faces,"wool_gold")
        layer.data.materials.append(pigment("wool_shadow"))
        for face in list(layer.data.polygons)[:n]:
            face.material_index=1
    for side in (-1,1):
        for i in range(13):
            x=-.115+i*.019
            stroke("Cotton fringe",[(x,side*.083,.112),(x+.001,side*.089,.100),
                                    (x+.004,side*.093,.088+(i%3)*.001)],.0016,"linen")
    def stripe(y, half_width, z, color):
        top_mark("Woven stripe",[(-.132,y-half_width),(.132,y-half_width),
                                 (.132,y+half_width),(-.132,y+half_width)],z,color)
    stripe(.002, .032, .1213, "clay")
    for y in (-.037,.041):
        stripe(y, .002, .1213, "linen")
    for x in (-.086,0,.086):
        top_mark("Woven lozenge",[(x-.029,.002),(x,-.023),(x+.029,.002),(x,.027)],.1221,"linen")
        top_mark("Dyed centre",[(x-.013,.002),(x,-.010),(x+.013,.002),(x,.014)],.1228,"sea")


def helping_hands():
    heart=[(.126*sin(a*2*pi/48)**3,
            .411+.008*(13*cos(a*2*pi/48)-5*cos(a*4*pi/48)-2*cos(a*6*pi/48)-cos(a*8*pi/48))) for a in range(48)]
    palm=[(-.23,.38),(-.203,.39),(-.163,.316),(-.104,.28),(-.066,.285),(-.106,.32),
          (-.09,.338),(-.028,.309),(-.012,.27),(-.024,.212),(-.105,.227),(-.181,.277)]
    return [("Heart",heart,"petal"),("Left palm",palm,"ivory"),("Right palm",[(-x,z) for x,z in palm],"ivory")]


def tray():
    rings=[(.85,.76,.090,.003),(.88,.79,.095,.012),(.95,.86,.104,.057),
           (.95,.86,.104,.067),(.932,.842,.099,.074),(.909,.819,.092,.065),
           (.850,.763,.082,.029),(.818,.731,.067,.026)]
    verts=[(x,y,z) for w,d,r,z in rings for x,y in rounded_loop(w,d,r)]
    n=len(rounded_loop(1,1,.1))
    faces=[tuple(reversed(range(n)))]
    for row in range(len(rings)-1):
        for i in range(n):
            a=row*n+i; b=row*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    faces.append(tuple(range(len(verts)-n,len(verts))))
    dish=geometry("Rolled enamel tray",verts,faces,"enamel")
    dish.data.materials.append(pigment("rim"))
    for face in dish.data.polygons[1+3*n:1+5*n]:
        face.material_index=1
    dish.data.polygons[-1].use_smooth=False
    for x in (-.49,.49):
        stroke("Enamel grip",[(x*.94,-.108,.055),(x*1.07,-.090,.057),
               (x*1.07,.090,.057),(x*.94,.108,.055)],.014,"rim")
    for name,outline,color in helping_hands():
        points=[(.87*x,.95*(z-.35)) for x,z in outline]
        area=sum(x1*y2-x2*y1 for (x1,y1),(x2,y2) in zip(points,points[1:]+points[:1]))
        top_mark("Printed "+name,points if area>0 else list(reversed(points)),.028,color)


def table():
    box("Bullnose table edge",(0,0,-.112),(4.38,2.67,.17),"edge",.055)
    for i in range(6):
        x=(i-2.5)*.722
        box("Oiled beech plank",(x,0,-.018),(.719,2.625,.036),"wood",.017)
        for y,span,dx in [(-.8+.14*(i%3),.25,.18),(.62-.1*(i%2),.27,-.22)]:
            stroke("Subtle wood grain",[(x+dx,y-span,.0008),(x+dx+.012,y,.0008),
                   (x+dx-.004,y+span,.0008)],.0021,"grain")


def tent_gable():
    # Undyed canvas panels meet under the ridge. A continuous bound hem hangs below the eaves.
    width=5.65
    count=64
    verts=[]
    for i in range(count+1):
        x=width*(i/count-.5)
        sag=.045*(.5-.5*cos(2*pi*i/8))
        top=.155+.61*(1-abs(2*i/count-1))
        verts.extend([(x,-.033,.048-sag),(x,-.043,.075-sag),(x,-.042,.14),
                      (x,-.025,top),(x,.021,top),(x,.03,.14),(x,.032,.075-sag),(x,.027,.048-sag)])
    faces=[]
    for i in range(count):
        for k in range(8):
            a=i*8+k; b=i*8+(k+1)%8
            faces.append((a,a+8,b+8,b))
    faces += [tuple(range(8)),tuple(reversed(range(count*8,count*8+8)))]
    gable=geometry("Bound canvas valance",verts,faces,"canvas")
    for color in ("sea","piping","mint"):
        gable.data.materials.append(pigment(color))
    for i in range(count):
        for k in (1,5):
            gable.data.polygons[i*8+k].material_index=1
        for k in (0,6,7):
            gable.data.polygons[i*8+k].material_index=2
        if i//8%2==0:
            for k in (2,3,4):
                gable.data.polygons[i*8+k].material_index=3
    for x in (-1.41,0,1.41):
        z=.155+.61*(1-abs(2*x/width))
        for side in (-1,1):
            stroke("Flat-felled canvas seam",[(x,side*.044,.145),(x,side*.038,(.145+z)/2),
                    (x,side*.027,z-.015)],.006,"seam")


def curtain_pair():
    rows, cols = 20, 24
    for side in (-1,1):
        verts=[]
        for j in range(rows+1):
            t=j/rows
            width=.17+.45*(abs(t-.46)/.54)**1.3+.23*t**4
            for i in range(cols+1):
                u=i/cols
                x=side*(2.19-width*u+.045*sin(pi*t))
                y=.065*u+.11*(width/.85)*cos(6*pi*u+.5*t)
                z=.065+3.12*t+.035*cos(6*pi*u)*(1-t)**9
                verts.append((x,y,z))
        faces=[]
        for j in range(rows):
            for i in range(cols):
                k=j*(cols+1)+i
                faces.append((k,k+1,k+cols+2,k+cols+1))
        cloth=geometry("Gathered cotton door flap",verts,faces,"sea")
        cloth.data.materials.append(pigment("mint"))
        cloth.data.materials.append(pigment("piping"))
        for j in range(rows):
            for i in range(cols):
                face=cloth.data.polygons[j*cols+i]
                if i in (20,21) or j==1:
                    face.material_index=1
                if i==23 or j==0:
                    face.material_index=2
        cloth.modifiers.new("Double-sided sailcloth","SOLIDIFY").thickness=.018
        for dz in (0,.027):
            stroke("Braided cotton tie",[(side*(2.15+.16*cos(a*pi/4)),.025+.092*sin(a*pi/4),1.505+dz+.021*cos(a*pi/4))
                   for a in range(8)],.015,"ochre",True)
        stroke("Loose tie",[(side*2.20,-.06,1.52),(side*2.25,-.085,1.41),(side*2.22,-.07,1.30)],.018,"piping")


def apron():
    span,cols,rows=3.62,56,12
    def point(x,t,offset=0):
        u=x/span+.5
        y=.023*cos(10*pi*u)*(.35+.65*t)+offset
        z=.63*(1-t)+t*(.048+.028*cos(8*pi*u))
        return x,y,z
    verts=[point(span*(i/cols-.5),j/rows) for j in range(rows+1) for i in range(cols+1)]
    faces=[]
    for j in range(rows):
        for i in range(cols):
            k=j*(cols+1)+i
            faces.append((k,k+1,k+cols+2,k+cols+1))
    cloth=geometry("Woven counter apron",verts,faces,"sea")
    for color in ("crest","piping","mint"):
        cloth.data.materials.append(pigment(color))
    for j in range(rows):
        for i in range(cols):
            face=cloth.data.polygons[j*cols+i]
            if i in (3,4,51,52) or j==11: face.material_index=1
            if i in (2,53) or j==10: face.material_index=2
            if i in (6,49): face.material_index=3
    cloth.modifiers.new("Back of cloth","SOLIDIFY").thickness=.012
    # A heart above two cupped hands, appliquéd in the middle of the real counter cloth.
    for side in (-1,1):
        def applique(name,outline,color,offset):
            coords=[]
            for x,z in outline:
                x *= .80
                z = .47+(z-.33)*.80
                _,y,_=point(x,(.63-z)/.58)
                coords.append((x,y+side*offset,z))
            base=geometry(name,coords,[tuple(range(len(coords)))],color,False)
            base.modifiers.new("Thread thickness","SOLIDIFY").thickness=.002
        for name,outline,color in helping_hands():
            applique("Embroidered "+name,outline,color,.035)


def export(name, build):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    build()
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    obj=bpy.context.object
    obj.name=obj.data.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    uv=obj.data.uv_layers.new(name="Paint swatches")
    obj.data.uv_layers.active=uv
    for layer in list(obj.data.uv_layers):
        if layer != uv:
            obj.data.uv_layers.remove(layer)
    uv=obj.data.uv_layers.active
    for face in obj.data.polygons:
        swatch=SWATCHES.index(obj.material_slots[face.material_index].material.name)
        coords=((swatch%8+.5)/8,(swatch//8+.5)/8)
        for loop in face.loop_indices:
            uv.data[loop].uv=coords
        face.material_index=0
    obj.data.materials.clear()
    obj.data.materials.append(bpy.data.materials.get("DeskPaint") or bpy.data.materials.new("DeskPaint"))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+".fbx")),use_selection=True,object_types={"MESH"},
        axis_forward="-Z",axis_up="Y",apply_unit_scale=True,add_leaf_bones=False,bake_anim=False,
        mesh_smooth_type="FACE",use_triangles=True)


requested=set(sys.argv[sys.argv.index("--")+1:]) if "--" in sys.argv else set()
write_palette()
for name,recipe in [("FieldFlask",flask),("TomatoTin",food_tin),("WoolRoll",blanket),
                    ("PocketCharger",charger),("WaterPrint",water_print),("FoodPrint",food_print),("BlanketPrint",blanket_print),
                    ("EnamelTray",tray),("BeechTabletop",table),
                    ("CottonGable",tent_gable),("CurtainPair",curtain_pair),("CounterApron",apron)]:
    if not requested or name in requested:
        export(name,recipe)
