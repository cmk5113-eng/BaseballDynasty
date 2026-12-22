using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // Generated original artwork. Rectangles are measured in source PNG pixels, top-down,
    // not guessed equal-cell crops. Each part is padded for bilinear filtering.
    // Existing player part IDs and saved event snapshots remain the authoritative identity.
    public static class PortraitImageParts
    {
        private const string Root = "PortraitParts/";
        private static Texture2D _heads, _hair, _features, _beards;
        private static Shader _shader;
        private static Material _tint;
        private static readonly Material[,] EyeMaterials = new Material[4,5];
        private static bool _checked;

        private static readonly RectInt[] Heads =
        {
            new RectInt(96,20,330,480), new RectInt(577,30,376,468),
            new RectInt(1096,20,349,480), new RectInt(107,523,308,494),
            new RectInt(577,527,370,488)
        };
        // Hair ID 4 is the existing shaved style and never draws a hair texture.
        private static readonly RectInt[] Hair =
        {
            new RectInt(30,68,365,292), new RectInt(444,72,362,298),
            new RectInt(855,32,377,335), new RectInt(41,498,344,262),
            new RectInt(0,0,0,0), new RectInt(437,465,375,298),
            new RectInt(853,471,384,291), new RectInt(21,881,378,298),
            new RectInt(438,885,380,309)
        };
        private static readonly RectInt[] Brows =
        {
            new RectInt(20,145,275,40), new RectInt(326,138,289,50),
            new RectInt(646,154,274,28), new RectInt(957,139,283,49)
        };
        // The eye sheet also illustrated eyebrows. Crop those out so the separate brow
        // selection remains visible. The eye shader feathers the cropped top edge.
        private static readonly RectInt[] Eyes =
        {
            new RectInt(16,454,280,65), new RectInt(331,451,281,72),
            new RectInt(645,454,279,68), new RectInt(962,458,273,62)
        };
        private static readonly RectInt[] Noses =
        {
            new RectInt(80,679,155,215), new RectInt(367,683,210,213),
            new RectInt(726,691,116,202), new RectInt(1028,651,141,262)
        };
        private static readonly RectInt[] Mouths =
        {
            new RectInt(35,1057,244,101), new RectInt(328,1050,286,112),
            new RectInt(671,1068,228,79), new RectInt(961,1060,276,99)
        };
        private static readonly RectInt[] Beards =
        {
            new RectInt(0,0,0,0), new RectInt(32,222,543,383),
            new RectInt(707,326,462,111), new RectInt(47,805,524,366),
            new RectInt(677,835,532,341)
        };
        // Pupil positions measured in source image coordinates, independent of portrait layout.
        private static readonly Vector4[] IrisPixels =
        {
            new Vector4(83,480,232,480), new Vector4(397,480,547,480),
            new Vector4(711,481,863,481), new Vector4(1022,483,1173,483)
        };
        private static readonly float[] IrisRadius = { 12f, 16f, 12.5f, 11.5f };

        public static bool AssetsAvailable
        {
            get
            {
                if(!_checked)
                {
                    _checked=true;
                    _heads=Resources.Load<Texture2D>(Root+"Heads");
                    _hair=Resources.Load<Texture2D>(Root+"Hair");
                    _features=Resources.Load<Texture2D>(Root+"Features");
                    _beards=Resources.Load<Texture2D>(Root+"Beards");
                    _shader=Resources.Load<Shader>(Root+"PortraitTint");
                }
                return _heads!=null && _hair!=null && _features!=null && _beards!=null && _shader!=null;
            }
        }

        public static bool Ready => AssetsAvailable && _shader.isSupported;

        private static bool Within(RectInt r,int width,int height) =>
            r.width>0 && r.height>0 && r.x>=0 && r.y>=0 && r.xMax<=width && r.yMax<=height;
        public static bool AtlasCoordinatesValid()
        {
            foreach(var r in Heads)if(!Within(r,1536,1024))return false;
            for(int i=0;i<Hair.Length;i++)if(i!=4&&!Within(Hair[i],1254,1254))return false;
            foreach(var list in new[]{Brows,Eyes,Noses,Mouths})
                foreach(var r in list)if(!Within(r,1254,1254))return false;
            for(int i=1;i<Beards.Length;i++)if(!Within(Beards[i],1247,1261))return false;
            return true;
        }

        private static Material CreateMaterial()
        {
            return new Material(_shader) { hideFlags=HideFlags.HideAndDontSave };
        }
        private static Material Tint
        {
            get { if(_tint==null)_tint=CreateMaterial();return _tint; }
        }

        // Use source dimensions, rather than imported texture size: Unity may compress/scale a texture.
        private static Rect Uv(RectInt pixels,int width,int height) => new Rect(
            pixels.x/(float)width, 1f-(pixels.y+pixels.height)/(float)height,
            pixels.width/(float)width,pixels.height/(float)height);

        private static Material EyeMaterial(int variant,int irisColor)
        {
            var material=EyeMaterials[variant,irisColor];
            if(material!=null)return material;
            material=CreateMaterial();
            material.SetFloat("_EyeMode",1f);
            var crop=Uv(Eyes[variant],1254,1254);
            material.SetVector("_CropRect",new Vector4(crop.x,crop.y,crop.width,crop.height));
            var points=IrisPixels[variant];
            material.SetVector("_IrisCenters",new Vector4(points.x/1254f,1f-points.y/1254f,points.z/1254f,1f-points.w/1254f));
            float radius=IrisRadius[variant]/1254f;
            material.SetVector("_IrisRadii",new Vector4(radius,radius*.90f,0,0));
            material.SetColor("_IrisTint",UniformCatalog.ColorOf(AppearanceRules.EyeColors[irisColor]));
            return EyeMaterials[variant,irisColor]=material;
        }

        private static RawImage Layer(Transform parent,string name,Texture2D texture,RectInt source,int sourceWidth,int sourceHeight,
            float centerX,float centerY,float width,float height,Color tint,Material material=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            go.transform.SetParent(parent,false);
            var rt=go.GetComponent<RectTransform>();
            rt.anchorMin=new Vector2(centerX-width*.5f,centerY-height*.5f);
            rt.anchorMax=new Vector2(centerX+width*.5f,centerY+height*.5f);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            var raw=go.GetComponent<RawImage>();
            raw.texture=texture;
            raw.uvRect=Uv(source,sourceWidth,sourceHeight);
            raw.color=tint;
            raw.material=material??Tint;
            raw.raycastTarget=false;
            return raw;
        }

        // Images are shared and loaded only on first portrait. No generated Texture2D per athlete,
        // changes to the simulation stream, file writes, or new save fields.
        public static bool TryDraw(Transform parent,PlayerAppearance f,int age,UniformDesign kit)
        {
            if(parent==null||f==null||!f.IsValid()||!Ready)return false;
            Color skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[f.Skin]);
            Color hair=AppearanceRules.HairAtAge(f,age);
            Color hairTint=Color.Lerp(hair,new Color(.28f,.24f,.20f),.12f);

            var head=Heads[f.Face];
            float headHeight=.68f;
            float headWidth=headHeight*head.width/head.height;
            Layer(parent,"Head",_heads,head,1536,1024,.5f,.56f,headWidth,headHeight,skin);

            float faceScale=Mathf.Clamp(headWidth/.4675f,.88f,1.13f);
            float yShift=f.Face==3 ? -.010f : f.Face==1 ? .008f : 0f;
            if(age>=22&&f.Beard>0)
            {
                var beard=Beards[f.Beard];
                bool moustache=f.Beard==2;
                float width=moustache ? .185f*faceScale:headWidth*(f.Beard==1 ? .80f:.86f);
                float height=moustache ? .038f:width*beard.height/beard.width;
                height=Mathf.Clamp(height,.032f,.265f);
                Color beardColor=hairTint;
                if(f.Beard==1)beardColor.a=.64f;
                Layer(parent,"Beard",_beards,beard,1247,1261,.5f,moustache ? .477f:.305f+height*.5f+yShift,
                    width,height,beardColor);
            }

            var brows=Brows[f.Brows];
            float bw=.282f*faceScale;
            Layer(parent,"Brows",_features,brows,1254,1254,.5f,.666f+yShift,bw,bw*brows.height/brows.width,hairTint);

            var eyes=Eyes[f.Eyes];
            float ew=.279f*faceScale;
            Color eyeSurround=Color.Lerp(skin,Color.white,.10f);
            Layer(parent,"Eyes",_features,eyes,1254,1254,.5f,.612f+yShift,ew,ew*eyes.height/eyes.width,
                eyeSurround,EyeMaterial(f.Eyes,f.EyeColor));

            var nose=Noses[f.Nose];
            float nh=f.Nose==3 ? .162f:.151f;
            float nw=nh*nose.width/nose.height;
            Layer(parent,"Nose",_features,nose,1254,1254,.5f,.529f+yShift,nw,nh,skin);

            var mouth=Mouths[f.Mouth];
            float mw=(f.Mouth==1 ? .175f:f.Mouth==2 ? .145f:.163f)*faceScale;
            Color lip=Color.Lerp(skin,UniformCatalog.ColorOf(0xA35D51),.26f);
            Layer(parent,"Mouth",_features,mouth,1254,1254,.5f,.421f+yShift,mw,Mathf.Clamp(mw*mouth.height/mouth.width*.75f,.032f,.052f),lip);

            if(f.Hair!=4)
            {
                var h=Hair[f.Hair];
                float hw=headWidth*(f.Hair==7?1.06f:f.Hair==3 ? .96f:1.00f);
                float hh=hw*h.height/h.width;
                float hairTop=f.Hair==3 ? .916f:f.Hair==2||f.Hair==7 ? .973f:.946f;
                Layer(parent,"Hair",_hair,h,1254,1254,.5f,hairTop-hh*.5f,hw,hh,hairTint);
            }

            var details=new GameObject("PortraitDetails",typeof(RectTransform),typeof(CanvasRenderer),typeof(PortraitImageDetailsGraphic));
            details.transform.SetParent(parent,false);
            var dr=details.GetComponent<RectTransform>();dr.anchorMin=Vector2.zero;dr.anchorMax=Vector2.one;
            dr.offsetMin=dr.offsetMax=Vector2.zero;
            details.GetComponent<PortraitImageDetailsGraphic>().Configure(f,age,kit,faceScale,yShift);
            return true;
        }
    }
}
