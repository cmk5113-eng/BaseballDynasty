using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BaseballDynasty
{
    // Authoring only: this window never changes player IDs, saves, or the live portrait renderer.
    public sealed class BoZo2DPartsExporter : EditorWindow
    {
        private const int ExportLayer = 31;
        private const int PortraitAge = 26;
        private static readonly Vector3 Origin = new Vector3(1000, 1000, 1000);
        private static bool running;
        private static bool cancel;
        private int resolution = 512;
        private bool fullPreviews;
        private string status = "";
        private string outputFolder = "";
        private int progressDone, progressTotal;

        private void OnDisable() { if (running) cancel=true; }

        [MenuItem("BaseballDynasty/BoZo 2D Parts Exporter")]
        private static void Open() => GetWindow<BoZo2DPartsExporter>("BoZo 2D 파츠 추출");

        private void OnGUI()
        {
            EditorGUILayout.LabelField("3D 외형 ID → 2D PNG", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("현재 선수 외형 ID를 유지합니다. 얼굴형 0~4별 기준 이미지, 파츠별 PNG와 교체 마스크, ID 매핑 JSON을 저장합니다. 기존 게임 화면 및 세이브는 수정하지 않습니다.", MessageType.Info);
            var prefab = Resources.Load<GameObject>("BaseballDynastyBoZoRig");
            EditorGUILayout.ObjectField("BoZo Rig", prefab, typeof(GameObject), false);
            if (prefab == null)
                EditorGUILayout.HelpBox("BoZo 에셋을 설치하고 BaseballDynasty > Setup BoZo Portrait Rig를 실행하세요.", MessageType.Warning);
            if (!EditorApplication.isPlaying)
                EditorGUILayout.HelpBox("BoZo의 비동기 모델 조립을 사용하므로 Unity Play Mode에서 추출합니다. 추출 중에는 게임 진행을 멈추세요. 가능하면 빈 테스트 씬에서 실행하세요.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(running))
            {
                resolution = EditorGUILayout.IntPopup("해상도", resolution, new[] {"512 × 512", "1024 × 1024"}, new[] {512, 1024});
                fullPreviews = EditorGUILayout.ToggleLeft("파츠별 전체 렌더링 검수 이미지도 저장", fullPreviews);
                using (new EditorGUI.DisabledScope(prefab == null || !EditorApplication.isPlaying))
                {
                    if (GUILayout.Button("전체 추출 (3D ID → 2D PNG)", GUILayout.Height(36)))
                    {
                        string folder = EditorUtility.SaveFolderPanel("2D 파츠 내보내기", Application.persistentDataPath, "");
                        if (!string.IsNullOrEmpty(folder)) Run(prefab, folder, resolution, fullPreviews);
                    }
                }
            }
            using (new EditorGUI.DisabledScope(!running))
                if (GUILayout.Button("추출 중단")) cancel = true;
            if (running && progressTotal>0)
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(false,20),(float)progressDone/progressTotal,$"{progressDone} / {progressTotal}");
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
            if (!string.IsNullOrEmpty(outputFolder) && Directory.Exists(outputFolder))
                if (GUILayout.Button("추출 폴더 열기")) EditorUtility.RevealInFinder(outputFolder);
        }

        [Serializable]
        private sealed class Manifest
        {
            public int version = 1, size, age = PortraitAge;
            public bool completed;
            public string error, sourcePreset, colorSpace;
            public string mode = "replace pixels wherever mask is white; not alpha-over";
            public string origin = "full canvas, bottom-left coordinates";
            public string note = "Face bases omit hair and beard. Each entry changes one ID on its named reference; overlapping patches and color/build combinations must be calibrated before runtime use. IDs are zero-based and follow the current game.";
            public string referenceAppearance = "Skin=2 HairColor=0 EyeColor=0 Hair=0 Brows=0 Eyes=0 Nose=0 Mouth=0 Beard=0 Build=1 Seed=0";
            public int[] skinColors, hairColors, eyeColors;
            public float orthographicSize;
            public Vector3 cameraPosition, cameraEuler;
            public List<Entry> entries = new List<Entry>();
            public List<string> warnings = new List<string>();
        }

        [Serializable]
        private sealed class Entry
        {
            public int faceId, partId;
            public string part, png, mask, reference, preview, status;
            public int x, y, width, height, changedPixels;
            public string[] outfitPaths;
            public string[] shapeNames;
            public float[] shapeValues;
        }

        private sealed class Variation
        {
            public string name;
            public int count;
            public Action<PlayerAppearance, int> set;
            public Variation(string n, int c, Action<PlayerAppearance, int> s) { name=n; count=c; set=s; }
        }

        private static readonly Variation[] Variations =
        {
            new Variation("Skin", AppearanceRules.SkinColors.Length, (p,i)=>p.Skin=i),
            new Variation("Build", 3, (p,i)=>p.Build=i),
            new Variation("Brows", 4, (p,i)=>p.Brows=i),
            new Variation("Eyes", 4, (p,i)=>p.Eyes=i),
            new Variation("EyeColor", AppearanceRules.EyeColors.Length, (p,i)=>p.EyeColor=i),
            new Variation("Nose", 4, (p,i)=>p.Nose=i),
            new Variation("Mouth", 4, (p,i)=>p.Mouth=i),
            new Variation("Hair", 9, (p,i)=>p.Hair=i),
            new Variation("Beard", 5, (p,i)=>p.Beard=i),
            new Variation("HairColor", AppearanceRules.HairColors.Length, (p,i)=>p.HairColor=i)
        };

        private async void Run(GameObject prefab, string parent, int size, bool previews)
        {
            if (running) return;
            running=true; cancel=false;
            var manifest = new Manifest {
                size=size, skinColors=AppearanceRules.SkinColors, hairColors=AppearanceRules.HairColors,
                eyeColors=AppearanceRules.EyeColors, colorSpace=QualitySettings.activeColorSpace.ToString()
            };
            string folder = Path.Combine(parent, "BoZo2D_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Capture capture = null;
            int total = 5 * (1 + Variations.Sum(v=>v.count)), done=0;
            progressTotal=total; progressDone=0;
            try
            {
                Directory.CreateDirectory(folder);
                outputFolder=folder;
                File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(manifest,true));
                capture=new Capture(prefab, size);
                for (int face=0; face<5; face++)
                {
                    CheckRunning();
                    var baseProfile = new PlayerAppearance{ Seed=0, Face=face, Skin=2, Build=1 };
                    string sub = "Face_" + face.ToString("D2");
                    Directory.CreateDirectory(Path.Combine(folder, sub));
                    status = $"얼굴형 {face} / 기준 이미지 ({done}/{total})"; Repaint();
                    var baseline = await capture.Render(baseProfile, false);
                    var baseEntry = new Entry {faceId=face, partId=face, part="Face", png=sub+"/Base.png",
                        status="base", width=size, height=size, outfitPaths=capture.Paths, shapeNames=capture.ShapeNames, shapeValues=capture.ShapeValues};
                    WritePng(folder, baseEntry.png, baseline, size);
                    manifest.entries.Add(baseEntry); progressDone=++done;
                    Color32[] hairReference = null;
                    string hairReferenceFile = sub+"/Hair_00_reference.png";
                    foreach (var variation in Variations)
                    {
                        for (int id=0; id<variation.count; id++)
                        {
                            CheckRunning();
                            status=$"{sub} / {variation.name} {id} ({done}/{total})"; Repaint();
                            var appearance=baseProfile.Copy(); variation.set(appearance,id);
                            bool includeHair=variation.name=="Hair" || variation.name=="HairColor";
                            var pixels=await capture.Render(appearance,includeHair);
                            string name=sub+"/"+variation.name+"_"+id.ToString("D2");
                            if (variation.name=="Hair" && id==0)
                            {
                                hairReference=pixels;
                                WritePng(folder,hairReferenceFile,pixels,size);
                            }
                            bool colorHair=variation.name=="HairColor";
                            var reference=colorHair?hairReference:baseline;
                            if (reference==null) throw new InvalidOperationException("Hair reference is missing.");
                            var entry=WritePatch(folder,name,reference,pixels,size);
                            entry.faceId=face; entry.partId=id; entry.part=variation.name;
                            entry.reference=colorHair?hairReferenceFile:baseEntry.png;
                            entry.outfitPaths=capture.Paths; entry.shapeNames=capture.ShapeNames; entry.shapeValues=capture.ShapeValues;
                            if (previews)
                            {
                                entry.preview=name+"_preview.png";
                                WritePng(folder,entry.preview,pixels,size);
                            }
                            if (entry.changedPixels==0)
                            {
                                entry.status="same_as_reference";
                                // Default values, absent outfit groups, or aliases may legitimately look identical.
                            }
                            manifest.entries.Add(entry); progressDone=++done;
                            await Task.Yield();
                        }
                    }
                    // Write an intermediate manifest so a stopped export cannot be mistaken for a complete one.
                    CopyCaptureInfo(capture,manifest);
                    File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(manifest,true));
                }
                manifest.completed=true;
                status=$"전체 추출 완료 ({done}/{total})";
            }
            catch (OperationCanceledException) { manifest.error="Canceled or Play Mode ended"; status=$"추출 중단 ({done}/{total})"; }
            catch (Exception e) { manifest.error=e.GetBaseException().Message; status="추출 실패: "+manifest.error; Debug.LogException(e); }
            finally
            {
                try
                {
                    if (capture!=null) { CopyCaptureInfo(capture,manifest); capture.Dispose(); }
                    if (Directory.Exists(folder)) File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(manifest,true));
                }
                catch (Exception e) { status="결과 저장 실패: "+e.Message; Debug.LogException(e); }
                finally { running=false; if (this!=null) Repaint(); }
            }
        }

        private static void CopyCaptureInfo(Capture capture, Manifest d)
        {
            d.sourcePreset=capture.Preset;
            d.orthographicSize=capture.Size;
            d.cameraPosition=capture.Position;
            d.cameraEuler=capture.Euler;
            d.warnings=capture.Warnings.OrderBy(s=>s,StringComparer.Ordinal).ToList();
        }

        private static void CheckRunning()
        {
            if (cancel || !EditorApplication.isPlaying || !Application.isPlaying)
                throw new OperationCanceledException();
        }

        private static Entry WritePatch(string folder, string path, Color32[] reference, Color32[] pixels, int size)
        {
            var patch = new Color32[pixels.Length];
            var mask = new Color32[pixels.Length];
            int left=size, bottom=size, right=-1, top=-1, count=0;
            for (int i=0; i<pixels.Length; i++)
            {
                var a=reference[i]; var b=pixels[i];
                // Ignore at most 2 quantization levels of matte/readback noise per channel.
                if (Math.Abs(a.r-b.r)<=2 && Math.Abs(a.g-b.g)<=2 && Math.Abs(a.b-b.b)<=2 && Math.Abs(a.a-b.a)<=2) continue;
                patch[i]=b; mask[i]=new Color32(255,255,255,255);
                int x=i%size, y=i/size; left=Math.Min(left,x); bottom=Math.Min(bottom,y);
                right=Math.Max(right,x); top=Math.Max(top,y); count++;
            }
            var entry=new Entry {png=path+".png", mask=path+"_mask.png", status="patch", changedPixels=count,
                x=count==0?0:left, y=count==0?0:bottom, width=count==0?0:right-left+1, height=count==0?0:top-bottom+1};
            WritePng(folder,entry.png,patch,size);
            WritePng(folder,entry.mask,mask,size);
            return entry;
        }

        private static void WritePng(string folder, string path, Color32[] pixels, int size)
        {
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            try
            {
                texture.SetPixels32(pixels); texture.Apply(false,false);
                File.WriteAllBytes(Path.Combine(folder,path),texture.EncodeToPNG());
            }
            finally { Object.Destroy(texture); }
        }

        private sealed class Capture : IDisposable
        {
            private readonly GameObject prefab;
            private readonly int size;
            private GameObject cameraObject, lightObject;
            private Camera camera;
            private RenderTexture target;
            private Texture2D readback;
            private string baselineJson;
            private bool framed;
            public string Preset {get; private set;}
            public string[] Paths {get; private set;} = Array.Empty<string>();
            public string[] ShapeNames {get; private set;} = Array.Empty<string>();
            public float[] ShapeValues {get; private set;} = Array.Empty<float>();
            public HashSet<string> Warnings {get;} = new HashSet<string>();
            public float Size => camera==null?0:camera.orthographicSize;
            public Vector3 Position => camera==null?Vector3.zero:camera.transform.position-Origin;
            public Vector3 Euler => camera==null?Vector3.zero:camera.transform.eulerAngles;

            public Capture(GameObject source, int pixels)
            {
                prefab=source; size=pixels;
            }

            private void CreateCamera(Bounds bounds, Transform model)
            {
                float height=Mathf.Max(.1f,bounds.size.y);
                Vector3 focus=bounds.center+Vector3.up*height*.34f;
                cameraObject=new GameObject("BoZo2DExportCamera");
                camera=cameraObject.AddComponent<Camera>();
                camera.enabled=false; camera.useOcclusionCulling=false; camera.orthographic=true; camera.orthographicSize=height*.24f;
                camera.transform.position=focus+model.forward*height*2; camera.transform.LookAt(focus);
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.cullingMask=1<<ExportLayer; camera.nearClipPlane=.01f; camera.farClipPlane=height*5;
                camera.allowHDR=false; camera.allowMSAA=false; camera.aspect=1;
                lightObject=new GameObject("BoZo2DExportLight");
                var light=lightObject.AddComponent<Light>();
                light.type=LightType.Directional; light.intensity=1.5f; light.cullingMask=1<<ExportLayer;
                light.shadows=LightShadows.None; light.transform.rotation=Quaternion.Euler(30,160,0);
                target=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                target.Create(); camera.targetTexture=target;
                readback=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
                framed=true;
            }

            public async Task<Color32[]> Render(PlayerAppearance p, bool includeHair)
            {
                CheckRunning();
                if (!p.IsValid()) throw new ArgumentException("Invalid saved appearance ID.");
                GameObject model=null;
                try
                {
                    model=Object.Instantiate(prefab,Origin,Quaternion.identity);
                    model.name="BoZo2DExportModel";
                    SetLayers(model);
                    var rig=model.GetComponentsInChildren<MonoBehaviour>(true)
                        .FirstOrDefault(c=>c!=null && c.GetType().FullName=="Bozo.ModularCharacters.OutfitSystem");
                    if (rig==null) throw new InvalidOperationException("BoZo rig missing OutfitSystem");
                    await Task.Yield(); CheckRunning();
                    var type=rig.GetType();
                    var api=type.Assembly.GetType("Bozo.ModularCharacters.BMAC_SaveSystem");
                    var dataType=type.Assembly.GetType("Bozo.ModularCharacters.CharacterData");
                    if (api==null || dataType==null) throw new InvalidOperationException("BoZo CharacterData API missing");
                    for (int frame=0; (bool)type.GetField("isloading").GetValue(rig); frame++)
                    {
                        CheckRunning();
                        if (frame>=600) throw new TimeoutException("BoZo loading timeout");
                        await Task.Yield();
                    }
                    var textureSize=type.GetProperty("textureSize");
                    if (textureSize!=null) textureSize.SetValue(rig,Enum.ToObject(textureSize.PropertyType,512));
                    if (baselineJson==null)
                    {
                        var saved=type.GetField("characterData").GetValue(rig);
                        object source=api.GetMethod("GetDataFromID").Invoke(null,new object[]{"BaseballPlayerTest"});
                        Preset="BaseballPlayerTest";
                        if (source==null && saved!=null)
                        {
                            source=saved.GetType().GetMethod("GetCharacterData",Type.EmptyTypes).Invoke(saved,null);
                            Preset="Rig characterData";
                        }
                        if (source==null)
                        {
                            foreach (var asset in Resources.LoadAll("",type.GetField("characterData").FieldType))
                            {
                                source=asset.GetType().GetMethod("GetCharacterData",Type.EmptyTypes).Invoke(asset,null);
                                if (source!=null) { Preset=asset.name; break; }
                            }
                        }
                        if (source==null) throw new InvalidOperationException("No preset: save BaseballPlayerTest in BoZo creator.");
                        baselineJson=JsonUtility.ToJson(source);
                    }
                    var data=JsonUtility.FromJson(baselineJson,dataType);
                    Configure(data,p,includeHair);
                    await (Task)type.GetMethod("LoadCharacter",new[]{dataType}).Invoke(rig,new[]{data});
                    CheckRunning(); await Task.Yield(); CheckRunning();
                    // A rebind can reset blend shapes. Preserve the weights just installed by BoZo.
                    var skinned=model.GetComponentsInChildren<SkinnedMeshRenderer>();
                    var weights=skinned.Select(r=>r.sharedMesh==null?Array.Empty<float>():Enumerable.Range(0,r.sharedMesh.blendShapeCount).Select(r.GetBlendShapeWeight).ToArray()).ToArray();
                    foreach (var animator in model.GetComponentsInChildren<Animator>(true))
                    {
                        if (animator.isActiveAndEnabled && animator.runtimeAnimatorController!=null)
                        {
                            // Sample one deterministic initial frame, not the current game time.
                            animator.Rebind(); animator.Update(0);
                        }
                        animator.enabled=false;
                    }
                    foreach (var animation in model.GetComponentsInChildren<Animation>(true))
                    { animation.Stop(); animation.enabled=false; }
                    for(int r=0;r<skinned.Length;r++)
                        for(int i=0;i<weights[r].Length;i++) skinned[r].SetBlendShapeWeight(i,weights[r][i]);
                    model.transform.SetPositionAndRotation(Origin,Quaternion.identity);
                    SetLayers(model);
                    var renderers=model.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Where(r=>r.enabled && r.sharedMesh!=null).ToArray();
                    if (renderers.Length==0) throw new InvalidOperationException("Empty BoZo portrait rig");
                    foreach (var r in renderers) { r.updateWhenOffscreen=true; r.forceRenderingOff=false; }
                    if (!framed)
                    {
                        var bounds=renderers[0].bounds;
                        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                        CreateCamera(bounds,model.transform);
                    }
                    // Both mattes are rendered from the same pose and camera. This also works when
                    // the installed render pipeline does not preserve the camera's alpha channel.
                    await Task.Yield(); CheckRunning();
                    var black=Read(Color.black);
                    var white=Read(Color.white);
                    var result=RecoverAlpha(black,white);
                    if (result.Count(pixel=>pixel.a>8)<100)
                        throw new InvalidOperationException("Invisible BoZo model in capture");
                    return result;
                }
                finally
                {
                    if (model!=null) { model.SetActive(false); Object.Destroy(model); }
                }
            }

            private static void SetLayers(GameObject model)
            {
                foreach (var tr in model.GetComponentsInChildren<Transform>(true))
                    tr.gameObject.layer=ExportLayer;
            }

            // Follows BoZoPortraitService's saved-ID mapping, except for deliberately omitted hair
            // in the reference and the neutral jersey; record actual choices in the manifest.
            private void Configure(object data, PlayerAppearance p, bool includeHair)
            {
                var dt=data.GetType();
                var shapes=BoZoPlayerAppearance.Shapes(p);
                var applied=new HashSet<string>();
                foreach (string prefix in new[]{"face","body"})
                {
                    var ids=(List<string>)dt.GetField(prefix+"IDs").GetValue(data);
                    var values=(List<float>)dt.GetField(prefix+"Shapes").GetValue(data);
                    for (int i=0; i<Math.Min(ids.Count,values.Count); i++)
                        if (shapes.TryGetValue(ids[i],out float value))
                        { values[i]=Mathf.Clamp(value,0,100); applied.Add(ids[i]); }
                }
                ShapeNames=applied.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
                ShapeValues=ShapeNames.Select(s=>Mathf.Clamp(shapes[s],0,100)).ToArray();
                foreach (string key in shapes.Keys)
                    if (!applied.Contains(key)) Warnings.Add("Preset has no shape: "+key);
                var parts=(IList)dt.GetField("outfitDatas").GetValue(data);
                var groups=new HashSet<string>();
                var paths=new List<string>();
                var skin=UniformCatalog.ColorOf(AppearanceRules.SkinColors[p.Skin]);
                var hair=AppearanceRules.HairAtAge(p,PortraitAge);
                var eyes=UniformCatalog.ColorOf(AppearanceRules.EyeColors[p.EyeColor]);
                for (int i=parts.Count-1; i>=0; i--)
                {
                    var part=parts[i]; var field=part.GetType().GetField("outfit");
                    var id=(string)field.GetValue(part);
                    if (string.IsNullOrEmpty(id)) continue;
                    var group=id.Split('/')[0]; groups.Add(group);
                    bool hairGroup=group=="HairFront" || group=="HairBack";
                    if (group=="Hat" || group=="Gloves" || group=="Prop" || group=="Props" ||
                        (group=="LowerFace" && p.Beard==0) || (hairGroup && !includeHair))
                    { parts.RemoveAt(i); continue; }
                    string replacement=group=="Top"?"Top/Top_BaseBallUniform":group=="Bottom"?"Bottom/Bottom_BaseBallPants":null;
                    if (hairGroup || group=="LowerFace")
                    {
                        var options=Resources.LoadAll<GameObject>(group);
                        Array.Sort(options,(a,b)=>string.CompareOrdinal(a.name,b.name));
                        if (options.Length>0)
                            replacement=group+"/"+options[(group=="LowerFace"?Math.Max(0,p.Beard-1):p.Hair)%options.Length].name;
                        else Warnings.Add("No resource options for "+group+"; using preset.");
                    }
                    var colors=(List<Color>)part.GetType().GetField("colors").GetValue(part);
                    Color? tint=null;
                    switch (group)
                    {
                        case "Head": case "Body": case "HeadType": case "BodyType": tint=skin; break;
                        case "HairFront": case "HairBack": case "LowerFace": case "EyeBrows": tint=hair; break;
                        case "Eyes": tint=eyes; break;
                    }
                    if (tint.HasValue && colors!=null && colors.Count>0)
                    { var c=tint.Value; c.a=colors[0].a; colors[0]=c; }
                    if (replacement!=null && Resources.Load<GameObject>(replacement)!=null)
                    { field.SetValue(part,replacement); id=replacement; }
                    parts[i]=part; paths.Add(id);
                }
                foreach (var group in new[]{"HairFront","HairBack","LowerFace","Eyes","EyeBrows"})
                    if (!groups.Contains(group)) Warnings.Add("Preset has no group: "+group+"; matching game ID may not change pixels.");
                Paths=paths.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
            }

            private Color32[] Read(Color background)
            {
                camera.backgroundColor=background;
                var previous=RenderTexture.active;
                try
                {
                    if (GraphicsSettings.currentRenderPipeline!=null)
                    {
                        var request=new RenderPipeline.StandardRequest{ destination=target };
                        if (!RenderPipeline.SupportsRenderRequest(camera,request))
                            throw new InvalidOperationException("SRP render request unsupported");
                        RenderPipeline.SubmitRenderRequest(camera,request);
                    }
                    else camera.Render();
                    RenderTexture.active=target;
                    readback.ReadPixels(new Rect(0,0,size,size),0,0); readback.Apply(false,false);
                    return readback.GetPixels32();
                }
                finally { RenderTexture.active=previous; }
            }

            private Color32[] RecoverAlpha(Color32[] black, Color32[] white)
            {
                var result=new Color32[black.Length];
                bool clearBackground=false, linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
                for (int i=0;i<result.Length;i++)
                {
                    var b=black[i]; var w=white[i];
                    float difference=((w.r-b.r)+(w.g-b.g)+(w.b-b.b))/(3f*255f);
                    float alpha=Mathf.Clamp01(1-difference);
                    if (alpha<.01f) { clearBackground=true; continue; }
                    float r=Mathf.Clamp01(b.r/(255f*alpha)), g=Mathf.Clamp01(b.g/(255f*alpha)), bl=Mathf.Clamp01(b.b/(255f*alpha));
                    if (linear) { r=Mathf.LinearToGammaSpace(r); g=Mathf.LinearToGammaSpace(g); bl=Mathf.LinearToGammaSpace(bl); }
                    result[i]=new Color32((byte)Mathf.RoundToInt(r*255),(byte)Mathf.RoundToInt(g*255),(byte)Mathf.RoundToInt(bl*255),(byte)Mathf.RoundToInt(alpha*255));
                }
                if (!clearBackground) throw new InvalidOperationException("Capture has no clear background; check render pipeline and rig.");
                return result;
            }

            public void Dispose()
            {
                if (camera!=null) camera.targetTexture=null;
                if (target!=null) { target.Release(); Object.Destroy(target); }
                if (readback!=null) Object.Destroy(readback);
                if (cameraObject!=null) Object.Destroy(cameraObject);
                if (lightObject!=null) Object.Destroy(lightObject);
            }
        }
    }
}
