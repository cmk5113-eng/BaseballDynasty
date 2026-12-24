using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void DrawPlayerPortrait(Transform parent,PlayerAppearance face,int age,UniformDesign kit,int number,
            float left,float bottom,float right,float top)
        {
            var frame=new GameObject("PlayerPortraitFrame",typeof(RectTransform));
            frame.transform.SetParent(parent,false);
            var rt=RuntimeUI.Rect(frame);rt.anchorMin=new Vector2(left,bottom);rt.anchorMax=new Vector2(right,top);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            var art=new GameObject("PlayerPortrait",typeof(RectTransform),typeof(CanvasRenderer),typeof(PlayerPortraitGraphic),typeof(AspectRatioFitter));
            art.transform.SetParent(frame.transform,false);
            var fit=art.GetComponent<AspectRatioFitter>();fit.aspectRatio=1f;fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            bool imageParts=PortraitImageParts.TryDraw(art.transform,face,age,kit);
            art.GetComponent<PlayerPortraitGraphic>().Configure(face,age,kit,imageParts);
            BoZoPortraitService.Request(art.transform,face,age,kit);
            if(kit!=null && kit.IsValid())
            {
                var ink=UniformCatalog.Ink(kit.FabricRgb,kit.TrimRgb);
                void Mark(string value,int size,float x0,float y0,float x1,float y1)
                {
                    var text=RuntimeUI.Label(art.transform,value,size,ink,TextAnchor.MiddleCenter,FontStyle.Bold,
                        new Vector2(x0,y0),new Vector2(x1,y1),Vector2.zero,Vector2.zero);
                    text.resizeTextForBestFit=true;text.resizeTextMinSize=7;text.resizeTextMaxSize=size;text.raycastTarget=false;
                    var outline=text.gameObject.AddComponent<Outline>();
                    outline.effectColor=UniformCatalog.ColorOf(kit.FabricRgb);outline.effectDistance=new Vector2(.7f,-.7f);
                }
                Mark(kit.Wordmark,25,.25f,.084f,.75f,.166f);
                if(number>0)Mark(number.ToString(),23,.67f,.048f,.83f,.092f);
            }
        }

        private void DrawCandidatePortrait(Transform parent,PlayerData player,float left,float bottom,float right,float top)=>
            DrawPlayerPortrait(parent,AppearanceRules.Ensure(player),player.Age,null,0,left,bottom,right,top);

        private void DrawPlayerAppearanceCard(Transform parent,PlayerData player,int clubSlot)
        {
            var retirement=player.Retired?_session.Career.Retirement(player):null;
            var snapshot=retirement?.LastAppearance;
            var face=snapshot!=null&&snapshot.IsValid()?snapshot.Face:AppearanceRules.Ensure(player);
            int age=retirement?.Age??player.Age;
            var uniform=retirement?.LastUniform;
            UniformDesign kit=clubSlot>=0?UniformCatalog.ForClub(_session,clubSlot).Home:
                uniform!=null&&uniform.IsValid()?uniform.Design:null;
            int number=clubSlot>=0?player.JerseyNumber:uniform!=null&&uniform.IsValid()?uniform.JerseyNumber:(retirement?.LastJerseyNumber??0);
            DrawPlayerPortrait(parent,face,age,kit,number,.05f,.35f,.30f,.715f);
            string club=clubSlot>=0?_session.League.Clubs[clubSlot].Name(_session.ClubName):
                retirement!=null?CareerClub(retirement.LastClubId):"미등록 / 영입 후보";
            RuntimeUI.Label(parent,(number>0?"#"+number+"  ":"")+player.Name,27,_white,TextAnchor.MiddleCenter,FontStyle.Bold,
                new Vector2(.05f,.285f),new Vector2(.30f,.35f),Vector2.zero,Vector2.zero);
            RuntimeUI.Label(parent,club+"\n"+age+"세 · "+player.PrimaryPosition,19,_muted,TextAnchor.MiddleCenter,FontStyle.Normal,
                new Vector2(.05f,.195f),new Vector2(.30f,.285f),Vector2.zero,Vector2.zero);
        }
    }
}
