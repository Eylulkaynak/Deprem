"""Author the rounded aid-desk playing piece; run with Blender in background mode."""
from pathlib import Path
import bpy
from math import radians

root = Path(__file__).resolve().parents[2]
output = root / "Assets/Story/Generated/AidDesk/VisitorToken.fbx"
output.parent.mkdir(parents=True, exist_ok=True)

# This script runs in an isolated, factory-startup Blender process.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

# A broad, rounded board-game piece, with a short neck and stubby arms/legs.
# One continuous surface avoids the joint seams of assembled primitives.
right = [
    (0.0, 2.05), (0.18, 2.02), (0.29, 1.87), (0.28, 1.69),
    (0.16, 1.55), (0.16, 1.48), (0.34, 1.44), (0.58, 1.22),
    (0.59, 1.10), (0.48, 1.04), (0.34, 1.17), (0.31, 0.89),
    (0.37, 0.58), (0.42, 0.19), (0.39, 0.08), (0.20, 0.07),
    (0.14, 0.21), (0.0, 0.50),
]
outline = right + [(-x, y) for x, y in reversed(right[1:-1])]
curve = bpy.data.curves.new("SoftVisitorOutline", "CURVE")
curve.dimensions = "2D"
curve.resolution_u = 8
curve.fill_mode = "BOTH"
curve.extrude = 0.12
curve.bevel_depth = 0.055
curve.bevel_resolution = 4
spline = curve.splines.new("BEZIER")
spline.bezier_points.add(len(outline) - 1)
for point, (x, y) in zip(spline.bezier_points, outline):
    point.co = (x, y, 0)
    point.handle_left_type = "AUTO"
    point.handle_right_type = "AUTO"
spline.use_cyclic_u = True
figure = bpy.data.objects.new("SoftVisitorToken", curve)
bpy.context.collection.objects.link(figure)
bpy.context.view_layer.objects.active = figure
figure.select_set(True)
figure.rotation_euler.x = radians(90)
bpy.ops.object.convert(target="MESH")
figure = bpy.context.object
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
for face in figure.data.polygons:
    # Keep broad faces flat, while rounding the narrow bevel around the outline.
    face.use_smooth = abs(face.normal.y) < 0.99
bpy.ops.export_scene.fbx(
    filepath=str(output), use_selection=True, object_types={"MESH"},
    axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
    bake_anim=False, add_leaf_bones=False, use_mesh_modifiers=True,
)
print(f"AID_DESK_VISITOR_ASSET: {output}; {len(figure.data.vertices)} vertices")
