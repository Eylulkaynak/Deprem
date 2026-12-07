"""Original editable toys for the ordinary-day carrying lesson. Metre-scale authored assets."""
import importlib.util,pathlib,bpy,sys,uuid
here=pathlib.Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('yy_art',here/'build_original_art.py')
art=importlib.util.module_from_spec(spec);spec.loader.exec_module(art)
def pos(p):return(p[0],-p[2],p[1])
def box(n,p,s,m,b=.02):return art.box(n,pos(p),(s[0],s[2],s[1]),m,b)
def curve(n,ps,r,m):return art.curve(n,[pos(p) for p in ps],r,m)

art.reset()
sys.path.insert(0,str(here))
import build_playbag
bpy.context.preferences.filepaths.save_version=0
build_playbag.make(art)
temporary=art.MODELS/('.IntroToyKit-'+uuid.uuid4().hex+'.fbx')
try:
    art.export('IntroToyKit','Props',temporary)
    temporary.replace(art.MODELS/'IntroToyKit.fbx')
finally:
    temporary.unlink(missing_ok=True)

if '--bag-only' in sys.argv:
    print('EXPORTED EFE PLAY BAG',flush=True)
    sys.exit(0)

art.reset()
box('LowToyShelfTop',(0,.54,0),(.86,.055,.26),'wood',.025)
for x in (-.32,.32):
    for z in (-.065,.065):box('RoundedShelfLeg',(x,.255,z),(.055,.51,.055),'tealDark',.015)
box('ShelfLowerBrace',(0,.17,0),(.67,.035,.10),'cream',.012)
art.export('IntroToyStand','Props')

art.reset()
for i in range(3):
    cushion=box('SoftPlayCushion',(0,.11+i*.215,0),(.46,.21,.24),('coral','cream','teal')[i],.065)
    box('WovenCushionSeam',(0,.11+i*.215,-.119),(.34,.013,.010),'cream' if i!=1 else 'coral',.004)
art.export('IntroCushionStack','Props')
print('INTRO PLAY KIT, LOW STAND AND SOFT CUSHIONS EXPORTED',flush=True)
