using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // Shared jersey/background mesh, and a complete vector fallback if the image atlases
    // or tint shader cannot be loaded. Coordinates are normalized in a square portrait.
    public sealed class PlayerPortraitGraphic : MaskableGraphic
    {
        private PlayerAppearance _face;
        private int _age;
        private UniformDesign _kit;
        private bool _imageParts;
        public void Configure(PlayerAppearance face,int age,UniformDesign kit,bool imageParts=false)
        {
            _face=face;_age=age;_kit=kit;_imageParts=imageParts;raycastTarget=false;SetVerticesDirty();
        }

        private static Vector2 P(float x,float y)=>new Vector2(x,y);
        private Vector3 Pos(Vector2 v)
        {
            Rect r=GetPixelAdjustedRect();
            return new Vector3(r.x+v.x*r.width,r.y+v.y*r.height,0);
        }
        private void Fan(VertexHelper vh,Color color,Vector2 center,params Vector2[] pts)
        {
            int start=vh.currentVertCount;
            vh.AddVert(Pos(center),color,Vector2.zero);
            for(int i=0;i<pts.Length;i++)vh.AddVert(Pos(pts[i]),color,Vector2.zero);
            for(int i=0;i<pts.Length;i++)vh.AddTriangle(start,start+1+i,start+1+(i+1)%pts.Length);
        }
        private void Poly(VertexHelper vh,Color color,params Vector2[] pts)
        {
            int start=vh.currentVertCount;
            foreach(var pt in pts)vh.AddVert(Pos(pt),color,Vector2.zero);
            for(int i=1;i+1<pts.Length;i++)vh.AddTriangle(start,start+i,start+i+1);
        }
        private void Box(VertexHelper vh,Color color,float x0,float y0,float x1,float y1)=>
            Poly(vh,color,P(x0,y0),P(x1,y0),P(x1,y1),P(x0,y1));
        private void Ellipse(VertexHelper vh,Color color,float x,float y,float rx,float ry,int steps=20,float tilt=0)
        {
            var pts=new Vector2[steps];
            float cos=Mathf.Cos(tilt),sin=Mathf.Sin(tilt);
            for(int i=0;i<steps;i++)
            {
                float a=2*Mathf.PI*i/steps,dx=Mathf.Cos(a)*rx,dy=Mathf.Sin(a)*ry;
                pts[i]=P(x+dx*cos-dy*sin,y+dx*sin+dy*cos);
            }
            Fan(vh,color,P(x,y),pts);
        }
        private void Line(VertexHelper vh,Color color,Vector2 a,Vector2 b,float width)
        {
            Vector2 d=b-a;
            if(d.sqrMagnitude<.0000001f)return;
            Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;
            Poly(vh,color,a+n,b+n,b-n,a-n);
        }
        private static Color Shade(Color c,float t)=>Color.Lerp(c,Color.black,t);
        private static Color Light(Color c,float t)=>Color.Lerp(c,Color.white,t);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(_face==null||!_face.IsValid())return;
            var f=_face;
            bool kit=_kit!=null&&_kit.IsValid();
            Color fabric=kit?UniformCatalog.ColorOf(_kit.FabricRgb):UniformCatalog.ColorOf(0x425166);
            Color trim=kit?UniformCatalog.ColorOf(_kit.TrimRgb):UniformCatalog.ColorOf(0xB5C2CF);
            Color skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[f.Skin]);
            Color shadow=Shade(skin,.20f), deep=Shade(skin,.34f), highlight=Light(skin,.17f);
            Color hair=AppearanceRules.HairAtAge(f,_age), hairDark=Shade(hair,.28f), hairLight=Light(hair,.13f);
            Color iris=UniformCatalog.ColorOf(AppearanceRules.EyeColors[f.EyeColor]);
            Color outline=Shade(skin,.53f);

            // Card backdrop and soft halo.
            Box(vh,UniformCatalog.ColorOf(0x152235),0,0,1,1);
            Ellipse(vh,Color.Lerp(UniformCatalog.ColorOf(0x1A2C43),trim,.20f),.5f,.59f,.43f,.39f,40);
            Box(vh,Color.Lerp(UniformCatalog.ColorOf(0x172235),trim,.30f),0,0,1,.035f);

            // Upper body and jersey shape. Build is visual only.
            float shoulder=f.Build==0 ? .33f:f.Build==2 ? .405f:.37f;
            float left=.5f-shoulder,right=.5f+shoulder;
            Fan(vh,Shade(fabric,.24f),P(.5f,.12f),P(.025f,.035f),P(.045f,.14f),P(left,.255f),P(.35f,.30f),P(.65f,.30f),P(right,.255f),P(.955f,.14f),P(.975f,.035f));
            Poly(vh,fabric,P(.07f,.045f),P(.09f,.135f),P(left+.025f,.244f),P(.355f,.29f),P(.645f,.29f),P(right-.025f,.244f),P(.91f,.135f),P(.93f,.045f));
            Color soft=Color.Lerp(fabric,trim,.54f);
            if(kit && _kit.Pattern==UniformPattern.Pinstripe)
                for(int i=0;i<9;i++)Box(vh,soft,.285f+.053f*i,.047f,.29f+.053f*i,.238f);
            if(kit && _kit.Pattern==UniformPattern.ContrastSleeves)
            {
                Poly(vh,trim,P(.07f,.045f),P(.09f,.135f),P(left+.025f,.244f),P(.255f,.24f),P(.22f,.045f));
                Poly(vh,trim,P(.93f,.045f),P(.91f,.135f),P(right-.025f,.244f),P(.745f,.24f),P(.78f,.045f));
            }
            if(kit && _kit.Pattern==UniformPattern.SidePanel)
            {
                Poly(vh,trim,P(.235f,.045f),P(.27f,.045f),P(.30f,.26f),P(.27f,.25f));
                Poly(vh,trim,P(.765f,.045f),P(.73f,.045f),P(.70f,.26f),P(.73f,.25f));
            }
            Line(vh,Shade(fabric,.22f),P(.50f,.045f),P(.50f,.21f),.008f);
            for(int i=0;i<3;i++)Ellipse(vh,Shade(fabric,.32f),.50f,.07f+i*.054f,.007f,.007f,8);

            // Image layers include the neck; display foreground collar separately.
            if(_imageParts)return;

            // Neck and collar, below the face.
            Poly(vh,deep,P(.406f,.39f),P(.594f,.39f),P(.606f,.27f),P(.5f,.205f),P(.394f,.27f));
            Poly(vh,skin,P(.426f,.385f),P(.58f,.385f),P(.579f,.275f),P(.5f,.23f),P(.419f,.28f));
            Poly(vh,trim,P(.35f,.29f),P(.405f,.31f),P(.50f,.215f),P(.595f,.31f),P(.65f,.29f),P(.50f,.176f));
            Poly(vh,Shade(fabric,.18f),P(.425f,.28f),P(.50f,.215f),P(.575f,.28f),P(.50f,.19f));

            float w=f.Face==1 ? .206f:f.Face==2 ? .198f:f.Face==3 ? .174f:f.Face==4 ? .213f:.19f;
            float jaw=f.Face==2 ? .164f:f.Face==4 ? .171f:f.Face==1 ? .153f:.133f;
            float chin=f.Face==3 ? .315f:f.Face==1 ? .36f:.335f;
            float top=.858f, cheek=.526f;
            float lx=.5f-w,rx=.5f+w;

            // Back hair silhouettes for styles with volume or length.
            if(f.Hair!=4)
            {
                float volume=f.Hair==7 ? .055f:f.Hair==5 ? .038f:f.Hair==2 ? .025f:.01f;
                Ellipse(vh,hairDark,.5f,.705f,w+.022f+volume,.218f+volume*.5f,32);
                if(f.Hair==8||f.Hair==6)
                {
                    Ellipse(vh,hair,.5f-w+.015f,.586f,.058f,.174f,24);
                    Ellipse(vh,hair,.5f+w-.015f,.586f,.058f,.174f,24);
                }
            }
            // Ears and inner cartilage.
            foreach(int side in new[]{-1,1})
            {
                float ex=.5f+side*(w-.006f);
                Ellipse(vh,shadow,ex,.573f,.046f,.073f,22);
                Ellipse(vh,skin,ex+side*.008f,.578f,.033f,.054f,18);
                Ellipse(vh,deep,ex+side*.010f,.574f,.013f,.034f,14);
                Ellipse(vh,highlight,ex+side*.017f,.600f,.008f,.017f,12);
            }
            // Facial shape: forehead, cheekbones, jaw and chin differ by individual part IDs.
            var contour=new[]{P(.5f,top),P(.5f+w*.60f,top-.018f),P(rx-.012f,.767f),P(rx,.678f),
                P(rx-.003f,cheek),P(.5f+jaw,.435f),P(.5f+jaw*.66f,chin+.045f),P(.5f+.046f,chin+.009f),
                P(.5f,chin),P(.5f-.046f,chin+.009f),P(.5f-jaw*.66f,chin+.045f),P(.5f-jaw,.435f),
                P(lx+.003f,cheek),P(lx,.678f),P(lx+.012f,.767f),P(.5f-w*.60f,top-.018f)};
            Fan(vh,shadow,P(.5f,.62f),contour);
            var inner=new[]{P(.5f,top-.005f),P(.5f+w*.54f,top-.024f),P(rx-.025f,.757f),P(rx-.015f,.68f),
                P(rx-.020f,cheek+.005f),P(.5f+jaw-.009f,.439f),P(.5f+jaw*.62f,chin+.047f),P(.5f+.045f,chin+.017f),
                P(.5f,chin+.008f),P(.5f-.046f,chin+.015f),P(.5f-jaw*.65f,chin+.045f),P(.5f-jaw,.441f),
                P(lx+.009f,cheek+.012f),P(lx+.009f,.678f),P(lx+.02f,.76f),P(.5f-w*.56f,top-.022f)};
            Fan(vh,skin,P(.5f,.62f),inner);
            Ellipse(vh,Light(skin,.095f),.453f,.707f,w*.55f,.108f,24);
            Ellipse(vh,Color.Lerp(skin,deep,.12f),.5f+w*.55f,.512f,.049f,.063f,20);
            Ellipse(vh,Light(skin,.11f),.5f-w*.52f,.521f,.049f,.055f,20);

            // Hair in front of the forehead. Each style uses a distinct silhouette.
            switch(f.Hair)
            {
                case 0:
                    Fan(vh,hair,P(.5f,.819f),P(lx-.01f,.69f),P(lx-.006f,.805f),P(.36f,.899f),P(.51f,.925f),P(.65f,.895f),P(rx+.008f,.805f),P(rx,.69f),
                        P(.64f,.782f),P(.54f,.804f),P(.42f,.784f),P(.35f,.775f));break;
                case 1:
                    Fan(vh,hair,P(.50f,.84f),P(lx,.69f),P(lx-.004f,.825f),P(.385f,.908f),P(.54f,.927f),P(.67f,.885f),P(rx+.01f,.79f),P(rx,.69f),
                        P(.644f,.787f),P(.457f,.752f),P(.40f,.817f),P(.35f,.763f));
                    Line(vh,hairLight,P(.40f,.817f),P(.48f,.90f),.011f);break;
                case 2:
                    Fan(vh,hair,P(.51f,.84f),P(lx,.70f),P(lx,.82f),P(.35f,.91f),P(.43f,.96f),P(.56f,.935f),P(.65f,.914f),P(rx,.81f),P(rx,.71f),
                        P(.65f,.789f),P(.57f,.829f),P(.46f,.82f),P(.36f,.765f));
                    Line(vh,hairLight,P(.38f,.858f),P(.50f,.924f),.013f);break;
                case 3:
                    Fan(vh,Shade(hair,.06f),P(.5f,.822f),P(lx,.729f),P(lx+.01f,.813f),P(.38f,.874f),P(.50f,.904f),P(.62f,.875f),P(rx-.01f,.814f),P(rx,.729f),
                        P(.62f,.799f),P(.38f,.799f));break;
                case 4: // shaved head
                    Ellipse(vh,Light(skin,.13f),.465f,.802f,.068f,.036f,18);break;
                case 5:
                case 7:
                    float curl=f.Hair==7 ? .071f:.051f;
                    for(int i=0;i<8;i++)
                    {
                        float a=Mathf.PI*(.12f+.76f*i/7f);
                        float x=.5f+Mathf.Cos(a)*(w-.008f),y=.745f+Mathf.Sin(a)*.137f;
                        Ellipse(vh,hair,x,y,curl,curl*.92f,16);
                        Ellipse(vh,hairLight,x-.011f,y+.012f,curl*.37f,curl*.25f,12);
                    }
                    Ellipse(vh,hair,.5f,.835f,w-.035f,.069f,22);break;
                case 6:
                    Fan(vh,hair,P(.50f,.83f),P(lx-.012f,.68f),P(lx-.008f,.84f),P(.36f,.91f),P(.44f,.887f),P(.54f,.925f),P(.64f,.897f),P(rx+.005f,.82f),P(rx,.68f),
                        P(.64f,.756f),P(.57f,.793f),P(.50f,.758f),P(.43f,.793f),P(.35f,.751f));break;
                case 8:
                    Fan(vh,hair,P(.50f,.84f),P(lx-.018f,.64f),P(lx-.009f,.82f),P(.36f,.90f),P(.50f,.923f),P(.65f,.90f),P(rx+.01f,.82f),P(rx+.013f,.64f),
                        P(.65f,.72f),P(.58f,.745f),P(.53f,.72f),P(.47f,.759f),P(.41f,.727f),P(.35f,.745f));break;
            }
            if(f.Hair!=4 && f.Hair!=7 && f.Hair!=5)
                Line(vh,hairLight,P(.36f,.862f),P(.49f,.897f),.009f);

            // Eyes, eyelids, brows and pupils. Shape and position vary, not linked to nationality.
            float eyeY=.620f, eyeSpace=f.Face==4 ? .096f:.087f;
            float eyeWidth=f.Eyes==1 ? .055f:f.Eyes==3 ? .041f:.048f;
            float eyeHeight=f.Eyes==2 ? .020f:f.Eyes==3 ? .014f:.016f;
            float browWeight=f.Brows==1 ? .013f:f.Brows==2 ? .0065f:.009f;
            Color brow=Shade(hair,.14f);
            foreach(int side in new[]{-1,1})
            {
                float ex=.5f+side*eyeSpace, tilt=side*(f.Eyes==1?-.11f:f.Eyes==2 ? .10f:.025f);
                Ellipse(vh,deep,ex,eyeY,eyeWidth+.006f,eyeHeight+.007f,22,tilt);
                Ellipse(vh,UniformCatalog.ColorOf(0xF0ECE6),ex,eyeY,eyeWidth,eyeHeight,22,tilt);
                Ellipse(vh,iris,ex+.003f,eyeY,.0165f,eyeHeight*.92f,18);
                Ellipse(vh,UniformCatalog.ColorOf(0x151519),ex+.003f,eyeY,.008f,.008f,14);
                Ellipse(vh,Color.white,ex-.002f,eyeY+.005f,.0037f,.0037f,10);
                Line(vh,outline,P(ex-eyeWidth,eyeY+.003f),P(ex,eyeY+eyeHeight),.0045f);
                Line(vh,outline,P(ex,eyeY+eyeHeight),P(ex+eyeWidth,eyeY+.003f),.0045f);
                float arch=f.Brows==3 ? .018f:f.Brows==1 ? .008f:.012f;
                float by=.659f;
                Line(vh,brow,P(ex-.048f,by-side*.008f),P(ex,by+arch),browWeight);
                Line(vh,brow,P(ex,by+arch),P(ex+.048f,by+side*.008f),browWeight*.85f);
            }
            // Nose bridge, nostrils and tip.
            float noseW=f.Nose==1 ? .040f:f.Nose==2 ? .021f:.030f;
            float noseY=f.Nose==3 ? .511f:.529f;
            Poly(vh,Color.Lerp(skin,shadow,.79f),P(.506f,.606f),P(.50f+noseW,noseY+.009f),P(.50f,noseY-.012f),P(.488f,noseY+.022f));
            Poly(vh,highlight,P(.487f,.602f),P(.500f,.602f),P(.491f,noseY+.014f),P(.48f,noseY+.008f));
            Ellipse(vh,Color.Lerp(skin,highlight,.55f),.5f,noseY+.003f,noseW*.78f,.017f,20);
            Ellipse(vh,deep,.5f-noseW*.70f,noseY-.006f,.008f,.0045f,14);
            Ellipse(vh,deep,.5f+noseW*.70f,noseY-.006f,.008f,.0045f,14);

            // Mature age and facial hair are visual variations only.
            if(_age>=22 && f.Beard>0)
            {
                Color beard=Color.Lerp(skin,hair,f.Beard==1 ? .27f:.73f);
                if(f.Beard==1||f.Beard==4)
                {
                    for(int i=0;i<21;i++)
                    {
                        float x=.5f-jaw+i*(2*jaw/20f),n=Mathf.Abs(x-.5f)/jaw;
                        float y=chin+.033f+n*.083f;
                        Ellipse(vh,beard,x,y,.007f,.008f,8);
                    }
                }
                if(f.Beard>=3)
                {
                    Fan(vh,beard,P(.50f,chin+.06f),P(.5f-jaw,.46f),P(.5f-jaw*.78f,chin+.05f),P(.5f,chin+.005f),
                        P(.5f+jaw*.78f,chin+.05f),P(.5f+jaw,.46f),P(.58f,.443f),P(.5f,.422f),P(.42f,.443f));
                }
                if(f.Beard==2||f.Beard>=3)
                {
                    Line(vh,beard,P(.452f,.477f),P(.496f,.493f),.012f);
                    Line(vh,beard,P(.504f,.493f),P(.548f,.477f),.012f);
                }
            }
            float mouthW=f.Mouth==1 ? .064f:f.Mouth==2 ? .039f:.050f, mouthY=.456f;
            float smile=f.Mouth==3 ? .010f:f.Mouth==0 ? .003f:-.003f;
            Color lip=Color.Lerp(skin,UniformCatalog.ColorOf(0x7B3D38),.39f);
            Poly(vh,lip,P(.5f-mouthW,mouthY+smile),P(.48f,mouthY+.008f),P(.50f,mouthY+.004f),P(.52f,mouthY+.008f),P(.5f+mouthW,mouthY+smile),P(.52f,mouthY-.012f),P(.48f,mouthY-.012f));
            Line(vh,deep,P(.5f-mouthW,mouthY+smile),P(.50f,mouthY-.001f),.0038f);
            Line(vh,deep,P(.50f,mouthY-.001f),P(.5f+mouthW,mouthY+smile),.0038f);
            Ellipse(vh,Light(lip,.35f),.50f,mouthY-.010f,mouthW*.50f,.004f,16);
            float age=AppearanceRules.AgeLines(_age);
            if(age>0)
            {
                Color crease=Color.Lerp(skin,deep,age*.43f);
                foreach(int side in new[]{-1,1})
                {
                    Line(vh,crease,P(.5f+side*(eyeSpace+.031f),.583f),P(.5f+side*(eyeSpace+.058f),.576f),.0035f);
                    Line(vh,crease,P(.5f+side*.058f,noseY-.025f),P(.5f+side*.075f,.463f),.0035f);
                }
                if(age>.4f && f.Hair!=8)
                    Line(vh,crease,P(.45f,.718f),P(.55f,.718f),.003f);
            }
        }
    }
}
