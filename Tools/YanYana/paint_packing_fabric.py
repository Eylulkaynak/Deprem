"""Paint the shared sRGB print sheet for FamilyPackingKit. Run with Python and Pillow."""
from pathlib import Path
import math

ROOT = Path(__file__).resolve().parents[2]
ATLAS = ROOT / 'Assets/YanYana/Art/Textures/FamilyPackingPrint.png'
COLOURS = {
    'canvas':'#267E7D', 'gusset':'#245D62', 'web':'#D4A366', 'leather':'#A86C48',
    'cream':'#F5E7C8', 'ink':'#263E44', 'brass':'#D8AE65', 'linen':'#DAC8A5',
    'coral':'#C85E48', 'amber':'#E4AF49', 'water':'#75C3C2', 'glass':'#AEDAD1',
    'navy':'#36596B', 'silver':'#B9C7BE', 'fox':'#CD7648', 'sage':'#849C83',
    'lining':'#E5DCC1', 'patch':'#EFDBAE', 'watermark':'#EEE4C7', 'wrapper':'#CC824E',
    'medicine':'#B84E40', 'tuner':'#335056', 'blanket':'#829EA3', 'idcard':'#EFDCB5',
    'strap':'#D0A16C', 'zip':'#314F50', 'waste':'#A5745A', 'rubber':'#453F39',
    'grille':'#315258', 'wool':'#D38A53','label':'#EEDAB2','spruce':'#315D54',
}
SUPPLIES=('Water','Radio','Flashlight','FirstAid','Blanket','Food','FamilyCard','Whistle','ComfortFox')
NAMES = list(COLOURS)+['Stamp'+key for key in SUPPLIES]

def paint():
    from PIL import Image, ImageChops, ImageDraw
    size=256
    atlas=Image.new('RGB',(8*size,8*size),COLOURS['linen'])
    grains={}
    for fabric,amplitude in ((True,2.1),(False,.58)):
        pixels=bytes(round(128+amplitude*(math.sin(x*.97)*math.cos(y*1.36)+.55*math.cos(y*2.39))) for y in range(size) for x in range(size))
        mask=Image.frombytes('L',(size,size),pixels)
        grains[fabric]=Image.merge('RGB',(mask,mask,mask))
    def tile(name):
        im=Image.new('RGB',(size,size),COLOURS.get(name,COLOURS['linen']))
        d=ImageDraw.Draw(im)
        P=lambda points: [(round(x*size),round(y*size)) for x,y in points]
        def polygon(points,c): d.polygon(P(points),fill=c)
        def line(points,c,w=.014): d.line(P(points),fill=c,width=max(1,round(w*size)),joint='curve')
        def oval(x,y,rx,ry,c):d.ellipse(P([(x-rx,y-ry),(x+rx,y+ry)]),fill=c)
        def rect(x0,y0,x1,y1,c):d.rectangle(P([(x0,y0),(x1,y1)]),fill=c)
        def stitch(y,c,step=.085):
            for i in range(math.ceil(1/step)):line([(i*step,y),(i*step+step*.55,y)],c,.012)
        dark=COLOURS['gusset']; cream=COLOURS['cream']; light='#E6CA9A'
        if name=='lining':
            for i in range(1,5):
                for j in range(32):line([(i/5,j/32),(i/5,(j+.59)/32)],'#A59776',.006)
            for j in range(1,6):stitch(j/6,'#A59776',.034)
        if name=='patch':
            rect(.045,.065,.955,.94,'#C7A773');rect(.076,.10,.924,.90,'#EBD6A5')
            oval(.70,.38,.106,.119,'#CC7049')
            polygon([(0,.82),(.23,.69),(.53,.77),(.83,.59),(1,.62),(1,.9),(0,.9)],'#89A395')
            rect(.359,.53,.403,.84,'#7B543C')
            for top,bottom,r in [(.16,.44,.13),(.32,.60,.19),(.46,.72,.24)]:
                polygon([(.38,top),(.38+r,bottom),(.38-r,bottom)],'#28574E')
        if name=='watermark':
            for y,c in [(.13,'#317677'),(.79,'#8ABBB0'),(.86,'#317677')]:
                line([(i/48,y+.025*math.sin(i/48*math.tau*3)) for i in range(49)],c,.022)
            polygon([(.5,.17),(.568,.46),(.561,.59),(.514,.69),(.469,.67),(.430,.55),(.441,.42)],'#317B88')
            oval(.468,.51,.013,.057,'#B6E5DA')
        if name=='wrapper':
            rect(0,.05,1,.15,'#F2C07B');rect(0,.82,1,.98,'#93563C')
            polygon([(.03,.28),(.72,.18),(.97,.63),(.26,.78)],'#F1D99A')
            for x in (.38,.56,.70):
                line([(x-.08,.70),(x+.06,.34)],'#74573A',.018)
                for j in range(3):
                    y=.42+j*.075;xx=x+.045-j*.025
                    oval(xx-.044,y,.049,.028,'#AD743B');oval(xx+.033,y+.026,.045,.026,'#AD743B')
        if name=='medicine':
            stitch(.12,'#E6A086');stitch(.88,'#E6A086')
            rect(.405,.23,.595,.77,cream);rect(.23,.405,.77,.595,cream)
        if name=='tuner':
            for i in range(17):
                x=.07+i*.054
                line([(x,.23),(x,.60 if i%4==0 else .44)],'#EBDDAB',.012)
            line([(.10,.74),(.91,.74)],'#78A9A0',.02);rect(.619,.13,.64,.78,'#F19C59')
        if name=='blanket':
            for x in (.15,.23,.72,.80):
                rect(x,0,x+.038,1,'#D5BC94')
            for y in (.12,.26,.62,.78):
                rect(0,y,1,y+.036,'#577C83')
        if name=='idcard':
            rect(.025,.025,.975,.13,dark);rect(.08,.81,.86,.84,'#B79D76')
            for x,h,hair,shirt in [(.30,.49,'#594139','#AE704D'),(.51,.47,'#443D34','#47817E'),(.70,.57,'#6D4A38','#BB8658')]:
                oval(x,h+.14,.123,.105,shirt);oval(x,h-.02,.091,.113,hair);oval(x,h+.006,.071,.079,'#E8B78B')
                oval(x-.027,h+.009,.009,.011,dark);oval(x+.028,h+.009,.009,.011,dark)
        if name in ('web','strap'):
            for y in (.08,.90):stitch(y,'#ECD1A3',.065)
            for y in (.19,.8):line([(0,y),(1,y)],'#BD8C60',.008)
        if name=='zip':
            for i in range(16):
                x=i/16;rect(x,.24,x+.037,.47,'#CFB384');rect(x+.023,.52,x+.059,.76,'#B49B75')
        if name=='grille':
            for j in range(12):
                for i in range(15):oval((i+.5+(j%2)*.42)/16,(j+.55)/12,.012,.023,'#182F36')
        if name=='label':
            for y in (.22,.40,.64,.77):line([(.12,y),(.87 if y<.5 else .62,y)],'#9D8766',.016)
        if name.startswith('Stamp'):
            item=name[5:];ink='#847961'
            def roundedbox(x,y,xx,yy,rad): d.rounded_rectangle(P([(x,y),(xx,yy)]),radius=round(rad*size),outline=ink,width=6)
            def loop(points):line(points+[points[0]],ink,.024)
            if item=='Water':
                loop([(.42,.12),(.58,.12),(.58,.23),(.65,.31),(.65,.80),(.62,.86),(.38,.86),(.35,.80),(.35,.31),(.42,.23)])
                line([(.36,.43),(.64,.43)],ink);line([(.36,.64),(.64,.64)],ink);oval(.50,.55,.046,.065,ink)
            if item=='Radio':
                roundedbox(.12,.31,.88,.77,.06);roundedbox(.27,.22,.72,.37,.036)
                rect(.20,.49,.49,.67,ink);oval(.71,.58,.069,.069,ink);line([(.19,.41),(.82,.41)],ink)
            if item=='Flashlight':
                loop([(.41,.19),(.62,.19),(.65,.31),(.61,.40),(.57,.48),(.57,.78),(.55,.82),(.44,.82),(.42,.78),(.42,.47),(.37,.38),(.36,.30)])
                line([(.39,.37),(.62,.37)],ink);oval(.5,.54,.04,.066,ink)
            if item=='FirstAid':
                roundedbox(.17,.33,.83,.78,.10);roundedbox(.37,.23,.64,.37,.05)
                rect(.46,.43,.54,.67,ink);rect(.39,.51,.61,.59,ink)
            if item=='Blanket':
                for y in (.38,.46,.54):roundedbox(.16,y,.83,y+.16,.07)
                rect(.36,.37,.42,.72,ink)
            if item=='Food':
                loop([(.10,.35),(.88,.35),(.91,.68),(.12,.68)]);line([(.17,.38),(.17,.64)],ink)
                for x in (.45,.59):line([(x-.09,.64),(x+.06,.40)],ink,.021);oval(x,.49,.052,.038,ink)
            if item=='FamilyCard':
                roundedbox(.12,.28,.88,.72,.05)
                for x in (.34,.50,.66):oval(x,.46,.045,.055,ink);oval(x,.56,.060,.034,ink)
            if item=='Whistle':
                loop([(.26,.64),(.23,.46),(.32,.34),(.47,.30),(.61,.36),(.65,.50),(.55,.63),(.41,.65),(.38,.76),(.23,.77)])
                roundedbox(.54,.29,.78,.63,.1);rect(.32,.51,.42,.57,ink)
            if item=='ComfortFox':
                loop([(.34,.23),(.46,.30),(.55,.30),(.68,.21),(.70,.42),(.60,.53),(.64,.71),(.58,.79),(.42,.79),(.34,.71),(.39,.54),(.28,.43)])
                for x in (.41,.57):oval(x,.40,.024,.027,ink)
                oval(.49,.47,.033,.020,ink);line([(.42,.56),(.60,.56)],ink)
        is_fabric=name.startswith('Stamp') or name in {'canvas','gusset','web','linen','lining','strap','blanket','medicine','wool','patch'}
        return ImageChops.add(im,grains[is_fabric],offset=-128)
    for i,name in enumerate(NAMES):
        atlas.paste(tile(name),(i%8*size,(7-i//8)*size))
    ATLAS.parent.mkdir(exist_ok=True,parents=True)
    atlas.resize((1024,1024),Image.Resampling.LANCZOS).save(ATLAS,optimize=True)

if __name__=='__main__':
    paint()
