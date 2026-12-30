using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace PawDefense
{
    // The atlas is built once in local coordinates. Only the road/flag vertex colours change.
    internal sealed partial class WorldLandscape : IDisposable
    {
        public GameObject Root { get; }
        public Vector3 Point(int id) => Root.transform.TransformPoint(towns[id]);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 P(float x, float z) => V(x, 0, z);
        readonly Vector3[] towns = {
            Vector3.zero,
            P(-7.7f,-25.9f), P(-11.5f,-21.7f), P(-3.95f,-21.8f), P(-8.55f,-16.9f), P(-2.95f,-14.1f),
            P(3.1f,-20.1f), P(7.25f,-25.8f), P(6.8f,-15.65f), P(11.67f,-19), P(4.3f,-11.45f),
            P(-6.35f,-9.15f), P(-11.4f,-4.8f), P(-3.22f,-3.75f), P(-7.25f,.96f), P(-10.68f,6.63f),
            P(7.8f,-7.05f), P(3.8f,-2.15f), P(11.72f,-2.26f), P(8.35f,2.74f), P(4.6f,7.55f),
            P(-6.55f,11.5f), P(-11.35f,16.3f), P(-3.67f,16.45f), P(-8.35f,21.25f), P(-3.17f,25.75f),
            P(3.58f,13.1f), P(3.15f,19.05f), P(11.45f,16.5f), P(7.32f,21.8f), P(11.2f,26.45f)
        };
        const int Wood = 0x844c38, Ink = 0x52364a, Cream = 0xffebc0, Gold = 0xffb736, Light = 0xfff3a4;
        const float Sea = -.6f, Step = .375f;
        const int W = 100, D = 176;
        readonly Material paint;
        Material ripple;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly System.Random dice = new System.Random(314159);
        float Rand(float a, float b) => a + (float)dice.NextDouble() * (b-a);
        struct Sample
        {
            public Vector3 p;
            public float shore, road, city;
            public int land, water;
        }
        Sample[,] grid = new Sample[W+1,D+1];

        public WorldLandscape(Material paint)
        {
            this.paint = paint;
            Root = new GameObject("Thirty lanterns");
            Root.transform.position = V(200,0,-60);
            try
            {
                PlanRoads();
                Sculpt();
                Ocean();
                Ripples();
                for (int i=0; i<6; ++i)
                {
                    Province(i);
                    Flush("Relief " + i);
                    for (int id=i*5+1; id<=i*5+5; ++id) Town(id);
                    Flush("Lantern towns " + i);
                }
                Bridges();
                Flush("Timber crossings");
                Inlay();
                signals = Flush("Royal post roads", true);
                grid = null;
                routes.Clear();
                vertices = normals = null;
                indices = null;
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (Root) UnityEngine.Object.Destroy(Root);
            foreach (Mesh m in meshes) if (m) UnityEngine.Object.Destroy(m);
            meshes.Clear();
            if (ripple) UnityEngine.Object.Destroy(ripple);
        }

        // Flat-shaded mesh builder. ForestToon's vertex alpha is a rig tag, always 255 here.
        List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        List<int> indices = new List<int>();
        List<Color32> colors = new List<Color32>();
        Mesh Flush(string label, bool dynamic = false, bool casts = true)
        {
            if (vertices.Count == 0) return null;
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(Root.transform,false);
            var mesh = new Mesh { name = label };
            meshes.Add(mesh);
            if (vertices.Count > 65534) mesh.indexFormat = IndexFormat.UInt32;
            if (dynamic) mesh.MarkDynamic();
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            if (!dynamic) mesh.UploadMeshData(true);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            if (!casts) renderer.shadowCastingMode = ShadowCastingMode.Off;
            vertices.Clear(); normals.Clear(); indices.Clear();
            if (!dynamic) colors.Clear();
            return mesh;
        }
        static Color32 C(int c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        static int Mix(int a, int b, float t)
        {
            Color32 c = Color32.Lerp(C(a),C(b),t);
            return c.r<<16 | c.g<<8 | c.b;
        }
        static int Dim(int c, float t = .8f) => Mix(0,c,t);
        void Vertex(Vector3 p, Vector3 n, int c)
        {
            indices.Add(vertices.Count); vertices.Add(p); normals.Add(n); colors.Add(C(c));
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c, int ca, int cb=-1, int cc=-1)
        {
            Vector3 n = Vector3.Cross(b-a,c-a).normalized;
            Vertex(a,n,ca); Vertex(b,n,cb<0 ? ca : cb); Vertex(c,n,cc<0 ? ca : cc);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col, int end=-1)
        {
            Vector3 n = Vector3.Cross(b-a,c-a).normalized;
            if (end<0) end=col;
            int i = vertices.Count;
            Vertex(a,n,col); Vertex(b,n,col); Vertex(c,n,end);
            indices.Add(i); indices.Add(i+2); Vertex(d,n,end);
        }
        // half-axes, x cross y = z
        void Block(Vector3 p, Vector3 x, Vector3 y, Vector3 z, int col)
        {
            var a=p-x-z; var b=p-x+z; var c=p+x+z; var d=p+x-z;
            Quad(a+y,b+y,c+y,d+y,col);
            Quad(d-y,c-y,b-y,a-y,col);
            Quad(a-y,b-y,b+y,a+y,col); Quad(b-y,c-y,c+y,b+y,col);
            Quad(c-y,d-y,d+y,c+y,col); Quad(d-y,a-y,a+y,d+y,col);
        }
        void Box(Vector3 p, float w, float h, float d, int col) => Block(p,X*(w*.5f),Y*(h*.5f),Z*(d*.5f),col);
        void Beam(Vector3 a, Vector3 b, float w, int col)
        {
            Vector3 y=(b-a)*.5f, x=Vector3.Cross(y,Abs(y.normalized.z)>.92f ? X : Z).normalized*(w*.5f);
            Block((a+b)*.5f,x,y,Vector3.Cross(x,y).normalized*(w*.5f),col);
        }
        static Vector3 Rad(float r) => P(Sin(r),Cos(r));
        void Cone(Vector3 p, float bottom, float top, float height, int col, int sides=8, float depth=1, bool lid=true)
        {
            Vector3 q=p+Y*height, u=Z*depth;
            for (int j=1; j<=sides; ++j)
            {
                Vector3 v=Rad(j*(2*PI/sides)); v.z*=depth;
                if (top==0) Tri(p+u*bottom,p+v*bottom,q,col);
                else
                {
                    Quad(p+u*bottom,p+v*bottom,q+v*top,q+u*top,col);
                    if (lid) Tri(q,q+u*top,q+v*top,col);
                }
                u=v;
            }
        }
        void Puff(Vector3 p, float r, float h, int col, int n=6)
        {
            Cone(p-Y*h*.48f,r*.53f,r,h*.43f,Dim(col,.91f),n,1,false);
            Cone(p-Y*h*.05f,r,r*.59f,h*.45f,col,n,1,false);
            Cone(p+Y*h*.4f,r*.59f,0,h*.1f,col,n);
        }
        void Oval(Vector3 p, float r, float depth, int col, int n=10)
        {
            Vector3 u=Z*depth;
            for (int i=1; i<=n; ++i)
            {
                var v=Rad(2*PI*i/n); v.z*=depth;
                Tri(p,p+u*r,p+v*r,col); u=v;
            }
        }

        // Distances cut tidal channels into a rounded shelf. A circular reserve keeps
        // each town and its plaza level even where the river would erode its bank.
        static float Rise(float z) => .026f*(z+24) + .12f*Sin(.25f*z);
        static float Noise(float x,float z) => PerlinNoise(x+73.3f,z+81.6f)-.5f;
        // Six organic islands and a trail of islets replace the old rectangular shelf.
        // Every blob is a soft ellipse; smooth-max unions round the joins and the
        // domain warp below bends coastlines so no landmass reads as a circle.
        static float Egg(float x, float z, float cx, float cz, float rx, float rz, float rot)
        {
            float dx=x-cx, dz=z-cz, c=Cos(rot), s=Sin(rot);
            float u=(dx*c+dz*s)/rx, v=(dz*c-dx*s)/rz;
            return 1f-Sqrt(u*u+v*v);
        }
        static float Blend(float a, float b)
        {
            const float k=.15f;
            float h=Clamp01(.5f+.5f*(a-b)/k);
            return Lerp(b,a,h)+k*h*(1-h);
        }
        static float Archipelago(float x, float z)
        {
            float e=-9f;
            // 01 喵村小岛与通往橡果乡的沙洲半岛
            e=Blend(e,Egg(x,z, 0f,-.6f, 2.9f,3.7f,.05f));
            e=Blend(e,Egg(x,z, -1.4f,-4.6f, 1.9f,2.3f,-.2f));
            e=Blend(e,Egg(x,z, -3.2f,-8.4f, 1.9f,2.4f,-.3f));
            e=Blend(e,Egg(x,z, -5.2f,-12f, 2.3f,2.6f,-.35f));
            e=Blend(e,Egg(x,z, -6.6f,-15.4f, 2.5f,2.5f,-.2f));
            // 橡果乡 02–05
            e=Blend(e,Egg(x,z, -7.9f,-21.4f, 5.8f,6.4f,.22f));
            e=Blend(e,Egg(x,z, -10.9f,-17.4f, 3f,2.6f,-.35f));
            e=Blend(e,Egg(x,z, -2.6f,-20.6f, 2.9f,3.1f,.4f));
            // 星汊水乡 06–10
            e=Blend(e,Egg(x,z, 7.4f,-19.2f, 5.9f,8.3f,-.14f));
            e=Blend(e,Egg(x,z, 4.4f,-11.1f, 2.9f,3.1f,.1f));
            e=Blend(e,Egg(x,z, 10.9f,-12.6f, 2.3f,2.4f,-.3f));
            // 青竹岭 11–15
            e=Blend(e,Egg(x,z, -7.5f,-2.4f, 5.6f,7.2f,.14f));
            e=Blend(e,Egg(x,z, -6.3f,-8.2f, 2.6f,2.4f,.1f));
            e=Blend(e,Egg(x,z, -10.2f,5.9f, 3f,3f,-.2f));
            // 赤砂峡 16–20
            e=Blend(e,Egg(x,z, 8.2f,-1.2f, 5.2f,6.6f,-.18f));
            e=Blend(e,Egg(x,z, 7.9f,-6.6f, 2.2f,2.2f,.1f));
            e=Blend(e,Egg(x,z, 4.2f,-1.8f, 2.3f,2.2f,.2f));
            e=Blend(e,Egg(x,z, 4.7f,6.4f, 3.3f,2.9f,.25f));
            // 霜冠山 21–25
            e=Blend(e,Egg(x,z, -7.8f,18.4f, 5.6f,7.9f,-.1f));
            e=Blend(e,Egg(x,z, -6.7f,11.2f, 2.5f,2.4f,.1f));
            e=Blend(e,Egg(x,z, -3.4f,24.5f, 3.1f,3.2f,.2f));
            // 烬灯群峰 26–30 与火山口
            e=Blend(e,Egg(x,z, 7f,19.2f, 6.1f,7.9f,.15f));
            e=Blend(e,Egg(x,z, 4f,12.9f, 2.5f,2.6f,-.1f));
            e=Blend(e,Egg(x,z, 8.7f,26.4f, 3.9f,3.6f,.05f));
            // 散布的无人礁岛
            e=Blend(e,Egg(x,z, -16f,-13.2f, 1.6f,1.1f,.4f));
            e=Blend(e,Egg(x,z, 16.2f,-8.8f, 1.35f,1.6f,-.3f));
            e=Blend(e,Egg(x,z, 15.9f,8.2f, 1.25f,1f,.1f));
            e=Blend(e,Egg(x,z, -16.3f,12.4f, 1.35f,1.15f,-.2f));
            e=Blend(e,Egg(x,z, -.8f,-26.6f, 1.15f,.95f,.3f));
            e=Blend(e,Egg(x,z, 15.2f,27.2f, 1.2f,1f,.5f));
            e=Blend(e,Egg(x,z, -14.9f,-27f, .9f,.8f,.2f));
            return e;
        }
        static float Shore(float x, float z)
        {
            float wx=x+1.05f*Noise(x*.19f+4.1f,z*.19f);
            float wz=z+1.05f*Noise(x*.19f,z*.19f+7.3f);
            float e=Archipelago(wx,wz);
            return e*4.75f + .5f*Noise(x*.42f,z*.42f) + .22f*Noise(x*.9f,z*.9f);
        }
        static int GroundColor(float x, float z)
        {
            float n=Noise(x*.33f,z*.33f), u=x+3*n, v=z+4*n;
            int south=Mix(0x99ce58,0x77d490,(u+1)*.5f);
            int mid=Mix(0x65bb68,0xf5ad68,(u+1)*.5f);
            int north=Mix(0xdef5ff,0x85647a,(u+1)*.5f);
            int g=Mix(Mix(south,mid,(v+12)*.36f),north,(v-8)*.31f);
            return n>0 ? Mix(g,0xfff49b,n*.44f) : Mix(g,0x295b67,-n*.58f);
        }
        void Sculpt()
        {
            for (int x=0; x<=W; ++x)
            for (int z=0; z<=D; ++z)
            {
                Vector3 p=P((x-W/2)*Step,(z-D/2)*Step);
                float u=p.x,v=p.z, city=1000, road=1000;
                int near=1;
                for (int id=1; id<=30; ++id)
                {
                    float d=(p-towns[id]).sqrMagnitude;
                    if (d<city) { near=id; city=d; }
                }
                city=Sqrt(city);
                foreach (Route r in routes)
                {
                    if (u<r.min.x || u>r.max.x || v<r.min.z || v>r.max.z) continue;
                    for (int j=1; j<r.path.Length; ++j)
                        road=Min(road,(p-r.path[j]).sqrMagnitude);
                }
                road=Sqrt(road);
                float shore=Max(Shore(u,v),2.64f-city);
                float rugged=SmoothStep(0,1,(road-.62f)*1.38f) * SmoothStep(0,1,(city-1.65f)*.85f);
                float a=Noise(u*.37f,v*.37f), b=Noise(u*.9f,v*.9f);
                float level=Lerp(Rise(v),Rise(towns[near].z),1-SmoothStep(0,1,city-1.6f));
                float hill=(a*.65f+b*.18f+.13f)*rugged;
                p.y=Lerp(Sea-.42f,level+hill,SmoothStep(0,1,(shore+.24f)*1.08f));
                int rock=v>9 && u<0 ? 0x78add4 : u>0 && v>8 ? 0x54415e : u>0 && v>-10 ? 0xbb624c : 0x98775e;
                int ground=GroundColor(u,v);
                int col=Mix(Mix(0xffdfa3,rock,(shore-.18f)*4),ground,(shore-.46f)*4.5f);
                if (u>0 && v>10 && shore>.65f && city>1.72f && road>.48f)
                {
                    float d=Lava(u,v);
                    col=Mix(Mix(0xffe24a,0xff5222,d*3.5f),col,(d-.26f)*2.8f);
                    p.y-=.073f*Clamp01((.62f-d)*2);
                }
                int water=Mix(0x217dbb,0x38cace,(shore+3.1f)*.38f);
                water=Mix(water,0x9befe0,(shore+.67f)*1.38f);
                grid[x,z]=new Sample { p=p, city=city, road=road, shore=shore,
                    land=Dim(col,.97f+b*.085f), water=Mix(water,0xeaffef,(shore+.1f)*3.6f) };
            }
            for (int i=1; i<=30; ++i) towns[i].y=Rise(towns[i].z)+.155f;
        }
        static Vector3 Wet(Vector3 p) => V(p.x,Sea,p.z);
        void Ocean()
        {
            float x=W*.5f*Step, z=D*.5f*Step;
            for (int i=0; i<W; ++i)
            for (int j=0; j<D; ++j)
            {
                Sample a=grid[i,j],b=grid[i,j+1],c=grid[i+1,j+1],d=grid[i+1,j];
                if (a.p.y>Sea && b.p.y>Sea && c.p.y>Sea && d.p.y>Sea) continue;
                Tri(Wet(a.p),Wet(b.p),Wet(c.p),a.water,b.water,c.water);
                Tri(Wet(a.p),Wet(c.p),Wet(d.p),a.water,c.water,d.water);
            }
            for (int s=-1; s<=1; s+=2)
            {
                Box(V(s*(x+72)*.5f,Sea-.05f,0),72-x,.1f,164,0x217dbb);
                Box(V(0,Sea-.05f,s*(z+82)*.5f),x*2,.1f,82-z,0x217dbb);
            }
            for (int i=0; i<2400; ++i)
            {
                float u=Rand(-35,35),v=Rand(-51,51);
                if (Shore(u,v)>.15f) continue;
                Vector3 p=V(u,Sea+.016f,v), m=X*Rand(.06f,.42f), l=Z*Rand(.016f,.054f);
                int tint=i%6==0 ? 0xc7fff9 : 0x65d7e5;
                Tri(p-m,p+l,p+m,tint); Tri(p-m*.55f,p+m*.7f,p-l,tint);
                if (i%4==0) Tri(p-m*.45f-l*3,p-l*2,p+m*.68f-l*3,tint);
            }
            Flush("Tidal shelf • 144 × 164",false,false);
        }
        // A transparent animation sheet floating just above the water plane. The shader
        // turns the shore distance and world position into lapping foam, channel streaks
        // and slow sea sparkles, so rivers and coastlines feel alive without new geometry.
        void Ripples()
        {
            var shader = Shader.Find("PawDefense/WaterRipple");
            if (!shader) return;
            ripple = new Material(shader);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var shores = new List<Vector2>();
            var tris = new List<int>();
            void Point(int x, int z)
            {
                Sample s = grid[x,z];
                verts.Add(V(s.p.x, Sea + .012f, s.p.z));
                uvs.Add(new Vector2(s.p.x, s.p.z));
                shores.Add(new Vector2(s.shore, 0));
            }
            for (int i=0; i<W; ++i)
            for (int j=0; j<D; ++j)
            {
                Sample a=grid[i,j],b=grid[i,j+1],c=grid[i+1,j+1],d=grid[i+1,j];
                if (a.p.y>Sea && b.p.y>Sea && c.p.y>Sea && d.p.y>Sea) continue;
                int k=verts.Count;
                Point(i,j); Point(i,j+1); Point(i+1,j+1); Point(i+1,j);
                tris.Add(k); tris.Add(k+1); tris.Add(k+2);
                tris.Add(k); tris.Add(k+2); tris.Add(k+3);
            }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Water ripples" };
            meshes.Add(mesh);
            if (verts.Count > 65534) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, shores);
            mesh.SetTriangles(tris, 0);
            mesh.UploadMeshData(true);
            var go = new GameObject("Water ripples", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(Root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ripple;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        // Exact interpolation of the two triangles sharing diagonal AC.
        Vector3 Ground(float x, float z)
        {
            float u=x/Step+W/2,v=z/Step+D/2;
            int i=Clamp(FloorToInt(u),0,W-1),j=Clamp(FloorToInt(v),0,D-1);
            u-=i; v-=j;
            Vector3 a=grid[i,j].p,c=grid[i+1,j+1].p;
            return u<v ? a*(1-v)+grid[i,j+1].p*(v-u)+c*u : a*(1-u)+grid[i+1,j].p*(u-v)+c*v;
        }
        sealed class Route
        {
            public int from,to;
            public Vector3[] path;
            public Vector3 min,max;
        }
        readonly List<Route> routes = new List<Route>();
        void PlanRoads()
        {
            for (int id=2; id<=30; ++id)
            foreach (int parent in WorldData.Get(id).parents)
            {
                Vector3 a=towns[parent], b=towns[id], side=Vector3.Cross(Y,(b-a).normalized);
                float bend=Rand(.35f,.78f)*(id%2==0 ? -1 : 1);
                if (id==10) bend=1.52f;
                if (id==26) bend=1.05f; // clear the ice port and the pottery kiln
                int count=CeilToInt((b-a).magnitude/.215f);
                var r=new Route { from=parent,to=id,path=new Vector3[count+1],min=a,max=a };
                for (int i=0; i<=count; ++i)
                {
                    float f=(float)i/count;
                    Vector3 p=Vector3.Lerp(a,b,f)+side*(Sin(PI*f)*bend+.17f*Sin(2*PI*f));
                    r.path[i]=p;
                    r.min=Vector3.Min(r.min,p-Vector3.one*2.6f);
                    r.max=Vector3.Max(r.max,p+Vector3.one*2.6f);
                }
                routes.Add(r);
            }
        }
        static Vector3 Direction(Route r,int i) =>
            (r.path[Min(i+1,r.path.Length-1)]-r.path[Max(i-1,0)]).normalized;
        Vector3 RoadPoint(Route r,int i)
        {
            Vector3 p=r.path[i];
            // Pull the deck below the plaza at either end, including on steep approaches.
            float a=towns[r.from].y, b=towns[r.to].y;
            float height=Rise(p.z)+.077f;
            height=Lerp(a-.088f,height,SmoothStep(0,1,(p-r.path[0]).magnitude-1.25f));
            p.y=Lerp(b-.088f,height,SmoothStep(0,1,(p-r.path[r.path.Length-1]).magnitude-1.25f));
            return p;
        }
        void Strip(Vector3 a, Vector3 u, Vector3 b, Vector3 v, float width, int tint)
        {
            Quad(a-u*width,b-v*width,b+v*width,a+u*width,tint);
        }
        void Bridges()
        {
            foreach (var r in routes)
            {
                Vector3 a=RoadPoint(r,0), u=Vector3.Cross(Y,Direction(r,0));
                for (int i=1; i<r.path.Length; ++i)
                {
                    Vector3 b=RoadPoint(r,i), v=Vector3.Cross(Y,Direction(r,i)), mid=(a+b)*.5f;
                    bool span=Shore(mid.x,mid.z)<.89f && (mid-towns[r.from]).sqrMagnitude>2.7f &&
                        (mid-towns[r.to]).sqrMagnitude>2.7f;
                    float width=span ? .37f : .261f;
                    Strip(a,u,b,v,width,span ? Wood : 0x80523d);
                    if (span)
                        Block(mid+Y*.006f,(u+v)*.178f,Y*.007f,(b-a)*.465f,i%2==0 ? 0xd99660 : 0xeeb074);
                    for (int s=-1; s<=1; s+=2)
                    {
                        Vector3 l=a+u*(width*s), h=b+v*(width*s);
                        if (s<0) Quad(l-Y*.14f,h-Y*.14f,h,l,0x845445);
                        else Quad(h-Y*.14f,l-Y*.14f,l,h,0x845445);
                        if (!span) continue;
                        Beam(l+Y*.14f,h+Y*.14f,.044f,0xffd28a);
                        if (i%3!=0) continue;
                        float d=l.y-Sea+.32f;
                        Cone(l+Y*(.21f-d),.075f,.065f,d,Wood,6);
                        Cone(l+Y*.18f,.078f,.078f,.046f,Gold,6);
                    }
                    a=b; u=v;
                }
            }
        }
        struct Signal
        {
            public int id, parent, start, end, last;
        }
        readonly List<Signal> ranges = new List<Signal>();
        readonly Mesh signals;
        void Tag(int start, int id, int parent=0)
        {
            ranges.Add(new Signal { start=start,end=colors.Count,id=id,parent=parent,last=-1 });
        }
        void Inlay()
        {
            foreach (Route r in routes)
            {
                int start=colors.Count;
                Vector3 a=RoadPoint(r,0)+Y*.028f,u=Vector3.Cross(Y,Direction(r,0));
                for (int i=1; i<r.path.Length; ++i)
                {
                    Vector3 b=RoadPoint(r,i)+Y*.028f, v=Vector3.Cross(Y,Direction(r,i));
                    Strip(a,u,b,v,.187f,0xd4b192);
                    a=b; u=v;
                }
                Tag(start,r.to,r.from);
                for (int i=7; i<r.path.Length-6; i+=3)
                {
                    Vector3 p=RoadPoint(r,i)+Y*.044f;
                    Oval(p,.07f,1,Cream,6);
                }
            }
            for (int id=1; id<=30; ++id)
            {
                Vector3 p=towns[id], o=p+V(.83f,1.64f,.05f);
                Cone(o-Y*1.65f,.032f,.026f,1.73f,Wood,6);
                Puff(o+Y*.09f,.068f,.15f,Gold);
                int start=colors.Count;
                Vector3 a=o,b=o-Y*.41f,c=o+V(.33f,.055f,-.09f),d=c-Y*.39f;
                Vector3 tip=o+V(.74f,-.19f,.04f);
                Quad(a,c,d,b,0x9c7897); Quad(b,d,c,a,0x9c7897);
                Tri(c,tip,d,0x9c7897); Tri(d,tip,c,0x9c7897);
                for (int i=0; i<24; ++i)
                {
                    Vector3 m=Rad(i*PI/12), n=Rad((i+1)*PI/12);
                    Vector3 ring=p+Y*.013f;
                    Quad(ring+m*1.414f,ring+n*1.414f,ring+n*1.325f,ring+m*1.325f,0x9c7897);
                }
                Tag(start,id);
                // A white diamond stitched to the cloth, facing south.
                Vector3 k=o+V(.20f,-.167f,-.075f);
                Quad(k-X*.092f,k+Y*.111f,k+X*.092f-Z*.024f,k-Y*.111f,Light);
            }
        }
        public void Refresh(WorldState state)
        {
            bool dirty=false;
            for (int i=0; i<ranges.Count; ++i)
            {
                Signal s=ranges[i];
                bool flag=s.parent==0, open=flag || state.Owns(s.parent);
                int c=state.alert==s.id || (!flag && state.alert==s.parent) ? 0xff493a :
                    open && state.Owns(s.id) ? (flag ? 0x03ba9b : 0x18d1ba) :
                    open && state.CanAttack(s.id) ? 0xffac26 : flag ? 0x8a6b99 : 0xc6a994;
                if (c==s.last) continue;
                Color32 color=C(c);
                for (int j=s.start; j<s.end; ++j) colors[j]=color;
                s.last=c; ranges[i]=s; dirty=true;
            }
            if (dirty && signals) signals.SetColors(colors);
        }
        // A vein of molten rock branches away from the northern caldera.
        static float Lava(float x,float z)
        {
            float vein=Abs(x-7-.104f*(z-23)-.84f*Sin(.79f*z)-.3f*Sin(z*1.8f));
            float spur=Abs(z-24.9f-.57f*Sin(x*1.5f));
            return Min(Max(vein,11-z),Max(spur,Abs(x-5)-3));
        }
        void Province(int zone)
        {
            int west=zone%2==0 ? 0 : W/2;
            int south=zone<2 ? 0 : zone<4 ? 58 : 114;
            int north=zone<2 ? 58 : zone<4 ? 114 : D;
            if (zone==0)
            {
                Field(-11.58f,-24.52f); Field(-8.62f,-21.77f); Field(-11.77f,-16.77f);
            }
            if (zone==1)
            {
                Boat(V(7.48f,Sea,-21.33f),.93f); Boat(V(9.11f,Sea,-22.1f),.53f);
            }
            if (zone==5) Mountain(Ground(6.83f,27.25f),2.35f,5);
            for (int x=west; x<west+W/2; ++x)
            for (int z=south; z<north; ++z)
            {
                Sample g=grid[x,z];
                if (g.city<1.92f || g.road<.74f) continue;
                Vector3 p=g.p;
                if (g.shore<.65f)
                {
                    if (g.shore<-.8f && g.shore>-2 && Rand(0,1)<.026f)
                        Puff(Wet(p),Rand(.12f,.42f),Rand(.27f,.81f),zone==4 ? 0xb9efff : 0x5396a4);
                    continue;
                }
                float n=Noise(p.x*.42f,p.z*.42f);
                if (zone==5 && (Lava(p.x,p.z)<.62f || P(p.x-6.83f,p.z-27.25f).magnitude<2.5f)) continue;
                if (zone==0 && (Abs(p.x+11.58f)<1.35f && Abs(p.z+24.52f)<1 ||
                    Abs(p.x+8.62f)<1.35f && Abs(p.z+21.77f)<1 || Abs(p.x+11.77f)<1.35f && Abs(p.z+16.77f)<1)) continue;
                float space=Min(g.shore-.18f,Min(g.road-.47f,g.city-1.56f));
                float t=Rand(0,1);
                if (space>1.03f && zone>=2 && t<.061f && n>-.06f)
                {
                    float r=Min(space,Rand(.85f,1.86f));
                    Mountain(p,r,zone);
                    Shade(x,z,r*1.36f);
                }
                else if (t<.08f + n*.32f && space>.32f)
                {
                    float r=Min(space,Rand(.26f,.58f));
                    Shade(x,z,r*1.7f);
                    if (zone==3 || zone==5)
                    {
                        if (zone==3 && t<.05f) Cactus(p,r);
                        else Puff(p,r,r*Rand(1,2.5f),zone==3 ? 0xe38258 : 0x544861);
                    }
                    else if (zone==2 && t<.076f) Bamboo(p,r);
                    else Tree(p,r,zone==4 || n<.13f,zone==4);
                }
                else if (t>.94f && space>.28f)
                {
                    int color=zone==4 ? 0x8bdbfe : zone==5 ? 0xff7532 : zone==3 ? 0xffe17e : n>0 ? 0xfff4b4 : 0xff9296;
                    for (int i=0; i<3; ++i)
                    {
                        Vector3 v=p+Rad(i*2)*(.06f*i);
                        Cone(v-Y*.06f,.068f,0,Rand(.14f,.24f),color,4);
                    }
                }
                if (vertices.Count>62000) Flush("Grove " + zone);
            }
            // Terrain seams share the same samples, independent of renderer culling.
            for (int x=west; x<west+W/2; ++x)
            for (int z=south; z<north; ++z)
            {
                Sample a=grid[x,z],b=grid[x,z+1],c=grid[x+1,z+1],d=grid[x+1,z];
                if (a.p.y<Sea && b.p.y<Sea && c.p.y<Sea && d.p.y<Sea) continue;
                Tri(a.p,b.p,c.p,a.land,b.land,c.land); Tri(a.p,c.p,d.p,a.land,c.land,d.land);
            }
        }
        void Shade(int x,int z,float r)
        {
            int k=CeilToInt(r/Step);
            for (int i=Max(0,x-k); i<=Min(x+k,W); ++i)
            for (int j=Max(0,z-k); j<=Min(z+k,D); ++j)
            {
                float d=(grid[i,j].p-grid[x,z].p).sqrMagnitude/(r*r);
                if (d<1) grid[i,j].land=Dim(grid[i,j].land,.7f+.3f*d);
            }
        }
        void Mountain(Vector3 p,float r,int zone)
        {
            if (zone==2 || zone==3)
            {
                int low=zone==2 ? 0x678852 : 0xb15349, cap=zone==2 ? 0xa2d35b : 0xffba72;
                for (int i=0;i<3;++i)
                {
                    float radius=r*(1-i*.24f);
                    Vector3 q=p+V(.07f*i*r,i*r*.34f,-.04f*i*r);
                    Cone(q-Y*.52f,radius*1.12f,radius*.89f,r*.29f+.52f,low,9,.88f,false);
                    Cone(q+Y*(r*.285f),radius*.94f,radius*.91f,.065f*r,cap,9,.88f);
                }
                if (zone==2) Bamboo(p+V(.14f,1,-.08f)*r,r*.32f);
                return;
            }
            bool snow=zone==4;
            float height=r*(snow ? 1.69f : 1.31f);
            int dark=snow ? 0x7292b4 : 0x4f4159, light=snow ? 0x9bc4d9 : 0x785469;
            Vector3 top=p+V(.12f*r,height,0), a=Z*r;
            Vector3 waist=p+a*.64f+Y*(height*.43f);
            for (int i=1;i<=9;++i)
            {
                Vector3 b=Rad(i*2*PI/9)*r;
                Vector3 next=i==9 ? p+b*.64f+Y*(height*.43f) : p+b*Rand(.54f,.73f)+Y*(height*Rand(.32f,.61f));
                int c=i%3==0 ? dark : light;
                Tri(p+a*1.31f-Y*.54f,p+b*1.31f-Y*.54f,next,c);
                Tri(p+a*1.31f-Y*.54f,next,waist,c);
                if (snow) Tri(waist,next,top,0xf6fcff);
                else
                {
                    Quad(waist,next,top+b*.34f,top+a*.34f,dark);
                    Quad(top+a*.34f,top+b*.34f,top+b*.245f,top+a*.245f,0xf76539);
                    Tri(top,top+a*.245f,top+b*.245f,0xffdc4d);
                }
                a=b; waist=next;
            }
        }
        void Tree(Vector3 p,float r,bool pine,bool frost)
        {
            Cone(p-Y*.16f,r*.22f,r*.13f,r*1.5f+.16f,Wood,5);
            if (pine)
            {
                for (int j=0;j<3;++j)
                {
                    float width=r*(1-j*.19f);
                    Vector3 q=p+Y*r*(.52f+j*.7f);
                    Cone(q,width,0,r*1.57f,j==0 ? 0x27725e : j==1 ? 0x3b9873 : 0x64b662,7);
                    if (frost) Cone(q+Y*r*.28f,width*.88f,0,r*1.37f,0xe8fbff,7);
                }
            }
            else
            {
                int c=Rand(0,1)<.18f ? 0xf0bd45 : Rand(0,1)<.55f ? 0x80c943 : 0x4ab669;
                Puff(p+Y*r*1.66f,r,2.15f*r,c);
                Puff(p+V(.56f,1.42f,-.12f)*r,r*.64f,r*1.32f,Dim(c,.89f),5);
            }
        }
        void Bamboo(Vector3 p,float r)
        {
            for (int i=0;i<4;++i)
            {
                Vector3 a=p+Rad(1.9f*i)*r*.41f-Y*.15f, b=a+V(Rand(-.3f,.3f),Rand(2.1f,4.1f),.11f)*r;
                Beam(a,b,.14f*r,i%2==0 ? 0x79bd48 : 0x337d52);
                for (int j=0;j<3;++j)
                {
                    Vector3 q=b-Y*(r*j*.38f);
                    Tri(q-X*r*.16f,q+Rad(2*i+j)*r*.76f+Y*r*.56f,q+X*r*.16f,0xb7dc64);
                }
            }
        }
        void Cactus(Vector3 p,float r)
        {
            Cone(p-Y*.11f,.31f*r,.27f*r,r*2.45f,0x439b74,6);
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 q=p+V(.58f*s,1+.41f*s,0)*r;
                Box(q-X*.24f*r*s,.62f*r,.32f*r,.32f*r,0x56b56c);
                Cone(q-Y*.15f*r,.19f*r,.15f*r,.86f*r,0x56b56c,6);
                Puff(q+Y*r*.74f,r*.16f,r*.31f,0xff6771,5);
            }
        }
        void Field(float x,float z)
        {
            for (int i=0;i<8;++i)
            {
                float u=x+(i-3.5f)*.245f;
                for (int j=0;j<5;++j)
                {
                    Vector3 a=Ground(u,z-.64f+j*.32f), b=Ground(u,z-.32f+j*.32f);
                    Block((a+b)*.5f+Y*.02f,X*.107f,Y*.113f,(b-a)*.51f,i%2==0 ? 0xffd447 : 0xf1ac34);
                    Cone(b+Y*.115f,.069f,0,.16f,0xffe578,4);
                }
            }
        }
        void Boat(Vector3 p,float size)
        {
            Cone(p-Y*.03f,.33f*size,.54f*size,.21f*size,Wood,8,.46f);
            Box(p+Y*.61f*size,.038f*size,1.06f*size,.038f*size,Ink);
            Vector3 q=p+Y*size*.34f;
            Tri(q+Y*.77f*size,q+X*.44f*size,q,0xfff8ce);
            Tri(q+Y*.63f*size,q,q-X*.37f*size,0xff7356);
        }
    }
}
