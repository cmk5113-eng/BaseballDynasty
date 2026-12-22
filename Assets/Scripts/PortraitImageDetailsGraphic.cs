using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // Small foreground details over the image layers: jersey collar and subtle age creases.
    // Torso/wordmark still use the existing jersey renderer, so customized kits are respected.
    public sealed class PortraitImageDetailsGraphic : MaskableGraphic
    {
        private PlayerAppearance _face;
        private int _age;
        private UniformDesign _kit;
        private float _faceScale,_yShift;
        public void Configure(PlayerAppearance face,int age,UniformDesign kit,float faceScale,float yShift)
        {
            _face=face;_age=age;_kit=kit;_faceScale=faceScale;_yShift=yShift;
            raycastTarget=false;SetVerticesDirty();
        }
        private Vector3 Point(Vector2 v)
        {
            Rect r=GetPixelAdjustedRect();
            return new Vector3(r.x+v.x*r.width,r.y+v.y*r.height,0f);
        }
        private void Line(VertexHelper vh,Color c,Vector2 a,Vector2 b,float width)
        {
            Vector2 d=b-a;
            if(d.sqrMagnitude<.0000001f)return;
            Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;
            int start=vh.currentVertCount;
            vh.AddVert(Point(a+n),c,Vector2.zero);vh.AddVert(Point(b+n),c,Vector2.zero);
            vh.AddVert(Point(b-n),c,Vector2.zero);vh.AddVert(Point(a-n),c,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(_face==null||!_face.IsValid())return;
            bool kit=_kit!=null&&_kit.IsValid();
            Color fabric=kit?UniformCatalog.ColorOf(_kit.FabricRgb):UniformCatalog.ColorOf(0x425166);
            Color trim=kit?UniformCatalog.ColorOf(_kit.TrimRgb):UniformCatalog.ColorOf(0xB5C2CF);
            Line(vh,Color.Lerp(fabric,Color.black,.23f),new Vector2(.356f,.296f),new Vector2(.5f,.184f),.039f);
            Line(vh,Color.Lerp(fabric,Color.black,.23f),new Vector2(.644f,.296f),new Vector2(.5f,.184f),.039f);
            Line(vh,trim,new Vector2(.356f,.296f),new Vector2(.5f,.193f),.026f);
            Line(vh,trim,new Vector2(.644f,.296f),new Vector2(.5f,.193f),.026f);

            float aging=AppearanceRules.AgeLines(_age);
            if(aging<=0f)return;
            Color skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[_face.Skin]);
            var crease=Color.Lerp(skin,Color.black,.39f);crease.a=.38f*aging;
            foreach(int side in new[]{-1,1})
            {
                Line(vh,crease,new Vector2(.5f+side*.115f*_faceScale,.584f+_yShift),
                    new Vector2(.5f+side*.144f*_faceScale,.577f+_yShift),.0028f);
                Line(vh,crease,new Vector2(.5f+side*.059f*_faceScale,.492f+_yShift),
                    new Vector2(.5f+side*.071f*_faceScale,.453f+_yShift),.0031f);
            }
            if(aging>.43f&&_face.Hair!=8)
                Line(vh,crease,new Vector2(.445f,.719f+_yShift),new Vector2(.555f,.719f+_yShift),.0025f);
        }
    }
}
