"""Blender 5.3 --background --factory-startup --python meadow.py [-- preview]
Work in drawing coordinates (right, distance, height), in metres.
"""
import bpy, random, sys, os, numpy as np
from math import sin,cos,pi,tau,sqrt,atan2,hypot,radians
from mathutils import Vector
out=os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
R=random.Random(7638); u=R.uniform; pick=R.choice
V=[]; F=[]; C=[]; smooth=[]
def rgb(c):return tuple(bytes.fromhex(c)) if type(c)==str else c
def shade(c,t):return tuple(v*t for v in rgb(c))
def lerp(a,b,t):return tuple(v+(w-v)*t for v,w in zip(rgb(a),rgb(b)))
def vert(x,z,h,c):
    V.append((x,-z,h)); C.append(rgb(c));return len(V)-1
def face(f,s=True):F.append(f[::-1]);smooth.append(s)
def bridge(a,b,s=True,closed=True):
    for i in range(len(a)-int(not closed)):
        j=(i+1)%len(a);face((a[i],a[j],b[j],b[i]),s)
def loft(rings,s=True,bottom=False,top=True):
    if bottom:face(rings[0][::-1],False)
    for a,b in zip(rings,rings[1:]):bridge(a,b,s)
    if top:face(rings[-1],False)
def profile(x,z,y,r,rows,n=8,a=0,sy=1,s=True,bottom=False,top=True,rough=0,lean=(0,0)):
    unit=[(cos(t)*f,sin(t)*f*sy) for t,f in ((a+tau*i/n,1+u(-rough,rough) if rough else 1) for i in range(n))]
    rings=[[vert(x+lean[0]*h+dx*r*w,z+lean[1]*h+dz*r*w,y+h,c) for dx,dz in unit] for h,w,c in rows]
    loft(rings,s,bottom,top)
def blob(x,z,y,w,d,h,c,n=7,rough=.09,flat=False,deep=False):
    rows=[(-h*.86,.46,shade(c,.68)),(-.15*h,1,shade(c,.87)),(.59*h,.82,shade(c,1.03)),(.94*h,.37,shade(c,1.09))]
    if not deep:rows.pop(0)
    profile(x,z,y,w,rows,n,u(0,tau),d/w,not flat,deep,rough=rough)
def box(x,z,y,w,d,h,c,b=.035,a=0,base=.77,top=1.06):
    # Bevels on all twelve edges. y is the bottom of the block.
    b=min(b,min(w,d,h)*.43);cs=cos(a);sn=sin(a);rings=[]
    for H,e,t in [(0,b,base*.88),(b,0,base),(h-b,0,1),(h,b,top)]:
        i=w*.5-e;j=d*.5-e;k=b-.66*e
        rings.append([vert(x+cs*p-sn*q,z+sn*p+cs*q,y+H,shade(c,t)) for p,q in [(-i+k,-j),(i-k,-j),(i,-j+k),(i,j-k),(i-k,j),(-i+k,j),(-i,j-k),(-i,-j+k)]])
    loft(rings,False,True)
def beam(p,q,r,r2,c,n=7):
    p=Vector(p);q=Vector(q);w=(q-p).normalized();a=w.orthogonal().normalized();b=w.cross(a)
    circle=[a*cos(i*tau/n)+b*sin(i*tau/n) for i in range(n)]
    loft([[vert(*(o+v*d),shade(c,f)) for v in circle] for o,d,f in [(p,r,.81),(q,r2,1)]],True,False)
def mark(x,z,y,w,d,c,n=7,a=0):
    cs=cos(a);sn=sin(a);ring=[]
    for i in range(n):
        p=w*cos(tau*i/n)*u(.8,1.12);q=d*sin(tau*i/n)*u(.8,1.12)
        ring.append(vert(x+p*cs-q*sn,z+p*sn+q*cs,y,c))
    face(ring,False)
def grain(x,z,h,a,w,d,c):
    cs=cos(a);sn=sin(a)
    face([vert(x+p*w*cs-q*d*sn,z+p*w*sn+q*d*cs,h,c) for p,q in [(-1,0),(-.28,-.4),(.23,-.7),(1,.15),(.19,.26),(-.44,.64)]],False)
def woodend(x,z,h,r):
    for i,c in enumerate(['FFD390','D28A4E','F8C682','DF9658','FFCC86','CB824C']):
        mark(x+.034*r*i,z-.018*r*i,h+.001*i,r*[1,.79,.715,.49,.42,.17][i],r*[1,.81,.72,.54,.445,.185][i],c,12)
# Ground, trail and soil

def clamp(v):return max(0,min(1,v))
def road(z):
    blend=clamp((z+1.07)/.57); taper=clamp((z-16.04)/1.4)
    return 1.47+2.75*blend-2.47*taper+.08*sin(2.27*z)+.072*sin(4.78*z)+.055*sin(.88*z)
def ground(x,z):
    d=abs(x)-road(z)
    return -.011+clamp(d*5)*(.047+.024*sin(8*z+x))+clamp((d-.62)/3)*(.39+.14*sin(x*3+z)+.15*sin(1.86*z))+clamp((abs(x)-6)/4)*(.71+.6*sin(2*x+z*.7))
shadows=[]
def occlusion(x,z,w,d,k):shadows.append((x,z,w,d,k))
for side in [-1,1]:
    old=None
    for i in range(166):
        z=-9+.2*i; w=road(z)+u(-.095,.095)
        row=[]
        for j,(x,c) in enumerate([(0,'FFE4A2'),(w*.47,'FEE09B'),(w*.74,'F9D590'),(w-.18,'F1C580'),(w,'DAA665'),(w+.048,'A4B94C'),(w+.125,'D4E660'),(w+.32,'C3DD59'),(w+.61,'B2D656'),(w+1.04,'90C757'),(w+1.56,'7CBB54'),(w+2.21,'5DA950'),(w+3.1,'479851'),(w+4.33,'418D4F'),(w+6,'40864F'),(13,'327957')]):
            y=0 if j<4 else (-.009 if j==4 else (.031 if j==5 else max(.05,ground(side*x,z))))
            factor=1 if not j else u(.977,1.018) if j<4 else u(.91,1.065)
            if j in (1,2,3):factor=1+(factor-1)*.15+.008*sin(z*2+x)
            row.append(vert(side*x,z,y,shade(c,factor)))
        if old:bridge(old if side>0 else row,row if side>0 else old,True,False)
        old=row
groundcount=len(V)
for i in range(630):
    z=u(-8,23); t=u(-1,1); x=t*(road(z)-.12)
    if -.9<z<.9:continue
    w=pick([u(.017,.046),u(.04,.09),u(.06,.15)])
    c=lerp('FFE3A0','F0C582',t*t)
    mark(x,z,u(.002,.005),w,w*u(.38,.87),shade(c,u(.90,1.045)),pick([5,6,7]),u(-.42,.42))
for i in range(25):
    z=u(1.4,16.2);x=pick([-1,1])*u(1.3,3.59)
    for j in range(3):mark(x+.036*j,z+.084*j,.006,.082-.014*j,.03,shade('E7BA79',u(.98,1.08)+(0 if i%3==0 else .062)),6,-.34)
# Seven bays of the timber rampart
steel='54586A';iron='7A8591';nail='B8C1C8'
for i in range(7):
    x=(i-3)*1.2
    occlusion(x,-.22,1.32,1.55,.3)
    box(x,0,-.09,1.195,1.42,.575,'A96138',.059)
    box(x,0,.35,1.198,1.49,.11,'84452C',.028)
    for j in [-1,0,1]:
        p=x+j*.393;box(p,0,.424,.393,1.13,.226,pick(['E6A25C','E19B53','EFB16A','EAA45A']),.032)
        for k in range(4):
            off=u(-.143,.143)
            if j==0 and abs(off)<.055:off=.055 if off>0 else -.055
            grain(p+off,u(-.31,.31),.6515,pi/2+u(-.065,.065),u(.07,.2),u(.009,.022),pick(['D9914C','FFD08B','F6BD70']))
        if R.random()<.42:
            q=u(-.4,.4)
            if j==0 and abs(q)<.152:q=.152 if q>0 else -.152
            mark(p,q,.652,.053,.093,'C38148');mark(p,q,.653,.035,.068,'F4B869')
    for sign in [-1,1]:
        z=sign*.643
        box(x,z,.372,.77,.214,.278,'D99650',.033)
        grain(x,z,.6515,.016,.26,.019,'F7BF75')
        for s in [-1,1]:
            p=x+.49*s
            box(p,z,-.03,.22,.214,.68,'CA7E45',.031)
            box(p,z,.302,.224,.22,.092,steel,.017)
            profile(p,z,.647,.052,[(0,1,steel),(.012,1,iron),(.024,.68,nail)],8)
            if sign<0:beam((p,-.75,.347),(p,-.767,.347),.032,.026,nail,6)
# Forest plants and props
barks=['955039','A35738','9C5536','814235','B46A41']
def root(x,z,y,r,h,c):
    profile(x,z,y,r,[(-.07,1.27,shade(c,.55)),(.18*h,1.09,shade(c,.85)),(.56*h,.91,c),(h,.78,shade(c,.9))],10,.12,rough=.095)
    for j in range(5):
        a=tau*j/5+u(-.31,.31)
        beam((x+r*.66*cos(a),z+r*.66*sin(a),y+.38*h),(x+r*1.6*cos(a),z+r*1.6*sin(a),y-.034),r*.25,r*.37,shade(c,u(.88,1.07)),5)
    occlusion(x,z,r*4.1,r*3.67,.28)
fircolors=[('25705F','419E74','87C86A'),('216060','32917C','68BF84'),('317D61','50A66B','A5D864'),('226866','399577','73B976'),('28636B','328784','60AC88')]
def fir(x,z,h,detail=True):
    y=ground(x,z)-.09;r=h*u(.26,.32); bark=pick(barks);pal=pick(fircolors)
    if detail:root(x,z,y,r*.27,h*.44,bark)
    else:beam((x,z,y-.24),(x,z,y+.55*h),r*.26,r*.17,bark)
    occlusion(x-.22*r,z-.18*r,r*1.68,r*1.48,.25)
    tilt=u(-.087,.087)
    for layer,(base,width,length) in enumerate([(.255,1,.432),(.434,.826,.406),(.615,.597,.397)]):
        n=[9,8,7][layer] if detail else 5
        a=u(0,tau); c=shade(pal[layer],1.22-.054*layer);rings=[]
        wiggles=[u(-.035,.034) for i in range(n)]
        for radius,alt,lobe,t in [(.79,.028,1,.62),(1,.057,1,1.005),(.97,.16,.87,1),(.52,.52,.29,1.04),(.106,.96,0,1.08),(.055,1,0,1.14)]:
            if not detail and alt in [.16,1]:continue
            ring=[]
            for j in range(5*n if detail else 3*n):
                steps=5 if detail else 3;theta=a+tau*j/(steps*n);val=[1,.29,0,0,.29][j%5] if detail else int(j%3==0)
                rad=radius*width*r*(1+(.03-.145*val+wiggles[j//steps])*lobe)
                ht=h*(base+length*(alt+(.132*val+wiggles[j//steps]-.06)*lobe))
                ring.append(vert(x+rad*cos(theta)+tilt*ht,z+rad*sin(theta),y+ht,shade(c,t*(1-.084*lobe*val))))
            rings.append(ring)
        loft(rings,True,True)
def oak(x,z,h,detail):
    y=ground(x,z)-.1;r=.31*h;c=pick(barks);tip=pick(['88C741','BAD855','69B94F','7CC353','71C462'])
    if detail:root(x,z,y,r*.25,h*.69,c)
    else: beam((x,z,y-.25),(x,z,y+.69*h),r*.22,r*.135,c)
    occlusion(x,z,1.6*r,1.4*r,.32)
    for i in range(5 if detail else 3):
        a=tau*i/(5 if detail else 3)+z; p=x+cos(a)*r*.65; q=z+sin(a)*r*.65
        if detail:beam((x,z,y+.33*h),(p,q,y+.69*h),r*.14,r*.084,c)
        blob(p,q,y+u(.61,.73)*h,r*.69,r*.68,r*.7,lerp('248760',tip,u(.1,.82)),8,.11,False,True)
        if detail:blob(p+.26*r*cos(a),q+.26*r*sin(a),y+.73*h,r*.4,r*.38,r*.38,shade(tip,.96),6,deep=True)
    blob(x,z,y+.808*h,r*.81,r*.78,r*.78,tip,9,.08,False,True)
def stump(x,z,r,h):
    y=ground(x,z)-.038;c=pick(barks);root(x,z,y,r,h,c)
    profile(x,z,y+h-.048,r,[(0,.816,c),(.048,.788,'C78350'),(.061,.73,'FFCE89')],11)
    woodend(x,z,y+h+.064,r*.675)
    beam((x,z,y+.32*h),(x+r*1.18,z-.075,y+.76*h),r*.28,r*.188,c)
    beam((x+r*1.18,z-.075,y+.76*h),(x+r*1.22,z-.076,y+.79*h),r*.186,r*.17,'F6B371')
    for i in range(6):
        a=pi+pi*i/6;beam((x+r*.97*cos(a),z+r*.97*sin(a),y+.35*h),(x+r*.82*cos(a),z+r*.82*sin(a),y+h*u(.61,.94)),r*.072,.005,shade(c,1.22),4)
def rock(x,z,r,moss=True):
    y=max(0,ground(x,z))-.034;h=r*u(.75,1.28) if moss else r*u(.42,.72)
    c=pick(['AB9C93','AFA6A1','9C9191','B9AA96','C2B19B'])
    profile(x,z,y,r,[(-.13*r,1,shade(c,.61)),(.35*h,1,shade(c,.89)),(.86*h,.73,shade(c,1.1)),(h,.42,shade(c,1.16))],7,u(0,1),.87,False,rough=.157,lean=(.17,-.077))
    if moss:
        profile(x+.14*h,z-.071*h,y,r,[(.68*h,.789,'698533'),(.846*h,.8,'94B43B'),(1.012*h,.56,'B9D751'),(1.058*h,.35,'CEE062')],8,.11,.86,rough=.088)
    occlusion(x,z,r*1.79,r*1.62,.3)
def bush(x,z,r):
    y=ground(x,z)-.04; c=pick(['5FAE4C','7EBC54','429E65','91C741','40996C'])
    for dx,dz,sz in [(0,0,1),(.66,-.33,.53),(-.62,.18,.62)]:
        blob(x+dx*r,z+dz*r,y+r*.23,r*sz,r*.89*sz,r*.78*sz,shade(c,u(.88,1.14)),7,.13)
    for i in range(6):
        a=u(0,tau);d=r*u(.19,.84);p=x+cos(a)*d;q=z+sin(a)*d
        blob(p,q,y+r*.93-.48*d,r*.302,r*.273,r*.265,shade(c,u(1,1.23)),5)
    occlusion(x,z,r*1.69,r*1.65,.2)
def mushroom(x,z,h):
    y=ground(x,z)-.012;r=h*.56; cap=pick(['F65037','ED5333','E54835','FF833D'])
    profile(x,z,y,r,[(0,.44,'BD834B'),(.16*h,.38,'FFDC9B'),(.6*h,.249,'FFF7D8')],7)
    profile(x,z,y,r,[(.47*h,.61,'FFDDB1'),(.52*h,.963,'FFF0BA'),(.59*h,1,shade(cap,.84)),(.864*h,.64,cap),(.99*h,.29,shade(cap,1.15))],10,bottom=True)
    for i in range(5):
        a=tau*i/5+.13; d=u(.48,.82);dy=(.988-.36*(d-.29) if d<.64 else .864-.75*(d-.64))*h
        p=x+r*cos(a)*d;q=z+r*sin(a)*d
        beam((p-r*.12*cos(a),q-r*.12*sin(a),y+dy-.095*h),(p+r*.017*cos(a),q+r*.017*sin(a),y+dy+.006*h),.155*r,.13*r,'FFF2CF',6)
    occlusion(x,z,r*1.58,r*1.58,.22)
def acorn(x,z,r):
    y=max(0,ground(x,z));a=u(0,tau);c=cos(a);s=sin(a);start=len(V)
    profile(0,0,0,r,[(r*b,d,t) for b,d,t in [(-1.52,.13,'B56430'),(-1.13,.71,'D78535'),(-.55,.95,'E49941'),(.18,.96,'BF6C2B'),(.24,1.12,'663529'),(.52,1.11,'9D5129'),(.92,.78,'A85C2E'),(1.14,.23,'73321B'),(1.49,.16,'915131')]],9)
    for i in range(9):
        t=i*tau/9;beam((r*cos(t),r*sin(t),r*.39),(.72*r*cos(t+.25),.72*r*sin(t+.25),.92*r),r*.16,r*.084,'D98541',4)
    for i in range(start,len(V)):
        p,q,t=V[i];d=t*.94+q*.341
        V[i]=(x+d*c-p*s,-(z+d*s+p*c),y+.94*r+t*.341-q*.94)
    occlusion(x,z,r*2.26,r*2.14,.19)
# Pathfinder gate: angled double doors and iron straps. The centre remains open.
def fence(p,q,count):
    x,z=p;dx=(q[0]-x)/count; dz=(q[1]-z)/count; a=atan2(dz,dx)
    for i in range(count+1):
        X=x+i*dx;Z=z+i*dz;y=ground(X,Z)-.08;h=u(.79,1.03)
        profile(X,Z,y,.128,[(-.13,1.06,'744027'),(.21,1,'A45D38'),(h-.034,1,'CE884B'),(h,.86,'FFCC85')],8,a)
        occlusion(X,Z,.49,.47,.19)
        if i<count:
            for dy in [.18,.51]:box(X+dx/2,Z+dz/2,y+dy,hypot(dx,dz)+.06,.116,.144,'B16E40',.02,a)
for sign in [-1,1]:
    fence((sign*2.64,17.53),(sign*7.01,16.12),5)
    fence((sign*5.72,6.37),(sign*5.84,9.53),4)
    fence((sign*4.63,-.21),(sign*5.49,-2.46),3)
    p=sign*2.36;z=17.5
    occlusion(p,z,1.42,1.53,.36)
    box(p,z,-.086,.86,.88,.58,'828187',.084)
    box(p,z,.41,.793,.828,.132,iron,.037)
    box(p,z,.5,.737,.722,2.076,'B86D3B',.062)
    box(p,z,2.38,.77,.765,.151,steel,.034)
    box(p,z,2.516,.867,.856,.25,'DD9249',.061)
    woodend(p,z,2.774,.31)
    for j in [-1,1]:beam((p+j*.233,z-.365,.51),(p+j*.201,z-.36,2.355),.036,.015,'D58A44',5)
    for y in [.64,2.08]:
        box(p,z,y,.762,.744,.146,steel,.026)
        for j in [-1,1]:beam((p+j*.24,z-.366,y+.073),(p+j*.24,z-.408,y+.073),.057,.039,nail,7)
    a=atan2(.867,-sign*.5)
    def leafpos(l,d):return (sign*1.951+l*cos(a)-d*sin(a),17.449+l*sin(a)+d*cos(a))
    for j in range(5):
        X,Z=leafpos(.152+.305*j,0);box(X,Z,.062,.307,.184,2.13-.068*j,pick(['AA6031','B97A47','BB6A36']),.026,a)
    for dy in [.38,1.55]:
        box(*leafpos(.758,0),dy,1.58,.232,.16,steel,.02,a)
        for t in [.14,.71,1.389]:
            beam((*leafpos(t,.113*sign),dy+.08),(*leafpos(t,.152*sign),dy+.08),.058,.046,nail,6)
for j in range(-2,3):box(j*.782,17.505,-.15,.777,.857,.208,pick(['DABD90','CBAD81','E8C491']),.061)
# Set dressing: preserve distinct negative spaces between tree crowns in the near rows.
for sign in [-1,1]:
    for x,z,h in ([(5.76,1.58,3.66),(5.98,5.9,4.35),(5.83,10.75,4.1),(5.58,14.25,3.84),(4.16,18.55,4.2),(3.16,21.54,3.24)] if sign==-1 else [(5.81,2.14,4.05),(6.01,7.84,4.47),(5.87,12.51,4.15),(5.42,15.6,3.48),(4.59,18.48,4.39),(3.61,21.88,4.11)]):fir(sign*x,z,h)
    for j in range(9):
        z=-4.44+3.29*j;x=sign*u(7.32,8.24)
        (oak if j%3==1 else fir)(x,z,u(4.3,5.94),False)
    for j in range(7):
        z=-6+4.51*j;(oak if j%2==0 else fir)(10.83*sign,z,u(4.1,6.24),False)
    oak(sign*4.57,-4.7,3.57,True);oak(sign*6.48,4.1 if sign==1 else 8.15,3.58,True)
    fir(sign*3.95,-2.89,2.69)
    for j in range(15):bush(sign*u(5.15,6.94),u(-1.38,17.12),u(.51,1.05))
    for j in range(14):
        z=u(-7.39,22.36);bush(sign*(road(z)+u(1.04,1.64)),z,u(.34,.66))
    for j in range(10):
        z=u(-5.9,22.32);rock(sign*(road(z)+u(.98,1.645)),z,u(.38,.71))
    for j in range(18):
        z=u(-5.9,22.32);x=sign*(road(z)+u(.07,.89));r=u(.094,.254)
        rock(x,z,r,False);rock(x+sign*.194,z+.19,r*.664,False)
    for j in range(10):
        z=u(.99,16);rock(sign*max(3.878,road(z)-u(.026,.291)),z,u(.055,.141),False)
for x,z,r,h in [(-4.85,8.8,.43,.78),(4.825,5.73,.534,.819),(4.879,10.38,.4,.759),(-4.67,3.89,.339,.607),(-2.524,-1.944,.388,.592)]:stump(x,z,r,h)
for x,z,r in [(-4.916,1.189,.642),(4.86,8.996,.674),(-4.976,12.583,.591),(4.795,14.13,.658),(2.372,-2.545,.442),(-3.876,16.971,.546)]:rock(x,z,r)
for x,z,h in [(-4.5,2.57,.415),(-4.68,5.82,.437),(-4.629,10.304,.315),(-4.64,13.586,.427),(-4.38,15.768,.43),(4.658,1.206,.547),(4.697,4.492,.388),(4.739,7.447,.419),(4.644,11.383,.416),(4.708,15.02,.396),(2.089,-1.873,.364),(-2.106,-2.81,.317)]:
    mushroom(x,z,h); mushroom(x-.26,z-.21,h*.626); mushroom(x+.165,z-.329,h*.37)
for x,z,r in [(3.816,3.911,.132),(3.69,5.197,.157),(-3.91,7.236,.14),(-3.803,12.331,.115),(4.175,8.01,.11),(-2.114,-1.889,.147),(3.864,14.72,.153)]:acorn((1 if x>0 else -1)*max(abs(x),3.76+1.55*r) if z>0 else x,z,r)
# Tiny folds in the grasses, buttercups, and daisies

def tuft(x,z,r,n):
    y=ground(x,z)-.051;c=pick(['74BB42','8CC749','BADD4F','A1D843','5EAA44']);t=u(0,tau)
    for j in range(n):
        a=t+tau*j/n;cs=cos(a);sn=sin(a);h=r*u(.47,1.11);w=h*u(.123,.238);stretch=u(.33,.98)*h
        def b(p,q,v,m):return vert(x+p*cs-q*sn,z+p*sn+q*cs,y+v,shade(c,m))
        l=b(0,-w*.43,0,.68);m=b(0,w*.43,0,.68);p=b(.41*stretch,-w,.62*h,1.014);q=b(.41*stretch,w,.62*h,1.073);tip=b(stretch,0,h,1.26)
        face((l,p,q,m),False);face((p,tip,q),False)
def flower(x,z,r,c):
    y=ground(x,z)+.028;h=y+r*2.136
    beam((x,z,y-.046),(x,z,h),.012,.009,'7AAA37',4)
    a=u(0,tau)
    for j in range(5):
        t=a+tau*j/5;cs=cos(t);sn=sin(t)
        face([vert(x+r*(cs*p-sn*q),z+r*(sn*p+cs*q),h+r*d,shade(c,f)) for p,q,d,f in [(.073,0,0,.84),(.61,-.384,.14,1),(.991,-.226,.313,1),(1,.254,.313,1),(.64,.39,.14,1)]],False)
    profile(x,z,h,r,[(0,.36,'EC861C'),(.31*r,.26,'FFDD46')],6)
for sign in [-1,1]:
    for j in range(328):
        z=u(-4.4,21.23);d=u(.01,1.451)**1.91; x=sign*(road(z)+d)
        tuft(x,z,u(.109,.237)+d*.083,pick([3,4,5]))
    for j in range(23):
        z=u(-3.77,18.217);x=sign*(road(z)+u(.22,.772)); c=pick(['FFFCDA','FFFFEE','FFF9D7','FFCF24','9DBEFF','FFD137','FFA48E'])
        for k in range(pick([2,3,4])):
            p=x+u(-.146,.146);q=z+u(-.212,.212);flower(p,q,u(.055,.101),c)
for sign in [-1,1]:
    for j in range(18):
        z=u(.85,16.42);x=sign*(road(z)+u(.075,.27));c=pick(['FFF8EA','FFFAD1','FFD758','FFFCE4'])
        for k in range(3):
            flower(x+u(-.11,.11),z+u(-.13,.13),u(.053,.089),c)
    for j in range(11):
        z=u(.91,16.1);x=sign*(road(z)+u(.039,.187));
        for k in range(4):
            p=x+u(-.128,.132);q=z+u(-.18,.18)
            blob(p,q,.038,.119,.117,.061,pick(['B7D753','BCD954','ABCF4A']),5)
# Bake broad contact shadows on the terrain into the same single vertex colour channel.
P=np.array(V[:groundcount]); ao=np.ones(len(P))
for x,z,w,d,k in shadows:
    weight=np.maximum(0,1-((P[:,0]-x)/w)**2-((P[:,1]+z)/d)**2)**1.64
    ao*=1-weight*k
for i,t in enumerate(ao):C[i]=shade(C[i],max(.715 if i%16>=4 else .93,t))
print('clearance',max((h,x,-z) for x,z,h in V if abs(x)<=3.7 and -16<=z<=-.8))
mesh=bpy.data.meshes.new('Meadow');mesh.from_pydata(V,[],F);mesh.update()
mesh.polygons.foreach_set('use_smooth',np.asarray(smooth,dtype=np.bool_))
colors=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
indices=np.empty(len(mesh.loops),dtype=np.int32);mesh.loops.foreach_get('vertex_index',indices)
rgba=np.ones((len(indices),4),dtype=np.float32);rgba[:,:3]=np.clip(np.array(C)[indices]/255,0,1)
colors.data.foreach_set('color_srgb',rgba.ravel());mesh.update()
ob=bpy.data.objects.new('Meadow',mesh);scene.collection.objects.link(ob);ob.select_set(True);bpy.context.view_layer.objects.active=ob
bpy.context.view_layer.update()
print('MEADOW vert',len(V),'faces',len(F),'tri',len(mesh.loop_triangles),'corners',len(indices),'bounds Blender',np.min(V,axis=0),np.max(V,axis=0),'attr',colors.name,colors.domain,colors.data_type,flush=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(out,'meadow.fbx'),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,colors_type='SRGB',prioritize_active_color=True,use_mesh_modifiers=False)
if 'preview' in sys.argv:
    # Temporary review camera and vertex-colour material are never part of the exported file.
    from mathutils import Matrix
    mesh.transform(Matrix.Diagonal((1,-1,1,1)));mesh.flip_normals();mesh.update()
    mat=bpy.data.materials.new('Look');mat.use_nodes=True
    nodes=mat.node_tree.nodes;v=nodes.new('ShaderNodeVertexColor');v.layer_name='Color'
    bs=nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.88;bs.inputs['Specular IOR Level'].default_value=.12
    mat.node_tree.links.new(v.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
    scene.world=bpy.data.worlds.new('World');scene.world.color=(.98,1.057,1.16)
    bpy.ops.object.light_add(type='SUN',location=(5,6,9));sun=bpy.context.object;sun.data.energy=2.13;sun.data.angle=.255;sun.rotation_euler=Vector((-.5,-.42,-1)).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add(location=(0,7.32-20*cos(radians(55)),20*sin(radians(55))))
    cam=bpy.context.object;cam.rotation_euler[0]=radians(35);cam.data.type='ORTHO';cam.data.ortho_scale=20.8;scene.camera=cam
    scene.render.engine='CYCLES';scene.cycles.samples=3;scene.cycles.use_denoising=True;scene.cycles.max_bounces=2
    scene.view_settings.view_transform='Standard';scene.render.resolution_x=860;scene.render.resolution_y=1490;scene.render.resolution_percentage=100
    scene.render.filepath=os.path.join(out,'preview.png');bpy.ops.render.render(write_still=True)
