"""Editable cotton play bag. Coordinates are metres in the Unity prop's local frame."""
import math
import struct
import zlib
import bpy
import bmesh
import numpy as np
from mathutils import Vector


TILES = ('canvas', 'gusset', 'pocket', 'webbing', 'zip', 'binding', 'brass', 'leather')


def rgb(value):
    return [int(value[i:i + 2], 16) for i in (0, 2, 4)]


def fabric_atlas(path):
    # Padded UV islands share one mobile material. The woven grain is deliberately
    # low contrast so mipmaps keep the colour blocks clean at gameplay distance.
    size = 256
    v, u = np.mgrid[:size*2, :size*2] / (size*2-1)
    grain = 1.25*np.sin(u*math.tau*72)*np.cos(v*math.tau*106) + .85*np.cos(v*math.tau*112)
    atlas = np.zeros((2*size, 4*size, 3), dtype=np.uint8)
    for index, name in enumerate(TILES):
        base = ('267E7D','245D62','457E77','D4A366','284F55','214B51','D6AB66','BD573B')[index]
        pixels = np.empty((*u.shape, 3), dtype=float)
        pixels[:] = rgb(base)

        def paint(mask, colour):
            pixels[mask] = rgb(colour)

        if name in ('canvas','gusset'):
            hem = .31 + .040*(2*u-1)**2
            paint(v < hem, 'A86C48')
            paint((v < hem) & (v > hem-.023), '81513C')
            paint((v < hem-.041) & (v > hem-.057) & ((u*39 % 1) < .59), 'E1BE8E')
        if name == 'pocket':
            # A sewn park badge, echoing the tree on Efe's play table.
            x, y = (u-.5)/.23, (v-.49)/.37
            badge = (np.maximum(np.abs(x)-.60,0)/.40)**2 + (np.maximum(np.abs(y)-.56,0)/.44)**2 < 1
            paint(badge, 'E9CE98')
            paint(badge & ((x-.40)**2+(y-.34)**2 < .26**2), 'C66B45')
            paint(badge & (y < -.52+.16*np.cos(2.4*x)), '83A293')
            paint(badge & (x>-.39)&(x<-.23)&(y>-.63)&(y<.05), '735240')
            for tip, foot, radius in ((.67,.06,.27),(.30,-.21,.38),(.02,-.40,.44)):
                paint(badge & (y>=foot)&(y<=tip)&(np.abs(x+.30) < radius*(tip-y)/(tip-foot)), '194D51')
        if name == 'webbing':
            paint((v<.12)|(v>.88), 'A5764E')
            paint(((np.abs(v-.19)<.026)|(np.abs(v-.81)<.026)) & ((u*29 % 1)<.65), 'E8C89B')
        if name == 'zip':
            paint(np.abs(v-.5)<.28, '385C59')
            for center, offset in ((.395,0),(.605,.5)):
                paint((np.abs(v-center)<.093)&(((u*46+offset)%1)<.62), 'D3B47D')
        pixels += grain[:,:,None] * (.28 if name == 'brass' else 1)
        tile = pixels.reshape(size,2,size,2,3).mean(axis=(1,3)).clip(0,255).astype('uint8')
        x, y = index%4*size, index//4*size
        atlas[y:y+size,x:x+size] = tile

    def chunk(tag, data):
        return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data)&0xffffffff)
    rows = b''.join(b'\0'+row.tobytes() for row in atlas[::-1])
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',1024,512,8,2,0,0,0))
                     +chunk(b'IDAT',zlib.compress(rows,9))+chunk(b'IEND',b''))


class Surface:
    def __init__(self, name, material):
        self.name, self.material = name, material
        self.vertices, self.uvs, self.faces = [], [], []

    def vertex(self, p, tile, u, v):
        i = TILES.index(tile)
        self.vertices.append((p[0],-p[2],p[1]))
        self.uvs.append(((i%4+.014+.972*u)/4,(i//4+.014+.972*v)/2))
        return len(self.vertices)-1

    def strip(self, a, b):
        self.faces.extend((a[j],a[j+1],b[j+1],b[j]) for j in range(len(a)-1))

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.vertices, [], self.faces)
        mesh.materials.append(self.material)
        layer = mesh.uv_layers.new(name='Cloth atlas')
        for poly in mesh.polygons:
            poly.use_smooth = True
            for loop in poly.loop_indices:
                layer.data[loop].uv = self.uvs[mesh.loops[loop].vertex_index]
        welded=bmesh.new()
        welded.from_mesh(mesh)
        bmesh.ops.remove_doubles(welded,verts=welded.verts[:],dist=.000001)
        welded.to_mesh(mesh)
        welded.free()
        mesh.update()
        item = bpy.data.objects.new(self.name,mesh)
        bpy.context.collection.objects.link(item)
        return item


def signed_power(value, exponent):
    return math.copysign(abs(value)**exponent,value)


def section(x, scale, angle):
    top = math.cos(angle)
    y = .05 + .110 * scale * signed_power(top,.82)
    z = .117 * scale * signed_power(math.sin(angle),.78) * (1 - .11*top)
    # Pulled shoulders and a slightly relaxed zipper give the stuffed bag its silhouette.
    end = min(1,max(0,(abs(x)-.147)/.123))
    crown = max(0,top)**1.4 * (.007 - .015*math.exp(-(x/.087)**2) - .055*end**1.4) * scale
    return Vector((x,y+crown,z))


def tube(surface, points, radius, tile, sides=8):
    previous = None
    for i,p in enumerate(points):
        tangent = (points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
        ref = Vector((1,0,0)) if abs(tangent.x)<.85 else Vector((0,0,1))
        normal = tangent.cross(ref).normalized()
        side = tangent.cross(normal)
        ring=[]
        for j in range(sides+1):
            a = math.tau*j/sides
            ring.append(surface.vertex(p+radius*(normal*math.cos(a)+side*math.sin(a)),tile,i/(len(points)-1),j/sides))
        if previous: surface.strip(previous,ring)
        previous=ring


def body(material):
    shell = Surface('Canvas body and sewn end panels',material)
    sections = [(-.275,.015),(-.274,.30),(-.272,.58),(-.267,.78),(-.253,.87),
                (-.235,.94),(-.207,.98),(-.155,1),(-.075,1),(0,1),
                (.075,1),(.155,1),(.207,.98),(.235,.94),(.253,.87),(.267,.78),
                (.272,.58),(.274,.30),(.275,.015)]
    steps=44
    for i in range(len(sections)-1):
        tile='gusset' if abs(sum(s[0] for s in sections[i:i+2])*.5)>.235 else 'canvas'
        rows=[]
        for x,scale in sections[i:i+2]:
            row=[]
            for j in range(steps+1):
                p=section(x,scale,math.tau*j/steps)
                u=(x+.275)/.55 if tile=='canvas' else (p.z+.122)/.244
                row.append(shell.vertex(p,tile,u,(p.y+.06)/.23))
            rows.append(row)
        shell.strip(*rows)
        if i==0: shell.faces.append(tuple(reversed(rows[0][:-1])))
        if i==len(sections)-2: shell.faces.append(tuple(rows[1][:-1]))
    shell.finish()
    welts=Surface('Gusset welts',material)
    for x in (-.235,.235):
        points=[section(x,.960,math.tau*j/steps) for j in range(steps+1)]
        tube(welts,points,.0035,'binding')
    welts.finish()


def pocket(material):
    patch=Surface('Front slip pocket',material)
    # Follow the convex front wall of the bag, including the turned-under pocket hem.
    def surface_z(y):
        c=signed_power(min(1,max(-1,(y-.05)/.110)),1/.82)
        return .117*(max(0,1-c*c)**.39)*(1-.11*c)
    rings=[]
    for width,height,offset in ((.136,.061,-.001),(.136,.061,.005),(.131,.055,.013),(.116,.046,.016),(.002,.001,.017)):
        row=[]
        for j in range(49):
            a=math.tau*j/48
            x=width*signed_power(math.cos(a),.42)
            y=.061+height*signed_power(math.sin(a),.40)
            row.append(patch.vertex(Vector((x,y,surface_z(y)+offset)),'pocket',.5+x/.272,.5+(y-.061)/.122))
        rings.append(row)
    for a,b in zip(rings,rings[1:]): patch.strip(a,b)
    patch.faces.append(tuple(rings[-1][:-1]))
    patch.finish()


def cubic(a,b,c,d,n):
    a,b,c,d=map(Vector,(a,b,c,d))
    return [a*(1-t)**3+3*b*(1-t)**2*t+3*c*(1-t)*t*t+d*t**3 for t in (i/n for i in range(n+1))]


def handles(material):
    cloth=Surface('Two woven carrying handles',material)
    for sign in (-1,1):
        left=cubic((-.163,-.026,.099),(-.173,.008,.124),(-.164,.079,.124),(-.158,.116,.105),10)
        left+=cubic(left[-1],(-.149,.158,.094),(-.142,.251,.037),(-.094,.251,.037),14)[1:]
        points=left+[Vector((-.094+.188*i/12,.251,.037)) for i in range(1,13)]
        points+=[Vector((-p.x,p.y,p.z)) for p in reversed(left[:-1])]
        for p in points: p.z*=sign
        previous=None
        for i,p in enumerate(points):
            tangent=(points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
            broad=tangent.cross(Vector((0,0,sign))).normalized()
            normal=tangent.cross(broad)
            row=[]
            for j in range(13):
                a=math.tau*j/12
                across=signed_power(math.cos(a),.46)
                q=p+broad*(.014*across)+normal*(.0045*signed_power(math.sin(a),.60))
                row.append(cloth.vertex(q,'webbing',i/(len(points)-1),.5+.49*across))
            if previous: cloth.strip(previous,row)
            previous=row
    cloth.finish()


def fastening(material):
    hardware=Surface('Recessed zipper and pull',material)
    rows=[]
    for j in range(53):
        x=-.258+.516*j/52
        scale=1-.10*min(1,(max(abs(x)-.14,0)/.118)**2)
        row=[]
        for across in (-1,0,1):
            p=section(x,scale,across*.072)
            p.y+=.0025
            row.append(hardware.vertex(p,'zip',j/52,(across+1)/2))
        rows.append(row)
    for a,b in zip(rows,rows[1:]): hardware.strip(a,b)
    def ellipsoid(center,dimensions,tile):
        rings=[]
        for i in range(11):
            a=math.pi*i/10
            row=[]
            for j in range(19):
                b=math.tau*j/18
                q=Vector((math.sin(a)*math.cos(b)*dimensions[0],math.cos(a)*dimensions[1],math.sin(a)*math.sin(b)*dimensions[2]))
                row.append(hardware.vertex(Vector(center)+q,tile,j/18,i/10))
            rings.append(row)
        for a,b in zip(rings,rings[1:]): hardware.strip(a,b)
    ellipsoid((-.106,.162,0),(.017,.007,.010),'brass')
    loop=[Vector((-.109+.011*math.cos(t),.168+.006*math.sin(t),.014+.015*math.sin(t))) for t in (math.tau*j/28 for j in range(29))]
    tube(hardware,loop,.0032,'brass')
    tag=cubic((-.109,.171,.026),(-.096,.174,.048),(-.078,.156,.078),(-.068,.139,.091),12)
    previous=None
    for j,point in enumerate(tag):
        width=.004+.007*math.sin(math.pi*(j+.6)/(len(tag)+.2))**.55
        row=[]
        for k in range(13):
            angle=math.tau*k/12
            q=point+Vector((width*math.cos(angle),.0028*math.sin(angle),0))
            row.append(hardware.vertex(q,'leather',j/(len(tag)-1),k/12))
        if previous: hardware.strip(previous,row)
        previous=row
    hardware.finish()


def make(art):
    texture=art.ROOT/'Assets/YanYana/Art/Textures/PlayBagCanvas.png'
    fabric_atlas(texture)
    material=bpy.data.materials.new('YY_PlayBagCanvas')
    material.use_nodes=True
    bsdf=material.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Roughness'].default_value=.80
    image=material.node_tree.nodes.new('ShaderNodeTexImage')
    image.image=bpy.data.images.load(str(texture),check_existing=True)
    image.image.pack()
    material.node_tree.links.new(image.outputs['Color'],bsdf.inputs['Base Color'])
    body(material)
    pocket(material)
    handles(material)
    fastening(material)
