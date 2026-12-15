using UnityEngine;
using UnityEngine.UI;

namespace NangClicker.HexWave
{
    /// <summary>Editable uGUI ornament, button face or vector rune. No runtime sprite atlas.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Rune Vale/Graphic")]
    public sealed class ValeUIMark : MaskableGraphic
    {
        public enum Shape { Panel, Seal, Diamond, Coin, Codex, Menu, Glyph, Diagram, Infinity }
        public Shape shape;
        public Color edge = new Color32(181,145,87,255);
        [Range(0,12)] public float bevel = 7;
        [Range(0,5)] public float stroke = 1.5f;
        [Range(0,8)] public int glyph;
        public Vector2[] footprint = System.Array.Empty<Vector2>();
        public int[] inputs = System.Array.Empty<int>(), outputs = System.Array.Empty<int>();

        VertexHelper mesh;
        Vector2 origin;
        float unit;
        static Color Shade(Color c,float v) => new Color(c.r*v,c.g*v,c.b*v,c.a);
        void Triangle(Vector2 a,Vector2 b,Vector2 c,Color pigment)
        {
            int n=mesh.currentVertCount;
            mesh.AddVert(a,pigment,Vector2.zero);
            mesh.AddVert(b,pigment,Vector2.zero);
            mesh.AddVert(c,pigment,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
        }
        void Block(float x,float y,float cut,Color pigment)
        {
            cut=Mathf.Clamp(cut,0,Mathf.Min(x,y));
            int n=mesh.currentVertCount;
            void V(float a,float b) => mesh.AddVert(origin+new Vector2(a,b),
                Shade(pigment,1+.075f*b/y),Vector2.zero);
            V(-x+cut,y);V(x-cut,y);V(x,y-cut);V(x,-y+cut);
            V(x-cut,-y);V(-x+cut,-y);V(-x,-y+cut);V(-x,y-cut);
            for(int j=1;j<7;j++)mesh.AddTriangle(n,n+j,n+j+1);
        }
        static Vector2 Dir(float degrees)
        {
            float angle=degrees*Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
        }
        void Line(Vector2 a,Vector2 b,float w,Color ink)
        {
            Vector2 t=Vector2.Perpendicular((b-a).normalized)*(w*.5f);
            Triangle(a-t,b-t,b+t,ink);Triangle(b+t,a+t,a-t,ink);
        }
        void Ring(Vector2 c,float r,int sides,Color ink,float w=0,float start=0)
        {
            Vector2 p=c+Dir(start)*r;
            for(int j=1;j<=sides;j++)
            {
                Vector2 q=c+Dir(start+j*(360f/sides))*r;
                if(w>0)Line(p,q,w,ink);else Triangle(c,p,q,ink);
                p=q;
            }
        }
        void Arrow(Vector2 a,Vector2 b,float width,Color ink)
        {
            var dir=(b-a).normalized;
            var end=b-dir*(width*2.8f);
            var wing=Vector2.Perpendicular(dir)*width*1.65f;
            Line(a,end,width,ink);
            Triangle(b,end+wing,end-wing,ink);
        }

        void DrawRune(Vector2 c,float r,Color ink)
        {
            Vector2 P(float x,float y)=>c+new Vector2(x,y)*r;
            float w=r*.123f;
            switch(glyph)
            {
                case 0:
                    Arrow(P(0,-.92f),P(0,1),w*1.45f,ink);
                    Line(P(-.34f,-.66f),P(-.34f,.24f),w*.74f,ink);
                    Line(P(.34f,-.66f),P(.34f,.24f),w*.74f,ink);break;
                case 1:
                    for(int k=-1;k<=1;k++)Arrow(P(0,-.67f),P(.84f*k,.91f-.28f*Mathf.Abs(k)),w,ink);
                    break;
                case 2:
                    Ring(c,.54f*r,24,ink,w);Ring(c,.22f*r,4,ink);
                    for(int j=0;j<8;j++)Line(c+Dir(j*45)*(.74f*r),c+Dir(j*45)*r,w,ink);
                    break;
                case 3:
                    for(int k=-1;k<=1;k++)
                    {
                        Line(P(-.64f,k*.55f-.19f),P(0,k*.55f+.26f),w*1.31f,ink);
                        Line(P(.64f,k*.55f-.19f),P(0,k*.55f+.26f),w*1.31f,ink);
                    }
                    break;
                case 4:
                    Ring(c,.39f*r,4,ink,w);
                    for(int k=-1;k<=1;k++)Arrow(c+Dir(k*65)*(.30f*r),c+Dir(k*65)*r,w,ink);
                    Line(P(0,-.89f),P(0,-.37f),w,ink);break;
                case 5:
                    Line(P(.45f,-.86f),P(.45f,.04f),w*1.5f,ink);
                    Arrow(P(.49f,0),P(-.86f,.77f),w*1.48f,ink);break;
                case 6:
                    Ring(c,r,6,ink,w,30);Ring(c,r*.49f,4,ink);break;
                case 7:
                    for(int k=0;k<4;k++)Triangle(c+Dir(k*90)*r,c+Dir(k*90+45)*(.28f*r),c+Dir(k*90-45)*(.28f*r),ink);
                    Ring(c,.3f*r,4,ink,0,45);break;
                case 8:
                    for(int k=0;k<3;k++)
                        for(int j=0;j<12;j++)
                        {
                            Vector2 Q(int v)=>c+Dir(v*11+k*120)*((1-v*.06f)*r);
                            Line(Q(j),Q(j+1),w,ink);
                        }
                    Ring(c,r*.12f,16,ink);break;
            }
        }

        void Diagram()
        {
            float u=unit;
            Vector2 pivot=origin;
            Ring(origin,u,56,new Color32(23,59,55,255));
            if(footprint.Length>0)
            {
                float extent=1;
                foreach(var p in footprint)extent=Mathf.Max(extent,p.magnitude);
                float k=Mathf.Min(.21f,1.18f/extent)*u;
                pivot.y-=glyph==2?k:u*.42f;
                foreach(var p in footprint)
                {
                    Vector2 c=pivot+p*k;
                    if((c-origin).magnitude<.94f*u) Ring(c,.48f*k,6,new Color32(169,121,55,255),0,30);
                }
            }
            foreach(int i in inputs)
                Arrow(pivot+Dir(i*60)*(.50f*u),pivot+Dir(i*60)*(.205f*u),.044f*u,new Color32(111,238,193,255));
            foreach(int i in outputs)
                Arrow(pivot+Dir(i*60)*(.195f*u),pivot+Dir(i*60)*(.53f*u),.045f*u,new Color32(255,216,117,255));
            Ring(pivot,u*.18f,24,new Color32(9,33,30,255));
            DrawRune(pivot,u*.136f,color);
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            mesh=helper;
            mesh.Clear();
            Rect rect=GetPixelAdjustedRect();
            origin=rect.center;
            float x=rect.width*.5f,y=rect.height*.5f;
            unit=Mathf.Min(x,y);
            if(unit<=0)return;
            switch(shape)
            {
                case Shape.Panel:
                    if(stroke>0)Block(x,y,bevel,edge);
                    if(unit>stroke)Block(x-stroke,y-stroke,Mathf.Max(0,bevel-stroke*.6f),color);
                    break;
                case Shape.Seal:
                case Shape.Coin:
                    Ring(origin,unit,40,edge);Ring(origin,unit-stroke,40,color);
                    if(shape==Shape.Coin)Ring(origin,unit*.62f,4,edge,unit*.12f);
                    break;
                case Shape.Diamond:Ring(origin,unit,4,color);break;
                case Shape.Menu:
                    for(int j=-1;j<=1;j++)
                        Line(origin+new Vector2(-.82f,j*.52f)*unit,origin+new Vector2(.82f,j*.52f)*unit,unit*.145f,color);
                    break;
                case Shape.Codex:
                    for(int j=-1;j<=1;j+=2)
                    {
                        Vector2 P(float a,float b)=>origin+new Vector2(a*j,b)*unit;
                        Triangle(P(.06f,.55f),P(.95f,.8f),P(.95f,-.51f),color);
                        Triangle(P(.06f,.55f),P(.95f,-.51f),P(.06f,-.75f),color);
                        for(int k=0;k<3;k++)Line(P(.22f,.29f-k*.26f),P(.79f,.45f-k*.26f),unit*.064f,edge);
                    }
                    break;
                case Shape.Glyph:DrawRune(origin,unit,color);break;
                case Shape.Diagram:Diagram();break;
                case Shape.Infinity:
                    // The static TMP atlas lacks U+221E. Trace both loops as a single stroke.
                    Vector2 previous=origin;
                    for(int j=1;j<=48;j++)
                    {
                        float t=j*Mathf.PI/24;
                        var next=origin+new Vector2(Mathf.Sin(t)*x*.88f,Mathf.Sin(2*t)*y*.72f);
                        Line(previous,next,stroke,color);
                        previous=next;
                    }
                    break;
            }
            mesh=null;
        }
    }
}

