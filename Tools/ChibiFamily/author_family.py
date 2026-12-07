"""Offline Blender asset authoring. No Unity scenes or runtime code are changed.

The approved family supplies body, garment and hair sculpts. New continuous
head topology, inset eyes, eyelids, oral cavity, facial skinning and expressions
are authored here. Outputs remain outside Assets pending visual review.
"""
from __future__ import annotations
import bpy, bmesh, math, json, pathlib, sys, argparse
import numpy as np
from mathutils import Vector

ROOT=pathlib.Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtDirection/ChibiFamily'
SOURCE=ROOT/'ArtDirection/YanYana/Characters/ApprovedStyle'
TAU=math.tau
SPECS={
 'Can':dict(source='Efe',trace='efe',child=True,gender='boy',cx=.0213,ez=.9062,scale=1.,cy=.004,neck=.765,headtop=1.142,skin='#E6AC82'),
 'Ece':dict(source='Efe',hair_source='Ada',trace='efe',child=True,gender='girl',cx=.0213,ez=.9062,scale=1.,cy=.004,neck=.765,headtop=1.142,skin='#E6AC82'),
 'Anne':dict(source='Derya',trace='derya',child=False,gender='woman',cx=.0269,ez=1.3304,scale=1.10,cy=-.063,neck=1.167,headtop=1.592,skin='#E6AC82'),
 'Baba':dict(source='Emre',trace='eren',child=False,gender='man',cx=.0282,ez=1.4079,scale=1.04,cy=-.027,neck=1.249,headtop=1.656,skin='#DDA274'),
}
SHAPES=['Blink_L','Blink_R','Smile','Mouth_A','Mouth_E','Mouth_O','Worried','Surprised']

def smooth(v):
    v=max(0.,min(1.,v));return v*v*(3-2*v)
def gaussian(x,z,cx,cz,rx,rz):return math.exp(-((x-cx)/rx)**2-((z-cz)/rz)**2)
def rgba(hex):
    c=[int(hex[k:k+2],16)/255 for k in (1,3,5)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)+(1.,)
def mat(name,hex,rough=.6):
    m=bpy.data.materials.new(name);m.use_nodes=True
    p=m.node_tree.nodes['Principled BSDF'];p.inputs['Base Color'].default_value=rgba(hex);p.inputs['Roughness'].default_value=rough;p.inputs['Specular IOR Level'].default_value=.28
    m.diffuse_color=rgba(hex);return m
def activate(obj):
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
def recalc(mesh):
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free();mesh.update()
def mesh(name,verts,faces,material,rig=None,weights=None):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    o=bpy.data.objects.new(name,data);bpy.context.scene.collection.objects.link(o)
    if material:data.materials.append(material)
    for p in data.polygons:p.use_smooth=True
    if rig:
        groups={}
        for i in range(len(verts)):
            w=weights[i] if weights else {'Head':1.}
            best=sorted(w.items(),key=lambda it:it[1],reverse=True)[:4];total=sum(a for _,a in best)
            for name,value in best:
                if value<1e-5:continue
                if name not in groups:groups[name]=o.vertex_groups.new(name=name)
                groups[name].add([i],value/total,'REPLACE')
        o.parent=rig;mod=o.modifiers.new('Family skin','ARMATURE');mod.object=rig
    return o
def keys(obj,targets):
    obj.shape_key_add(name='Basis').value=0
    for name,vs in targets.items():
        k=obj.shape_key_add(name=name);k.value=0
        for d,co in zip(k.data,vs):d.co=co

def polish_subdivision(obj):
    """Bake one Catmull-Clark pass into every expression with identical indices."""
    mods=[m for m in obj.modifiers if m.type=='ARMATURE']
    for m in mods:m.show_viewport=False
    sub=obj.modifiers.new('Sculpt finish','SUBSURF');sub.levels=1;sub.render_levels=1
    original=obj.data.shape_keys;targets={};deps=bpy.context.evaluated_depsgraph_get()
    bpy.context.view_layer.update();base=bpy.data.meshes.new_from_object(obj.evaluated_get(deps),preserve_all_data_layers=True,depsgraph=deps)
    for key in original.key_blocks[1:]:
        key.value=1;bpy.context.view_layer.update();evaluated=obj.evaluated_get(deps).to_mesh()
        targets[key.name]=[v.co.copy() for v in evaluated.vertices];obj.evaluated_get(deps).to_mesh_clear();key.value=0
    obj.modifiers.remove(sub);obj.data=base;keys(obj,targets)
    for m in mods:m.show_viewport=True

class Head:
    def __init__(self,s,rig):
        self.s=s;self.rig=rig;self.v=[];self.f=[];self.w=[];self.keys={k:[] for k in SHAPES};self.meta=[]
        self.profile=[(-.150,.002,.003,-.020),(-.142,.043,.057,-.020),(-.127,.083,.102,-.018),(-.101,.121,.136,-.008),(-.065,.151,.163,0),(-.020,.163,.174,.004),(.027,.164,.175,.006),(.074,.165,.166,.009),(.119,.157,.154,.012),(.160,.143,.134,.015),(.199,.108,.099,.015),(.226,.054,.049,.015),(.235,.002,.002,.015)]
        self.eye_x=.061;self.eye_rx=.027;self.eye_rz=.028;self.eye_y=self.surface(self.eye_x,0)+.022
        self.mouthz=-.083;self.mw=.046
        self.skin=mat(s['name']+' / warm skin',s['skin'],.55)
        p=self.skin.node_tree.nodes['Principled BSDF'];p.inputs['Subsurface Weight'].default_value=.055;p.inputs['Subsurface Radius'].default_value=(.55,.25,.16);p.inputs['Subsurface Scale'].default_value=.06
        a=self.skin.node_tree.nodes.new('ShaderNodeVertexColor');a.layer_name='SkinColor';self.skin.node_tree.links.new(a.outputs['Color'],p.inputs['Base Color'])
        self.ivory=mat(s['name']+' / eye ivory','#F3EBDE',.27)
        self.iris=mat(s['name']+' / chestnut iris','#51301B',.22)
        self.pupil=mat(s['name']+' / pupil','#120C08',.16)
        self.sparkle=mat(s['name']+' / catchlights','#FFF9E8',.18)
        self.pupil.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=0
        self.iris.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.10
        self.browmat=mat(s['name']+' / brows','#4C2A19',.62)
        self.mouthmat=mat(s['name']+' / mouth interior','#68312E',.75)
        self.teethmat=mat(s['name']+' / teeth','#F7E8CE',.4)
        self.tonguemat=mat(s['name']+' / tongue','#C16D66',.65)

    def world(self,p):return (self.s['cx']+p[0]*self.s['scale'],self.s['cy']+p[1]*self.s['scale'],self.s['ez']+p[2]*self.s['scale'])
    def prof(self,z):
        pr=self.profile
        for i in range(len(pr)-1):
            a,b=pr[i:i+2]
            if a[0]<=z<=b[0]:
                t=(z-a[0])/(b[0]-a[0]);before=pr[max(0,i-1)];after=pr[min(len(pr)-1,i+2)];out=[]
                for j in range(1,4):
                    ma=(b[j]-before[j])/(b[0]-before[0])*(b[0]-a[0]);mb=(after[j]-a[j])/(after[0]-a[0])*(b[0]-a[0])
                    out.append((2*t**3-3*t*t+1)*a[j]+(t**3-2*t*t+t)*ma+(-2*t**3+3*t*t)*b[j]+(t**3-t*t)*mb)
                return out
        return pr[0][1:] if z<pr[0][0] else pr[-1][1:]
    def surface(self,x,z):
        wx,dy,cy=self.prof(z);u=min(.999999,abs(x)/wx)
        y=cy-dy*(max(0,1-u**2.05)**(1/2.05))
        y-=.050*gaussian(x,z,0,-.044,.025,.020)+.009*gaussian(x,z,0,-.008,.015,.036)
        y-=.010*(gaussian(x,z,-.016,-.049,.011,.011)+gaussian(x,z,.016,-.049,.011,.011))
        y-=.005*(gaussian(x,z,-.104,-.045,.043,.038)+gaussian(x,z,.104,-.045,.043,.038))
        y-=.003*gaussian(x,z,0,-.085,.070,.027)
        return y
    def eye_point(self,x,z,side):
        ex=side*self.eye_x;r=1-((x-ex)/.035)**2-(z/.038)**2
        return (x,self.eye_y-.027*math.sqrt(max(.005,r)),z)
    def mouth_point(self,t,key):
        width=self.mw;height=.0009;corner=.008;z=self.mouthz
        if key=='Smile':width=.054;height=.009;corner=.013
        if key=='Mouth_A':width=.044;height=.019;corner=.002;z-=.004
        if key=='Mouth_E':width=.057;height=.010;corner=.006;z-=.001
        if key=='Mouth_O':width=.024;height=.019;corner=.001;z-=.003
        if key=='Worried':width=.045;height=.0015;corner=-.007;z+=.003
        if key=='Surprised':width=.027;height=.022;corner=0;z-=.003
        x=width*math.cos(t);zz=z+height*math.sin(t)+corner*math.cos(t)**2
        return Vector((x,self.surface(x,zz)-.001,zz))
    def basic_delta(self,p,key):
        q=Vector(p);x,y,z=p;front=smooth((-y-.065)/.08)
        if key in ('Smile','Worried','Surprised'):
            if key=='Smile':q.y-=.0025*(gaussian(x,z,-.10,-.05,.047,.04)+gaussian(x,z,.10,-.05,.047,.04))*front
            if key=='Surprised':q.z+=.004*(gaussian(x,z,-.068,.050,.049,.035)+gaussian(x,z,.068,.050,.049,.035))*front
            if key=='Worried':q.z+=.003*(gaussian(x,z,-.046,.049,.039,.027)+gaussian(x,z,.046,.049,.039,.027))*front
        if key in ('Mouth_A','Mouth_O','Surprised'):q.z-=.005*gaussian(x,z,0,-.120,.105,.029)*front
        return q
    def weights(self,p,role=None):
        x,y,z=p;w={'Head':1.};front=smooth((-y-.065)/.085)
        if role and role[0]=='eye':
            _,side,t,amount=role;name=('LidUpper' if math.sin(t)>0 else 'LidLower')+('.L' if side>0 else '.R');v=.72*amount;return {'Head':1-v,name:v}
        jaw=.58*gaussian(x,z,0,-.12,.125,.050)*front
        if jaw>.01:w={'Head':1-jaw,'Jaw':jaw}
        cheek=.35*gaussian(abs(x),z,.110,-.045,.041,.032)*front
        if cheek>.02:
            w={k:v*(1-cheek) for k,v in w.items()};w['Cheek.L' if x>0 else 'Cheek.R']=cheek
        if role and role[0]=='mouth':
            _,t,amount=role;corner=abs(math.cos(t))**4
            center=(1-corner)*.84*amount;edge=corner*.60*amount
            w={k:q*(1-amount) for k,q in w.items()}
            w['Head']=w.get('Head',0)+amount-center-edge
            w['LipUpper' if math.sin(t)>=0 else 'LipLower']=center
            w['LipCorner.L' if math.cos(t)>0 else 'LipCorner.R']=edge
        return w
    def add(self,p,role=None,targets=None):
        i=len(self.v);self.v.append(self.world(p));self.meta.append(tuple(p));self.w.append(self.weights(p,role))
        for k in SHAPES:self.keys[k].append(self.world(targets[k] if targets else self.basic_delta(p,k)))
        return i
    def build(self):
        N=64;R=52;zs=[-.150+(.385*j/R) for j in range(R+1)];eyej=min(range(len(zs)),key=lambda j:abs(zs[j]));mouthj=min(range(len(zs)),key=lambda j:abs(zs[j]-self.mouthz))
        self.holes=[dict(kind='eye',ic=28,jc=eyej,hi=3,hj=5,side=-1,ex=-self.eye_x,ez=0,rx=.043,rz=.039),dict(kind='eye',ic=36,jc=eyej,hi=3,hj=5,side=1,ex=self.eye_x,ez=0,rx=.043,rz=.039),dict(kind='mouth',ic=32,jc=mouthj,hi=5,hj=3,ex=0,ez=self.mouthz,rx=.068,rz=.023)]
        grid={}
        for j,z in enumerate(zs):
            wx,dy,cy=self.prof(z)
            for i in range(N):
                if any(abs(i-h['ic'])<h['hi'] and abs(j-h['jc'])<h['hj'] for h in self.holes):continue
                t=(i-32)*TAU/N;x=wx*math.sin(t);y=cy-dy*math.cos(t);zz=z
                if math.cos(t)>0:
                    for h in self.holes:
                        u=(i-h['ic'])/h['hi'];v=(j-h['jc'])/h['hj'];q=max(abs(u),abs(v))
                        if abs(q-1)<1e-7:
                            angle=math.atan2(v,u);x=h['ex']+h['rx']*math.cos(angle);zz=h['ez']+h['rz']*math.sin(angle)
                    y=self.surface(x,zz)
                grid[i,j]=self.add((x,y,zz))
        for j in range(R):
            for i in range(N):
                if any(h['ic']-h['hi']<=i<h['ic']+h['hi'] and h['jc']-h['hj']<=j<h['jc']+h['hj'] for h in self.holes):continue
                inds=[grid.get((i,j)),grid.get(((i+1)%N,j)),grid.get(((i+1)%N,j+1)),grid.get((i,j+1))]
                if None not in inds:self.f.append(tuple(inds))
        self.f.append(tuple(grid[i,0] for i in reversed(range(N))));self.f.append(tuple(grid[i,R] for i in range(N)))
        for h in self.holes:
            boundary=[]
            for (i,j),vi in grid.items():
                u=(i-h['ic'])/h['hi'];v=(j-h['jc'])/h['hj']
                if abs(max(abs(u),abs(v))-1)<1e-7:boundary.append((math.atan2(v,u),vi))
            boundary.sort();previous=[vi for t,vi in boundary];angles=[t for t,vi in boundary]
            for step in range(1,5):
                f=step/4;row=[]
                for t,outervi in boundary:
                    outer=Vector(self.meta[outervi])
                    if h['kind']=='eye':
                        side=h['side'];x=h['ex']+self.eye_rx*math.cos(t);z=self.eye_rz*math.sin(t)*(.85 if math.sin(t)>0 else 1)
                        inner=Vector(self.eye_point(x,z,side));inner.y-=.0008
                        p=outer.lerp(inner,f);p.y-=.0015*math.sin(math.pi*f)
                        targets={}
                        for k in SHAPES:
                            q=self.basic_delta(p,k)
                            if k==('Blink_L' if side>0 else 'Blink_R'):
                                # Skin rolls over the eye surface; no shrinking or flattening of the eyeball.
                                targetz=-.003+.003*math.cos(t)**2
                                innerclosed=Vector(self.eye_point(x,targetz,side));innerclosed.y-=.0013
                                q+= (innerclosed-inner)*f
                                eye_r=((q.x-side*self.eye_x)/.035)**2+(q.z/.038)**2
                                if eye_r<.995:q.y=min(q.y,self.eye_point(q.x,q.z,side)[1]-.0038)
                            if k=='Smile':q.z-=.0035*math.sin(t)*f
                            targets[k]=q
                        row.append(self.add(p,('eye',side,t,f),targets))
                    else:
                        inner=self.mouth_point(t,'Basis');p=outer.lerp(inner,f);p.y-=.0008*math.sin(math.pi*f)
                        targets={k:self.basic_delta(p,k)+(self.mouth_point(t,k)-inner)*f for k in SHAPES}
                        row.append(self.add(p,('mouth',t,f),targets))
                for i in range(len(row)):self.f.append((previous[i],previous[(i+1)%len(row)],row[(i+1)%len(row)],row[i]))
                previous=row
            if h['kind']=='mouth':self.mouthangles=angles
        obj=mesh(self.s['name']+'_Face_Quad',self.v,self.f,self.skin,self.rig,self.w);keys(obj,self.keys)
        colors=obj.data.color_attributes.new(name='SkinColor',type='BYTE_COLOR',domain='POINT');base=np.array(rgba(self.s['skin']));blush=np.array(rgba('#DF8D76'))
        for i,p in enumerate(self.meta):
            x,y,z=p;f=.24*(gaussian(x,z,-.112,-.048,.041,.029)+gaussian(x,z,.112,-.048,.041,.029))*smooth((-y-.05)/.09)
            f+=.20*gaussian(x,z,0,-.044,.026,.021)
            colors.data[i].color=tuple(base*(1-f)+blush*f)
        self.face=obj
        polish_subdivision(obj)
        # Restore the button-nose sculpt after subdivision rather than leaving
        # its apex as the interpolation of four coarse control-cage vertices.
        for i,v in enumerate(obj.data.vertices):
            x=(v.co.x-self.s['cx'])/self.s['scale'];y=(v.co.y-self.s['cy'])/self.s['scale'];z=(v.co.z-self.s['ez'])/self.s['scale']
            f=gaussian(x,z,0,-.044,.035,.026)*smooth((-y-.09)/.05)
            dy=(self.surface(x,z)-y)*f*self.s['scale']
            for key in obj.data.shape_keys.key_blocks:key.data[i].co.y+=dy
            color=obj.data.color_attributes['SkinColor'].data[i]
            nose=.45*gaussian(x,z,0,-.043,.024,.019)*smooth((-y-.09)/.05)
            c=np.array(color.color);nc=np.array(rgba('#D79770'));color.color=tuple(c*(1-nose)+nc*nose)
        self.make_eyes();self.make_mouth();self.make_brows();self.make_ears();self.make_nose();self.make_neck()
        self.make_scalp()
        return obj
    def make_scalp(self):
        # A continuous scalp beneath the inherited sculpted locks closes all
        # root gaps. Its front edge remains beneath the fringe.
        vs=[];fs=[];N=64;R=18
        for j in range(R+1):
            for i in range(N):
                a=TAU*i/N;angle=abs((a+math.pi)%(TAU)-math.pi);front=1-smooth((angle-1.30)/.65);low=-.035+.155*front;z=low+(.232-low)*j/R;wx,dy,cy=self.prof(z)
                x=(wx+.004)*math.sin(a);y=cy-(dy+.004)*math.cos(a);vs.append(self.world((x,y,z)))
        for j in range(R):
            for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
        fs.append(tuple(R*N+i for i in range(N)))
        m=bpy.data.materials[self.s['name']+' / chestnut hair'];mesh(self.s['name']+'_Scalp',vs,fs,m,self.rig)
    def make_nose(self):
        vs=[];fs=[];N=32;R=18;cy=self.surface(0,-.044)+.010
        for j in range(R+1):
            a=math.pi*j/R
            for i in range(N):
                t=TAU*i/N;vs.append(self.world((.022*math.sin(a)*math.cos(t),cy+.026*math.sin(a)*math.sin(t),-.044+.018*math.cos(a))))
        for j in range(R):
            for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
        o=mesh(self.s['name']+'_Nose',vs,fs,self.skin,self.rig);a=o.data.color_attributes.new(name='SkinColor',type='BYTE_COLOR',domain='POINT')
        for v,c in zip(o.data.vertices,a.data):
            front=smooth((cy-(v.co.y-self.s['cy'])/self.s['scale'])/.02);base=np.array(rgba(self.s['skin']));warm=np.array(rgba('#E2A17B'));c.color=tuple(base*(1-front*.65)+warm*front*.65)
    def make_neck(self):
        vs=[];fs=[];ws=[];N=32;R=12;bottom=self.s['neck']-.083;top=self.s['ez']-.078*self.s['scale'];cx=self.s['cx'];cy=self.s['cy']-.025
        for j in range(R+1):
            t=j/R;z=bottom+(top-bottom)*t;flare=(1-t)**3 if self.s['child'] else 0;rx=(.046+.016*flare)*self.s['scale'];ry=(.041+.017*flare)*self.s['scale']
            for i in range(N):
                a=TAU*i/N;vs.append((cx+rx*math.sin(a),cy-ry*math.cos(a),z));f=smooth((t-.35)/.65);ws.append({'Neck':1-f,'Head':f})
        for j in range(R):
            for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
        fs.append(tuple(reversed(range(N))));fs.append(tuple(R*N+i for i in range(N)))
        o=mesh(self.s['name']+'_Neck',vs,fs,self.skin,self.rig,ws);a=o.data.color_attributes.new(name='SkinColor',type='BYTE_COLOR',domain='POINT')
        for c in a.data:c.color=rgba(self.s['skin'])
    def make_eyes(self):
        for side in (-1,1):
            suffix='.L' if side>0 else '.R';vs=[];fs=[];uvs=[];segments=32;rings=16
            for j in range(rings+1):
                a=math.pi*j/rings
                for i in range(segments):
                    t=TAU*i/segments;vs.append(self.world((side*self.eye_x+.035*math.sin(a)*math.cos(t),self.eye_y-.027*math.cos(a),.038*math.sin(a)*math.sin(t))))
            for j in range(rings):
                for i in range(segments):fs.append((j*segments+i,j*segments+(i+1)%segments,(j+1)*segments+(i+1)%segments,(j+1)*segments+i))
            mesh(self.s['name']+'_Eye'+suffix,vs,[tuple(reversed(f)) for f in fs],self.ivory,self.rig,[{'Eye'+suffix:1}]*len(vs))
            # Concentric spherical iris, with no ring of exposed eyeball sticking out.
            vs=[];fs=[];mids=[];rads=[.0235*j/16 for j in range(17)]
            for rad in rads:
                for i in range(segments):
                    t=TAU*i/segments;x=side*self.eye_x+rad*math.cos(t);z=.0015+rad*1.06*math.sin(t);p=Vector(self.eye_point(x,z,side));p.y-=.00085;vs.append(self.world(p))
            for j in range(len(rads)-1):
                for i in range(segments):fs.append((j*segments+i,j*segments+(i+1)%segments,(j+1)*segments+(i+1)%segments,(j+1)*segments+i));mids.append(1 if rads[j]<.0165 else (2 if rads[j]>.022 else 0))
            iris=mesh(self.s['name']+'_Iris'+suffix,vs,[tuple(reversed(f)) for f in fs],self.iris,self.rig,[{'Eye'+suffix:1}]*len(vs));iris.data.materials.append(self.pupil);iris.data.materials.append(self.browmat)
            for p,mi in zip(iris.data.polygons,mids):p.material_index=mi
            for index,(dx,dz,r) in enumerate([(-.007,.010,.0042),(.008,-.007,.0017)]):
                vs=[];fs=[]
                for rr in [0,1]:
                    for i in range(16):
                        t=TAU*i/16;x=side*self.eye_x+dx+rr*r*math.cos(t);z=dz+rr*r*math.sin(t);p=Vector(self.eye_point(x,z,side));p.y-=.00135;vs.append(self.world(p))
                for i in range(16):fs.append((i,16+i,16+(i+1)%16,(i+1)%16))
                mesh(self.s['name']+'_Catchlight'+suffix+str(index),vs,fs,self.sparkle,self.rig,[{'Eye'+suffix:1}]*len(vs))
            # Tapered upper lid margin, carried by the same blink targets.
            vs=[];fs=[];ws=[];targets={k:[] for k in SHAPES}
            for i in range(25):
                t=math.pi*i/24;x=side*self.eye_x+self.eye_rx*math.cos(t);z=self.eye_rz*.85*math.sin(t)
                for j in range(2):
                    p=Vector(self.eye_point(x,z+j*.0016*math.sin(t),side));p.y-=.00105;vs.append(self.world(p));ws.append({'LidUpper'+suffix:.8,'Head':.2})
                    for k in SHAPES:
                        q=p.copy()
                        if k==('Blink_L' if side>0 else 'Blink_R'):
                            q=Vector(self.eye_point(x,-.003+.003*math.cos(t)**2+j*.0016*math.sin(t),side));q.y-=.0052
                        if k=='Smile':q.z-=.0035*math.sin(t)
                        targets[k].append(self.world(q))
            for i in range(24):fs.append((2*i,2*i+2,2*i+3,2*i+1))
            o=mesh(self.s['name']+'_LidMargin'+suffix,vs,fs,self.browmat,self.rig,ws);keys(o,targets)
    def make_mouth(self):
        vs=[];fs=[];ws=[];targets={k:[] for k in SHAPES};angles=self.mouthangles;N=len(angles)
        for step in range(5):
            f=step/4
            for t in angles:
                p=self.mouth_point(t,'Basis');skin_weights=self.weights(p,('mouth',t,1));p.y+=.0004+.032*f;p.x*=1-.35*f;p.z=self.mouthz+(p.z-self.mouthz)*(1-.2*f)
                vs.append(self.world(p));ws.append(skin_weights)
                for k in SHAPES:
                    q=self.mouth_point(t,k);q.y+=.0004+.032*f;q.x*=1-.35*f;q.z=self.mouthz+(q.z-self.mouthz)*(1-.2*f);targets[k].append(self.world(q))
        for j in range(4):
            for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
        fs.append(tuple(4*N+i for i in reversed(range(N))))
        oral=mesh(self.s['name']+'_MouthCavity',vs,fs,self.mouthmat,self.rig,ws);keys(oral,targets)
        for kind in ['Teeth','Tongue']:
            vs=[];fs=[];ws=[];targets={k:[] for k in SHAPES}
            for j in range(3):
                for i in range(17):
                    x=(i/16*2-1)*.030;t=math.acos(x/self.mw);t=t if kind=='Teeth' else -t
                    p=self.mouth_point(t,'Basis');ws.append(self.weights(p,('mouth',t,1)));p.y+=.004+j*.004;p.z+=(-.0006*j if kind=='Teeth' else .0005*j)
                    vs.append(self.world(p))
                    for k in SHAPES:
                        q=self.mouth_point(t,k);q.y+=.004+j*.004
                        opened=k in ('Smile','Mouth_A','Mouth_E','Mouth_O','Surprised')
                        q.z+=(-.003*j if kind=='Teeth' else .002*j) if opened else (-.0006*j if kind=='Teeth' else .0005*j)
                        targets[k].append(self.world(q))
            for j in range(2):
                for i in range(16):a=j*17+i;fs.append((a,a+1,a+18,a+17))
            o=mesh(self.s['name']+'_'+kind,vs,fs,self.teethmat if kind=='Teeth' else self.tonguemat,self.rig,ws);keys(o,targets)
    def make_brows(self):
        for side in (-1,1):
            vs=[];fs=[];ws=[];target={k:[] for k in SHAPES};suffix='.L' if side>0 else '.R'
            for i in range(17):
                t=i/16;x=side*(.028+.067*t);z=.050+.012*math.sin(math.pi*t)-.004*t;r=.006*(.25+.75*math.sin(math.pi*t))
                if self.s['gender']=='man':r*=1.25
                y=self.surface(x,z)-.002
                for j in range(6):
                    a=TAU*j/6;p=Vector((x,y+math.cos(a)*r*.8,z+math.sin(a)*r));vs.append(self.world(p));ws.append({'BrowInner'+suffix:1-t,'BrowOuter'+suffix:t})
                    for k in SHAPES:
                        q=p.copy()
                        if k=='Surprised':q.z+=.013
                        if k=='Worried':q.z+=.012*(1-t)-.003*t
                        if k=='Smile':q.z+=.002
                        target[k].append(self.world(q))
            for i in range(16):
                for j in range(6):a=i*6+j;b=i*6+(j+1)%6;fs.append((a,b,b+6,a+6))
            fs.append(tuple(reversed(range(6))));fs.append(tuple(96+j for j in range(6)))
            o=mesh(self.s['name']+'_Brow'+suffix,vs,fs,self.browmat,self.rig,ws);keys(o,target)
    def make_ears(self):
        for side in (-1,1):
            vs=[];fs=[];segments=24;rings=12
            for j in range(rings+1):
                a=math.pi*j/rings
                for i in range(segments):
                    t=TAU*i/segments;x=side*(.155+.028*math.sin(a)*math.cos(t));z=-.024+.041*math.cos(a);y=-.006+.022*math.sin(a)*math.sin(t)
                    vs.append(self.world((x,y,z)))
            for j in range(rings):
                for i in range(segments):fs.append((j*segments+i,j*segments+(i+1)%segments,(j+1)*segments+(i+1)%segments,(j+1)*segments+i))
            o=mesh(self.s['name']+'_Ear'+('.L' if side>0 else '.R'),vs,fs,self.skin,self.rig)
            attr=o.data.color_attributes.new(name='SkinColor',type='BYTE_COLOR',domain='POINT')
            for d in attr.data:d.color=rgba(self.s['skin'])

def source_parts(s):
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE/(s['source']+'.blend')))
    bpy.context.preferences.filepaths.save_version=0
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    rig.name=s['name']+'_Rig';body.name=s['name']+'_GarmentsBody'
    if body.data.shape_keys:body.shape_key_clear()
    for o in list(bpy.context.scene.objects):
        if o not in (body,rig):bpy.data.objects.remove(o,do_unlink=True)
    template=body;hs=s
    if s.get('hair_source'):
        with bpy.data.libraries.load(str(SOURCE/(s['hair_source']+'.blend')),link=False) as (src,dst):dst.objects=['Komsu']
        template=dst.objects[0];hs=dict(cx=.0205,cy=-.056,ez=1.0557,scale=1.,gender='girl')
    image=next(n.image for m in template.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
    pix=np.array(image.pixels[:],dtype=np.float32).reshape(image.size[1],image.size[0],4);uv=template.data.uv_layers.active;cols={}
    for loop in template.data.loops:
        u,v=uv.data[loop.index].uv;cols[loop.vertex_index]=pix[min(image.size[1]-1,int(v*(image.size[1]-1))),min(image.size[0]-1,int(u*(image.size[0]-1))),:3]
    # Copy the original scalp/locks only. Eyebrows and all old facial surface
    # are excluded. A closed new skull covers the root boundary from every view.
    hair=template.copy();hair.data=template.data.copy();bpy.context.scene.collection.objects.link(hair);hair.name=s['name']+'_SculptedHair';hair.parent=rig;hair.modifiers.clear();mod=hair.modifiers.new('Head skin','ARMATURE');mod.object=rig
    if hair.data.shape_keys:hair.shape_key_clear()
    keep=set()
    for v in template.data.vertices:
        x=(v.co.x-hs['cx'])/hs['scale'];z=(v.co.z-hs['ez'])/hs['scale'];y=(v.co.y-hs['cy'])/hs['scale'];c=cols[v.index]
        frontal=abs(x)<.143 and y<-.095 and z<.093
        ishair=(float(c.mean())<.43 and z>(-.21 if s['gender']=='woman' else -.065) and not frontal) or z>.139
        if ishair:keep.add(v.index)
    bm=bmesh.new();bm.from_mesh(hair.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in keep],context='VERTS');bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00006);bm.to_mesh(hair.data);bm.free()
    if template!=body:
        for v in hair.data.vertices:
            v.co=(s['cx']+(v.co.x-hs['cx'])*s['scale']/hs['scale'],s['cy']+(v.co.y-hs['cy'])*s['scale']/hs['scale'],s['ez']+(v.co.z-hs['ez'])*s['scale']/hs['scale'])
        bpy.data.objects.remove(template,do_unlink=True)
    hair.vertex_groups.clear();g=hair.vertex_groups.new(name='Head');g.add(list(range(len(hair.data.vertices))),1,'REPLACE')
    bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,s['neck']),plane_no=(0,0,1),clear_outer=True,clear_inner=False,dist=.000001);bm.to_mesh(body.data);bm.free()
    neck_image=next(n.image for m in body.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
    neck_pixels=np.array(neck_image.pixels[:],dtype=np.float32).reshape(neck_image.size[1],neck_image.size[0],4);neck_colors={}
    for loop in body.data.loops:
        u,v=body.data.uv_layers.active.data[loop.index].uv;neck_colors[loop.vertex_index]=neck_pixels[int(v*(neck_image.size[1]-1)),int(u*(neck_image.size[0]-1)),:3]
    discard=[]
    for v in body.data.vertices:
        c=neck_colors.get(v.index,(0,0,0));skin=c[0]>c[1]*1.05 and (s['gender']!='woman' or c[0]<c[1]*1.65)
        if v.co.z>s['neck']-.080 and abs(v.co.x-s['cx'])<.095*s['scale'] and skin:discard.append(v.index)
    # Adult collars share the source skin's warm texture colours. Preserve
    # their complete stitched rim; the new neck bridges the original cut.
    if not s['child']:discard=[]
    bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.verts[i] for i in discard],context='VERTS');bm.to_mesh(body.data);bm.free()
    if not s['child']:
        # Tuck the old cut neck inside the continuous new neck without deleting
        # the collar's connected topology or stretching it onto the chin.
        for v in body.data.vertices:
            if v.co.z>s['neck']-.025 and abs(v.co.x-s['cx'])<.09*s['scale']:
                dx=v.co.x-s['cx'];dy=v.co.y-(s['cy']-.025);radius=math.sqrt((dx/(.040*s['scale']))**2+(dy/(.035*s['scale']))**2)
                if radius>1:v.co.x=s['cx']+dx/radius;v.co.y=s['cy']-.025+dy/radius
    # Gentle spatial smoothing removes high-frequency generated surface noise.
    for o,target in [(body,12500),(hair,4200)]:
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00008);bm.to_mesh(o.data);bm.free()
        if o==hair:
            activate(o)
            # Close cut hair roots and polish the silhouette into a solid sculpt.
            solid=o.modifiers.new('Closed hair roots','SOLIDIFY');solid.thickness=.004;solid.offset=-1;bpy.ops.object.modifier_apply(modifier=solid.name)
            remesh=o.modifiers.new('Hair surface repair','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.0035;remesh.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=remesh.name)
            bm=bmesh.new();bm.from_mesh(o.data);unseen=set(bm.verts);parts=[]
            while unseen:
                start=unseen.pop();part={start};stack=[start]
                while stack:
                    v=stack.pop()
                    for e in v.link_edges:
                        v2=e.other_vert(v)
                        if v2 in unseen:unseen.remove(v2);part.add(v2);stack.append(v2)
                parts.append(part)
            if parts:
                threshold=max(35,max(len(p) for p in parts)*.008)
                bmesh.ops.delete(bm,geom=[v for p in parts if len(p)<threshold for v in p],context='VERTS')
            bm.to_mesh(o.data);bm.free()
        activate(o);m=o.modifiers.new('Surface cleanup','SMOOTH');m.factor=.25;m.iterations=2;bpy.ops.object.modifier_apply(modifier=m.name)
        tri=sum(len(p.vertices)-2 for p in o.data.polygons)
        if tri>target:
            d=o.modifiers.new('Mobile topology budget','DECIMATE');d.ratio=target/tri;d.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=d.name)
        recalc(o.data)
    hair.vertex_groups.clear();g=hair.vertex_groups.new(name='Head');g.add(list(range(len(hair.data.vertices))),1,'REPLACE')
    # Hair is sculpted geometry; the new shared chestnut material removes
    # baked highlights and grey photographic noise from the former texture.
    hair.data.materials.clear();hair.data.materials.append(mat(s['name']+' / chestnut hair','#54301E',.58))
    for p in hair.data.polygons:p.material_index=0
    # Keep the source clothing seams and UVs, with a coherent deeper teal.
    for m in body.data.materials:
        if not m or not m.use_nodes:continue
        p=m.node_tree.nodes.get('Principled BSDF');link=next((l for l in m.node_tree.links if l.to_socket==p.inputs['Base Color']),None)
        p.inputs['Roughness'].default_value=.85;p.inputs['Specular IOR Level'].default_value=.15
        if not link:continue
        source=link.from_socket
        if s['name'] in ('Can','Ece'):
            sep=m.node_tree.nodes.new('ShaderNodeSeparateColor');m.node_tree.links.new(source,sep.inputs[0])
            sub=m.node_tree.nodes.new('ShaderNodeMath');sub.operation='SUBTRACT';m.node_tree.links.new(sep.outputs[1],sub.inputs[0]);m.node_tree.links.new(sep.outputs[0],sub.inputs[1])
            test=m.node_tree.nodes.new('ShaderNodeMath');test.operation='GREATER_THAN';m.node_tree.links.new(sub.outputs[0],test.inputs[0]);test.inputs[1].default_value=.03
            mul=m.node_tree.nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.inputs[0].default_value=1;m.node_tree.links.new(source,mul.inputs[1]);mul.inputs[2].default_value=(.23,.45,.5,1) if s['name']=='Can' else (2,.25,.18,1)
            mix=m.node_tree.nodes.new('ShaderNodeMixRGB');m.node_tree.links.new(test.outputs[0],mix.inputs[0]);m.node_tree.links.new(source,mix.inputs[1]);m.node_tree.links.new(mul.outputs[0],mix.inputs[2]);m.node_tree.links.new(mix.outputs[0],p.inputs['Base Color'])
    if s['child']:
        # Recolour at texture resolution, never across coarse triangle edges.
        image=next(n.image for m in body.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
        m=mat(s['name']+' / tailored cloth atlas','#FFFFFF',.82);nodes=m.node_tree.nodes;links=m.node_tree.links
        tex=nodes.new('ShaderNodeTexImage');tex.image=image;source=tex.outputs['Color']
        sep=nodes.new('ShaderNodeSeparateColor');links.new(source,sep.inputs[0]);r,g,b=sep.outputs[:3]
        def calc(op,a,c):
            n=nodes.new('ShaderNodeMath');n.operation=op
            for socket,value in zip(n.inputs[:2],(a,c)):
                if isinstance(value,(int,float)):socket.default_value=value
                else:links.new(value,socket)
            return n.outputs[0]
        mask=calc('MULTIPLY',calc('GREATER_THAN',g,calc('MULTIPLY',r,1.5)),calc('GREATER_THAN',g,calc('MULTIPLY',b,1.08)))
        mask=calc('MULTIPLY',mask,calc('GREATER_THAN',g,.08))
        bw=nodes.new('ShaderNodeRGBToBW');links.new(source,bw.inputs[0]);shade=calc('ADD',calc('MULTIPLY',calc('DIVIDE',bw.outputs[0],.42),.35),.65);shade=calc('MINIMUM',calc('MAXIMUM',shade,.70),1.25)
        target=nodes.new('ShaderNodeMixRGB');target.blend_type='MULTIPLY';target.inputs[0].default_value=1;target.inputs[1].default_value=rgba('#157F88' if s['name']=='Can' else '#D97760');links.new(shade,target.inputs[2])
        mix=nodes.new('ShaderNodeMixRGB');links.new(mask,mix.inputs[0]);links.new(source,mix.inputs[1]);links.new(target.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],nodes['Principled BSDF'].inputs['Base Color'])
        nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.15
        body.data.materials.clear();body.data.materials.append(m)
        for p in body.data.polygons:p.material_index=0
    return body,hair,rig

def face_rig(h):
    rig=h.rig;activate(rig);bpy.ops.object.mode_set(mode='EDIT');bones=rig.data.edit_bones
    def add(name,head,tail,parent='FaceRoot'):
        b=bones.new(name);b.head=h.world(head);b.tail=h.world(tail);b.parent=bones[parent];b.use_deform=True
    add('FaceRoot',(0,.015,-.05),(0,-.025,-.05),'Head')
    add('Jaw',(0,.005,-.061),(0,-.13,-.13))
    add('LipUpper',(0,-.177,-.078),(0,-.197,-.078));add('LipLower',(0,-.177,-.09),(0,-.197,-.09),'Jaw')
    for side in (-1,1):
        suf='.L' if side>0 else '.R';x=side*h.eye_x
        add('Eye'+suf,(x,h.eye_y,0),(x,h.eye_y-.04,0))
        for name,z in [('LidUpper',.020),('LidLower',-.020)]:add(name+suf,(x,h.eye_y-.025,z),(x,h.eye_y-.045,z))
        for name,xx in [('BrowInner',.041),('BrowOuter',.092)]:add(name+suf,(side*xx,-.160,.057),(side*xx,-.180,.057))
        add('LipCorner'+suf,(side*.048,-.164,-.075),(side*.048,-.184,-.075))
        add('Cheek'+suf,(side*.108,-.15,-.050),(side*.108,-.17,-.05))
    bpy.ops.object.mode_set(mode='OBJECT');rig.show_in_front=True
    coll=rig.data.collections.new('Face controls')
    for b in rig.data.bones:
        if b.name not in ['Hips','Spine','Chest','Neck','Head'] and not b.name.startswith(('Left','Right')):coll.assign(b)

def shorten_child(s,rig,objects):
    amount=s.get('body_shorten',0)
    if not amount:return
    neck=s['neck'];factor=(neck-amount)/neck
    def warp(p):
        p=p.copy();p.z=p.z*factor if p.z<neck else p.z-amount
        if p.z<neck-amount:p.x=s['cx']+(p.x-s['cx'])*.90
        return p
    for o in objects:
        if o.type!='MESH':continue
        if o.data.shape_keys:
            for k in o.data.shape_keys.key_blocks:
                for v in k.data:v.co=warp(v.co)
        else:
            for v in o.data.vertices:v.co=warp(v.co)
    activate(rig);bpy.ops.object.mode_set(mode='EDIT')
    for b in rig.data.edit_bones:b.head=warp(b.head);b.tail=warp(b.tail)
    bpy.ops.object.mode_set(mode='OBJECT')

def stage(name,head_z,height):
    sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=32;sc.cycles.use_denoising=True
    sc.world=bpy.data.worlds.new('Warm neutral studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.63,.69,.73,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.35
    floor=mat('Studio / warm ivory','#DBD8D0',.85);bpy.ops.mesh.primitive_plane_add(size=200);o=bpy.context.object;o.name='STUDIO_Floor';o.data.materials.append(floor)
    for n,pos,power,size in [('Key',(-3,-4,5),650,3),('Fill',(3,-2,3),110,3),('Rim',(1,3,4),450,3)]:
        d=bpy.data.lights.new('STUDIO_'+n,'AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new(d.name,d);sc.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
    d=bpy.data.cameras.new('STUDIO_Camera');cam=bpy.data.objects.new(d.name,d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO';d.ortho_scale=height*1.18;cam.location=(.35,-5,height*.57);cam.rotation_euler=(Vector((0,0,height*.50))-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast';sc.render.resolution_x=760;sc.render.resolution_y=960;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
    return cam

def report_and_save(s,rig):
    folder=OUT/s['name'];folder.mkdir(parents=True,exist_ok=True)
    obs=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]
    rep={'name':s['name'],'source_body_hair':str(SOURCE/(s['source']+'.blend')),'status':'visual_review_draft','new_geometry':['quad head','inset eyes','looped eyelids','mouth cavity','teeth','tongue','brows','ears'],'body_bones':21,'total_bones':len(rig.data.bones),'expressions':SHAPES,'objects':[]}
    for o in obs:
        rep['objects'].append(dict(name=o.name,vertices=len(o.data.vertices),triangles=sum(len(p.vertices)-2 for p in o.data.polygons),max_influences=max((len([w for w in v.groups if w.weight>1e-5]) for v in o.data.vertices),default=0)))
    rep['triangles']=sum(o['triangles'] for o in rep['objects']);rep['vertices']=sum(o['vertices'] for o in rep['objects'])
    (folder/'Character.json').write_text(json.dumps(rep,indent=2),encoding='utf8')
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(s['name']+'.blend')))
    print('AUTHORED',s['name'],rep['triangles'],'triangles',rep['total_bones'],'bones',flush=True)
    return folder

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--name',default='Can',choices=SPECS);parser.add_argument('--face',action='store_true');parser.add_argument('--no-render',action='store_true');args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    s=dict(SPECS[args.name],name=args.name);body,hair,rig=source_parts(s);h=Head(s,rig);face_rig(h);h.build()
    sys.path.insert(0,str(pathlib.Path(__file__).parent))
    from fit_hair import fit_meshes
    fit_meshes(args.name,s)
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];shorten_child(s,rig,objects)
    height=max(v.co.z for o in objects for v in o.data.vertices);cam=stage(args.name,s['ez'],height);folder=report_and_save(s,rig)
    if not args.no_render:
        sc=bpy.context.scene;sc.render.filepath=str(folder/'FullBody.png');bpy.ops.render.render(write_still=True)
        cam.data.ortho_scale=.55*s['scale'];z=s['ez']-s.get('body_shorten',0)+.015;cam.location=(s['cx'], -5,z);cam.rotation_euler=(Vector((s['cx'],0,z))-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.resolution_x=900;sc.render.resolution_y=900;sc.render.filepath=str(folder/'Face.png');bpy.ops.render.render(write_still=True)

if __name__=='__main__':main()
