using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

namespace BaseballDynasty
{
    // Uses existing saved appearance IDs; never consumes simulation RNG.
    public static class BoZoPlayerAppearance
    {
        public static Dictionary<string,float> Shapes(PlayerAppearance p)
        {
            if (p == null || !p.IsValid()) throw new ArgumentException("Invalid appearance");
            return new Dictionary<string,float> {
                {"Squareness", 15 + p.Face * 18}, {"Sharpness", 20 + p.Face * 14},
                {"NoseWidth", 15 + p.Nose * 22}, {"MouthWide", 20 + p.Mouth * 20},
                {"MouthThin", 75 - p.Mouth * 20}, {"EyeLidHeight", 20 + p.Eyes * 20},
                {"EyesSquare", 15 + p.Eyes * 22}, {"RaiseBrows", 15 + p.Brows * 20},
                {"Muscle", 35 + p.Build * 25}, {"Weight", 10 + p.Build * 20},
                {"NeckThickness", 25 + p.Build * 25}, {"EarsElf", 0}
            };
        }

        public static async Task Apply(MonoBehaviour rig, PlayerAppearance p, int age,
            string[] frontHair, string[] backHair, string[] beard,
            bool striped = false, Color? jersey = null)
        {
            if (rig == null) throw new ArgumentNullException(nameof(rig));
            var shapes = Shapes(p);
            var api = rig.GetType().Assembly.GetType("Bozo.ModularCharacters.BMAC_SaveSystem");
            if (api == null) throw new InvalidOperationException("BoZo OutfitSystem required.");
            var loading = rig.GetType().GetField("isloading");
            for(int frame=0; loading!=null && (bool)loading.GetValue(rig);frame++)
            {
                if(frame>=600) throw new TimeoutException("BoZo initial load timed out");
                await Task.Yield();
            }
            var source = api.GetMethod("GetCharacterData").Invoke(null,new object[]{rig});
            var data = JsonUtility.FromJson(JsonUtility.ToJson(source),source.GetType());
            var t = data.GetType();
            foreach (string prefix in new[]{"face","body"})
            {
                var ids = (List<string>)t.GetField(prefix+"IDs").GetValue(data);
                var values = (List<float>)t.GetField(prefix+"Shapes").GetValue(data);
                for(int i=0;i<Math.Min(ids.Count,values.Count);i++)
                    if(shapes.TryGetValue(ids[i],out float value)) values[i]=Mathf.Clamp(value,0,100);
            }
            var outfits = (System.Collections.IList)t.GetField("outfitDatas").GetValue(data);
            Color skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[p.Skin]);
            Color hair=AppearanceRules.HairAtAge(p,age);
            Color eyes=UniformCatalog.ColorOf(AppearanceRules.EyeColors[p.EyeColor]);
            for(int i=outfits.Count-1;i>=0;i--)
            {
                object item=outfits[i];
                var it=item.GetType();
                var field=it.GetField("outfit");
                string id=(string)field.GetValue(item);
                if(string.IsNullOrEmpty(id)) continue;
                string group=id.Split('/')[0];
                string replacement=null;
                if(group=="HairFront" && frontHair==null) frontHair=Paths("HairFront");
                if(group=="HairBack" && backHair==null) backHair=Paths("HairBack");
                if(group=="LowerFace" && beard==null) beard=Paths("LowerFace");
                Color? color=null;
                switch(group)
                {
                    case "Head": case "HeadType": case "Body": case "BodyType": color=skin; break;
                    case "EyeBrows": color=hair; break;
                    case "Eyes": color=eyes; break;
                    case "HairFront": replacement=Pick(frontHair,p.Hair); color=hair; break;
                    case "HairBack": replacement=Pick(backHair,p.Hair); color=hair; break;
                    case "LowerFace":
                        if(p.Beard==0){outfits.RemoveAt(i);continue;}
                        replacement=Pick(beard,p.Beard-1); color=hair; break;
                    case "Top": replacement=striped?"Top/Top_BaseBallUniformStriped":"Top/Top_BaseBallUniform"; color=jersey; break;
                    case "Bottom": replacement="Bottom/Bottom_BaseBallPants"; break;
                    case "Hat": case "Gloves": case "Props": outfits.RemoveAt(i); continue;
                }
                if(!string.IsNullOrEmpty(replacement)) field.SetValue(item,replacement);
                var colors=(List<Color>)it.GetField("colors").GetValue(item);
                if(color.HasValue && colors!=null && colors.Count>0)
                {
                    var c=color.Value; c.a=colors[0].a; colors[0]=c;
                }
                outfits[i]=item;
            }
            await (Task)api.GetMethod("LoadCharacter",new[]{rig.GetType(),t,typeof(bool),typeof(bool),typeof(bool),typeof(List<string>)}).Invoke(null,new object[]{rig,data,false,false,true,null});
        }
        private static string[] Paths(string group)
        {
            var list=new List<string>();
            foreach(var obj in Resources.LoadAll<GameObject>(group)) list.Add(group+"/"+obj.name);
            list.Sort(StringComparer.Ordinal);
            return list.ToArray();
        }
        private static string Pick(string[] items,int index) =>
            items==null || items.Length==0 ? null : items[index%items.Length];
    }
}
