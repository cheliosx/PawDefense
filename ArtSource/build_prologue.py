"""Blender 5.3, --background --factory-startup --python-exit-code 1 --python build_prologue.py -- dog bean
Static miniatures, metres, X right, -Y toward viewer, Z up. No implicit export.
The primitive builders below are copied from ArtSource/build_units.py to avoid
executing that script, touching Units, or writing an import cache in this tree.
"""
import sys
import bpy
from math import sin, cos, tau, pi, sqrt, radians
from mathutils import Vector as V, Euler
from pathlib import Path
from functools import lru_cache
from io_scene_fbx import parse_fbx

OUT = Path(__file__).resolve().parent / 'Prologue'
verts, faces, rgb, smooth = [], [], [], []
cream='FFF1CD'; white='FFFEFF'; gold='FFC246'; brass='C47430'; ink='331F32'; wood='85402C'; leather='69342C'

@lru_cache(None)
def col(h):
    return tuple(int(h[i:i+2],16)/255 for i in (0,2,4))

def add(p,c,light=1):
    verts.append(tuple(p))
    rgb.append(tuple(min(1,t*light) for t in col(c))+(1.,))
    return len(verts)-1

def skin(rows,soft=True,closed=True):
    def face(f):
        faces.append(f); smooth.append(soft)
    for a,b in zip(rows,rows[1:]):
        n=max(len(a),len(b))
        for j in range(0 if closed else 1,n):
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

# Alpha encodes rigid motion groups in the hero vertex shader.
def motion(start, group):
    for i in range(start,len(rgb)):
        rgb[i]=(*rgb[i][:3],group)

# PROLOGUE
sides=(-1,1)
coal='272638'; sable='3D3D51'; milk='FFF9EB'; honey='FFE786'
violet='754797'; plum='392052'; mint='33E8CB'; ocean='076771'; ice='DAFFFA'


def plate(center,outline,profile,turn=(0,0,0),soft=False):
    """Bevel a CCW x,z outline around an interior point. Profile: back to front."""
    rot=Euler(tuple(map(radians,turn))).to_matrix()
    rows=[]
    for scale,depth,color in profile:
        rows.append([add(V(center)+rot@V((x*scale,-depth,z*scale)),color)
                     for x,z in (outline if scale else [(0,0)])])
    skin(rows,soft)


def star(center,r,angle=0,yaw=0):
    points=[]
    for i in range(10):
        a=pi/2+i*pi/5+radians(angle)
        k=r*(.5 if i%2 else 1)
        points.append((k*cos(a),k*sin(a)))
    plate(center,points,[(0,-.28*r,brass),(.89,-.18*r,brass),(1,0,'F19921'),
                         (.86,.16*r,gold),(0,.42*r,'FFF7AA')],(0,0,yaw))


def ring(center,r,tube,color,turn=(0,0,0),n=20,m=6):
    rot=Euler(tuple(map(radians,turn))).to_matrix()
    rows=[]
    for j in range(m):
        t=tau*j/m; w=r+tube*cos(t)
        rows.append([add(V(center)+rot@V((w*cos(a),-tube*sin(t),w*sin(a))),color,1+.09*sin(a))
                     for a in (tau*i/n for i in range(n))])
    skin(rows+[rows[0]])


def pet_body(fox,ragged):
    # Same feet, belly and shoulder levels as hero() in the classic set.
    feet='502739' if fox else milk
    coat=('B65E36' if fox else '556883') if ragged else coal
    for s in sides:
        ball((.156*s,0,.153),(.104,.114,.14),feet,12,8,turn=(0,-12*s,0))
        ball((.18*s,-.042,.081),(.12,.157,.081),feet,16,8,turn=(0,0,13*s))
    ball((0,0,.338),(.286,.251,.282),coat,20,12,shape=.88)
    ball((0,-.186,.329),(.182,.092,.188),cream if fox else milk,16,10)
    ball((0,0,.225),(.287,.275,.046),leather,20,6,shape=.5)
    jewel((0,-.272,.22),.042,brass)
    arms=len(verts)
    for s in sides:
        p=((.544,-.304,.497) if fox else (.432,-.267,.473)) if s>0 else (-.365,-.21,.34)
        sweep([(s*.19,-.045,.439,.108),(s*.322,-.156,.415,.104),(*p,.083)],coat,12)
        ball(p,(.099,.104,.099),feet,14,8)
        if not fox:
            for j in (-1,0,1): ball((p[0]+j*.047,p[1]-.068,p[2]+.016-.013*abs(j)),(.04,.044,.05),milk,8,5)
    motion(arms,.25)


def collie_head(ragged):
    head=len(verts)
    ball((0,0,.819),(.424,.36,.34),coal,32,20,shape=.87)
    # The white blaze wraps from the snout all the way over the crown.
    # Its width tapers towards the eyes and ends in a point on the nape.
    rows=[]
    for deg,w in [(-106,0),(-95,.126),(-85,.11),(-69,.06),(-53,.061),(-37,.076),
                  (-20,.092),(-10,.096),(0,.095),(10,.09),(20,.085),(32,.064),(45,.05),(57,0)]:
        a=radians(deg); row=[]
        for j in (range(-4,5) if w else (0,)):
            b=j*.25; x=b*w; scale=sqrt(1-(x/.424)**2)
            row.append(add((x,.36*sin(a)*scale*(1.04-.017*b*b),.819+.34*cos(a)*scale*(1.036-.013*b*b)),milk))
        rows.append(row)
    # Closed underside, recessed slightly into the skull.
    under=[[add((verts[i][0],verts[i][1]*.87,.819+(verts[i][2]-.819)*.87),milk) for i in row] for row in rows]
    skin(rows,closed=False); skin(under[::-1],closed=False)
    for s in (0,-1):
        edge=[[a[s],b[s]] for a,b in zip(rows,under)]
        skin(edge if s==-1 else edge[::-1],closed=False)
    for s in sides:
        # Semi-prick ears with a fold projecting forward, tipped at different levels.
        lift=.046 if s<0 else -.012
        sweep(mirror([(.215,.012,.972,.138),(.277,.011,1.096,.145),(.33,.012,1.19+lift,.095),(.355,.004,1.239+lift,0)],s),coal,14,.68)
        sweep(mirror([(.23,-.091,1.04,.049),(.296,-.09,1.12,.064),(.335,-.069,1.196+lift,0)],s),'AF6560',10,.37)
        sweep(mirror([(.256,-.043,1.198+lift,0),(.313,-.06,1.204+lift,.061),(.397,-.084,1.16+lift,.104),(.46,-.111,1.077+lift,.08),(.491,-.131,1.007+lift,.036),(.484,-.142,.988+lift,0)],s),sable,14,.58)
        sweep(mirror([(.265,-.121,1.206+lift,0),(.341,-.131,1.188+lift,.023),(.424,-.153,1.114+lift,.016),(.482,-.154,1.028+lift,0)],s),'555264',7)
        for i in (0,1):
            z=.815-.101*i
            sweep(mirror([(.256,-.107,z,.117),(.366,-.103,z-.026,.081),(.473-.017*i,-.07,z-.019-.052*i,0)],s),coal,11,.88)
        # Split white ruff and soft cheeks.
        sweep(mirror([(.083,-.232,.667,.113),(.208,-.184,.649,.112),(.33,-.116,.63,.072),(.426,-.063,.585,0)],s),milk,14,.92)
        sweep(mirror([(.071,-.164,.632,.095),(.195,-.122,.596,.084),(.308,-.078,.53,0)],s),milk,11)
        x=s*.153; turn=(0,0,s*17)
        ball((x,-.339,.857),(.079,.034,.09),milk,16,10,turn)
        ball((x*.94,-.364,.855),(.061,.025,.078),'522B23',16,9,turn)
        ball((x*.94,-.381,.826),(.048,.011,.039),'C9732D',12,7,turn)
        ball((x*.94,-.386,.867),(.047,.012,.058),'1D1720',14,8,turn)
        ball((x*.94-.016,-.397-.005*s,.892),.021,white,9,6)
        ball((x*.94+.016,-.396+.005*s,.833),.009,honey,7,4)
        ball((x,-.307,.969),(.05,.017,.017),'C6ADA0' if ragged else 'A99887',10,6,(0,(22 if ragged else 8)*s,s*19))
        ball((s*.239,-.299,.758),(.042,.014,.021),'F99578',10,6,(0,0,27*s))
    ball((0,-.335,.675),(.132,.058,.095),milk,16,9)
    ball((0,-.389,.685),(.112,.029,.07),ink,18,10)
    if not ragged:
        ball((0,-.414,.639),(.06,.031,.061),'F26D73',14,8)
        sweep([(0,-.444,.627,0),(0,-.444,.652,.005),(0,-.439,.674,0)],'C54254',6)
    for s in sides:
        ball((s*.068,-.359,.746),(.111,.082,.072),milk,16,10,(0,-10*s,14*s))
        for i in range(2): ball((s*(.091+i*.023),-.439+i*.008,.742+i*.014),.008,'A87660',7,4)
    ball((0,-.428,.794),(.078,.05,.053),'211927',16,10,shape=.81)
    ball((-.021,-.469,.814),(.027,.009,.011),'918D99',9,5)
    sweep([(-.062,-.065,1.11,.056),(-.091,-.054,1.17,.037),(-.143,-.027,1.218,0)],sable,10)
    sweep([(-.018,-.06,1.13,.043),(-.041,-.065,1.184,.029),(-.068,-.051,1.209,0)],milk,9)
    motion(head,.5)


def shawl(ragged):
    blue,mid,light=('384967','597798','97ADB3') if ragged else ('154998','2185DF','68D9FF')
    # Flared, scalloped cape and a contrasting woven hem on the gameplay side.
    rows=[]
    for u,c in [(0,blue),(.24,mid),(.72,mid),(.82,mid),(.85,light),(.91,light),(.94,blue),(1,blue)]:
        row=[]
        for j in range(25):
            a=(j-12)*pi/23; wave=cos(a*8)
            r=.302+(.088+.013*wave)*u
            z=.55-(.35-.134*abs(sin(a)))*u+.014*wave*u
            if ragged and j in (3,6,7,16,21): z+=.081*u**5
            row.append(add((r*sin(a),r*cos(a)+.027,z),c,1+.07*wave))
        rows.append(row)
    under=[[add((verts[i][0]*.93,verts[i][1]*.93,verts[i][2]+.008),blue) for i in row] for row in rows]
    skin(rows,closed=False); skin(under[::-1],closed=False)
    skin([under[0],rows[0]],closed=False); skin([rows[-1],under[-1]],closed=False)
    for s in (0,-1):
        edge=[[a[s],b[s]] for a,b in zip(rows,under)]
        skin(edge if s==-1 else edge[::-1],closed=False)
    ball((0,0,.503),(.33,.305,.113),blue,20,9,(0,-6,0))
    ball((0,0,.545),(.342,.318,.092),mid,20,9,(0,6,0))
    if not ragged:
        ball((0,.395,.347),(.062,.021,.047),cream,12,6)
        for i in (-1,0,1): ball((i*.062,.38,.424-.019*abs(i)),(.024,.02,.032),cream,9,6,(0,13*i,0))
    # Pendant with lanyard, suspension ring, resonator and hollow mouthpiece.
    for s in sides: rod((s*.158,-.269,.534),(0,-.344,.393),.012,honey)
    ring((0,-.345,.38),.031,.01,brass,n=12)
    ball((0,-.349,.314),(.069,.041,.068),brass,16,8)
    ball((0,-.37,.319),(.066,.036,.063),gold,16,8)
    ball((0,-.401,.32),(.041,.009,.04),'FFE895',12,7)
    sweep([(.028,-.355,.344,.035),(.085,-.36,.365,.028),(.152,-.376,.398,.032,honey)],gold,8)
    rod((.148,-.376,.396),(.155,-.378,.401),.02,leather)
    rod((.067,-.388,.358),(.091,-.39,.369),.011,leather)


def dog(ragged=False):
    pet_body(False,ragged)
    shawl(ragged)
    tail=len(verts)
    sweep([(-.064,.181,.266,.07),(-.21,.339,.255,.083),(-.369,.431,.293,.107),
           (-.464,.434,.389,.116),(-.496,.422,.47,.108,sable),(-.503,.419,.496,.107,milk),
           (-.535,.398,.584,.077,milk),(-.605,.356,.672,0,milk)],coal,15)
    sweep([(-.469,.405,.456,.058),(-.553,.407,.506,.047,milk),(-.625,.381,.537,0,milk)],coal,10)
    motion(tail,.75)
    collie_head(ragged)


def wheat(center,size,angle):
    rot=Euler((0,radians(angle),0)).to_matrix()
    def pt(x,z,y=0): return V(center)+rot@V((x,y,z))*size
    rod(pt(0,-.56),pt(0,.44),size*.026,honey,7)
    for j in range(4):
        for s in sides:
            z=-.29+j*.153+.023*s
            sweep([(*pt(0,z),0),(*pt(s*.069,z+.087),size*.064),(*pt(s*.109,z+.148),size*.035,honey),(*pt(s*.166,z+.235),0,honey)],gold,7,.71)
    sweep([(*pt(0,.241),0),(*pt(0,.365),size*.069),(*pt(0,.545),0,honey)],gold,8)


def bean():
    # One seamless egg, two little boots and folded carapace fins.
    for s in sides:
        ball((s*.237,-.037,.086),(.143,.178,.086),plum,14,8,(0,0,s*14))
        ball((s*.23,-.011,.138),(.119,.115,.094),violet,12,6)
    start=len(verts)
    ball((0,0,.561),(.497,.466,.503),violet,32,20,shape=.92)
    for s in sides:
        sweep(mirror([(.389,-.014,.695,.077),(.475,-.018,.715,.067),(.544,-.024,.748,0)],s),'A574CC',10,1.42)
        sweep(mirror([(.416,0,.684,.081),(.507,-.028,.622,.062),(.57,-.05,.512,0)],s),'633984',11,1.69)
        star((s*.398,-.262,.426),.056,-12*s,54*s)
    # Orbital, raised upper eyelid, honey iris and paired reflections.
    ball((0,-.392,.799),(.219,.076,.171),plum,24,12,(-20,0,0))
    ball((0,-.422,.796),(.184,.084,.138),cream,24,12,(-20,0,0))
    ball((.008,-.485,.794),(.118,.038,.118),'632A25',20,10)
    ball((.008,-.493,.791),(.106,.039,.108),'EC8523',20,10)
    ball((.008,-.514,.754),(.08,.018,.064),gold,14,8)
    ball((.008,-.525,.801),(.067,.023,.081),'281634',16,10)
    ball((-.036,-.545,.844),.029,white,10,6)
    ball((.064,-.539,.771),.013,honey,8,5)
    sweep([(-.226,-.389,.751,0),(-.182,-.423,.842,.026),(-.108,-.409,.915,.032),
           (0,-.379,.947,.035),(.106,-.409,.913,.033),(.184,-.421,.835,.026),(.229,-.385,.755,0)],'573072',10)
    # Crescent grin, tiny tongue and one off-centre fang.
    sweep([(-.216,-.421,.623,0),(-.146,-.445,.593,.023),(-.069,-.462,.561,.042),(.016,-.47,.557,.054),
           (.106,-.456,.582,.036),(.178,-.437,.62,.021),(.212,-.422,.651,0)],'281331',10,.55)
    ball((-.022,-.493,.529),(.055,.009,.016),'EF6683',10,5)
    sweep([(.093,-.483,.556,0),(.105,-.484,.596,.029),(.107,-.482,.61,.03)],cream,9,.55)
    # Convex opaque glass. Concentric shell mouldings, banded colour and
    # reflections stand in for refraction; alpha stays exclusively a pose tag.
    oval=[(.335*cos(a),.163*sin(a)+.041*cos(a)**2) for a in (tau*i/28 for i in range(28))]
    plate((0,-.346,.309),oval,[(0,-.11,plum),(1,-.05,plum),(1,.031,plum),(.94,.056,ocean),
          (.899,.062,mint),(.86,.059,ocean),(.72,.1,'0DB8AC'),(.44,.127,mint),(0,.138,'B0FFF1')],(-18,0,0),True)
    wheat((0,-.511,.335),.341,63)
    ball((-.217,-.457,.421),(.041,.015,.022),ice,10,6,(0,22,-20))
    ball((-.26,-.425,.384),.012,ice,7,4)
    ball((.229,-.439,.29),(.039,.011,.014),ice,10,6,(0,-27,34))
    # Tilt the presentation towards the elevated battle camera, keeping feet flat.
    rot=Euler((radians(-10),0,0)).to_matrix(); pivot=V((0,0,.561))
    for i in range(start,len(verts)): verts[i]=tuple(pivot+rot@(V(verts[i])-pivot))
    ball((0,.06,1.054),(.069,.066,.04),plum,12,6)
    sweep([(0,.06,1.05,.031),(-.012,.045,1.14,.026),(-.053,.023,1.198,.022),(-.103,.004,1.247,.021)],plum,9)
    star((-.119,.003,1.277),.135,11)


# Mountain travellers --------------------------------------------------------
rectangle=[(-1,-1),(1,-1),(1,1),(-1,1)]


def block(center,radii,color,turn=(0,0,0),edge=None):
    x,y,z=radii; edge=edge or color
    plate(center,[(a*x,b*z) for a,b in rectangle],[(0,-y,color),(.93,-y,color),
          (1,-y*.8,edge),(1,y*.8,edge),(.93,y,color),(0,y,color)],turn)


def patch(center,w,h,turn,color='C28759'):
    rot=Euler(tuple(map(radians,turn))).to_matrix()
    block(center,(w,.012,h),color,turn,wood)
    for s in sides:
        for i in (-1,0,1):
            a=V(center)+rot@V((s*w*.78,-.013,i*h*.61))
            b=a+rot@V((s*w*.28,0,.009))
            rod(a,b,.005,cream,5)


def torn_coat(fox):
    color='AB4930' if fox else '546F88'
    hem='743733' if fox else '344960'
    # Missing teeth on the uneven hem; short fringes follow the weave.
    for j in range(11):
        a=tau*(j+.5)/11; x,y=sin(a),-cos(a)
        low=.129+.041*cos(4*a)+.022*cos(7*a)
        sweep([(.236*x,.21*y,.416,.084),(.261*x,.25*y,.261,.09),
               (.284*x,.264*y,low+.05,.068,hem),(.31*x,.282*y,low,0,hem)],color,8,.38,(x,y,0))
    patch((-.172,-.236,.256),.072,.065,(8,-14,-32),'C89656')
    patch((.233,.153,.277),.078,.072,(0,9,123),'91A8AC' if not fox else 'DEA057')


def raider_dog():
    dog(True)
    torn_coat(False)
    patch((-.113,.38,.353),.081,.067,(-16,16,198),'B48763')
    patch((.166,.315,.405),.053,.054,(-8,-11,153),'839DA1')
    # Coiled tow line and a blunt gate hook carried by the right paw.
    arm=len(verts)
    for j in range(3):
        ring((.462+j*.01,-.279-j*.033,.331),.127+j*.005,.02,('C8874B','EAB068','FFCE84')[j],(0,0,15))
    sweep([(.459,-.325,.47,.023),(.51,-.356,.519,.023),(.562,-.347,.526,.022),(.593,-.328,.501,.022)],'E9B56F',8)
    sweep([(.587,-.329,.502,.032,brass),(.62,-.325,.432,.022),(.642,-.316,.37,.027),(.684,-.301,.355,.025),(.714,-.296,.392,.017),(.7,-.302,.43,0)],'7D848A',9)
    motion(arm,.25)


def fox_head():
    # Classic pet_face(False,False) proportions, tired brows and taped cheek.
    start=len(verts); fur='ED5127'
    ball((0,0,.819),(.424,.36,.34),fur,32,20,shape=.87)
    for s in sides:
        sweep(mirror([(.209,0,.925,.165),(.238,.001,1.029,.173),(.28,.009,1.15,.117),(.308,.022,1.245,.084,'5C2A39'),(.353,.038,1.361,.034,'5C2A39'),(.369,.042,1.378,0,'5C2A39')],s),fur,16,.72)
        sweep(mirror([(.235,-.106,1.026,.103),(.266,-.105,1.086,.102),(.3,-.084,1.171,.064),(.34,-.032,1.326,0)],s),'FFD3AE',12,.32)
        ball((s*.097,-.301,.712),(.166,.072,.104),cream,16,9,(0,-10*s,14*s))
        sweep(mirror([(.151,-.3,.709,.069),(.27,-.232,.71,.093),(.369,-.152,.73,.07),(.456,-.077,.791,0)],s),cream,12,.73)
        sweep(mirror([(.207,-.196,.669,.046),(.326,-.169,.654,.051),(.418,-.093,.658,0)],s),cream,10,.65)
        x=s*.155
        ball((x,-.335,.837),(.066,.034,.084),ink,16,10,(0,0,s*17))
        ball((x,-.362,.803),(.041,.012,.032),'97432C',10,6,(0,0,s*17))
        ball((x-.015,-.369-.005*s,.864),.021,white,10,6)
        ball((x+.021,-.367+.005*s,.816),.009,honey,8,5)
        ball((x,-.303,.953),(.059,.019,.018),'933225',12,6,(0,23*s,19*s))
        sweep(mirror([(0,-.38,.741,.009),(.011,-.378,.718,.009),(.041,-.375,.715,.008),(.069,-.373,.7,0)],s),ink,7)
    ball((0,-.38,.755),(.033,.021,.023),'512438',12,7)
    sweep([(-.049,.035,1.091,.081),(-.019,.037,1.167,.063),(-.05,.052,1.249,0)],'FF5B22',10)
    sweep([(.034,.018,1.093,.083),(.081,.021,1.157,.043),(.113,.031,1.2,0)],'FF742F',9)
    block((-.249,-.308,.737),(.064,.012,.023),'EDB477',(0,23,-32))
    block((-.25,-.316,.737),(.026,.01,.022),cream,(0,23,-32))
    motion(start,.5)


def raider_fox():
    pet_body(True,True); torn_coat(True)
    ball((0,0,.505),(.325,.293,.112),'AB4927',20,9,(0,-6,0))
    ball((0,0,.547),(.335,.306,.093),'E99B37',20,9,(0,5,0))
    for i in (0,1):
        sweep([(-.18,.218,.482,.062),(-.269,.282,.456,.076),(-.368,.314,.41+i*.062,.064),(-.476+i*.043,.318,.407+i*.094,0)],'E79E45',9,.41)
    for s in sides: rod((s*.061,-.31,.46),(-s*.061,-.31,.535),.012,cream,6)
    # An empty satchel with the flap hanging open.
    block((.177,-.246,.241),(.112,.058,.093),'884128',(0,9,31),leather)
    block((.199,-.287,.306),(.116,.059,.021),'B36A3C',(-29,8,31))
    rod((.194,-.325,.29),(.21,-.34,.244),.015,brass)
    tail=len(verts)
    sweep([(-.067,.177,.248,.079),(-.211,.32,.256,.129),(-.386,.408,.318,.174),(-.508,.442,.42,.196),(-.591,.442,.535,.176,'FF742F'),(-.599,.44,.551,.174,cream),(-.654,.406,.669,.116,cream),(-.722,.328,.819,0,cream)],'ED4424',18)
    motion(tail,.75)
    arm=len(verts)
    def axis(z): return (.544+.187*(z-.497),-.304,z)
    rod(axis(.128),axis(.834),.036,wood,10)
    for j in range(4):
        ball(axis(.266+j*.042),(.043,.044,.024),'BF7443',10,5,(0,21,0))
    sweep([(*axis(.707),.048),(*axis(.75),.086),(*axis(.882),.106,'482D28'),(*axis(.913),.087,'2F2525')],leather,11,soft=False)
    for z in (.749,.784,.831): ring(axis(z),.087+(z-.749)*.155,.014,'B67544' if z<.8 else '71432E',(90,12,0),14)
    for i in range(6):
        a=i*tau/6; x=.619+.069*cos(a); y=-.304+.069*sin(a)
        sweep([(x,y,.846,.028),(x+.009,y,.902,.031,'401E22'),(x+.016,y,.917+.015*cos(3*a),.021,'F65322')],coal,6,soft=False)
    # A last, wind-bent lick of flame, not the hero's fire staff.
    sweep([(.618,-.304,.897,.032),(.619,-.304,.953,.062,'FF5319'),(.597,-.301,.99,.04,'FFA126'),(.615,-.29,1.047,0,'FFECA2')],'BD271D',11)
    sweep([(.622,-.351,.914,.019),(.624,-.355,.953,.031),(.597,-.343,.985,0,honey)],'FFB124',9)
    ball((.666,-.299,1.027),.013,'FF9628',7,4)
    motion(arm,.25)
    fox_head()


# Star Jars -----------------------------------------------------------------
def dart():
    teal='136469'; tide='1C9896'; deep='123A50'
    sweep([(0,-.747,.222,0),(0,-.515,.304,.217),(0,-.336,.341,.308),
           (0,-.126,.382,.345),(0,.054,.409,.296),(0,.187,.43,.256,teal),
           (0,.24,.445,.242,mint),(0,.454,.487,.174,tide),(0,.622,.521,.094,ocean)],
          teal,20,.92,(0,0,1))
    sweep([(0,-.741,.229,0),(0,-.584,.35,.094),(0,-.406,.54,.124),
           (0,-.21,.657,.132),(0,-.015,.715,.09),(0,.117,.681,0)],tide,11,.57,(0,0,1))
    sweep([(0,-.014,.639,.09),(0,.106,.727,.092),(0,.343,.834,0,mint)],teal,10,.45,(1,0,0))
    for s in sides:
        turn=(-14,0,36*s)
        ball((.177*s,-.475,.385),(.144,.053,.122),deep,16,9,turn)
        ball((.178*s,-.5,.389),(.123,.052,.099),cream,16,9,turn)
        ball((.175*s,-.531,.385),(.069,.033,.079),'E68420',14,8,turn)
        ball((.172*s,-.557,.396),(.038,.021,.052),ink,12,7,turn)
        ball((.17*s-.013,-.578,.418),.014,white,7,5)
        sweep(mirror([(.049,-.591,.416,.029),(.125,-.566,.473,.056),(.203,-.483,.52,.069),(.28,-.355,.529,.043),(.328,-.253,.508,0)],s),tide,11)
        sweep(mirror([(.186,-.099,.344,.075),(.33,-.012,.352,.114),(.465,.124,.34,.103,tide),(.541,.241,.377,.061,mint),(.55,.348,.422,0,ice)],s),teal,12,.34,(0,0,1))
        sweep(mirror([(.111,.179,.31,.048),(.22,.303,.269,.07,tide),(.315,.434,.26,0,mint)],s),teal,9,.42,(0,0,1))
        for j in range(3):
            star(((.32-.015*j)*s,-.199+.102*j,.49+.036*cos(j*2)),.046-.006*j,-17*s,72*s)
        sweep(mirror([(.193,.183,.566,0),(.166,.3,.583,.018),(.108,.467,.596,0)],s),ice,7)
        sweep(mirror([(.03,-.682,.213,0),(.101,-.621,.221,.023),(.178,-.539,.233,.022),(.237,-.467,.223,0)],s),ink,8)
        for j in (0,1):
            x=.09+.054*j; y=-.638+.055*j
            sweep([(s*x,y,.209,0),(s*x,y,.236,.016)],cream,6)
    # A paired lightning fork; the angled outside prong stays readable head on.
    tail=len(verts)
    for y,r,c in [(.536,.138,deep),(.574,.133,gold),(.617,.12,plum)]:
        rod((0,y-.024,.50),(0,y+.024,.521),r,c,14)
    for s in sides:
        # Prongs are built as connected convex sections to keep the corners sharp.
        z=.513; y=.617
        for u,v,w,t,r in [(0,0,.154,.18,.064),(.154,.18,.108,.08,.081),(.108,.08,.344,.376,.067)]:
            a=V((s*u,y+.54*u+.39*v,z+s*v)); b=V((s*w,y+.54*w+.39*t,z+s*t))
            sweep([(*a,r),(*a.lerp(b,.42),r*1.08,gold),(*b,0 if t>.3 else r,honey)],'E98B1A',6,.48,(0,1,0),False)
        ball((s*.133,.758,z+s*.134),(.082,.046,.092),gold,8,5)
    motion(tail,.75)


def lid():
    shadow='321C43'; metal='654070'; seam='FF8539'; shell='86619B'
    ball((0,.028,.291),(.587,.498,.249),shadow,24,12,shape=.74)
    for s in sides:
        # Three jointed, plated feet per side.
        for j in (-1,0,1):
            x=.522-.077*abs(j); y=j*.317
            sweep(mirror([(x*.69,y*.81,.261,.078),(x,y,.174,.062),(x+.097,y*1.13,.191,.081)],s),plum,10)
            ball((s*(x+.092),y*1.13,.181),.079,brass,10,6)
            sweep(mirror([(x+.077,y*1.13,.219,.047),(x+.111,y*1.18,.166,.079,metal),
                          (x+.15,y*1.24,.065,.058),(x+.166,y*1.28,.036,.032,shadow)],s),violet,9)
            ball(((x+.191)*s,y*1.3,.043),(.087,.065,.043),plum,10,6)
            ball(((x+.15)*s,y*1.24-.052,.108),.017,gold,7,4)
    ball((0,-.398,.293),(.354,.204,.207),metal,20,10)
    for s in sides:
        turn=(0,-13*s,22*s)
        ball((s*.159,-.564,.295),(.121,.051,.094),shadow,16,8,turn)
        ball((s*.159,-.58,.294),(.099,.048,.077),gold,14,8,turn)
        ball((s*.141,-.614,.299),(.036,.021,.06),ink,12,7,turn)
        sweep(mirror([(.033,-.628,.321,.026),(.116,-.607,.351,.044),(.23,-.536,.401,.04),(.31,-.48,.416,0)],s),plum,9)
        sweep(mirror([(.219,-.51,.233,.049),(.255,-.568,.194,.042,brass),(.234,-.619,.142,.036),(.167,-.666,.12,0)],s),plum,9)
    sweep([(-.128,-.57,.223,0),(-.091,-.595,.19,.013),(.028,-.597,.182,.012),(.062,-.601,.213,.013),(.127,-.576,.181,0)],ink,6)
    cap=len(verts)
    # Fixed shoulder pivot: _Pose.y=0 leaves a slit, -.24 shields the eyes.
    sweep([(0,0,.38,.633,shadow),(0,0,.406,.678,seam),(0,0,.437,.69,brass),
           (0,0,.457,.688,shadow),(0,0,.66,.522,shadow),(0,0,.772,.292,shadow)],shadow,24,.93)
    for j in range(6):
        a=j*tau/6; x,y=sin(a),-cos(a)
        # Shield scales; narrow upper edges meet the crown hexagon.
        outline=[(-.288,-.126),(0,-.197),(.288,-.126),(.268,.044),(.138,.165),(-.138,.165),(-.268,.044)]
        plate((x*.525,y*.511,.598),outline,[(0,-.095,shadow),(.993,-.067,shadow),(1,.03,brass),
              (.969,.047,seam),(.933,.056,metal),(.88,.075,shell),(0,.095,violet)],(-44,0,j*60))
        star((.626*x,.614*y,.59),.066,0,j*60)
        for s in sides:
            ball((.656*x+s*.226*cos(a),.642*y+s*.226*sin(a),.519),.023,'DB8D53',8,5)
    crown=[(.322*cos(pi*j/3),.322*sin(pi*j/3)) for j in range(6)]
    plate((0,0,.763),crown,[(0,-.058,plum),(1,0,plum),(.93,.025,shell),(0,.062,violet)],(-90,0,0))
    ring((0,0,.822),.138,.016,brass,(90,0,0),18)
    plate((0,0,.826),[(cos(i*pi/5)*(.114 if i%2==0 else .054),sin(i*pi/5)*(.114 if i%2==0 else .054)) for i in range(10)],
          [(0,-.019,brass),(1,0,gold),(0,.031,honey)],(-90,0,0))
    motion(cap,.5)


# Props ---------------------------------------------------------------------
def hay():
    # A loose, wind-swept stook. Alternating broad straw locks hide the core.
    straw=['E79127','F5B837','FFD059','FFDC71','EAA931']
    sweep([(0,0,.018,.451,'BD6521'),(0,0,.179,.439),(.014,0,.424,.26),(.049,.006,.723,0)],straw[1],16,.83)
    for j in range(26):
        a=tau*j/26; x,y=cos(a),sin(a)*.82
        r=.446+.046*sin(7*a); z=.674+.093*cos(4*a)+.046*sin(9*a)
        sweep([(x*(r+.038),y*(r+.038),.026+.026*cos(10*a),0,'CA7722'),(x*r,y*r,.092,.085),
               (x*.331,y*.331,.231,.095),(x*.237,y*.237,.377,.068),(.045+x*.154,y*.154,z-.126,.065,straw[(j+1)%5]),
               (.113+x*.218,y*.23,z,0,honey)],straw[(j*3)%5],8,.76,(x,y,0))
        if j%2:
            sweep([(x*.472,y*.48,.057,0),(x*.402,y*.412,.192,.015),(x*.29,y*.29,.31,0)],honey,6)
    for i in range(3):
        start=len(verts)
        ring((0,0,.317+.032*i),.328-.02*i,.021,('AE5E26','E38930','A65421')[i],(90,0,0),23,7)
        for k in range(start,len(verts)):
            x,y,z=verts[k]; verts[k]=(x,y*.86,z)
    for s in sides:
        sweep(mirror([(.004,-.28,.353,.022),(.095,-.312,.292,.018),(.117,-.367,.158,.018),(.142,-.374,.113,0)],s),'AD5C28',7)
    ball((0,-.285,.345),(.055,.036,.043),wood,10,6)
    for j in range(3): wheat((-.083+j*.123,-.085,.664-.054*(j%2)),.333,(-24,3,42)[j])
    for j in range(5):
        x=-.369+j*.173
        rod((x,-.328+.06*sin(j*4),.027),(x+.159,-.427+.055*sin(j*5),.033),.013,straw[j],6)


def whistle():
    # +Y in design space -> +Z in Unity, as with the classic arrow.
    # Three advancing pressure fronts and a small pair of comet trails.
    for j,(y,r,t,c) in enumerate([(-.275,.334,.027,'4EACFA'),(-.079,.274,.035,'4EF6FF'),(.139,.187,.041,ice)]):
        ring((0,y,0),r,t,c,n=28,m=8)
        for s in sides:
            a=s*.65+j*.27
            ball((r*cos(a),y+t*.4,r*sin(a)),t*1.32,white,8,6)
    sweep([(0,-.355,0,0,'2774EF'),(0,-.01,0,.08,'46DFFF'),(0,.262,0,.115),
           (0,.371,0,.071,ice),(0,.449,0,0,white)],mint,10,ref=(0,0,1))
    for s in sides:
        sweep(mirror([(.124,-.431,.034,0),(.123,-.22,.063,.024),(.087,.068,.041,.033,ice),(.027,.297,.017,0)],s),'62D1FF',7)
        star((.224*s,.167,.114*s),.056,17*s)


def plank():
    # Splintered pine palisade with iron strap, nail heads and split heartwood.
    pine='C27C42'; grain='8C4728'; iron='536074'
    outline=[(-.173,-.46),(.173,-.46),(.173,.327),(.097,.238),(.049,.468),(.004,.277),(-.108,.391),(-.139,.201),(-.173,.258)]
    # Concave break: partition the serrated edge into trapezoids, bevel around
    # the sides independently of the front/back face triangulation.
    for i in range(2,len(outline)-1):
        right,zr=outline[i]; left,zl=outline[i+1]
        row=[]
        for y,c in [(.062,grain),(-.062,pine)]:
            row.append([add((x,y,z+.46),c) for x,z in [(left,-.46),(right,-.46),(right,zr),(left,zl)]])
        faces.extend([tuple(reversed(row[0])),tuple(row[1])]); smooth.extend([False,False])
        for j in (0,2,3,1):
            if (j==3 and i<len(outline)-2) or (j==1 and i>2): continue
            k=(j+1)%4
            f=[row[0][j],row[0][k],row[1][k],row[1][j]]
            faces.append(tuple(add(verts[v],'F6C47F' if j==2 else grain) for v in f)); smooth.append(False)
    for x,z,d in [(-.115,.071,.49),(-.063,.32,.37),(.084,.053,.53),(.128,.38,.247)]:
        sweep([(x,-.064,z,0),(x-.012,-.064,z+d*.41,.009),(x+.014,-.064,z+d*.76,.006),(x,-.064,z+d,0)],grain,6,.5)
    ring((.023,-.066,.427),.034,.008,grain,n=11)
    ball((.024,-.065,.425),(.014,.007,.022),wood,8,5)
    block((0,0,.223),(.193,.075,.067),iron,(0,5,0),'354051')
    for s in sides:
        ball((s*.107,-.074,.222-.01*s),(.029,.019,.029),'A9B8C2',9,5)
    sweep([(.041,-.066,.823,.007),(.038,-.067,.674,.01),(.009,-.067,.606,.006),(.014,-.067,.55,0)],leather,5,.38)
    sweep([(-.009,0,.66,.029),(-.036,.016,.734,.019),(-.061,.062,.852,0)],'E6A45C',5,.53,soft=False)


def granary():
    # Oak frame, honey plaster, reinforced double doors and a wheat cartouche.
    timber='86412A'; pine='BD733B'; wall='F6CD87'; roof='B63C30'; tile='EB673C'
    block((0,0,.082),(.612,.467,.082),'88756D',edge='715954')
    block((0,0,.532),(.545,.421,.404),wall,edge=pine)
    for s in sides:
        for t in sides: block((.505*s,.389*t,.537),(.067,.063,.413),timber)
        for j in range(3):
            block((.554*s,-.227+j*.224,.532),(.024,.088,.324),'EFB263',edge=pine)
        block((s*.236,-.451,.507),(.234,.039,.369),pine,edge=timber)
        for j in range(3): block(((.086+.147*j)*s,-.485,.497),(.069,.021,.339),('D08C47','DEA05B','D08C47')[j])
        for z in (.266,.733):
            block((s*.243,-.516,z),(.228,.025,.037),timber)
            for x in (.084,.401): ball((s*x,-.544,z),.018,brass,7,5)
        block((s*.237,-.523,.5),(.032,.021,.284),timber,(0,-39*s,0))
        ring((s*.078,-.559,.494),.042,.01,gold,n=13)
        ball((s*.078,-.555,.533),.022,brass,8,6)
    for z in (.162,.889): block((0,0,z),(.597,.472,.045),timber)
    plate((0,0,1.02),[(-.61,-.122),(.61,-.122),(0,.327)],[(0,-.416,pine),(1,-.416,wall),(1,.416,wall),(0,.416,wall)])
    # Offset terracotta tile courses and cat ear dormers.
    for s in sides:
        block((s*.333,0,1.147),(.43,.562,.064),roof,(0,34*s,0),timber)
        for j in range(4):
            for i in range(6):
                x=.103+.174*j; z=1.468-.118*j
                block((s*x,-.457+.183*i,z),(.122,.093,.039),tile if (i+j)%3 else 'DD5330',(0,28*s,0),roof)
        plate((s*.423,-.194,1.383),[(-.166,-.118),(.166,-.118),(s*.085,.185)],
              [(0,-.125,timber),(1,-.108,roof),(1,.11,roof),(.85,.128,tile),(0,.13,tile)])
        plate((s*.423,-.329,1.383),[(-.096,-.078),(.096,-.078),(s*.055,.104)],
              [(0,-.012,timber),(1,0,timber),(.81,.012,'FFC375'),(0,.012,'FFB467')])
    rod((0,-.598,1.467),(0,.598,1.467),.073,roof,10)
    ball((0,-.488,1.078),(.181,.032,.166),timber,16,9)
    ring((0,-.525,1.078),.151,.012,gold,n=18)
    wheat((0,-.538,1.078),.231,24)
    for s in sides:
        rod((.546*s,-.471,.921),(.546*s,-.522,.79),.01,brass)
        ball((.546*s,-.522,.73),(.066,.066,.088),'FFBE46',12,6,shape=.65)
        for z in (.653,.807): rod((.546*s,-.522,z-.011),(.546*s,-.522,z+.011),.051,timber)


builders={'dog':dog,'bean':bean,'raiderFox':raider_fox,'raiderDog':raider_dog,'dart':dart,'lid':lid,
          'hay':hay,'whistle':whistle,'plank':plank,'granary':granary}


def child(node,key): return next(e for e in node.elems if e.id==key)
def props(node): return {p.props[0]:p.props[4:] for p in child(node,b'Properties70').elems}


def verify(path,name):
    root,_=parse_fbx.parse(str(path))
    objects=child(root,b'Objects')
    types=[e.id for e in objects.elems]
    assert all(types.count(k)==1 for k in (b'Model',b'Geometry',b'Material'))
    assert not set(types).intersection((b'Deformer',b'Texture',b'AnimationStack',b'Video'))
    geom=child(objects,b'Geometry'); coords=child(geom,b'Vertices').props[0]
    gs=props(child(root,b'GlobalSettings')); tf=props(child(objects,b'Model'))
    assert gs[b'UpAxis']==[1] and gs[b'UpAxisSign']==[1] and gs[b'UnitScaleFactor']==[100.]
    for k in (b'Lcl Translation',b'Lcl Rotation',b'Lcl Scaling'):
        assert all(abs(x-int(k==b'Lcl Scaling'))<.0001 for x in tf.get(k,()))
    assert len(coords)==len(verts)*3 and abs(min(coords[1::3]))<.0001
    assert max(abs(coords[3*i+j]-v) for i,(x,y,z) in enumerate(verts) for j,v in enumerate((-x,z,y)))<.0001
    idx=child(geom,b'PolygonVertexIndex').props[0]
    assert len(idx)==3*sum(len(f)-2 for f in faces) and all((v<0)==(i%3==2) for i,v in enumerate(idx))
    norm=child(geom,b'LayerElementNormal')
    normals=child(norm,b'Normals').props[0]
    count=len(idx) if child(norm,b'MappingInformationType').props[0]==b'ByPolygonVertex' else len(verts)
    if child(norm,b'ReferenceInformationType').props[0]==b'IndexToDirect':
        ni=child(norm,b'NormalsIndex').props[0]
        assert len(ni)==count and max(ni)<len(normals)//3
    else: assert len(normals)==count*3
    assert all(.99<normals[j]**2+normals[j+1]**2+normals[j+2]**2<1.01 for j in range(0,len(normals),3))
    assert set(child(child(geom,b'LayerElementMaterial'),b'Materials').props[0])=={0}
    layer=child(geom,b'LayerElementColor'); colors=child(layer,b'Colors').props[0]
    assert child(layer,b'MappingInformationType').props[0]==b'ByPolygonVertex'
    ids=child(layer,b'ColorIndex').props[0]
    assert len(ids)==len(idx)
    for v,c in zip(idx,ids):
        expected=rgb[v if v>=0 else ~v]
        assert max(abs(colors[c*4+j]-expected[j]) for j in range(4))<.005
    tags=set(round(a*255) for a in colors[3::4])
    expected={64,128,191,255} if name in ('dog','raiderFox','raiderDog') else {'lid':{128,255},'dart':{191,255}}.get(name,{255})
    assert tags==expected, tags
    print('VERIFIED',path,'vertices',len(verts),'triangles',len(idx)//3,'FBX xyz (m)',
          *[round(max(coords[i::3])-min(coords[i::3]),4) for i in range(3)],'alpha8',sorted(tags),'1 mesh / 1 material')


def build(name,check_only=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system='METRIC'
    verts.clear(); faces.clear(); rgb.clear(); smooth.clear()
    builders[name]()
    bottom=min(z for x,y,z in verts)
    verts[:]=[(x,y,z-bottom) for x,y,z in verts]
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([(-x,-y,z) for x,y,z in verts],[],faces)
    assert not mesh.validate(verbose=True)
    mesh.polygons.foreach_set('use_smooth',smooth)
    layer=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
    for loop in mesh.loops: layer.data[loop.index].color_srgb=rgb[loop.vertex_index]
    mesh.color_attributes.active_color=layer
    mesh.materials.append(bpy.data.materials.new('ProloguePaint'))
    mesh.update()
    if check_only:
        mesh.calc_loop_triangles()
        assert min(t.area for t in mesh.loop_triangles)>1e-10, name
        assert all(len({rgb[j][3] for j in f})==1 for f in faces), name
        print('IN MEMORY ONLY',name,len(mesh.loop_triangles),'triangles',sorted({c[3] for c in rgb}))
        return
    ob=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob; ob.select_set(True)
    path=OUT/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,global_scale=1,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
        colors_type='SRGB',prioritize_active_color=True,bake_anim=False,use_triangles=True,mesh_smooth_type='OFF')
    verify(path,name)


if __name__=='__main__':
    names=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    check_only=names[:1]==['--check-only']
    if check_only: names=names[1:]
    if not names or any(n not in builders for n in names):
        raise ValueError('Specify models after -- [--check-only], choices: '+', '.join(builders))
    if not check_only: OUT.mkdir(exist_ok=True)
    for name in dict.fromkeys(names): build(name,check_only)
