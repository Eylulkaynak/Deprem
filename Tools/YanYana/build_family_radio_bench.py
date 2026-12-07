"""Author the tabletop tuning mechanism from the radio in FamilyPackingKit.blend."""
import math
import sys
from collections import defaultdict
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_family_packing_kit import Part, ROOT, TAU, render_icon


WHEEL = Vector((.075, -.013, .059))
TRACK = .091
SCALE_Y = .037


def islands(mesh):
    adjacency = defaultdict(list)
    for edge in mesh.edges:
        a, b = edge.vertices
        adjacency[a].append(b)
        adjacency[b].append(a)
    group = {}
    for vertex in mesh.vertices:
        if vertex.index in group:
            continue
        todo = [vertex.index]
        while todo:
            i = todo.pop()
            if i in group:
                continue
            group[i] = vertex.index
            todo.extend(adjacency[i])
    pieces = defaultdict(list)
    for poly in mesh.polygons:
        pieces[group[poly.vertices[0]]].append(poly)
    return pieces.values()


def copy_family_radio(case, dial):
    path = ROOT / 'ArtDirection/YanYana/Props/FamilyPackingKit.blend'
    with bpy.data.libraries.load(str(path)) as (src, dest):
        assert 'Radio' in src.objects
        dest.objects = ['Radio']
    source = dest.objects[0]
    mesh = source.data
    uv = mesh.uv_layers.active.data
    for polys in islands(mesh):
        verts = [mesh.vertices[i].co for i in {i for face in polys for i in face.vertices}]
        lo = [min(v[i] for v in verts) for i in range(3)]
        hi = [max(v[i] for v in verts) for i in range(3)]
        # Replace the one printed scale (which has a fixed needle in the packing asset).
        if lo[1] > .028 and lo[2] > .055 and hi[0] - lo[0] > .19:
            continue
        on_wheel = lo[0] > .045 and lo[1] > -.045 and hi[1] < .020 and lo[2] > .046
        part = dial if on_wheel else case
        if on_wheel and hi[0] - lo[0] < .023:
            continue  # Replace the small index line with an inlaid pointer on the same hub.
        for poly in polys:
            face = []
            for loop in poly.loop_indices:
                v = mesh.vertices[mesh.loops[loop].vertex_index].co.copy()
                if on_wheel:
                    v -= WHEEL
                    v.x *= 1.07
                    v.y *= 1.07
                    v.z += .006
                    # Planar enamel UVs keep the inherited dome's pole from sampling other atlas tiles.
                    face.append(part.point(v, 'web', .5 + v.x*12, .5 + v.y*12))
                    continue
                face.append(len(part.verts))
                part.verts.append(tuple(v))
                part.uv.append(tuple(uv[loop].uv))
            part.face(tuple(face), poly.use_smooth)
    assert len(case.faces) > 100 and len(dial.faces) > 100
    bpy.data.objects.remove(source, do_unlink=True)


def print_shape(part, outline, z, tile, thickness=.00025):
    front = [part.point((x, y, z), tile) for x, y in outline]
    back = [part.point((x, y, z-thickness), tile) for x, y in outline]
    part.face(tuple(front), False)
    part.face(tuple(reversed(back)), False)
    part.join(back+back[:1], front+front[:1])


def bar(part, x0, y0, x1, y1, z, tile):
    print_shape(part, [(x0,y0), (x1,y0), (x1,y1), (x0,y1)], z, tile)


def lettering(part, label, x, y, z, size, tile):
    curve = bpy.data.curves.new(label, 'FONT')
    curve.body = label
    curve.size = size
    curve.align_x = 'CENTER'
    curve.align_y = 'CENTER'
    curve.extrude = .00012
    obj = bpy.data.objects.new(label, curve)
    bpy.context.collection.objects.link(obj)
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = evaluated.to_mesh()
    for face in mesh.polygons:
        part.face(tuple(part.point(Vector((x,y,z))+mesh.vertices[i].co, tile) for i in face.vertices), False)
    evaluated.to_mesh_clear()
    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.curves.remove(curve)


def faceplate(case):
    case.plate((0,SCALE_Y,.0565), .212,.035,.006,.0065, 'brass', 'ink')
    case.plate((0,SCALE_Y,.0618), .204,.031,.0012,.0048, 'navy','ink')
    lo = -TRACK + 2 * TRACK * 112 / 180
    hi = -TRACK + 2 * TRACK * 128 / 180
    bar(case, lo,.0290,hi,.0505,.0635,'canvas')
    for edge, inward in ((lo,1),(hi,-1)):
        width = inward*.0016
        x0,x1 = sorted((edge,edge+width))
        bar(case, x0,.0290,x1,.0507,.0640,'cream')
        x0,x1 = sorted((edge,edge+3*width))
        bar(case, x0,.0488,x1,.0507,.0642,'cream')
    for j in range(21):
        x = -TRACK + 2*TRACK*j/20
        high = j%5==0
        if lo-.0009 < x < hi+.0009:
            continue
        bar(case, x-.00065,.0360,x+.00065,.0467 if high else .0418,.0636,'cream')
    for x, label in [(-.090,'88'),(0,'98'),(.087,'108')]:
        lettering(case,label,x,.0291,.0637,.0087,'cream')

    # Two mechanical end stops frame the turning knob. The scale remains visible above the hand.
    for a in (-90, 90):
        angle=math.radians(a)
        case.tube([(WHEEL.x+r*math.sin(angle),WHEEL.y+r*math.cos(angle),.0592)
                   for r in (.030,.0337)],.0012,'gusset',7)
    case.plate((.071,-.054,.0576),.080,.0195,.0027,.006,'gusset','navy')
    lettering(case,'FM',.044,-.054,.0607,.0084,'cream')
    for index in range(3):
        x, y, height = .060 + .009*index, -.0595, .0042+.0033*index
        bar(case,x,y,x+.006,height+y,.0608,'gusset')
    # Parts of the portable antenna slide out of the original silver socket.
    root, joint, tip = (-.113,.082,.043), (-.129,.120,.0445), (-.141,.151,.0457)
    case.tube([root,joint],.00175,'silver',12)
    case.tube([joint,tip],.00112,'silver',10)
    case.ellipsoid(tip,(.00265,.0027,.0027),'navy')
    # A fold-out wire stand supports the tilted case on the worktop.
    case.tube([(-.069,.025,0),(-.069,-.044,-.054),(-.064,-.048,-.056),
               (.064,-.048,-.056),(.069,-.044,-.054),(.069,.025,0)],.0028,'rubber',9)


def wheel(dial):
    # The original honey-coloured knob sits on a scalloped brass skirt.
    count=108
    rows=[]
    for z,r in [(-.001,.0257),(.001,.0280),(.005,.0280),(.007,.0257)]:
        row=[]
        for j in range(count):
            a=TAU*j/count
            radius=r+.00072*math.cos(18*a)
            row.append(dial.point((radius*math.cos(a),radius*math.sin(a),z),'brass',j/count,.5))
        rows.append(row+row[:1])
    for a,b in zip(rows,rows[1:]):
        dial.join(a,b)
    dial.face(tuple(reversed(rows[0][:-1])),False)
    dial.face(tuple(rows[-1][:-1]),False)
    # The ivory insert follows the dome from its centre to the rim.
    dial.tube([(0,.003,.0147),(0,.009,.0140),(0,.016,.0126),(0,.020,.0113)],.0020,'ink',8)
    dial.tube([(0,.004,.0160),(0,.010,.0154),(0,.016,.0140),(0,.019,.0128)],.00125,'cream',8)


def mechanism():
    case, dial = Part('FamilyReceiver'), Part('TuningWheel')
    copy_family_radio(case,dial)
    faceplate(case)
    wheel(dial)
    case.finish(0)
    dial.finish(1)
    p=Part('TuningPointer')
    print_shape(p,[(-.0020,-.008),(.0020,-.008),(.0020,.0056),(.0058,.0102),
                   (.0058,.0138),(-.0058,.0138),(-.0058,.0102),(-.0020,.0056)],.0016,'ink',.0014)
    print_shape(p,[(-.0011,-.007),(.0011,-.007),(.0011,.0067),(.0045,.0106),
                   (.0045,.0125),(-.0045,.0125),(-.0045,.0106),(-.0011,.0067)],.0021,'coral')
    p.finish(2)
    for index in range(3):
        part=Part(('FirstSignalBar','SecondSignalBar','StationLock')[index])
        x=.060+.009*index
        bar(part,x,-.0595,x+.006,-.0553+.0033*index,.0613, 'cream')
        if index==2:
            print_shape(part,[(.087,-.054),(.089,-.052),(.092,-.055),(.099,-.048),(.101,-.050),
                              (.092,-.059)],.0614,'cream')
        part.finish(3+index)


mechanism()
objects = {obj.name:obj for obj in bpy.context.scene.objects if obj.type=='MESH'}
# Keep the source assembly usable in Blender; Unity binds each mesh at its own moving pivot.
for obj in objects.values():
    obj.location=(0,0,0)
objects['TuningWheel'].location=WHEEL
objects['TuningPointer'].location=(-TRACK+2*TRACK*20/180,SCALE_Y,.0645)
source=ROOT/'ArtDirection/YanYana/Props/FamilyRadioBench.blend'
target=ROOT/'Assets/YanYana/Art/Models/FamilyRadioBench.fbx'
bpy.ops.wm.save_as_mainfile(filepath=str(source))
temp=target.with_name('.FamilyRadioBench.export.fbx')
bpy.ops.export_scene.fbx(filepath=str(temp),object_types={'MESH'},bake_anim=False,
                         axis_forward='-Z',axis_up='Y',add_leaf_bones=False,path_mode='AUTO')
temp.replace(target)
render_icon(set(objects.values()),Vector((-.007,.028,.020)),(.30,-.54,1.55),.31,'FamilyRadioIcon.png')
