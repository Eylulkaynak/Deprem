"""Split the original family torch at its service hatch and author its working parts in Blender."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_family_packing_kit import Part, ROOT, TAU, render_icon, rounded


# The two battery pivots are 62 mm apart on the table. The head rests a little
# higher than the handle. Keep the original outer mesh, UVs and switch.
SCALE = 3.02
HATCH_BACK, HATCH_FRONT, HATCH_HEIGHT = -.085, .001, .034


def bench(p):
    longitudinal = (p[1] + .036) * SCALE
    return (p[0] * SCALE, longitudinal, (p[2] - .034) * SCALE + .011 + longitudinal * .092)


def clip(poly, axis, value, above):
    clipped = []
    for i, (p, uv) in enumerate(poly):
        prev, prev_uv = poly[i - 1]
        d, prev_d = p[axis] - value, prev[axis] - value
        inside = d >= 0 if above else d <= 0
        previous_inside = prev_d >= 0 if above else prev_d <= 0
        if inside != previous_inside:
            t = prev_d / (prev_d - d)
            clipped.append((prev.lerp(p, t), prev_uv.lerp(uv, t)))
        if inside:
            clipped.append((p, uv))
    return clipped


def put(part, polygon, smooth):
    if len(polygon) < 3:
        return
    ids = []
    for p, uv in polygon:
        ids.append(len(part.verts))
        part.verts.append(bench(p))
        part.uv.append(tuple(uv))
    part.face(tuple(ids), smooth)


def split_torch():
    family = ROOT / 'ArtDirection/YanYana/Props/FamilyPackingKit.blend'
    with bpy.data.libraries.load(str(family)) as (source, dest):
        assert 'Flashlight' in source.objects
        dest.objects = ['Flashlight']
    source = dest.objects[0]
    mesh = source.data
    layer = mesh.uv_layers.active.data
    body, lid, switch = (Part(n) for n in ('TorchShell', 'SlidingHatch', 'CoralSwitch'))
    for face in mesh.polygons:
        poly = [(mesh.vertices[mesh.loops[i].vertex_index].co.copy(), layer[i].uv.copy()) for i in face.loop_indices]
        points = [p for p, uv in poly]
        front, back = max(p.y for p in points), min(p.y for p in points)
        if len(poly) > 8 and front - back < .00001 and -.054 < front < -.020:
            continue  # Hidden cylinder end caps of the four grip ribs.
        if back >= -.0006 and front < .0256 and all(abs(p.x) < .0113 and p.z > .054 for p in points):
            put(switch, poly, face.use_smooth)
            continue
        # Partition each face exactly once. In particular a long barrel quad can
        # span both hatch ends even if none of its vertices lies inside the hatch.
        for axis, value, above in [(1, HATCH_BACK, True), (1, HATCH_FRONT, False), (2, HATCH_HEIGHT, True)]:
            if not poly:
                break
            coords = [p[axis] for p, uv in poly]
            if all((v >= value if above else v <= value) for v in coords):
                continue
            put(body, clip(poly, axis, value, not above), face.use_smooth)
            poly = clip(poly, axis, value, above)
        put(lid, poly, face.use_smooth)
    assert switch.faces and lid.faces and body.faces
    bpy.data.objects.remove(source, do_unlink=True)
    # Close the visible cross-section under the switch. The tail half of the
    # actual end cap travels with the lid, uncovering the two near-end labels.
    end_radius = .02275
    shoulder = [bench((end_radius * math.cos(k * math.pi / 40), HATCH_FRONT,
                       .034 + end_radius * math.sin(k * math.pi / 40))) for k in range(41)]
    polygon(body, shoulder, 'gusset', .0018)
    # The open hatch exposes the liner and the two opposing sets of contacts.
    for x in (-.031, .031):
        positive = 1 if x < 0 else -1
        body.plate((x, .002, -.024), .058, .191, .008, .012, 'gusset', 'ink')
        for side in (-1, 1):
            body.tube([(x + side * .024, y, -.009) for y in (-.065, .065)], .0032, 'silver')
        body.plate((x, positive * .061, -.008), .037, .0045, .023, .002, 'brass')
        spring = [(x + .010 * math.cos(TAU * j / 12), -positive * (.059 + j / 48 * .012),
                   .001 + .010 * math.sin(TAU * j / 12)) for j in range(49)]
        body.tube(spring, .0021, 'silver', 7)
        for end in (-1, 1):
            y = end * .084
            # These labels are visible beyond the ends of an installed battery.
            z = .013 + .092 * y
            plus = end == positive
            body.plate((x, y, z), .049, .036, .003, .009, 'linen', 'web' if plus else 'navy')
            sign(body, x, y, z + .0036, plus, 'ink' if plus else 'cream', .026, .0061)
    lid.plate((0, -.008, .009), .119, .220, .004, .009, 'gusset', 'gusset')
    # A level thumb pad keeps the arrow legible across the round handle.
    edge = [(x, y + .032) for x, y in rounded(.101, .057, .017)]
    top = [lid.point((x, y, .085 + .092*y), 'gusset') for x, y in edge]
    bottom = [lid.point((x, y, .010 + .092*y + math.sqrt(.067**2 - x*x)), 'gusset') for x, y in edge]
    lid.join(bottom + bottom[:1], top + top[:1])
    lid.face(tuple(top), False)
    lid.face(tuple(reversed(bottom)), False)
    body.finish(0)
    lid.finish(1)
    switch.finish(2)


def polygon(part, coords, tile, thickness=.00035):
    # Open, coplanar islands can be culled after FBX normal recalculation.
    # Give each ink mark a thin closed volume, including the concave plus signs.
    points = [Vector(p) for p in coords]
    normal = sum((p.cross(points[(i+1) % len(points)]) for i, p in enumerate(points)), Vector()).normalized()
    front = [part.point(p, tile) for p in points]
    back = [part.point(p - normal * thickness, tile) for p in points]
    part.face(tuple(front), False)
    part.face(tuple(reversed(back)), False)
    part.join(back + back[:1], front + front[:1])


def sign(part, x, y, z, positive, tile, width, stroke):
    a, t = width / 2, stroke / 2
    outline = [(-a, -t), (-t, -t), (-t, -a), (t, -a), (t, -t), (a, -t), (a, t),
               (t, t), (t, a), (-t, a), (-t, t), (-a, t)] if positive else [(-a, -t), (a, -t), (a, t), (-a, t)]
    polygon(part, [(x + dx, y + dy, z) for dx, dy in outline], tile)


def hatch_arrows():
    # One broad enamel arrow per state, mounted on the crown of the curved lid.
    for i, direction in enumerate((1, -1)):
        p = Part('SlideRight' if direction == 1 else 'SlideLeft')
        outline = [(-.040, -.0065), (.007, -.0065), (.007, -.0195), (.041, 0),
                   (.007, .0195), (.007, .0065), (-.040, .0065)]
        polygon(p, [(direction*x, y+.032, .0861 + (y+.032)*.092) for x, y in outline], 'cream')
        p.finish(3 + i)


def cell():
    p = Part('AlkalineCell')
    # Real asymmetric terminals, with the same copper cap on both cells.
    p.barrel([(y, r, 0, tile) for y, r, tile in [
        (-.054, .016, 'silver'), (-.052, .020, 'navy'), (-.047, .021, 'navy'),
        (.012, .021, 'cream'), (.016, .021, 'web'), (.043, .021, 'web'),
        (.048, .020, 'silver'), (.051, .018, 'silver'), (.0512, .0095, 'brass'),
        (.058, .0095, 'brass'), (.059, .008, 'brass')]])
    # Put the marks on the surface following the curvature, not on an invisible vertical end face.
    for y, positive, tile in [(.030, True, 'ink'), (-.028, False, 'cream')]:
        for j in range(6):
            ends = [-.013 + .026 * k / 6 for k in (j, j + 1)]
            half = .013 if positive and j in (2, 3) else .0036
            polygon(p, [(x, y + dy, math.sqrt(.021**2 - x*x) + .0009)
                        for x, dy in [(ends[0], -half), (ends[1], -half), (ends[1], half), (ends[0], half)]], tile)
    p.finish(5)


def power_mark():
    p = Part('PowerPrint')
    # All coordinates share the shell's origin, so the mark stays on the original switch.
    for j in range(26):
        a, b = (math.radians(135 + 270 * k / 26) for k in (j, j + 1))
        ring = []
        for radius, angle in [(.019, a), (.019, b), (.014, b), (.014, a)]:
            x, y = radius * math.cos(angle), .145 + radius * math.sin(angle)
            ring.append((x, y, .0915 + .092 * y))
        polygon(p, ring, 'cream')
    p.plate((0, .157, .1062), .006, .023, .0018, .002, 'cream')
    p.finish(6)


def card():
    # A folded target catches the beam; its front and foot form a single paper object.
    p = Part('LightTestCard')
    width, height, lean = .091, .165, .032
    for face in [[(-width, 0, 0), (width, 0, 0), (width, lean, height), (-width, lean, height)],
                 [(-width, lean, height), (width, lean, height), (width, .057, 0), (-width, .057, 0)]]:
        polygon(p, face, 'cream')
        polygon(p, list(reversed([(x, y + .001, z) for x, y, z in face])), 'linen')
    p.finish(7)
    p = Part('LightSpot')
    # A soft-edged printed light spot on the test card reinforces the real lamp in daylight.
    for radius, tile, gap in [(.058, 'web', .0016), (.050, 'amber', .002), (.039, 'cream', .0024)]:
        coords = []
        for j in range(48):
            x = radius * math.cos(TAU * j / 48)
            z = .095 + radius * math.sin(TAU * j / 48)
            coords.append((x, z * lean / height - gap, z))
        polygon(p, coords, tile)
    p.finish(8)


def cell_holder():
    p = Part('BatteryCloth')
    p.plate((0, 0, 0), .151, .164, .0042, .015, 'leather', 'sage')
    for x in (-.037, .037):
        p.plate((x, 0, .0038), .055, .137, .002, .020, 'sage', 'linen')
    for y in (-.074, .074):
        for i in range(8):
            x = -.061 + i * .016
            p.tube([(x, y, .0046), (x + .007, y, .0046)], .0011, 'cream', 5)
    p.finish(9)


def turn_badge():
    p = Part('TurnCell')
    p.plate((0, 0, .0228), .041, .036, .002, .013, 'coral')
    z = .0256
    for j in range(18):
        angles = [math.radians(25 + 252 * k / 18) for k in (j, j + 1)]
        polygon(p, [(r * math.cos(a), r * math.sin(a), z) for r, a in
                    [(.014, angles[0]), (.014, angles[1]), (.009, angles[1]), (.009, angles[0])]], 'cream')
    polygon(p, [(-.002, -.005, z+.00015), (.011, -.010, z+.00015), (-.001, -.016, z+.00015)], 'cream')
    p.finish(10)


split_torch()
hatch_arrows()
cell()
power_mark()
card()
cell_holder()
turn_badge()
source = ROOT / 'ArtDirection/YanYana/Props/FamilyFlashlightBench.blend'
target = ROOT / 'Assets/YanYana/Art/Models/FamilyFlashlightBench.fbx'
bpy.ops.wm.save_as_mainfile(filepath=str(source))
temp = target.with_name('.FamilyFlashlightBench.export.fbx')
bpy.ops.export_scene.fbx(filepath=str(temp), object_types={'MESH'}, bake_anim=False,
                         axis_forward='-Z', axis_up='Y', add_leaf_bones=False, path_mode='AUTO')
temp.replace(target)

icon_parts = {bpy.data.objects[name] for name in ('TorchShell', 'SlidingHatch', 'SlideRight', 'CoralSwitch', 'PowerPrint')}
for part in icon_parts:
    part.location = (0, 0, 0)
render_icon(icon_parts, Vector((0, .042, .025)), (.9, 1.0, .80), .56, 'FamilyFlashlightIcon.png')
