using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private bool _rosterThoughtView;
        private int _thoughtRosterSort=5;
        private bool _thoughtRosterDescending=true;

        private Color ThoughtColor(ThoughtMood mood) => mood switch
        {
            ThoughtMood.Urgent=>new Color(1f,.46f,.42f),
            ThoughtMood.Concern=>new Color(1f,.76f,.43f),
            ThoughtMood.Positive=>new Color(.44f,.86f,.68f),
            _=>new Color(.72f,.79f,.87f)
        };

        // Use the game's existing dark table style with a restrained accent and
        // explicit mood label; important information is not conveyed by color alone.
        private void DrawThoughtBadge(Transform parent,PlayerThought thought,float left,float bottom,float right,float top)
        {
            if(thought==null)
            {
                TradeLabel(parent,"관찰 정보 없음",19,_muted,left,bottom,right,top);
                return;
            }
            var color=ThoughtColor(thought.Mood);
            var panel=RuntimeUI.Panel(parent,"PlayerThought",new Color(color.r*.18f+.035f,color.g*.18f+.035f,color.b*.18f+.048f,1f),
                new Vector2(left,bottom),new Vector2(right,top),Vector2.zero,Vector2.zero);
            panel.GetComponent<Image>().raycastTarget=false;
            var stripe=RuntimeUI.Panel(panel.transform,"MoodAccent",color,new Vector2(0,.12f),new Vector2(0,.88f),
                Vector2.zero,new Vector2(4,0));
            stripe.GetComponent<Image>().raycastTarget=false;
            var label=RuntimeUI.Label(panel.transform,PlayerThoughts.MoodLabel(thought.Mood)+" · "+thought.Text,
                21,color,TextAnchor.MiddleLeft,FontStyle.Normal,Vector2.zero,Vector2.one,new Vector2(12,1),new Vector2(-6,-1));
            label.resizeTextForBestFit=true;label.resizeTextMinSize=14;label.resizeTextMaxSize=21;label.raycastTarget=false;
        }

        private void DrawRosterThoughtTable(Transform main,Transform header,List<PlayerData> players)
        {
            var snapshots=PlayerThoughts.ForRoster(_session,players);
            players=players.Where(snapshots.ContainsKey).ToList();
            IEnumerable<PlayerData> ordered;
            switch(_thoughtRosterSort)
            {
                case 1:ordered=ByText(players,p=>p.Name,_thoughtRosterDescending);break;
                case 2:ordered=ByText(players,p=>p.PrimaryPosition,_thoughtRosterDescending);break;
                case 3:ordered=ByNumber(players,p=>p.Age,_thoughtRosterDescending);break;
                case 4:ordered=ByNumber(players,p=>ClubhouseData.ReadProfile(p).Morale,_thoughtRosterDescending);break;
                case 5:ordered=ByNumber(players,p=>snapshots[p].Primary.Priority,_thoughtRosterDescending);break;
                default:ordered=ByNumber(players,p=>p.JerseyNumber,_thoughtRosterDescending);break;
            }
            players=ordered.ToList();
            PrepareRosterBatchRows(players,false);
            DrawRosterBatchHeader(header);
            string[] columns={"#","선수","POS","나이","사기","현재 생각"};
            float[] bounds=RosterBatchBounds(new[]{0f,.05f,.22f,.29f,.36f,.48f,1f});
            SortColumns(header,columns,bounds,_thoughtRosterSort,_thoughtRosterDescending,index=>
            {
                ChangeSort(ref _thoughtRosterSort,ref _thoughtRosterDescending,index,index>=4);
                ShowRoster();
            });
            var content=RuntimeUI.ScrollArea(main,"RosterThoughtScroll",new Vector2(.035f,.125f),new Vector2(.965f,.745f),
                Vector2.zero,Vector2.zero,Mathf.Max(500f,players.Count*62f));
            for(int i=0;i<players.Count;i++)
            {
                var p=players[i];var thought=snapshots[p].Primary;
                var m=ClubhouseData.ReadProfile(p);
                float y=-i*62f;
                var row=RuntimeUI.Button(content,"",i%2==0?_panel:new Color(.055f,.07f,.10f),_white,
                    new Vector2(0,1),new Vector2(1,1),new Vector2(0,y-57f),new Vector2(0,y),()=>ShowPlayerDetail(p));
                DrawRosterBatchCheckbox(row.transform,p);
                LeagueColumns(row.transform,new[]{p.JerseyNumber.ToString(),DisplayPlayerName(p),p.PrimaryPosition,p.Age.ToString(),
                    ClubhouseData.MoraleLabel(m.Morale),""},bounds);
                DrawThoughtBadge(row.transform,thought,bounds[5]+.006f,.09f,.987f,.91f);
            }
            if(players.Count==0)TradeLabel(content,"해당 선수단에 등록된 선수가 없습니다.",23,_muted,.02f,.83f,.98f,.99f);
        }
    }
}
