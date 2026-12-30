using UnityEngine;
using static UnityEngine.Mathf;

namespace PawDefense
{
    internal sealed partial class WorldLandscape
    {
        static readonly int[] Tiles = { 0xe16035, 0x2a9cb4, 0x248e78, 0xa74149, 0x3d7ed7, 0xb0425b };
        static readonly int[] Trim = { 0xffad53, 0xef7146, 0xd9ab49, 0x28b6a6, 0x9ae8ff, 0xff982d };
        static readonly int[] Stone = { 0xe7ab64, 0xc89563, 0xafa56f, 0xe28858, 0x95b7d6, 0xa37772 };
        static readonly int[] Square = { 0xffdf95, 0xffda98, 0xf4dc9e, 0xffcc89, 0xeefbff, 0xdeb38e };
        void Town(int id)
        {
            Vector3 p=towns[id];
            int zone=(id-1)/5, tile=Tiles[zone], accent=Trim[zone], stone=Stone[zone];
            bool capital=id%5==0;
            // Stone apron and a recessed, almost level inner circle of paving.
            Cone(p-Y*.405f,1.58f,1.47f,.34f,Dim(stone,.66f),24,1,false);
            Cone(p-Y*.095f,1.49f,1.435f,.08f,capital ? Gold : stone,24,1,false);
            Cone(p-Y*.015f,1.435f,1.435f,.015f,Square[zone],24);
            for (int i=0;i<16;++i)
            {
                Vector3 d=Rad(PI*i/8);
                Block(p+d*1.27f+Y*.016f,Vector3.Cross(Y,d)*.096f,Y*.012f,d*.045f,capital ? Gold : stone);
            }
            for (int i=0;i<5;++i)
            {
                Vector3 q=p+V((i%2-.5f)*.09f,.017f,-.42f-i*.19f);
                Box(q,.29f,.03f,.148f,i%2==0 ? Cream : 0xfff8d9);
            }
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 q=p+V(s*.825f,0,s*.06f-.442f);
                Cottage(q,s<0 ? .64f : .57f,(s<0 ? .51f : .4f)+.05f*(id%3),
                    s<0 ? tile : accent,zone);
                Vector3 bush=p+V(.55f*s,0,-.956f);
                Oval(bush+Y*.016f,.246f,.55f,Dim(stone));
                Puff(bush+Y*.14f,.194f,.36f,zone==4 ? 0x8cdbe1 : 0x7eb648);
                Puff(bush+V(-.085f,.244f,-.09f),.056f,.115f,s<0 ? Light : 0xff7688,5);
                Puff(bush+V(.064f,.233f,-.101f),.048f,.1f,Cream,5);
            }
            if (!capital && id!=1 && id!=2 && id!=19)
                Cottage(p+P(-.844f,.577f),.48f,.48f,accent,zone);
            else Tree(p+P(-.917f,.521f),.248f,true,zone==4);
            if (zone==2) Bamboo(p+P(.825f,.626f),.22f);
            else Tree(p+P(.774f,.664f),.267f,zone>=3 || id==3,zone==4);
            Vector3 center=p+Z*.299f;
            Oval(center+Y*.015f,.74f,.86f,Dim(stone,.83f),14);
            Landmark(id,center,tile,accent,stone);
            if (capital)
            {
                for (int s=-1;s<=1;s+=2)
                {
                    Vector3 q=p+V(.364f*s,0,-.7f);
                    Cone(q,.105f,.073f,.43f,Wood,6);
                    Lamp(q+Y*.43f,.105f);
                }
            }
            if (vertices.Count>49500) Flush("Village quarter " + id);
        }

        // Front is -Z. Windows, dormers, roof courses and timber braces are modelled,
        // not texture decals, so they retain their silhouette in the close view.
        void Cottage(Vector3 p,float w,float h,int tile,int zone)
        {
            float d=w*.82f;
            Oval(p+Y*.012f,w*.81f,.78f,Dim(Stone[zone]),10);
            Box(p+Y*h*.5f,w,h,d,zone==4 ? 0xfff8e6 : Cream);
            Box(p+Y*.067f,w+.044f,.12f,d+.043f,Stone[zone]);
            Box(p+Y*(h-.044f),w+.035f,.085f,d+.05f,Wood);
            Vector3 front=p-Z*(d*.5f);
            Door(front,w*.28f,h*.55f);
            for (int s=-1;s<=1;s+=2)
            {
                Box(front+V(s*w*.455f,h*.5f,-.015f),.041f,h,.042f,Wood);
                Window(front+V(s*w*.296f,h*.559f,-.01f),w*.147f,h*.27f);
                Vector3 side=p+V(s*(w*.5f+.01f),h*.5f,0);
                Box(side,.031f,h*.39f,w*.25f,Ink);
                Box(side+X*s*.014f,.025f,h*.28f,w*.175f,0xffc361);
            }
            if (zone==2 || zone==3 || zone==5)
            {
                Hip(p+Y*h,w*1.34f,d*1.41f,w*.47f,tile);
                if (zone==2) Hip(p+Y*(h+.23f*w),w*.95f,d,w*.31f,Dim(tile,.89f));
            }
            else
            {
                Vector3 a=p+Y*h;
                float r=.5f*w;
                Tri(a-X*r-Z*(d*.5f),a+Y*r-Z*(d*.5f),a+X*r-Z*(d*.5f),Cream);
                Tri(a+X*r+Z*(d*.5f),a+Y*r+Z*(d*.5f),a-X*r+Z*(d*.5f),Cream);
                Window(a+Y*r*.364f-Z*(d*.5f+.012f),w*.172f,w*.159f);
                for (int s=-1;s<=1;s+=2)
                {
                    Vector3 along=V(s,-1,0)*w*.317f, normal=V(s,1,0)*.032f;
                    Vector3 q=a+Y*r+along;
                    Block(q,along*s,normal,Z*d*.69f,tile);
                    if (zone==4) Block(q+normal*1.34f,along*s*.96f,normal*.55f,Z*d*.66f,0xeafaff);
                    else Block(q+along,along*s*.056f,normal*1.16f,Z*d*.705f,Dim(tile,.74f));
                }
                Box(a+Y*(r+.035f),.084f,.081f,d*1.42f,zone==4 ? 0xfcffff : tile);
                Vector3 chimney=a+V(w*.25f,r*.86f,d*.214f);
                Box(chimney,.096f,.307f,.103f,Wood);
                Box(chimney+Y*.14f,.127f,.065f,.13f,Stone[zone]);
            }
        }
        void Window(Vector3 p,float w,float h)
        {
            Box(p,w+.036f,h+.035f,.037f,Ink);
            Box(p-Z*.018f,w,h,.024f,0xffbc54);
            Box(p-Z*.034f,w*.15f,h,.012f,Light);
            Box(p-Z*.035f,w,h*.12f,.012f,Light);
        }
        void Door(Vector3 p,float w,float h)
        {
            Box(p+V(0,h*.5f,-.026f),w+.049f,h+.06f,.076f,Ink);
            Box(p+V(0,h*.49f,-.066f),w,h,.031f,Wood);
            Box(p+V(w*.28f,h*.52f,-.092f),.031f,.031f,.028f,Gold);
            Box(p+V(0,.038f,-.085f),w+.088f,.069f,.149f,Cream);
        }
        void Hip(Vector3 p,float width,float depth,float height,int c)
        {
            Vector3 x=X*width*.5f,z=Z*depth*.5f,r=p+Y*height, l=X*width*.17f;
            Box(p,width,.063f,depth,Dim(c,.78f));
            Quad(p+x-z,p-x-z,r-l,r+l,c);
            Quad(p-x+z,p+x+z,r+l,r-l,c);
            Tri(p-x-z,p-x+z,r-l,Dim(c,.89f));
            Tri(p+x+z,p+x-z,r+l,Dim(c,.89f));
            Box(r,width*.43f,.07f,.087f,Gold);
        }
        void Lamp(Vector3 p,float r)
        {
            Cone(p,r*1.21f,r,.48f*r,Ink,8);
            Cone(p+Y*.44f*r,r,r,1.64f*r,Light,8);
            Cone(p+Y*2.02f*r,r*1.36f,0,1.1f*r,Gold,8);
            for (int i=0;i<4;++i)
                Box(p+Rad(i*PI*.5f+.39f)*r*.93f+Y*1.22f*r,.16f*r,1.79f*r,.16f*r,Gold);
        }
        void Tower(Vector3 p,float r,float h,int wall,int tile)
        {
            Cone(p,r*1.11f,r,.16f,h>.9f ? Wood : Ink,10);
            Cone(p+Y*.149f,r,r*.86f,h-.149f,wall,10);
            Cone(p+Y*(h-.19f),r*.98f,r*.98f,.073f,Gold,10);
            Cone(p+Y*h,r*1.33f,r*1.25f,.091f,Dim(tile,.69f),10);
            Cone(p+Y*(h+.087f),r*1.28f,.054f,r*1.54f,tile,10);
            Puff(p+Y*(h+.094f+r*1.54f),r*.17f,r*.39f,Gold);
            Door(p-Z*(r*.944f),r*.56f,Min(.39f,h*.38f));
            Window(p+V(0,h*.627f,-r*.921f),r*.445f,r*.55f);
        }
        void Gate(Vector3 p,int tile,int stone,bool bell)
        {
            for (int s=-1;s<=1;s+=2)
                Tower(p+X*s*.451f,.224f,1.023f,stone,tile);
            Box(p+Y*.826f,.75f,.419f,.393f,Cream);
            Box(p+Y*.625f,.66f,.087f,.474f,Wood);
            Hip(p+Y*1.058f,.878f,.628f,.27f,tile);
            Window(p+V(0,.829f,-.217f),.174f,.179f);
            if (bell)
            {
                Cone(p+Y*.297f,.172f,.075f,.285f,Gold,9);
                Puff(p+Y*.282f,.052f,.11f,Wood);
            }
            Lamp(p+Y*1.336f,.144f);
        }
        void Mill(Vector3 p,int tile,bool wheel)
        {
            Tower(p,.415f,1.34f,Cream,tile);
            Vector3 hub=p+V(0,wheel ? .734f : 1.172f,-.544f);
            int n=wheel ? 12 : 4;
            for (int i=0;i<n;++i)
            {
                float a=PI*2*i/n+.42f;
                Vector3 v=V(Cos(a),Sin(a),0),u=V(-Sin(a),Cos(a),0);
                Beam(hub,hub+v*(wheel ? .593f : .803f),.041f,Wood);
                if (wheel)
                {
                    Vector3 b=V(Cos(a+PI/6),Sin(a+PI/6),0);
                    Beam(hub+v*.548f,hub+b*.548f,.075f,Wood);
                    Block(hub+v*.58f,v*.055f,u*.093f,Z*.112f,0xe59b4e);
                }
                else
                {
                    Vector3 q=hub+v*.563f+u*.106f;
                    Block(q,v*.247f,u*.099f,Z*.023f,0xfff6d9);
                    Block(q+v*.168f-Z*.024f,v*.04f,u*.1f,Z*.01f,tile);
                }
            }
            Box(hub+Z*.111f,.21f,.21f,.353f,Ink);
            Puff(hub-Z*.102f,.112f,.229f,Gold);
        }
        void Landmark(int id,Vector3 p,int tile,int accent,int stone)
        {
            switch (id)
            {
                case 1: // Acorn post office built into a hollow oak
                    Cone(p,.536f,.389f,1.25f,0x9f5b32,11);
                    for (int i=0;i<5;++i)
                    {
                        Vector3 q=p+Rad(i*2*PI/5)*.366f+Y*(1.34f+i*.054f);
                        Puff(q,.519f,.88f,i%2==0 ? 0x75c137 : 0xa5d733,8);
                    }
                    Puff(p+Y*1.866f,.49f,.74f,0xa2dc44,9);
                    Door(p-Z*.488f,.317f,.523f);
                    Hip(p+V(0,.66f,-.51f),.717f,.439f,.187f,tile);
                    Box(p+V(0,.984f,-.5f),.412f,.231f,.056f,Cream);
                    for (int s=-1;s<=1;s+=2)
                    {
                        Beam(p+V(s*.194f,1.074f,-.531f),p+V(0,.944f,-.531f),.024f,tile);
                        Puff(p+V(s*.442f,1.47f,-.614f),.097f,.214f,tile);
                    }
                    break;
                case 2: case 19: Mill(p,tile,false); break;
                case 6: case 12: Mill(p,tile,true); break;
                case 3: case 21: case 22: case 26:
                    Cottage(p,.992f,.811f,tile,(id-1)/5);
                    if (id==3) Lamp(p+Y*1.347f,.123f);
                    if (id==21 || id==22)
                    {
                        for (int s=-1;s<=1;s+=2)
                            Beam(p+V(.334f*s,.453f,-.494f),p+V(.19f*s,.988f,-.494f),.065f,accent);
                    }
                    if (id==26) for (int i=0;i<3;++i) Puff(p+V(.22f+i*.111f,.169f,-.53f),.111f,.226f,0xe99536);
                    break;
                case 4:
                    Cone(p,.493f,.576f,.812f,Wood,10);
                    for (int i=0;i<4;++i) Cone(p+Y*(.782f+i*.201f),.688f-i*.11f,.57f-i*.118f,.191f,i%2==0 ? Gold : 0xeb8624,10);
                    Door(p-Z*.52f,.294f,.438f);
                    for (int s=-1;s<=1;s+=2) Window(p+V(s*.307f,.592f,-.46f),.109f,.126f);
                    break;
                case 5: case 10: case 17: case 20: case 29:
                    Gate(p,tile,stone,id==17 || id==20); break;
                case 7: case 16:
                    Cone(p,.62f,.59f,.129f,Wood,12);
                    Cone(p+Y*.129f,.57f,.57f,.081f,0x44d2db,12);
                    Boat(p+Y*.216f,1.19f);
                    break;
                case 8: case 18: case 28:
                    Cone(p,.625f,.589f,.259f,stone,14);
                    Cone(p+Y*.259f,.515f,.515f,.023f,0x53ddec,14);
                    if (id==18)
                    {
                        for (int s=-1;s<=1;s+=2) Box(p+V(s*.411f,.683f,0),.086f,.961f,.086f,Wood);
                        Hip(p+Y*1.12f,1.236f,.868f,.46f,tile);
                        Box(p+Y*.843f,.756f,.073f,.073f,Wood);
                        Beam(p+Y*.84f,p+Y*.507f,.022f,Wood);
                        Cone(p+Y*.353f,.103f,.147f,.197f,Gold,8);
                    }
                    else if (id==8)
                    {
                        for (int i=0;i<8;++i) Puff(p+Rad(i*PI/4)*.282f+Y*.517f,.191f,.611f,i%2==0 ? 0xff94b7 : 0xffc4c9);
                        Puff(p+Y*.687f,.203f,.332f,Gold);
                    }
                    else for (int i=0;i<4;++i) Puff(p+V(Sin(i)*.166f,.462f+i*.21f,0),.104f+i*.028f,.305f,0xe8fffc);
                    break;
                case 9:
                    Cottage(p,.963f,.862f,tile,1);
                    for (int i=0;i<7;++i)
                        Block(p+V((i-3)*.145f,.547f,-.536f),X*.072f,V(0,.04f,-.017f),V(0,.08f,.185f),i%2==0 ? Cream : accent);
                    break;
                case 11: case 13: case 15:
                    for (int j=0;j<(id==15 ? 3 : 2);++j)
                    {
                        float w=.93f-j*.163f;
                        Vector3 q=p+Y*(j*.477f);
                        Box(q+Y*.292f,w,.592f,w*.8f,Cream);
                        Hip(q+Y*.577f,w*1.42f,w*1.13f,.326f,tile);
                        Window(q+V(0,.297f,-w*.41f),.23f,.258f);
                    }
                    if (id==15)
                    {
                        Lamp(p+Y*1.86f,.112f);
                        for (int i=0;i<5;++i) Cone(p+V(-.61f+.077f*i,0,-.451f),.046f,.046f,.991f-.12f*i,0xa3c948,6);
                    }
                    if (id==13)
                    {
                        Beam(p+V(-.792f,1.623f,0),p+V(.644f,1.93f,0),.036f,Ink);
                        Beam(p+V(-.626f,1.643f,0),p+V(-.626f,1.151f,0),.027f,Ink);
                        Cone(p+V(-.626f,.955f,0),.116f,.153f,.248f,accent,7);
                    }
                    break;
                case 14:
                    Cone(p,.383f,.278f,.923f,Cream,10);
                    Puff(p+Y*.963f,.687f,.986f,0xf35f48,11);
                    for (int i=0;i<7;++i) Puff(p+Rad(i*PI*2/7)*.508f+Y*1.176f,.094f,.147f,Cream);
                    Door(p-Z*.342f,.266f,.425f); break;
                case 23: case 25:
                    Tower(p,.397f,1.354f,0xcce4fb,tile);
                    for (int s=-1;s<=1;s+=2) Tower(p+V(s*.436f,0,-.199f),.208f,.797f,0xebfaff,accent);
                    if (id==25) Lamp(p+Y*2.086f,.113f);
                    break;
                case 24:
                    Cone(p,.556f,.556f,.699f,Cream,12);
                    Door(p-Z*.542f,.238f,.431f);
                    Cone(p+Y*.69f,.632f,.572f,.107f,Gold,12);
                    Puff(p+Y*.784f,.551f,1.132f,tile,12);
                    Beam(p+Y*1.147f,p+V(.653f,1.659f,-.217f),.193f,Ink);
                    Puff(p+V(.653f,1.659f,-.217f),.155f,.329f,accent);
                    break;
                case 27:
                    Cone(p,.54f,.388f,.812f,0xba613f,10);
                    Cone(p+Y*.812f,.394f,.171f,.381f,stone,10);
                    Cone(p+Y*1.19f,.171f,.177f,.397f,Ink,9);
                    Cone(p+Y*1.583f,.214f,.214f,.097f,tile,9);
                    Box(p+V(0,.233f,-.51f),.383f,.362f,.082f,Ink);
                    Cone(p+V(0,.067f,-.585f),.121f,0,.321f,Gold,7); break;
                case 30:
                    for (int i=0;i<5;++i)
                        Cone(p+Y*(i*.362f),.491f-i*.047f,.444f-i*.047f,.362f,i%2==0 ? Cream : tile,12);
                    Cone(p+Y*1.81f,.416f,.485f,.126f,Ink,12);
                    Door(p-Z*.466f,.262f,.441f);
                    Lamp(p+Y*1.93f,.318f);
                    Puff(p+Y*2.932f,.083f,.172f,Light); break;
            }
        }
    }
}
