using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        // Each shirt is scaled into a square frame; artwork and text share the same aspect ratio.
        private Text DrawUniformJersey(Transform parent, UniformDesign design, bool back, string playerName, int jerseyNumber,
            float left, float bottom, float right, float top)
        {
            var frame = new GameObject("JerseyPreview", typeof(RectTransform));
            frame.transform.SetParent(parent, false);
            var fr = RuntimeUI.Rect(frame); fr.anchorMin = new Vector2(left, bottom); fr.anchorMax = new Vector2(right, top);
            fr.offsetMin = fr.offsetMax = Vector2.zero;
            var art = new GameObject("JerseyArt", typeof(RectTransform), typeof(CanvasRenderer), typeof(UniformJerseyGraphic), typeof(AspectRatioFitter));
            art.transform.SetParent(frame.transform, false);
            art.GetComponent<AspectRatioFitter>().aspectRatio = 1f;
            art.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            art.GetComponent<UniformJerseyGraphic>().Configure(design, back);
            Color ink = UniformCatalog.Ink(design.FabricRgb, design.TrimRgb);
            Text JerseyText(string value, int size, float x0, float y0, float x1, float y1)
            {
                var label = RuntimeUI.Label(art.transform, value, size, ink, TextAnchor.MiddleCenter, FontStyle.Bold,
                    new Vector2(x0,y0), new Vector2(x1,y1), Vector2.zero, Vector2.zero);
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = size;
                label.raycastTarget = false;
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = UniformCatalog.ColorOf(design.FabricRgb); outline.effectDistance = new Vector2(1,-1);
                return label;
            }
            if (back)
            {
                JerseyText(playerName, 30, .29f,.62f,.71f,.75f);
                return JerseyText(jerseyNumber.ToString(), 94, .295f,.25f,.705f,.64f);
            }
            var wordmark = JerseyText(design.Wordmark, 45, .29f,.53f,.71f,.70f);
            JerseyText(jerseyNumber.ToString(), 42, .53f,.30f,.68f,.48f);
            return wordmark;
        }

        private void ShowUniformCenter(int slot = 0, bool away = false, string saveStatus = "")
        {
            int count = _session.League.Clubs.Count;
            slot = (slot + count) % count;
            var set = UniformCatalog.ForClub(_session, slot);
            var design = away ? set.Away : set.Home;
            var club = _session.League.Clubs[slot];
            var dialog = RosterDialog("UniformCenter", .075f, .06f);
            TradeLabel(dialog.transform, "유니폼 디자인", 35, _white, .035f,.91f,.965f,.985f,true);
            RuntimeUI.Button(dialog.transform,"◀",_panel2,_white,new Vector2(.045f,.825f),new Vector2(.14f,.90f),Vector2.zero,Vector2.zero,
                () => ShowUniformCenter(slot-1,away));
            RuntimeUI.Button(dialog.transform,"▶",_panel2,_white,new Vector2(.86f,.825f),new Vector2(.955f,.90f),Vector2.zero,Vector2.zero,
                () => ShowUniformCenter(slot+1,away));
            RuntimeUI.Label(dialog.transform, club.Name(_session.ClubName) + "  ·  " + (slot+1) + "/" + count,
                30,_white,TextAnchor.MiddleCenter,FontStyle.Bold,new Vector2(.15f,.825f),new Vector2(.85f,.90f),Vector2.zero,Vector2.zero);
            RuntimeUI.Button(dialog.transform,"홈 유니폼",away?_panel2:_session.ClubColor,_white,new Vector2(.28f,.735f),new Vector2(.49f,.81f),Vector2.zero,Vector2.zero,
                () => ShowUniformCenter(slot,false));
            RuntimeUI.Button(dialog.transform,"원정 유니폼",away?_session.ClubColor:_panel2,_white,new Vector2(.51f,.735f),new Vector2(.72f,.81f),Vector2.zero,Vector2.zero,
                () => ShowUniformCenter(slot,true));
            DrawUniformJersey(dialog.transform,design,false,"선수 이름",27,.05f,.22f,.49f,.73f);
            DrawUniformJersey(dialog.transform,design,true,"선수 이름",27,.51f,.22f,.95f,.73f);
            TradeLabel(dialog.transform,"앞면",22,_muted,.17f,.18f,.42f,.23f);
            TradeLabel(dialog.transform,"뒷면",22,_muted,.63f,.18f,.87f,.23f);
            TradeLabel(dialog.transform,UniformCatalog.PatternLabel(design.Pattern) + " · 등번호 27번 예시" +
                (string.IsNullOrEmpty(saveStatus) ? "" : " · " + saveStatus),20,_muted,.035f,.12f,.965f,.18f);
            if (slot == 0)
                RuntimeUI.Button(dialog.transform,"디자인 편집",_session.ClubColor,_white,new Vector2(.045f,.025f),new Vector2(.30f,.105f),Vector2.zero,Vector2.zero,
                    () => ShowUniformEditor(away,design.Copy()));
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.75f,.025f),new Vector2(.955f,.105f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowUniformEditor(bool away, UniformDesign draft)
        {
            var dialog = RosterDialog("UniformEditor", .06f,.045f);
            TradeLabel(dialog.transform,(away?"원정":"홈") + " 유니폼 편집",35,_white,.035f,.91f,.965f,.985f,true);
            var front = DrawUniformJersey(dialog.transform,draft,false,"선수 이름",27,.025f,.43f,.47f,.90f);
            DrawUniformJersey(dialog.transform,draft,true,"선수 이름",27,.025f,.10f,.47f,.47f);

            void Palette(string title, bool fabric, float y)
            {
                TradeLabel(dialog.transform,title,23,_white,.50f,y+.055f,.95f,y+.105f,true);
                for (int i = 0; i < UniformCatalog.Palette.Length; i++)
                {
                    int rgb = UniformCatalog.Palette[i]; float x = .50f + i * .0375f;
                    bool active = (fabric ? draft.FabricRgb : draft.TrimRgb) == rgb;
                    RuntimeUI.Button(dialog.transform, active ? "✓" : "", UniformCatalog.ColorOf(rgb),
                        UniformCatalog.Ink(rgb,0xffffff),new Vector2(x,y),new Vector2(x+.032f,y+.047f),Vector2.zero,Vector2.zero,
                        () => { if(fabric) draft.FabricRgb=rgb; else draft.TrimRgb=rgb; ShowUniformEditor(away,draft); });
                }
            }
            Palette("바탕색",true,.77f);
            Palette("배색 / 테두리",false,.63f);
            TradeLabel(dialog.transform,"패턴",23,_white,.50f,.55f,.96f,.61f,true);
            var patterns = (UniformPattern[])Enum.GetValues(typeof(UniformPattern));
            for(int i=0;i<patterns.Length;i++)
            {
                var pattern=patterns[i]; int col=i%2,row=i/2;
                float x=.50f+col*.235f,y=.48f-row*.075f;
                RuntimeUI.Button(dialog.transform,UniformCatalog.PatternLabel(pattern),draft.Pattern==pattern?_session.ClubColor:_panel2,_white,
                    new Vector2(x,y),new Vector2(x+.225f,y+.065f),Vector2.zero,Vector2.zero,
                    () => { draft.Pattern=pattern; ShowUniformEditor(away,draft); });
            }
            TradeLabel(dialog.transform,"가슴 문구",23,_white,.50f,.33f,.96f,.39f,true);
            var input=RuntimeUI.Input(dialog.transform,"구단 문구",new Vector2(.50f,.25f),new Vector2(.96f,.325f),Vector2.zero,Vector2.zero);
            input.characterLimit=UniformCatalog.MaxWordmark; input.text=draft.Wordmark;
            input.onValueChanged.AddListener(value => { draft.Wordmark=UniformCatalog.SafeWordmark(value); front.text=draft.Wordmark; });
            TradeLabel(dialog.transform,"글자색은 대비를 기준으로 자동 선택됩니다.",19,_muted,.50f,.195f,.96f,.245f);
            var feedback=RuntimeUI.Label(dialog.transform,"저장하기 전까지 기존 유니폼은 유지됩니다.",18,_muted,TextAnchor.MiddleLeft,FontStyle.Normal,
                new Vector2(.50f,.115f),new Vector2(.96f,.195f),Vector2.zero,Vector2.zero);
            RuntimeUI.Button(dialog.transform,"기본 디자인",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.25f,.10f),Vector2.zero,Vector2.zero,
                () => { var original=UniformCatalog.Defaults(_session,0); ShowUniformEditor(away,away?original.Away:original.Home); });
            RuntimeUI.Button(dialog.transform,"취소",_panel2,_white,new Vector2(.50f,.025f),new Vector2(.70f,.10f),Vector2.zero,Vector2.zero,
                () => ShowUniformCenter(0,away));
            RuntimeUI.Button(dialog.transform,"디자인 저장",_session.ClubColor,_white,new Vector2(.72f,.025f),new Vector2(.96f,.10f),Vector2.zero,Vector2.zero,() =>
            {
                if(string.IsNullOrWhiteSpace(input.text)) { feedback.text="가슴 문구를 입력하세요."; return; }
                var existing=UniformCatalog.ForClub(_session,0);
                var prior=away?existing.Away:existing.Home;
                if (!UniformCatalog.Apply(_session,away,draft)) { feedback.text="디자인을 확인하세요."; return; }
                if(!draft.SameAs(prior))
                    _session.Newsroom.Publish(_session.Calendar.CurrentDate,NewsCategory.Club,
                        _session.ClubName+" 새 "+(away?"원정":"홈")+" 유니폼 공개",
                        draft.Wordmark+" · "+UniformCatalog.PatternLabel(draft.Pattern)+" 디자인으로 변경했습니다.",0,true);
                string report=AutoSaveReport();
                ShowUniformCenter(0,away,report.Contains("실패") ? "적용 완료 · 자동 저장 실패 (설정에서 다시 저장)" : "디자인 저장 완료");
            });
        }

        private void ShowPlayerUniform(PlayerData player, int slot, bool away, Action onClose)
        {
            var set=UniformCatalog.ForClub(_session,slot);
            var design=away?set.Away:set.Home;
            var dialog=RosterDialog("PlayerUniform",.12f,.085f);
            TradeLabel(dialog.transform,"#"+player.JerseyNumber+" "+player.Name,36,_white,.035f,.90f,.965f,.985f,true);
            TradeLabel(dialog.transform,_session.League.Clubs[slot].Name(_session.ClubName),22,_muted,.035f,.83f,.965f,.90f);
            RuntimeUI.Button(dialog.transform,"홈",away?_panel2:_session.ClubColor,_white,new Vector2(.30f,.735f),new Vector2(.49f,.81f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerUniform(player,slot,false,onClose));
            RuntimeUI.Button(dialog.transform,"원정",away?_session.ClubColor:_panel2,_white,new Vector2(.51f,.735f),new Vector2(.70f,.81f),Vector2.zero,Vector2.zero,
                ()=>ShowPlayerUniform(player,slot,true,onClose));
            DrawUniformJersey(dialog.transform,design,false,player.Name,player.JerseyNumber,.04f,.15f,.49f,.73f);
            DrawUniformJersey(dialog.transform,design,true,player.Name,player.JerseyNumber,.51f,.15f,.96f,.73f);
            RuntimeUI.Button(dialog.transform,"선수 정보",_panel2,_white,new Vector2(.73f,.025f),new Vector2(.965f,.11f),Vector2.zero,Vector2.zero,onClose);
        }
    }
}
