using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NangClicker.HexWave
{
    // The grove is one decorative mesh in map-space, without colliders or scene lighting changes.
    // Coordinates are measured in hex spacings relative to the centre of the playing field.
    internal sealed class GroveScenery
    {
        private readonly System.Random random = new System.Random(81645);
        private readonly List<Vector3> vertices = new(100000);
        private readonly List<Color32> pigments = new(100000);
        private readonly List<int> indices = new(150000);
        private static readonly Vector3 Up = Vector3.up;
        private const float Ground = -.68f;
        private readonly Color stone = Ink(0xadb59c), trim = Ink(0xe0cc93), brass = Ink(0xe5ad54);
        private readonly Color leaf = Ink(0x86ba4d), moss = Ink(0x658e44), rock = Ink(0x546d65);

        private static Color Ink(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        private float R(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
        private static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));

        private void Face(Vector3 a, Vector3 b, Vector3 c, Color shade, bool wind = false)
        {
            int index = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            shade.a = wind ? 0 : 1;
            Color32 pigment = shade;
            pigments.Add(pigment); pigments.Add(pigment); pigments.Add(pigment);
            indices.Add(index); indices.Add(index+1); indices.Add(index+2);
        }

        private void Plane(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, bool wind = false)
        {
            Face(a,b,c,color,wind);
            Face(a,c,d,color,wind);
        }

        // Tapered polygon rings are shared by masonry courses, trunks and the facets of the canopy.
        private void Tier(Vector3 origin, float bottom, float top, float h, int count, Color color,
            float turn = 0, bool cap = true, bool leaves = false, float lean = 0)
        {
            Vector3 end = origin + Up*h + Vector3.right*lean;
            float angle = 2*Mathf.PI/count;
            var a = Dir(turn);
            for(int i=0;i<count;i++)
            {
                var b = Dir(turn+angle*(i+1));
                float k = .77f + (a.z+b.z-a.x-b.x)*.066f;
                var side = color * (leaves ? k*R(.95f,1.12f) : k);
                Vector3 p = origin+a*bottom, q = origin+b*bottom, r = end+b*top, s = end+a*top;
                if(bottom > 0) Face(p,q,r,side,leaves);
                if(top > 0) Face(p,r,s,leaves ? side*1.07f : side,leaves);
                if(cap && top>0) Face(end,r,s,color,leaves);
                a = b;
            }
        }

        private void Shadow(Vector3 p, float radius)
        {
            Tier(new Vector3(p.x,Ground+.008f,p.z),0,radius,.005f,8,Ink(0x183d37),0,false);
        }

        private void Crown(Vector3 p, float r, Color shade)
        {
            float turn = R(0,6);
            Tier(p,r*.56f,r,r*.54f,7,shade*.73f,turn,false,true);
            Tier(p+Up*r*.54f,r,r*.64f,r*.55f,7,shade*1.09f,turn,false,true);
            Tier(p+Up*r*1.09f,r*.64f,0,r*.23f,7,shade*1.29f,turn,false,true);
        }

        private void Tree(float x,float z,float size,float season,bool distant)
        {
            Vector3 root = new Vector3(x,Ground,z);
            float turn = R(0,6);
            var foliage = season<.10f ? Ink(0xca8646) : season<.25f ? Ink(0x86ac4e)
                : season<.48f ? Ink(0x529b5c) : season<.78f ? Ink(0x368568) : Ink(0x22685e);
            foliage *= R(.82f,1.07f)*(distant?.82f:1);
            Shadow(root,1.12f*size);
            Tier(root,.25f*size,.11f*size,1.45f*size,6,Ink(0x754832),turn,false);
            var top = root+Up*size*1.17f;
            Crown(top,1.04f*size,foliage);
            int count = distant ? 2 : 5;
            for(int j=0; j<count; j++)
            {
                var radial = Dir(turn+j*(6.283f/count));
                var center = top + radial*R(.61f,.92f)*size - Up*(R(.10f,.73f)*size);
                Crown(center, R(.51f,.80f)*size, foliage*R(.81f,1.06f));
            }
            if (distant) return;
            for(int j = 0; j < 12; j++)
            {
                var d = Dir(j*2.4f);
                var basePoint = top + (d*R(.2f,.66f)+Up*R(1.06f,1.25f))*size;
                Face(basePoint,basePoint + Up*.11f*size,basePoint+d*.22f*size,foliage*1.47f,true);
            }
        }

        private void Boulder(Vector3 p, float size, Color color)
        {
            float turn = R(0,6), height = R(.44f,1.16f)*size;
            int n = random.Next(5,8);
            Tier(p,size,size*.86f,height*.7f,n,color*.77f,turn,false);
            Tier(p + Up*height*.7f,size*.86f,size*.59f,height*.30f,n,color,turn);
            if(R(0,1)<.67f)
                Tier(p+Up*height,size*.54f,size*.37f,size*.07f,n,moss*R(.81f,1.32f),turn);
        }

        private void Fern(Vector3 p,float r,bool flowers)
        {
            float start = R(0,6);
            for(int i=0;i<8;i++)
            {
                var radial = Dir(start+i*.785398f);
                var mid = p + (radial*.55f+Up*R(.42f,.9f))*r;
                var tip = mid + (radial*.48f+Up*R(-.13f,.33f))*r;
                var wing = Vector3.Cross(radial, Up)*r*.16f;
                Color tone = leaf*R(.57f,1.14f);
                Face(p,mid-wing,tip,tone,true);
                Face(p,tip,mid+wing,tone*1.17f,true);
                if (flowers && i%3==0)
                    Tier(mid+Up*.024f,.045f,.088f,.078f,5,i==0?Ink(0xffdb65):Ink(0xffefd3),0,true,true);
            }
        }

        private void Pillar(Vector3 root, float height, bool broken)
        {
            Shadow(root,.92f);
            float a = Mathf.PI/4;
            Tier(root,.88f,.86f,.21f,4,rock,a);
            Tier(root+Up*.21f,.84f,.70f,.15f,4,stone,a);
            Tier(root+Up*.36f,.56f,.48f,.16f,8,trim);
            int courses = Mathf.Max(1,Mathf.RoundToInt(height/.57f));
            for(int i = 0; i<courses; i++)
            {
                var basePoint = root + Up*(.52f+i*height/courses);
                Tier(basePoint,.451f,.45f,height/courses-.015f,8,stone*R(.95f,1.07f),0,false);
                Tier(basePoint+Up*(height/courses-.015f),.44f,.44f,.016f,8,rock,0,false);
            }
            var top = root+Up*(height+.52f);
            if(broken)
            {
                Tier(top,.48f,.33f,.098f,7,moss);
                Fern(top+Up*.1f,.49f,true);
                return;
            }
            Tier(top,.47f,.53f,.1f,8,brass);
            Tier(top+Up*.1f,.54f,.66f,.16f,8,stone);
            Tier(top+Up*.26f,.81f,.76f,.17f,4,trim,a);
            // Swag of ivy winds down the face beneath the gilded capital.
            for(int n=0;n<12;n++)
            {
                var point = top+Dir(n*.23f-2.51f)*.45f - Up*(n*.11f);
                Crown(point,.151f,moss*R(.81f,1.35f));
            }
        }

        private void Arcade(float x, float z)
        {
            var centre = new Vector3(x,Ground,z);
            const float r = 1.27f;
            Pillar(centre-Vector3.right*r,1.39f,false);
            Pillar(centre+Vector3.right*r,1.39f,false);
            var spring = centre + Up*2.31f;
            Vector3 bend(float t) => new Vector3(Mathf.Cos(t),Mathf.Sin(t),0);
            var near = Vector3.back*.345f;
            for(int i=0;i<11;i++)
            {
                Vector3 d = bend(i*Mathf.PI/11), e = bend((i+1)*Mathf.PI/11-.009f);
                float outside = i==5 ? 1.83f : 1.60f;
                var a = spring+d*.93f;
                var b = spring+d*outside;
                var c = spring+e*outside;
                var f = spring+e*.93f;
                var color = i==5 ? brass : stone*R(.90f,1.05f);
                Plane(a+near,b+near,c+near,f+near,color*.82f);
                Plane(b+near,c+near,c-near,b-near,color);
                Plane(a+near,f+near,f-near,a-near,rock*.78f);
                Plane(a-near,b-near,c-near,f-near,color*.65f);
            }
            // Embroidered split pennant under the keystone.
            var banner = spring + Up*1.06f + Vector3.back*.38f;
            var left = Vector3.left*.39f;
            var end = banner-Up*1.12f;
            Plane(banner+left,banner-left,end-left,end+left,Ink(0x41578a));
            Face(end+left,end-left,end-Up*.48f,Ink(0x41578a));
            var heart = banner-Up*.63f+Vector3.back*.012f;
            Plane(heart+Up*.35f,heart-left*.54f,heart-Up*.35f,heart+left*.54f,brass);
            heart += Vector3.back*.01f;
            Plane(heart+Up*.18f,heart-left*.25f,heart-Up*.18f,heart+left*.25f,Ink(0x4f786c));
        }

        private void Populate()
        {
            Plane(new Vector3(-100,Ground,-100),new Vector3(-100,Ground,100),
                new Vector3(100,Ground,100),new Vector3(100,Ground,-100), Ink(0x42694a));
            // Soft silhouette beyond the court. Keep crowns clear of the near row at 57 degrees.
            for (float x=-29; x<=29; x+=2.74f)
            for (float z=-19; z<=19; z+=2.61f)
            {
                var p = new Vector3(x+R(-.62f,.62f),0,z+R(-.70f,.70f));
                var a = Mathf.Abs(p.x);
                if(a<12.2f && p.z<11 && p.z>-13.4f) continue;
                if(a<16 && Mathf.Abs(p.z)<3.25f) continue;
                bool far = a>17 || Mathf.Abs(p.z)>13;
                Tree(p.x,p.z,R(1.04f,1.92f),R(.12f,1),far);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Arcade(side*13.1f,side*.55f);
                Tree(side*11.6f,6.4f,1.32f,side==1?.088f:.32f,false);
                Tree(side*13.5f,-6.4f,1.72f,side==-1?.075f:.18f,false);
                Tree(side*10.9f,-8.3f,1.37f,.37f,false);
                Tree(side*8.5f,8.7f,1.1f,.75f,false);
                Pillar(new Vector3(side*8.6f,Ground,7.6f),1.61f,side<0);
                Pillar(new Vector3(side*10.74f,Ground,-4.48f),1.23f,side>0);
                Pillar(new Vector3(side*8.37f,Ground,-8.1f),.7f,true);
                Pillar(new Vector3(side*15.12f,Ground,2.33f),1.91f,true);
                Pillar(new Vector3(side*15.71f,Ground,-2.77f),1.11f,true);
                for(int j = 0; j<8; j++)
                {
                    var p = new Vector3(side*(10.75f+j*.70f),Ground+.025f,side*.55f+R(-.19f,.19f));
                    Tier(p,.56f,.51f,R(.035f,.085f),6,rock*R(1.23f,1.71f),.18f);
                }
            }

            for(int i=0;i<720;i++)
            {
                var p = new Vector3(R(-18,18),Ground,R(-13,12));
                float x = Mathf.Abs(p.x), z = Mathf.Abs(p.z);
                float edge = Mathf.Max(x-9.54f,z-8.5f,(x*1.1547f+z-16f)*.655f);
                if (edge < .66f || Mathf.Abs(p.z - Mathf.Sign(p.x)*.55f)<.64f && x<15.7f) continue;
                if (i<165)
                {
                    float r = Mathf.Min(edge*.83f,R(.33f,1.19f));
                    Boulder(p,r,rock*R(.87f,1.36f));
                    Boulder(p+Dir(i)*r*.80f,r*.48f,rock*.98f);
                }
                else if(i<292)
                    Crown(p,R(.40f,.93f),moss*R(.75f,1.24f));
                else
                    Fern(p,R(.19f,.62f),i%4==0);
            }
        }

        private void Vale()
        {
            Plane(new Vector3(-100,Ground,-100),new Vector3(-100,Ground,100),
                new Vector3(100,Ground,100),new Vector3(100,Ground,-100),Ink(0x24473c));
            // Match the cutouts in the actual playable silhouette instead of stretching the old forest.
            bool Clear(float x,float z,float radius)
            {
                var c=HexCoordinate.FromLocalPosition(new Vector3(x,0,z),1);
                for(int a=-(int)radius;a<=radius;a++)
                for(int b=-(int)radius;b<=radius;b++)
                {
                    var q=HexCoordinate.FromAxial(a,b);
                    if(q.DistanceTo(default)<=radius && ValePaths.Court(c+q))return false;
                }
                return true;
            }
            for(float x=-48;x<49;x+=2.9f)
            for(float z=-24;z<34;z+=2.81f)
            {
                float a=x+R(-.65f,.65f), b=z+R(-.72f,.72f);
                if(!Clear(a,b,3)||Mathf.Abs(Mathf.Abs(a)-22)<3 && Mathf.Abs(b-6)<2)continue;
                bool far=Mathf.Abs(a)>26||b>23||b< -15;
                Tree(a,b,R(1.26f,2.11f),R(.02f,1),far);
            }
            foreach(int sign in new[]{-1,1})
            {
                Arcade(sign*22,6);
                Pillar(new Vector3(sign*20.8f,Ground,10),1.65f,true);
                Pillar(new Vector3(sign*20.7f,Ground,2),1.8f,false);
                Pillar(new Vector3(sign*15.75f,Ground,-7.9f),1.4f,true);
                Pillar(new Vector3(sign*13.25f,Ground,18.3f),1.5f,true);
            }
            for(int i=0;i<2400;i++)
            {
                var p=new Vector3(R(-26,26),Ground,R(-15,23));
                if(!Clear(p.x,p.z,1))continue;
                if(i<720)Boulder(p,R(.34f,1.04f),rock*R(.81f,1.35f));
                else if(i<980)Crown(p,R(.53f,.99f),moss*R(.91f,1.21f));
                else Fern(p,R(.23f,.63f),i%4==0);
            }
            // Only the centre of each stone cluster has a column. Ground cells are never decoration.
            foreach(var (x,k) in new[]{(14,-4),(-13,15),(0,28),(8,18),(-7,17),(4,-6),(-7,-7),(18,8)})
            {
                var p=new Vector3(x*.8660254f,.57f,k*.5f);
                Pillar(p,R(.35f,.9f),true);
                for(int i=0;i<6;i++)Fern(p+Dir(i*1.0472f)*.85f,R(.32f,.58f),i%3==0);
            }
        }

        public static Mesh Build(bool vale=false)
        {
            var scenery = new GroveScenery();
            if(vale)scenery.Vale();else scenery.Populate();
            var mesh = new Mesh {name="Academy ruins",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(scenery.vertices);
            mesh.SetColors(scenery.pigments);
            mesh.SetTriangles(scenery.indices,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}