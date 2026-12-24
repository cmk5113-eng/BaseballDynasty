using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace BaseballDynasty
{
    public sealed class BoZoPortraitService : MonoBehaviour
    {
        private static BoZoPortraitService instance;
        private readonly Queue<Job> queue = new Queue<Job>();
        private readonly Queue<Job> preload = new Queue<Job>();
        private readonly HashSet<string> scheduled = new HashSet<string>();
        private readonly Dictionary<string,Texture2D> cache = new Dictionary<string,Texture2D>();
        private readonly Queue<string> order = new Queue<string>();
        private bool busy;
        private static bool missingReported;
        private GameObject prefab;
        private sealed class Job { public RawImage Target; public PlayerAppearance Face; public int Age; public UniformDesign Kit; public string Key; }

        private static bool EnsureService()
        {
            if(instance==null)
            {
                var source=Resources.Load<GameObject>("BaseballDynastyBoZoRig");
                if(source==null) { if(!missingReported){missingReported=true;Debug.LogWarning("BoZo portrait: Resources/BaseballDynastyBoZoRig missing.");} return false; }
                var go=new GameObject("BoZoPortraitService");
                DontDestroyOnLoad(go);
                instance=go.AddComponent<BoZoPortraitService>(); instance.prefab=source;
            }
            return true;
        }
        public static void Preload(PlayerAppearance face,int age,UniformDesign kit)
        {
            if(face==null || !face.IsValid() || !EnsureService())return;
            var key=PresetKey(face,age,kit);
            if(instance.cache.ContainsKey(key)||File.Exists(CachePath(key))||!instance.scheduled.Add(key))return;
            instance.preload.Enqueue(new Job{Face=face.Copy(),Age=age,Kit=kit?.Copy(),Key=key});
        }
        public static void Request(Transform parent, PlayerAppearance face, int age, UniformDesign kit)
        {
            if(face==null || !face.IsValid() || !EnsureService())return;
            var overlay=new GameObject("3D Portrait",typeof(RectTransform),typeof(RawImage));
            overlay.transform.SetParent(parent,false);
            var rect=(RectTransform)overlay.transform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=overlay.GetComponent<RawImage>();image.raycastTarget=false;image.enabled=false;
            ShowStatus(overlay.transform,"3D: queued");
            string key=PresetKey(face,age,kit);
            if(instance.TryCached(key,out var tex)){image.texture=tex;image.enabled=true;ClearStatus(image.transform);return;}
            instance.queue.Enqueue(new Job{Target=image,Face=face.Copy(),Age=age,Kit=kit?.Copy(),Key=key});
        }
        private static string PresetKey(PlayerAppearance face,int age,UniformDesign kit)
        {
            var file=Path.Combine(Application.persistentDataPath,"BoZo_StylizedModularCharacters","CustomCharacters","BaseballPlayerTest.json");
            var raw=face.PartsKey+"|"+JsonUtility.ToJson(face)+"|"+age+"|"+(kit==null?"none":kit.FabricRgb+"|"+kit.TrimRgb+"|"+kit.Pattern)+"|"+(File.Exists(file)?File.GetLastWriteTimeUtc(file).Ticks.ToString():"default");
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return "individual-v4-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(raw))).Replace("-","");
        }
        private static string CachePath(string key) => Path.Combine(Application.persistentDataPath,"BoZoPortraitCache",key+".png");
        private bool TryCached(string key,out Texture2D tex)
        {
            if(cache.TryGetValue(key,out tex) && tex!=null)return true;
            tex=null;
            try
            {
                var path=CachePath(key);
                if(!File.Exists(path))return false;
                tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(path))){Destroy(tex);tex=null;return false;}
                cache[key]=tex;order.Enqueue(key);return true;
            }
            catch(Exception e){if(tex!=null)Destroy(tex);tex=null;Debug.LogWarning("Portrait cache read: "+e.Message);return false;}
        }
        private static void ClearStatus(Transform parent)
        {
            var child=parent.Find("BoZo diagnostic");if(child!=null)Destroy(child.gameObject);
        }
        private static void ShowStatus(Transform parent,string message)
        {
            var child=parent.Find("BoZo diagnostic");
            Text label;
            if(child==null)
            {
                var go=new GameObject("BoZo diagnostic",typeof(RectTransform),typeof(Text));
                go.transform.SetParent(parent,false);
                var rect=(RectTransform)go.transform;
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                label=go.GetComponent<Text>();
                label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize=14;label.color=Color.yellow;label.alignment=TextAnchor.LowerCenter;
                label.raycastTarget=false;
            }
            else label=child.GetComponent<Text>();
            label.text=message;
        }
        private async void Update()
        {
            if(busy || (queue.Count==0 && preload.Count==0)) return;
            bool warming=queue.Count==0;
            var job=warming?preload.Dequeue():queue.Dequeue();
            if(warming){scheduled.Remove(job.Key);if(File.Exists(CachePath(job.Key)))return;}
            else if(job.Target==null)return;
            if(TryCached(job.Key,out var cached)){if(job.Target!=null){job.Target.texture=cached;job.Target.enabled=true;ClearStatus(job.Target.transform);}return;}
            busy=true;
            if(job.Target!=null)ShowStatus(job.Target.transform,"3D: creating model");
            GameObject model=null, cameraObject=null, lightObject=null;
            RenderTexture rt=null;Texture2D result=null;
            try
            {
                model=Instantiate(prefab,new Vector3(0,0,0),Quaternion.identity);
                MonoBehaviour rig=null;
                foreach(var component in model.GetComponentsInChildren<MonoBehaviour>(true))
                    if(component!=null && component.GetType().FullName=="Bozo.ModularCharacters.OutfitSystem"){rig=component;break;}
                if(rig==null)throw new InvalidOperationException("Portrait rig missing OutfitSystem");
                await Task.Yield();
                if(job.Target!=null)ShowStatus(job.Target.transform,"3D: loading character");
                var type=rig.GetType();
                var api=type.Assembly.GetType("Bozo.ModularCharacters.BMAC_SaveSystem");
                var dataType=type.Assembly.GetType("Bozo.ModularCharacters.CharacterData");
                object data=null;
                var saved=type.GetField("characterData").GetValue(rig);
                data=api.GetMethod("GetDataFromID").Invoke(null,new object[]{"BaseballPlayerTest"});
                if(data==null && saved!=null) data=saved.GetType().GetMethod("GetCharacterData",Type.EmptyTypes).Invoke(saved,null);
                if(data==null)
                {
                    foreach(var asset in Resources.LoadAll("",type.GetField("characterData").FieldType))
                    {
                        var candidate=asset.GetType().GetMethod("GetCharacterData",Type.EmptyTypes).Invoke(asset,null);
                        if(candidate!=null){data=candidate;break;}
                    }
                }
                if(data==null) throw new InvalidOperationException("No character preset: save BaseballPlayerTest in BoZo creator");
                for(int frame=0;(bool)type.GetField("isloading").GetValue(rig);frame++)
                {
                    if(frame>=600)throw new TimeoutException("BoZo loading timeout");
                    await Task.Yield();
                }
                var size=type.GetProperty("textureSize");
                if(size!=null)size.SetValue(rig,Enum.ToObject(size.PropertyType,512));
                data=JsonUtility.FromJson(JsonUtility.ToJson(data),dataType);
                var shapes=BoZoPlayerAppearance.Shapes(job.Face);
                foreach(var prefix in new[]{"face","body"})
                {
                    var ids=(List<string>)dataType.GetField(prefix+"IDs").GetValue(data);
                    var values=(List<float>)dataType.GetField(prefix+"Shapes").GetValue(data);
                    for(int i=0;i<Math.Min(ids.Count,values.Count);i++)
                        if(shapes.TryGetValue(ids[i],out var value))values[i]=Mathf.Clamp(value,0,100);
                }
                var parts=(System.Collections.IList)dataType.GetField("outfitDatas").GetValue(data);
                var skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[job.Face.Skin]);
                var hair=AppearanceRules.HairAtAge(job.Face,job.Age);
                var eyes=UniformCatalog.ColorOf(AppearanceRules.EyeColors[job.Face.EyeColor]);
                for(int i=parts.Count-1;i>=0;i--)
                {
                    var part=parts[i];var field=part.GetType().GetField("outfit");
                    var id=(string)field.GetValue(part);
                    if(string.IsNullOrEmpty(id))continue;
                    var group=id.Split('/')[0];
                    if(group=="Hat" || group=="Gloves" || group=="Prop" || group=="Props"){parts.RemoveAt(i);continue;}
                    if(group=="LowerFace" && job.Face.Beard==0){parts.RemoveAt(i);continue;}
                    string replacement=group=="Top"?(job.Kit?.Pattern==UniformPattern.Pinstripe?"Top/Top_BaseBallUniformStriped":"Top/Top_BaseBallUniform"):group=="Bottom"?"Bottom/Bottom_BaseBallPants":null;
                    if(group=="HairFront" || group=="HairBack" || group=="LowerFace")
                    {
                        var options=Resources.LoadAll<GameObject>(group);
                        Array.Sort(options,(a,b)=>string.CompareOrdinal(a.name,b.name));
                        if(options.Length>0)replacement=group+"/"+options[(group=="LowerFace"?Math.Max(0,job.Face.Beard-1):job.Face.Hair)%options.Length].name;
                    }
                    var colors=(List<Color>)part.GetType().GetField("colors").GetValue(part);
                    Color? tint=null;
                    switch(group)
                    {
                        case "Head":case "Body":case "HeadType":case "BodyType":tint=skin;break;
                        case "HairFront":case "HairBack":case "LowerFace":case "EyeBrows":tint=hair;break;
                        case "Eyes":tint=eyes;break;
                        case "Top":if(job.Kit!=null)tint=UniformCatalog.ColorOf(job.Kit.FabricRgb);break;
                    }
                    if(tint.HasValue && colors!=null && colors.Count>0){var c=tint.Value;c.a=colors[0].a;colors[0]=c;}
                    parts[i]=part;
                    if(replacement!=null && Resources.Load<GameObject>(replacement)!=null){field.SetValue(part,replacement);parts[i]=part;}
                }
                await (Task)type.GetMethod("LoadCharacter",new[]{dataType}).Invoke(rig,new[]{data});
                var outfits=(System.Collections.IList)dataType.GetField("outfitDatas").GetValue(data);
                if(outfits==null || outfits.Count==0)throw new InvalidOperationException("Character preset has no outfits");
                await Task.Yield();
                if(!warming && job.Target==null)return;
                var renderers=Array.FindAll(model.GetComponentsInChildren<SkinnedMeshRenderer>(), x=>x.enabled && x.sharedMesh!=null);
                foreach(var renderer in renderers) { renderer.updateWhenOffscreen=true; renderer.forceRenderingOff=false; }
                if(job.Target!=null)ShowStatus(job.Target.transform,"3D: renderers "+renderers.Length);
                if(renderers.Length==0)throw new InvalidOperationException("Empty portrait rig");
                var bounds=renderers[0].bounds;
                foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                foreach(var tr in model.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=0;
                float height=Mathf.Max(.1f,bounds.size.y);
                Vector3 focus=bounds.center+Vector3.up*height*.34f;
                cameraObject=new GameObject("PortraitCamera");var cam=cameraObject.AddComponent<Camera>();
                cam.enabled=false;cam.useOcclusionCulling=false;cam.orthographic=true;cam.orthographicSize=height*.20f;
                cam.transform.position=focus+model.transform.forward*height*2;cam.transform.LookAt(focus);
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.12f,.18f,.25f,1);
                cam.cullingMask=~0;cam.nearClipPlane=.01f;cam.farClipPlane=height*5;
                lightObject=new GameObject("PortraitLight");var light=lightObject.AddComponent<Light>();
                light.type=LightType.Directional;light.intensity=1.5f;light.cullingMask=~0;
                light.transform.rotation=Quaternion.Euler(30,160,0);
                rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32);rt.Create();cam.targetTexture=rt;
                await Task.Yield();
                var previous=RenderTexture.active;
                try {
                    if(GraphicsSettings.currentRenderPipeline!=null)
                    {
                        var request=new RenderPipeline.StandardRequest { destination=rt };
                        if(!RenderPipeline.SupportsRenderRequest(cam,request)) throw new InvalidOperationException("SRP render request unsupported");
                        RenderPipeline.SubmitRenderRequest(cam,request);
                    }
                    else cam.Render();
                    RenderTexture.active=rt;result=new Texture2D(512,512,TextureFormat.RGBA32,false);
                    result.ReadPixels(new Rect(0,0,512,512),0,0);result.Apply();
                    var pixels=result.GetPixels32(); int different=0; var bg=pixels[0]; foreach(var pixel in pixels) if(Math.Abs(pixel.r-bg.r)+Math.Abs(pixel.g-bg.g)+Math.Abs(pixel.b-bg.b)>24) different++;
                    if(different<100) throw new InvalidOperationException("invisible: "+renderers[0].name+" / "+(renderers[0].sharedMaterial==null?"no material":renderers[0].sharedMaterial.name));}
                finally {RenderTexture.active=previous;cam.targetTexture=null;}
                if(job.Target!=null){job.Target.texture=result;job.Target.enabled=true;ClearStatus(job.Target.transform);}
                try {var path=CachePath(job.Key);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,result.EncodeToPNG());}
                catch(Exception e){Debug.LogWarning("Portrait cache write: "+e.Message);}
                cache[job.Key]=result;order.Enqueue(job.Key);result=null;
                // Keep textures still referenced by visible UI alive; evict only unused ones.
                if(order.Count>64){var key=order.Dequeue();var old=cache[key];cache.Remove(key);
                    bool used=false;foreach(var image in FindObjectsByType<RawImage>(FindObjectsSortMode.None))if(image.texture==old){used=true;break;}
                    if(!used)Destroy(old);}
            }
            catch(Exception e){if(job.Target!=null)ShowStatus(job.Target.transform,"3D: "+e.GetBaseException().Message);Debug.LogException(e); Debug.LogWarning("3D portrait fallback: "+e.GetBaseException().Message);}
            finally {if(result!=null)Destroy(result);if(rt!=null){rt.Release();Destroy(rt);}if(model!=null)Destroy(model);
                if(cameraObject!=null)Destroy(cameraObject);if(lightObject!=null)Destroy(lightObject);busy=false;}
        }
    }
}
