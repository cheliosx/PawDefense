"""blender --background --factory-startup --python-exit-code 1 --python build_units.py
Original static miniatures. Design space: X right, -Y toward viewer, Z up, metres.
"""
import bpy
from math import sin, cos, tau, pi, sqrt, radians
from mathutils import Vector as V, Euler
from pathlib import Path
from functools import lru_cache
from io_scene_fbx import parse_fbx

OUT = Path(__file__).resolve().parent / 'Units'
OUT.mkdir(exist_ok=True)
verts, faces, rgb, smooth = [], [], [], []
cream='FFF1CD'; white='FFFEFF'; gold='FFC246'; brass='C47430'; ink='331F32'; wood='85402C'; leather='69342C'

@lru_cache(None)
def col(h):
    return tuple(int(h[i:i+2],16)/255 for i in (0,2,4))

def add(p,c,light=1):
    verts.append(tuple(p))
    rgb.append(tuple(min(1,t*light) for t in col(c))+(1.,))
    return len(verts)-1

def skin(rows,soft=True):
    def face(f):
        faces.append(f); smooth.append(soft)
    for a,b in zip(rows,rows[1:]):
        n=max(len(a),len(b))
        for j in range(n):
            i=j-1
            if len(a)==1: face((a[0],b[j],b[i]))
            elif len(b)==1: face((a[i],a[j],b[0]))
            else: face((a[i],a[j],b[j],b[i]))

def ball(c,r,h,n=12,m=8,turn=(0,0,0),shape=1):
    if isinstance(r,(int,float)): r=(r,)*3
    rot=Euler(tuple(map(radians,turn))).to_matrix()
    rows=[]
    for j in range(m+1):
        a=pi*(j/m-.5); z=sin(a); w=max(0,cos(a))**shape
        row=[]
        for i in range(n if j not in (0,m) else 1):
            t=tau*i/n
            p=rot@V((cos(t)*r[0]*w,sin(t)*r[1]*w,r[2]*z))
            row.append(add(V(c)+p,h,1+.105*z-.045*z*z))
        rows.append(row)
    skin(rows)

# Generalized tapered sweep. Each knot is x,y,z, radius[, sRGB colour].
def sweep(points,h,n=10,flat=1,ref=(0,1,0),soft=True):
    ps=[V(p[:3]) for p in points]; rows=[]; guide=V(ref)
    for i,(k,p) in enumerate(zip(points,ps)):
        d=(ps[min(len(ps)-1,i+1)]-ps[max(0,i-1)]).normalized()
        u=guide.cross(d)
        if u.length<.001: u=V((0,0,1)).cross(d)
        u.normalize(); guide=d.cross(u).normalized()
        r=k[3]; c=k[4] if len(k)>4 else h
        row=[]
        for j in range(n if r else 1):
            t=tau*j/n; v=u*cos(t)+guide*sin(t)*flat
            row.append(add(p+v*r,c,1+.08*v.z if r else 1))
        rows.append(row)
    if len(rows[0])>1: rows.insert(0,[add(ps[0],points[0][4] if len(points[0])>4 else h)])
    if len(rows[-1])>1: rows.append([add(ps[-1],points[-1][4] if len(points[-1])>4 else h)])
    skin(rows,soft)

def rod(a,b,r,h,n=8):
    sweep([(*a,r),(*b,r)],h,n)

def mirror(points,s): return [(s*p[0],*p[1:]) for p in points]

def jewel(c,r,h):
    x,y,z=c
    ball(c,(r,r*.43,r),gold,10,6)
    ball((x,y-.28*r,z),(.74*r,.46*r,.75*r),h,10,6)
    ball((x-.2*r,y-.698*r,z+.27*r),r*.165,white,7,4)

def scarf(c1,c2,hero=True):
    z=.505 if hero else .275
    r=.325 if hero else .487
    ball((0,0,z),(r,r*.9,.112),c2,20,9,turn=(0,-6,0))
    ball((0,0,z+.042),(r+.01,r*.94,.093),c1,20,9,turn=(0,5,0))
    ball((-.185,.217,z+.007),(.107,.092,.09),c1)
    sweep([(-.17,.235,z,.068),(-.28,.317,z-.044,.095),(-.408,.34,z-.065,.081),(-.49,.31,z-.045,.052),(-.524,.29,z-.026,0)],c1,10,.35)
    sweep([(-.165,.25,z,.051),(-.206,.325,z-.076,.069),(-.29,.385,z-.147,.071),(-.36,.369,z-.156,0)],c2,9,.42)

def ears(cat,bun,base):
    for s in [-1,1]:
        if bun:
            # Asymmetric lifted ears, with soft pink inlays
            a=-19*s+(5 if s==1 else 0)
            x=.205*s
            ball((x,.019,1.211),(.121,.096,.306),'EFF6FF',16,12,turn=(-7,a,0),shape=.83)
            ball((x,-.05,1.223),(.078,.036,.231),'FFABC2',14,10,turn=(-7,a,0))
        else:
            e=.0 if cat else .079
            tip=base if cat else '5C2A39'
            sweep(mirror([(.209,0,.925,.165),(.238,.001,1.029,.173),(.28,.009,1.15,.117),(.308,.022,1.212+e*.42,.084,tip),(.353,.038,1.282+e,.034,tip),(.369,.042,1.299+e,0,tip)],s),base,16,.72)
            sweep(mirror([(.235,-.106,1.026,.103),(.266,-.105,1.086,.102),(.3,-.084,1.171,.064),(.34,-.032,1.257+e*.87,0)],s),'FF9B87' if cat else 'FFD3AE',12,.32)

def pet_face(cat,bun,base):
    ball((0,0,.819),(.424,.36,.34),base,32,20,shape=.87)
    ears(cat,bun,base)
    if not cat and not bun:
        sweep([(-.049,.035,1.091,.081),(-.019,.037,1.167,.063),(-.05,.052,1.249,0)],'FF5B22',10)
        sweep([(.034,.018,1.093,.083),(.081,.021,1.157,.043),(.113,.031,1.2,0)],'FF742F',9)
    if cat:
        # Stripes track the crown front to back.
        for s in [-1,0,1]:
            x=.113*s
            knots=[]
            for i in range(19):
                t=i/18; a=-1.06+.18*abs(s)+t*(2.43-.28*abs(s))
                z=.34*cos(a)*sqrt(1-(x/.424)**2)**(1/.87)
                y=(1 if a>0 else -1)*.36*sqrt(max(0,(1-(z/.34)**2)**.87-(x/.424)**2))
                r=.041*sin(pi*t)**.54 if i not in (0,18) else 0
                knots.append((x,y*1.009,.819+z*1.009,r))
            sweep(knots,'CF6022',10,.44,(0,0,1))
    for s in [-1,1]:
        if cat:
            for i in range(2):
                z=.772+i*.09
                sweep(mirror([(.298,-.243,z-.015,0),(.359,-.186,z,.024),(.412,-.074,z+.018,.027),(.415,.068,z+.024,.025),(.367,.165,z+.014,0)],s),'D26B27',8,.6,(0,0,1))
        if not bun:
            ball((s*.097,-.301,.712),(.166,.072,.104),cream,16,9,turn=(0,-10*s,14*s))
            if not cat:
                sweep(mirror([(.151,-.3,.709,.069),(.27,-.232,.71,.093),(.369,-.152,.73,.07),(.456,-.077,.791,0)],s),cream,12,.73)
                sweep(mirror([(.207,-.196,.669,.046),(.326,-.169,.654,.051),(.418,-.093,.658,0)],s),cream,10,.65)
        x=.155*s
        ball((x,-.335,.837),(.066,.034,.084),ink if not bun else '273655',16,10,turn=(0,0,s*17))
        ball((x,-.362,.803),(.041,.012,.032),'884333' if not bun else '4782AB',10,6,turn=(0,0,s*17))
        ball((x-.015,-.369-.005*s,.864),.021,white,10,6)
        ball((x+.021,-.367+.005*s,.816),.009,'FFECC1',8,5)
        ball((s*.242,-.299,.757),(.053,.012,.024),'FF9793' if bun else 'FF9670',12,6,turn=(0,0,27*s))
        sweep(mirror([(0,-.38,.741,.009),(.029,-.378,.712,.009),(.051,-.374,.712,.008),(.069,-.375,.729,0)],s),ink,7)
        if not bun: ball((.155*s,-.303,.955),(.047,.013,.015),cream,10,5,turn=(0,11*s,19*s))
    if bun: ball((0,-.341,.722),(.118,.036,.067),white,14,7)
    ball((0,-.38,.755),(.033,.021,.023),'C5626E' if bun else '512438',12,7)

# Alpha encodes rigid motion groups in the hero vertex shader.
def motion(start, group):
    for i in range(start,len(rgb)):
        rgb[i]=(*rgb[i][:3],group)

def bow():
    start=len(verts)
    # The bent bow sits on the opposite flank to the quiver.
    a=(-.415,-.31,.19); b=(-.581,-.164,.94)
    sweep([(*a,.017,gold),(-.492,-.326,.252,.028),(-.569,-.345,.378,.033),(-.595,-.33,.503,.03),(-.628,-.307,.62,.033),(-.634,-.246,.761,.032),(-.612,-.184,.884,.023),(*b,.014,gold)],wood,10)
    rod(a,b,.006,cream,6)
    for p in [a,b]: ball(p,.029,gold,9,6)
    rod((-.588,-.338,.463),(-.627,-.31,.618),.043,leather)
    for z in (.469,.608): ball((-.589-.25*(z-.469),-.336+.16*(z-.469),z),(.049,.049,.021),gold,10,5,turn=(0,-14,0))
    # Nocked arrow
    rod((.202,-.417,.416),(-.702,-.38,.605),.014,'B86A37')
    sweep([(-.667,-.382,.597,.025,gold),(-.7,-.38,.605,.071),(-.822,-.375,.63,0)],'CEDAE2',5,.46,soft=False)
    motion(start,.25)
    # Tilted leather quiver and three separate fletchings.
    p=V((.19,.265,.213)); d=V((.428,.085,.9)).normalized()
    sweep([(*(p+d*t),r,c) for t,r,c in [(0,.078,leather),(.045,.098,brass),(.061,.096,leather),(.383,.117,'9A4C2F'),(.396,.126,gold),(.416,.127,brass),(.442,.121,leather)]],wood,14)
    for i in (-1,0,1):
        v=V((.063*i,.022 if i else -.035,-.026*i))
        a=p+v+d*.415; b=p+v+d*(.684 if not i else .632)
        rod(a,b,.012,wood)
        sweep([(*(b-d*.129),.012),(*(b-d*.086),.033),(*(b-d*.013),.032),(*b,.014)],cream,6,.56)
        ball(b,.016,brass,8,4)

def wand(ice):
    s=-1 if ice else 1
    shaft='295DA6' if ice else '713031'
    def axis(z): return (s*(.421+(.174 if ice else .248)*z),-.295,z)
    rod(axis(.081),axis(.808),.032,shaft,12)
    for z,r in [(.119,.046),(.393,.043),(.562,.043),(.729,.048),(.795,.073)]:
        ball(axis(z),(r,r,r*.57),gold,10,6,turn=(0,s*10,0))
    x,y,z=axis(.815)
    for a in [-1,1]:
        sweep([(x,y,z-.049,.043),(x+.09*a,y,z,.036),(x+.148*a,y,z+.085,.024),(x+.138*a,y,z+.165,0)],gold,9)
    if ice:
        for a in [0,-1,1]:
            k=.63 if a else 1
            sweep([(x+.055*a,y,z,.025),(x+.115*a,y,z+.135*k,.117*k,'279CFF'),(x+.155*a,y,z+.228*k,.093*k,'70E8FE'),(x+.218*a,y,z+.366*k,0,'EEFFFF')],'1C55EE',6,soft=False)
        jewel((x,y-.054,z),.065,'00D7FC')
        ball((x-.014,y-.098,z+.222),(.021,.013,.055),white,8,5,turn=(0,24,0))
    else:
        sweep([(x,y,z,.054),(x,y,z+.084,.13),(x+.012,y,z+.164,.136,'FF5916'),(x+.04,y,z+.235,.089,'FF8821'),(x+.028,y,z+.306,.051,'FFBE2D'),(x-.044,y,z+.402,0,'FFF491')],'D52514',15,.94)
        for a in [-1,1]:
            sweep([(x+.077*a,y,z+.062,.047),(x+.126*a,y,z+.132,.048,'FF8019'),(x+.157*a,y,z+.228+.032*a,0,'FFDE40')],'FF4C0C',10)
        for b in [-1,1]:
            sweep([(x,y+b*.068,z+.022,.032),(x,y+b*.09,z+.103,.081),(x-.011,y+b*.098,z+.154,.056,'FFDF2E'),(x+.014,y+b*.069,z+.263,0,'FFF781')],'FFBC0E',12,.63)
        jewel((x,y-.067,z),.049,'ED2236')

def hero(kind):
    cat=kind=='cat'; bun=kind=='rabbit'
    fur,feet,coat,trim,shade={'cat':('FFA53C','FFBC58','AF5430','F3322A','AF1524'),'rabbit':('F7FAFF','EDF4FF','6CBFF9','4CCBFF','2477D9'),'fox':('ED4424','512138','902033','FB5034','B51B2B')}[kind]
    for s in [-1,1]:
        ball((.156*s,0,.153),(.104,.114,.14),feet,14,8,turn=(0,-12*s,0))
        ball((.18*s,-.042,.081),(.12,.157,.081),feet,16,8,turn=(0,0,13*s))
    ball((0,0,.338),(.286,.251,.282),coat,20,12,shape=.88)
    ball((0,-.186,.329),(.182,.092,.188),white if bun else cream,16,10)
    if not bun:
        ball((0,0,.269),(.302,.298,.069),leather,20,8,shape=.51)
        jewel((0,-.296,.274),.057,brass)
        for s in [-1,1]:
            sweep([(-.223,s*.141,.26,.051),(-.104,s*.29,.335,.051),(.042,s*.269,.429,.052),(.166,s*.171,.524,.047)],leather,8,.44)
    arms=len(verts)
    for s in [-1,1]:
        holds=(s<0 if cat or bun else s>0)
        p=(s*(.58 if cat else .507 if bun else .544),-.304,.497) if holds else (s*.202,-.383,.407) if cat else (s*.353,-.175,.339)
        sweep([(s*.19,-.045,.439,.108),(s*.322,-.156,.415,.104),(*p,.083)],fur if cat else coat,12)
        ball(p,(.099,.104,.099),feet,12,8)
    motion(arms,.25)
    scarf(trim,shade)
    jewel((0,-.298,.494),.061,'46CEFF' if bun else 'FF9E1A')
    tail=len(verts)
    if cat:
        sweep([(-.079,.182,.267,.066),(-.195,.348,.277,.069),(-.352,.409,.29,.082,'DF6B2B'),(-.416,.403,.313,.083,fur),(-.492,.357,.378,.085,fur),(-.528,.333,.426,.085,'DB6927'),(-.554,.324,.483,.086,'FFD378'),(-.562,.321,.53,.062,'FFD378'),(-.562,.312,.566,0,'FFD378')],fur,12)
        motion(tail,.75)
        bow()
    elif bun:
        ball((0,.285,.244),.142,white,16,10)
        motion(tail,.75)
    else:
        sweep([(-.067,.177,.248,.079),(-.211,.32,.256,.129),(-.386,.408,.318,.174),(-.508,.442,.42,.196),(-.591,.442,.535,.176,'FF742F'),(-.599,.44,.551,.174,cream),(-.654,.406,.669,.116,cream),(-.722,.328,.819,0,cream)],fur,18)
        motion(tail,.75)
    if not cat:
        staff=len(verts)
        wand(bun)
        motion(staff,.25)
    head=len(verts)
    pet_face(cat,bun,fur)
    motion(head,.5)

def projectile(name):
    if name=='arrow':
        rod((0,-.56,0),(0,.37,0),.036,'733429')
        sweep([(0,.22,0,.055,gold),(0,.30,0,.15,'FFC041'),(0,.36,0,.149,'FFF6BE'),(0,.68,0,0,'FFFEF0')],brass,5,soft=False)
        for a in range(3):
            t=a*tau/3
            sweep([(0,-.55,0,.025),(.074*cos(t),-.5,.074*sin(t),.068),(0,-.26,0,0)],'F34525',5,soft=False)
    elif name=='ice':
        sweep([(0,-.43,0,0,'2162C1'),(0,-.09,0,.174,'2278E5'),(0,.07,0,.185,'4BF2FF'),(0,.48,0,0,'F4FFFF')],white,6,soft=False)
        for a in range(3):
            t=a*tau/3
            sweep([(.19*cos(t),-.39,.19*sin(t),0),(.148*cos(t),-.18,.148*sin(t),.073),(0,.13,0,0)],'85FFFF',4,soft=False)
    else:
        ball((0,.015,0),.212,'FFA322',10,7)
        for a in range(7):
            t=a*tau/7
            sweep([(.14*cos(t),.124,.14*sin(t),.052,'FFEA59'),(.173*cos(t),-.01,.173*sin(t),.088,'FF8026'),(.094*cos(t),-.26,.094*sin(t),.069,'F9390C'),(0,-.48-.08*cos(3*t),0,0,'FF9623')],'FF6104',6)
    bottom=min(v[2] for v in verts)
    verts[:]=[(x,y,z-bottom) for x,y,z in verts]

def beast_face(kind):
    for s in [-1,1]:
        tilt=(0,-23*s,s*17)
        ball((s*.174,-.41,.673),(.148,.057,.125),'391852',18,10,turn=tilt)
        ball((s*.174,-.434,.675),(.126,.056,.101),'FFF7DB',18,10,turn=tilt)
        ball((s*.146,-.481,.669),(.054,.022,.071),'351439',14,9,turn=(0,0,s*12))
        ball((s*.145,-.499,.647),(.038,.009,.031),'A82A52',10,6)
        ball((s*.146-.015,-.502,.696),.018,white,9,6)
        # Swept brows and cheek flecks
        sweep(mirror([(.021,-.472,.694,0),(.082,-.482,.717,.035),(.171,-.448,.771,.052),(.267,-.373,.814,.032),(.327,-.289,.862,0)],s),'441761',10)
        for i in [0,1]:
            ball((s*(.264+.057*i),-.39+.038*i,.506+.036*i),(.031,.018,.019),'DE8AF2',9,5,turn=(0,-12*s,29*s))
    w=.193 if kind in ('chief','guard') else .155
    ball((0,-.445,.473),(w,.032,.078),'391436',18,9)
    ball((0,-.469,.442),(w*.59,.012,.032),'F0617C',12,7)
    for s in [-1,1]:
        x=w*s*.622
        sweep([(x*.87,-.483,.446,0),(x,-.474,.503,.028),(x,-.47,.524,.03)],cream,9,.61)

def helm():
    sweep([(0,0,.85,.464,leather),(0,0,.912,.46),(0,0,1.004,.425),(0,0,1.093,.354),(0,0,1.163,.25),(0,0,1.207,.12),(0,0,1.221,0)],'AC6638',24,.95)
    sweep([(0,0,.831,.477,'673439'),(0,0,.854,.493),(0,0,.907,.493),(0,0,.924,.473)],gold,28,.95)
    sweep([(0,-.47,.861,.049),(0,-.433,.96,.049),(0,-.351,1.081,.048),(0,-.198,1.181,.049),(0,0,1.217,.048),(0,.198,1.181,.049),(0,.351,1.081,.048),(0,.433,.96,.049),(0,.47,.861,.049)],gold,9,.52,(0,0,1))
    jewel((0,-.47,.925),.065,'DA4935')
    sweep([(0,0,1.208,.092),(0,0,1.249,.087),(0,0,1.364,0)],gold,12)
    for i in range(12):
        a=tau*i/12
        ball((.492*cos(a),.467*sin(a),.882),.023,'FFF29C',8,5)
    for s in [-1,1]:
        sweep(mirror([(.342,0,1,.128,leather),(.423,0,1.023,.122,gold),(.446,0,1.035,.103),(.522,0,1.09,.086),(.582,0,1.175,.056),(.617,0,1.304,0)],s),cream,12)

def crown():
    # Gilded acorn diadem with alternating leaf points and a russet cap.
    ball((0,0,1.006),(.339,.323,.205),'B7343C',20,11)
    sweep([(0,0,.915,.364,brass),(0,0,.948,.391),(0,0,1.034,.384),(0,0,1.052,.393,'FFDC6C')],gold,24)
    for i in range(8):
        a=tau*i/8; x,y=sin(a),-cos(a); top=1.266 if i%2==0 else 1.192
        sweep([(.327*x,.327*y,1.008,.147),(.347*x,.347*y,1.089,.107),(.394*x,.394*y,top,0,'FFF4A5')],gold,10,.42,(-x,-y,0))
        ball((.394*x,.394*y,top),.035,'FFDC71',9,6)
        if i%2==0: ball((.38*x,.38*y,1.067),.061,'FB3948',12,7)
    ball((0,0,1.268),(.127,.127,.15),'F09C32',14,9)
    ball((0,0,1.344),(.15,.15,.084),'884226',16,8)
    for i in range(10): ball((.127*cos(tau*i/10),.127*sin(tau*i/10),1.323),.033,'B55B28',8,5)
    sweep([(0,0,1.384,.031),(.011,0,1.446,.028),(.057,0,1.482,.016)],wood,8)
    sweep([(.005,0,1.427,.011),(-.063,0,1.465,.052),(-.147,0,1.48,0)],'8ECB45',8,.34)
    for s in [-1,1]:
        sweep(mirror([(.313,.016,.838,.145),(.456,.016,.896,.131),(.55,.04,.973,.103,'783655'),(.6,.073,1.108,.077,brass),(.595,.079,1.138,.071,gold),(.55,.109,1.283,0,cream)],s),'401C50',12)
    sweep([(0,.301,.085,.501,'FFC74E'),(0,.299,.126,.507,'D72537'),(0,.211,.402,.46),(0,.165,.657,.392)],'AD1330',20,.63)
    ball((0,.526,.329),(.126,.072,.126),gold,12,8)
    ball((0,.576,.329),(.088,.045,.088),'D01936',12,8)

def beast(kind):
    base,light={'puff':('8245C8','AA6CEE'),'swift':('A142C4','DC6FEC'),'shell':('6150C4','9382F8'),'guard':('6834A6','A66EE7'),'chief':('752399','B94ABE')}[kind]
    dark='472062'; foot='422045'
    # Short planted feet and sculpted mitts.
    for s in [-1,1]:
        ball((s*.202,0,.155),(.111,.116,.145),dark,12,8)
        ball((s*.211,-.05,.082),(.127,.155,.082),foot,14,8,turn=(0,0,s*12))
        for i in [-1,1]:
            x=.211*s+i*.043
            sweep([(x,-.136,.083,.033),(x,-.187,.069,.029),(x,-.219,.032,0)],'DB9FA6',8)
        sweep(mirror([(.352,0,.607,.111),(.46,-.042,.59,.106),(.536,-.085,.544,.089),(.571,-.129,.494,.078)],s),base,12)
        ball((s*.571,-.124,.493),(.091,.086,.093),base,12,7)
        for i in [-1,0,1]:
            x=.571+i*.053
            ball((x*s,-.174,.457+.015*abs(i)),(.037,.054,.054),dark,9,6)
    ball((0,0,.602),(.493,.461,.487),base,32,20,shape=.92)
    # Layered fur along the silhouette, with tufts over the back.
    for s in [-1,1]:
        for x,y,z in [(.306,-.135,.427),(.355,.013,.513),(.351,.102,.711),(.303,.185,.425),(.157,.311,.501),(.156,.313,.724)]:
            sweep(mirror([(x,y,z+.047,.113),(x*1.177,y*1.178,z,.096),(x*1.42,y*1.43,z-.102,0)],s),base,10)
        for i in [0,1,2]:
            x=.062+i*.112
            sweep(mirror([(x,-.199,.362,.104),(x,-.221,.29+.02*i,.079),(x*1.18,-.226,.174+.039*i,0)],s),base,10)
    if kind=='guard': helm()
    elif kind=='chief': crown()
    else:
        for s in [-1,1]:
            if kind=='swift':
                sweep(mirror([(.265,.017,.863,.144),(.4,.079,.928,.141),(.544,.162,1.028,.077),(.68,.277,1.168,0)],s),dark,12,.76)
                sweep(mirror([(.329,-.069,.89,.061),(.43,-.004,.953,.074),(.59,.157,1.098,0)],s),'FE8ACC',10,.6)
                sweep(mirror([(.336,.007,.757,.07),(.485,.121,.789,.086),(.638,.274,.892,0)],s),light,10)
            else:
                sweep(mirror([(.286,-.013,.857,.116,dark),(.359,-.006,.919,.093,'9B5376'),(.406,.009,.981,.068,'D78192'),(.469,.034,1.088,0,cream)],s),dark,12)
        for i in [-1,0,1]:
            x=i*.136; z=1.173-.049*abs(i)
            sweep([(x,-.06,.944,.116),(x,-.048,1.035,.103),(x+.032,.044,z-.047,.057,light),(x+.068,.159 if kind!='swift' else .375,z+.032,0,light)],base,11)
        if kind=='swift':
            scarf('34EADA','008CA8',False)
        elif kind=='shell':
            ball((0,.265,.663),(.512,.355,.496),'342B80',22,14)
            for a in range(10):
                t=tau*a/10; x,z=cos(t),sin(t)
                sweep([(.357*x,.252,.663+.353*z,.129),(.485*x,.272,.663+.466*z,.106,light),(.633*x,.338,.663+.61*z,0,'DCD4FF')],dark,9,soft=False)
            for x,z in [(0,0),(.26,0),(-.26,0),(0,.264),(0,-.264)]:
                sweep([(x,.458,.662+z,.152),(x,.556,.662+z,.119,light),(x,.728,.662+z,0,'BDAFFF')],base,7,ref=(0,0,1),soft=False)
        else:
            for x in [-.18,0,.18]:
                sweep([(x,.182,.827,.144),(x,.272,.933,.102),(x,.435,1.003,0,light)],base,11)
    beast_face(kind)


def children(e,key): return [c for c in e.elems if c.id==key]
def child(e,key): return next(c for c in e.elems if c.id==key)
def properties(e): return {p.props[0]:p.props[4:] for p in child(e,b'Properties70').elems}

def verify(path):
    root,_=parse_fbx.parse(str(path))
    objects=child(root,b'Objects')
    assert len(children(objects,b'Model'))==len(children(objects,b'Geometry'))==1
    assert not any(children(objects,k) for k in (b'Material',b'Texture',b'Deformer'))
    geom=child(objects,b'Geometry'); coords=child(geom,b'Vertices').props[0]
    c=child(geom,b'LayerElementColor'); colors=child(c,b'Colors').props[0]
    assert child(c,b'MappingInformationType').props[0]==b'ByPolygonVertex'
    assert len(colors)>40 and abs(max(colors)-1)<.001
    gs=properties(child(root,b'GlobalSettings')); tf=properties(child(objects,b'Model'))
    assert gs[b'UpAxis']==[1] and gs[b'UpAxisSign']==[1] and gs[b'UnitScaleFactor']==[100.]
    for k in (b'Lcl Translation',b'Lcl Rotation',b'Lcl Scaling'):
        assert all(abs(x-int(k==b'Lcl Scaling'))<.0001 for x in tf.get(k,()))
    assert abs(min(coords[1::3]))<.0001
    assert max(abs(coords[i]-(-x,z,y)[j]) for p,(x,y,z) in enumerate(verts) for j,i in enumerate(range(3*p,3*p+3)))<.0001
    print(path.name,'vertices',len(verts),'triangles',sum(len(f)-2 for f in faces),'FBX xyz (m)',*[round(max(coords[i::3])-min(coords[i::3]),3) for i in range(3)],'color values',len(colors)//4,'OK')


def build(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1
    verts.clear(); faces.clear(); rgb.clear(); smooth.clear()
    if name in ('cat','rabbit','fox'): hero(name)
    elif name in ('arrow','ice','fire'): projectile(name)
    else: beast(name)
    mesh=bpy.data.meshes.new(name)
    # Rotate our front to Blender +Y so FBX baked (X,Z,-Y) maps it to -Z.
    mesh.from_pydata([(-x,-y,z) for x,y,z in verts],[],faces)
    assert not mesh.validate(verbose=True)
    mesh.polygons.foreach_set('use_smooth',smooth)
    layer=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
    for loop in mesh.loops: layer.data[loop.index].color_srgb=rgb[loop.vertex_index]
    mesh.color_attributes.active_color=layer
    mesh.update()
    ob=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob; ob.select_set(True)
    path=OUT/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,colors_type='SRGB',prioritize_active_color=True,bake_anim=False,use_triangles=True,mesh_smooth_type='OFF')
    verify(path)

if __name__=='__main__':
    import sys
    names=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ('cat','fox','rabbit','puff','swift','shell','guard','chief','arrow','ice','fire')
    for name in names: build(name)
