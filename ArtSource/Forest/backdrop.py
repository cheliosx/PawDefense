"""blender --background --factory-startup --python-exit-code 1 --python backdrop.py
Forest beyond the gate. Drawing coordinates (right, distance, height), metres.
The sister script is source only: never import/run its scene builder or exporter.
"""
import ast, bpy, random, numpy as np
from math import sin, cos, pi, tau, sqrt, atan2, hypot, radians, exp
from mathutils import Vector
from pathlib import Path

folder = Path(__file__).resolve().parent
path = str(folder / 'backdrop.fbx')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
R = random.Random(7638)
u, pick = R.uniform, R.choice
V, F, C, smooth, shadows = [], [], [], [], []

# Use the meadow primitives and reproduce just its first terrain pass (same RNG).
# Keep the last cross-section on each bank, including the irregular grass lip.
source = folder / 'meadow.py'
tree = ast.parse(source.read_text(encoding='utf-8-sig'))
for stmt in tree.body:
    if isinstance(stmt, ast.FunctionDef) or (isinstance(stmt, ast.Assign) and
            getattr(stmt.targets[0], 'id', '') in ('fircolors', 'barks')):
        exec(compile(ast.Module([stmt], []), str(source), 'exec'))
first_pass = next(s for s in tree.body if isinstance(s, ast.For) and getattr(s.target, 'id', '') == 'side')
exec(compile(ast.Module([first_pass], []), str(source), 'exec'))
assert len(V) == 2*166*16 and V[-1][1] == -24
lip = {s: [(abs(x), h, c) for (x, z, h), c in zip(V[i-16:i], C[i-16:i])]
       for s, i in [(-1,len(V)//2), (1,len(V))]}
V.clear(); F.clear(); C.clear(); smooth.clear(); R.seed(391842)


def ease(t):
    t = clamp(t)
    return t*t*(3-2*t)


def trail(z):
    turns = [(24,0),(30.7,2.57),(39.5,-3.64),(48.2,4.2),(57,-1.9)]
    for (a,x), (b,y) in zip(turns,turns[1:]):
        if z < b:
            return x + (y-x)*ease((z-a)/(b-a))
    return -1.9


def width(z):
    return road(24) - .78*ease((z-24)/23) + .068*sin(1.62*(z-24))


def ground(x,z):
    d = max(0, z-24)
    e = max(0, abs(x-trail(z))-width(z))
    rise = d*(.18+.098*ease(d/21)) + .21*sin(.63*d)*ease(d/4)
    berm = .105*ease(e/.3) + ease(e/3.7)*(.68+.23*sin(.67*z+.9*x))
    bank = ease((e-2)/11)*(2.6+1.03*cos(.37*z+x*.56)+.68*sin(.55*z-.27*x))
    # Fall away behind the crest: the last terrain row must never form a skyline.
    rise *= 1-ease((z-53)/19)
    return rise + berm + bank + ease((abs(x)-14)/15)*(2+1.3*sin(.32*x+.32*z))*(1-ease((z-42)/12))


# The first metre is an underlap. The z=24 boundary coincides vertex for vertex.
for sign in (-1,1):
    prev = None
    for z in [23,24] + [24+.4*i for i in range(1,76)] + [57,60,64,69,74,78]:
        center = trail(z)
        k = ease((z-24)/2.4)
        row = []
        extras = [15.5,19,23,28,34,40+.16*(z-23)]
        section = lip[sign] + [(d,0,'327957') for d in extras]
        for j,(d,h,c) in enumerate(section):
            offset = d/lip[sign][4][0]*width(z) if j<=4 else d+width(z)-lip[sign][4][0]
            if j>=15: offset = d
            x = sign*(d+(offset-d)*k) + center*(1-ease((d-8)/7))
            new = ground(x,z)
            if j>=16: h = 1.1+(.21*sin(.7*x))
            y = h+(new-h)*k if z>=24 else min(0,h)-.48
            col = shade(c,1+u(-.055,.052)*k*(.15 if j<4 else 1))
            if j>=9: col=lerp(col,'70AE55',.44*k*(.6+.4*cos(.36*x+.3*z)))
            col=lerp(col,'398475',ease((z-46)/9)*.94)
            row.append(vert(x,z,y,col))
        if prev: bridge(prev if sign>0 else row,row if sign>0 else prev,True,False)
        prev = row
terrain = len(V)

# Road flecks aligned to the local slope, flower patches and mossy banks.
for i in range(99):
    z=u(24.7,45); x=trail(z)+u(-.84,.84)*width(z); r=u(.052,.205)
    face([vert(p,q,ground(p,q)+.028,shade('F2CC84',1+.06*sin(i)))
          for p,q in [(x+r*cos(t*1.257),z+.65*r*sin(t*1.257)) for t in range(5)]],False)
for sign in (-1,1):
    for i in range(24):
        z=u(24.5,43); x=trail(z)+sign*(width(z)+u(.23,1.4))
        if i<11: rock(x,z,u(.24,.66),i%3==0)
        elif i<17: bush(x,z,u(.46,.8))
        else:
            for j in range(3): flower(x+.18*j,z+.07*j,u(.085,.14),pick(['FFFDCA','FFD62D']))
        tuft(x+.25*sign,z-.15,.32,4)
    for i in range(7):
        z=25.6+i*1.19 if sign<0 else 32.3+i*1.1
        x=trail(z)+sign*(width(z)+.58)
        y=ground(x,z)-.18
        profile(x,z,y,.116,[(0,1,'905338'),(.96,1,'D49658'),(1,.83,'FFD190')],6)
        if i:
            for offset in (.45,.8):beam((px,pz,py+offset),(x,z,y+offset),.077,.08,'BF7941',5)
        px,pz,py=x,z,y

# Timber cottages: deep eaves, bowed shingle courses, butter-yellow panes and flues.
def cottage(x,z,scale,angle,variant):
    y = ground(x,z)-.06
    cs,sn=cos(angle),sin(angle)
    def pos(p,q,h):return (x+scale*(cs*p-sn*q),z+scale*(sn*p+cs*q),y+scale*h)
    def block(p,q,h,w,d,b,c):
        box(*pos(p,q,h),w*scale,d*scale,b*scale,c,.042*scale,angle)
    def rod(a,b,r,c):beam(pos(*a),pos(*b),r*scale,r*scale,c,6)
    timber='89432D'; wall=['FFD38A','FFE4AF','FFC074'][variant%3]
    roof=['ED502F','CB3430','E96831'][variant%3]
    block(0,0,-.91,3.4,2.94,1.18,'A7836A')
    block(0,0,.18,3.28,2.82,2.07,wall)
    block(0,0,1.99,3.55,3,.25,timber)
    block(0,0,.24,3.43,2.91,.17,timber)
    for side in (-1,1):
        for q in (-1.39,1.39):block(1.56*side,q,.34,.21,.18,1.78,timber)
        block(1.65*side,-.06,.91,.13,1,.99,timber)
        block(1.73*side,-.06,1,.08,.77,.78,'FFE473')
        block(1.78*side,-.06,1,.06,.085,.78,timber)
        block(.99*side,-1.45,.87,.77,.15,.91,timber)
        block(.99*side,-1.55,.975,.59,.09,.691,'FFF08C')
        block(.99*side,-1.61,.975,.075,.055,.691,'B96635')
        block(.99*side,-1.61,1.31,.59,.055,.069,'B96635')
        block(.99*side,-1.59,.81,.91,.28,.14,'AA5A2D')
        q=1.42*side
        tri=[vert(*pos(p,q,h),wall) for p,h in [(-1.91,2.17),(1.91,2.17),(0,4.35)]]
        face(tri if q<0 else tri[::-1],False)
        # Low ends sweep outward; overlapping rows catch a bright strip on each lip.
        for j in range(4):
            t=j/4; t2=(j+1)/4
            def end(f):return (side*(2.1*(1-f)),2.09+1.42*f+.91*f*f)
            p,h=end(t); p2,h2=end(t2)
            c=shade(roof,[.84,.96,1,1.11][j]);rings=[]
            for q in (-1.88,1.85):
                row=[vert(*pos(a,q,b),shade(c,m)) for a,b,m in [(p,h-.15,.49),(p+.09*side,h+.06,.9),(p+.06*side,h+.15,1.14),(p2,h2+.13,1),(p2,h2-.16,.58)]]
                rings.append(row[::-1] if side>0 else row)
            loft(rings,False,True)
            rod((p,-1.895,h-.04),(p2,-1.895,h2-.04),.088,'FFA24C')
    rod((0,-1.99,4.51),(0,1.94,4.51),.163,'FF8745')
    block(0,-1.49,.2,.85,.23,1.53,timber)
    block(0,-1.64,.22,.63,.09,1.32,'BF7238')
    block(0,-1.76,.04,1.17,.62,.19,'DFA561')
    for q,r,c in [(-1.41,.45,timber),(-1.56,.332,'FFEE8C')]:rod((0,q,2.95),(0,q-.155,2.95),r,c)
    block(0,-1.73,2.63,.074,.05,.65,timber)
    block(0,-1.73,2.91,.64,.05,.08,timber)
    chimney=.93 if variant%2 else -.93
    block(chimney,.74,2.74,.58,.58,1.88,'B56649')
    block(chimney,.74,4.43,.78,.73,.24,'FFD597')
    if variant<3:
        for i in range(3):
            r=.175+.102*i
            blob(*pos(chimney+.27*i**1.4,.74,4.99+.59*i),r*scale*1.3,r*scale,r*scale,'FFF3D7',7,deep=True)
    occlusion(x,z,scale*3.15,scale*2.59,.48)

village=[(-2.7,31.95,1.02,.39,0),(4.24,37.55,1.19,-.53,1),(-7.72,41.84,1.03,.64,2),
         (-.34,47.38,.92,-.25,3),(10.8,45.3,.92,-.67,3),(-13.7,36.25,.87,.74,4),(15,32,.86,-.86,5)]
for house in village:cottage(*house)

# Small silhouette pines are deliberately simpler beyond the first two rows.
def pine(x,z,y,h,tone):
    r=u(.193,.293)*h; a=u(0,tau)
    pal=pick(fircolors)
    profile(x,z,y,r,[(-.17*h,.236,'614139'),(.4*h,.13,'905F3F')],5,top=False)
    for j,(start,w,length) in enumerate([(.18,1,.46),(.385,.82,.417),(.575,.64,.425)]):
        c=lerp(pal[j],'337F84',tone)
        rows=[(h*start,w*.78,shade(c,.62)),(h*(start+.046),w,c),(h*(start+length),.054,shade(c,1.23))]
        profile(x,z,y,r,rows,6,a+j*.42,rough=.08,lean=(.045*sin(z),0))

for sign in (-1,1):
    for x,z,h in ([(4.64,25.8,4.56),(3.04,27.69,3.32),(7.55,27,5.68),(6.36,30,5),(8.61,32,5.37)] if sign<0 else
                  [(4.38,25.11,3.86),(6.44,28.7,5),(8.37,26.04,5.61),(6.2,32.55,3.6),(7.96,34.18,5.38)]):
        fir(sign*x,z,h,False)
    for x,z,h in [(9.85,25.74,4.31),(5.49,28.1,2.91),(10.45,31.05,4.53),(12.23,28.5,3.75)]:
        oak(sign*x,z,h,False)
    for i in range(15):
        z=u(24.65,34); x=sign*u(6.8,15.5)
        bush(x,z,u(.6,1.42)) if i<5 else pine(x,z,ground(x,z),u(3.5,6.2),.1)

for row,(z0,stride,reach) in enumerate([(33.6,2.66,23),(38.7,2.78,26),(43.6,2.87,29),(48.5,3.12,32),(52.5,2.5,34),(57,2.56,34)]):
    for i in range(-int(reach/stride),int(reach/stride)+1):
        x=(i+.48*(row%2))*stride+u(-.68,.68); z=z0+u(-1.75,1.75)
        if z<52 and abs(x-trail(z))<width(z)+1.25:continue
        if any(hypot(x-p,z-q)<3.14*s for p,q,s,_,_ in village):continue
        h=u(3.15,6.79) if abs(x)>11 or z>50 else u(2.59,4.97)
        if z<47 and abs(x)<12 and i%3==0:oak(x,z,h*.8,False)
        else:pine(x,z,ground(x,z)-.16,min(h,21.9-ground(x,z)),.1+.085*row)
        occlusion(x,z,h*.58,h*.51,.26)

# Shaded rock buttresses with grassy crowns and clifftop pines.
for x,z,top,r in [(-14,40,10,3.3),(17,44,12,4.1),(-10.7,50,12.65,3.75),(9,53,12.26,4.36),
                   (-23,51,15,5.6),(26,48,14,5),(-4.7,56,11.9,3),(18.6,58,15.3,4.5)]:
    for j in range(4):
        p=x+(j-1.5)*.8*r; q=z+u(-1,1.3); h=top+u(-1.81,1.37); w=r*u(.52,.83)
        c=pick(['708699','778E98','6A8290','729194']); a=u(0,1)
        profile(p,q,0,w,[(.5,1.24,shade(c,.59)),(.72*h,1,shade(c,.89)),(h-.68,.91,c),(h-.23,.72,shade(c,1.16))],7,a,.97,False,rough=.136)
        profile(p,q,h,w,[(-.85,.83,'3F786A'),(-.47,.95,'63A566'),(-.04,.78,'8FC467'),(.08,.49,'9DCF77')],7,a)
        if j!=2:pine(p,q,h,u(2.47,4.15),.42)

# Layered off-axis, rounded summits. Lower saddle along the road, not a straight wall.
for layer,peaks in enumerate([
        [(-37,69,15,10),(-28,69,22,11),(-14,69,19,12),(1,69,16,12),(12,70,21.9,12),(25,69,18.4,10),(37,69,21,10)],
        [(-35,62,17,12),(-23,61,15,10),(-9,62,17.4,8.2),(4.2,61,13.5,9.6),(20,63,17,11),(33,62,14,12)] ]):
    for x,z,h,r in peaks:
        c=pick(['679FC2','7AABCA','669BBC']) if not layer else pick(['38898E','4C969D','458AA0'])
        rows=[(.02,1,.61),(.48,.9,.81),(.73,.68,.98),(.92,.42,1.11),(.994,.17,1.16),(1,.065,1.18)]
        profile(x,z,0,r,[(h*t,w,shade(c,f)) for t,w,f in rows],13,u(0,1),.56,rough=.116,lean=(u(-.144,.144),0))

# Wind-swept banks of round clouds, no sky shell or background plane.
for x,z,y,s in [(-29,58,18.7,1.18),(-14.5,56,16.75,.83),(-4,64,19.4,1.04),(8.55,56,17.68,.76),(24,62,19.35,1.09),(36,58,16.87,.85)]:
    for p,q,t,w,d,h in [(0,0,-.38,5.24,1.28,.86),(-2.65,.03,.22,1.89,1.29,1.22),(-.51,.12,.62,2.19,1.75,1.93),(1.74,.1,.22,1.62,1.32,1.38),(3.17,.08,-.15,1.33,1.08,.89)]:
        blob(x+p*s,z+q*s,y+t*s,w*s,d*s,h*s,'F3FFFF',10,.033,deep=True)

P=np.asarray(V[:terrain]); ao=np.ones(len(P))
for x,z,w,d,k in shadows:
    ao*=1-k*np.maximum(0,1-((P[:,0]-x)/w)**2-((P[:,1]+z)/d)**2)**1.64
for i,t in enumerate(ao):
    if P[i,1]<-24: C[i]=shade(C[i],max(.68,t))

mesh=bpy.data.meshes.new('Backdrop');mesh.from_pydata(V,[],F);mesh.update()
mesh.polygons.foreach_set('use_smooth',np.asarray(smooth,dtype=np.bool_))
colors=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
indices=np.empty(len(mesh.loops),dtype=np.int32);mesh.loops.foreach_get('vertex_index',indices)
rgba=np.ones((len(indices),4),dtype=np.float32);rgba[:,:3]=np.clip(np.array(C)[indices]/255,0,1)
colors.data.foreach_set('color_srgb',rgba.ravel());mesh.update()
ob=bpy.data.objects.new('Backdrop',mesh);scene.collection.objects.link(ob);ob.select_set(True);bpy.context.view_layer.objects.active=ob
bpy.context.view_layer.update()
assert not mesh.validate() and max(v[1] for v in V)<=-23
triangles=len(mesh.loop_triangles)
bpy.ops.export_scene.fbx(filepath=path,object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,colors_type='SRGB',prioritize_active_color=True,use_mesh_modifiers=False)

# Real FBX round trip: count, vertex color layer, world coordinates and no extra objects.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path,colors_type='SRGB',use_anim=False)
ob,=bpy.context.scene.objects
assert ob.type=='MESH'
mesh=ob.data
assert len(mesh.vertices)==len(V) and len(mesh.loop_triangles)==triangles
attr=mesh.color_attributes['Color']
assert attr.domain=='CORNER' and len(attr.data)==len(indices)
readback=np.empty_like(rgba);attr.data.foreach_get('color_srgb',readback.ravel())
assert np.max(np.abs(np.mean(readback,axis=0)-np.mean(rgba,axis=0)))<.004
xyz=np.array([ob.matrix_world @ v.co for v in mesh.vertices])
assert np.max(abs(xyz-np.asarray(V)))<.0001
xyz=xyz[:,[0,2,1]]*[1,1,-1]
print('BACKDROP verified:',len(mesh.vertices),'vertices',len(mesh.polygons),'faces',triangles,'triangles',attr.name,attr.domain,attr.data_type,'bytes',Path(path).stat().st_size)
print('Unity XYZ min / max / size (m):',xyz.min(0),xyz.max(0),np.ptp(xyz,axis=0))
