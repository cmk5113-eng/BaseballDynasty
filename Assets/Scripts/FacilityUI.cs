using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    public sealed partial class BaseballDynastyApp
    {
        private void ShowFacilities()
        {
            ClearScreen();
            if (_session == null) _session = new GameSession();
            RecordTutorial(TutorialAction.Facilities);
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var sidebar = RuntimeUI.Panel(_screen.transform, "Sidebar", new Color(0.028f, 0.038f, 0.058f, 1f),
                new Vector2(0, 0), new Vector2(0.16f, 1), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, "BD", 48, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.08f, 0.88f), new Vector2(0.28f, 0.96f), Vector2.zero, Vector2.zero);
            RuntimeUI.Label(sidebar.transform, _session.ClubName, 25, _white, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.30f, 0.88f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero);
            DrawMainNavigation(sidebar.transform, MainSection.Club, 3);

            var top = RuntimeUI.Panel(_screen.transform, "FacilitiesTop", new Color(0.045f, 0.058f, 0.083f, 1f),
                new Vector2(0.16f, 0.91f), Vector2.one, Vector2.zero, Vector2.zero);
            TradeLabel(top.transform, "시설 관리", 27, _white, 0.03f, 0f, 0.34f, 1f, true);
            DrawAdvanceDate(top.transform, 0.34f, 0.65f);
            TradeLabel(top.transform, "현금 " + FormatMoney(_session.Finance.CashEok), 21, _white, 0.65f, 0f, 0.80f, 1f);
            DrawAdvanceButtons(top.transform);
            var main = RuntimeUI.Panel(_screen.transform, "FacilitiesMain", _bg,
                new Vector2(0.16f, 0f), Vector2.one, Vector2.zero, new Vector2(0f, -97f));

            TradeLabel(main.transform, _session.ClubName + " 시설 관리", 37, _white, 0.035f, 0.90f, 0.56f, 0.98f, true);
            RuntimeUI.Button(main.transform,"부대시설",_session.ClubColor,_white,new Vector2(.035f,.84f),new Vector2(.265f,.895f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness());
            RuntimeUI.Button(main.transform,"역사관·기념시설",_panel2,_white,new Vector2(.28f,.84f),new Vector2(.535f,.895f),Vector2.zero,Vector2.zero,ShowStadiumMuseum);
            RuntimeUI.Button(main.transform, "리그 시설", _panel2, _white, new Vector2(.55f,.84f),new Vector2(.73f,.895f),Vector2.zero,Vector2.zero,ShowLeagueFacilities);
            RuntimeUI.Button(main.transform, "유지관리: " + FacilityData.MaintenanceLabel(facilities.MaintenancePolicyAt(date)), _panel2, _white,
                new Vector2(.745f,.84f),new Vector2(.965f,.895f),Vector2.zero,Vector2.zero,ShowMaintenancePolicy);
            RuntimeUI.Button(main.transform, "신구장 / 이전", _panel2, _white, new Vector2(.58f,.90f),new Vector2(.78f,.97f),Vector2.zero,Vector2.zero,OpenVenueCenter);
            RuntimeUI.Button(main.transform, "공사 이력", _panel2, _white,
                new Vector2(0.79f, 0.90f), new Vector2(0.965f, 0.97f), Vector2.zero, Vector2.zero, ShowFacilityHistory);

            AddMetricCard(main.transform, "홈구장", facilities.StadiumCapacityAt(date).ToString("N0") + "석", "현재 수용 인원", 0.035f, 0.72f, 0.245f, 0.83f);
            AddMetricCard(main.transform, "공사 진행", facilities.ActiveCount(date) + " / " + FacilityData.MaxConcurrentProjects, "동시 착공 가능", 0.265f, 0.72f, 0.475f, 0.83f);
            AddMetricCard(main.transform, "월 유지비", Money2(_session.Finance.GetFacilityMonthlyExpense(date)), FacilityData.MaintenanceLabel(facilities.MaintenancePolicyAt(date)) + " / 기본비 포함", 0.495f, 0.72f, 0.705f, 0.83f);
            AddMetricCard(main.transform, "연간 시설 투자", Money2(facilities.YearCapitalSpent(date.Year)), "착공 지출액", 0.725f, 0.72f, 0.965f, 0.83f);

            for (int i = 0; i < facilities.Definitions.Length; i++)
            {
                var definition = facilities.Definitions[i];
                float x = 0.035f + (i % 3) * 0.31f;
                float upper = i < 3 ? 0.699f : 0.376f;
                DrawFacilityCard(main.transform, definition, x, upper, date);
            }
        }

        private void DrawFacilityCard(Transform parent, FacilityDefinition definition, float x, float upper, DateTime date)
        {
            var facilities = _session.Facilities;
            int level = facilities.LevelAt(definition.Kind, date);
            var project = facilities.ActiveProject(definition.Kind, date);
            var quote = facilities.Quote(definition.Kind, date);
            var panel = RuntimeUI.Panel(parent, "Facility_" + definition.Kind, _panel,
                new Vector2(x, upper - 0.302f), new Vector2(x + 0.29f, upper), Vector2.zero, Vector2.zero);
            TradeLabel(panel.transform, definition.Name, 26, _white, 0.055f, 0.79f, 0.76f, 0.96f, true);
            TradeLabel(panel.transform, "Lv." + level, 25, _green, 0.77f, 0.79f, 0.94f, 0.96f, true);
            float condition = facilities.ConditionAt(definition.Kind, date);
            Color conditionColor = condition >= 80f ? _green : condition >= 60f ? new Color(.95f,.73f,.35f) : new Color(.95f,.46f,.42f);
            var named=facilities.StadiumBusiness.NamedFacility(definition.Kind);
            TradeLabel(panel.transform, "상태 " + condition.ToString("0") + "%"+(named==null?"":" · "+named.Player.Name+" 기념"), 19, conditionColor, .055f,.69f,.945f,.79f,true);
            var conditionBar = RuntimeUI.Panel(panel.transform, "ConditionBar", _panel2, new Vector2(.055f,.655f),new Vector2(.945f,.68f),Vector2.zero,Vector2.zero);
            RuntimeUI.Panel(conditionBar.transform,"Fill",conditionColor,Vector2.zero,new Vector2(condition/100f,1f),Vector2.zero,Vector2.zero);
            TradeLabel(panel.transform, facilities.EffectLabel(definition.Kind, level), 20, _white, 0.055f, 0.51f, 0.945f, 0.65f, true);
            if (project != null)
            {
                int remaining = Math.Max(0, (project.Finish - date).Days);
                TradeLabel(panel.transform, (project.FromLevel == project.TargetLevel ? "개보수" : "증축 Lv." + project.TargetLevel) + " · " + project.Finish.ToString("yy.MM.dd") + " 완공 (" + remaining + "일)", 19, _muted, 0.055f, 0.31f, 0.945f, 0.50f);
                var progress = RuntimeUI.Panel(panel.transform, "BuildProgress", _panel2,
                    new Vector2(0.055f, 0.273f), new Vector2(0.945f, 0.307f), Vector2.zero, Vector2.zero);
                RuntimeUI.Panel(progress.transform, "Fill", _green, Vector2.zero, new Vector2(project.Progress(date), 1f), Vector2.zero, Vector2.zero);
            }
            else if (quote == null)
                TradeLabel(panel.transform, "개보수로 상태 회복 가능", 20, _muted, 0.055f, 0.31f, 0.945f, 0.50f, true);
            else
                TradeLabel(panel.transform, "다음 Lv." + quote.TargetLevel + "  /  " + Money2(quote.CostEok) + "  /  " + quote.BuildDays + "일",
                    20, _muted, 0.055f, 0.31f, 0.945f, 0.50f);
            RuntimeUI.Button(panel.transform, project != null ? "공사 상세" : "시설 상세 / 투자",
                project != null || quote == null ? _panel2 : _session.ClubColor, _white,
                new Vector2(0.055f, 0.065f), new Vector2(0.945f, 0.24f), Vector2.zero, Vector2.zero,
                () => ShowFacilityDetail(definition.Kind));
        }

        private void ShowFacilityDetail(FacilityKind kind)
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var definition = facilities.Definition(kind);
            int level = facilities.LevelAt(kind, date);
            var project = facilities.ActiveProject(kind, date);
            var quote = facilities.Quote(kind, date);
            var dialog = RosterDialog("FacilityDetail", 0.19f, 0.12f);
            var memorial=facilities.StadiumBusiness.NamedFacility(kind);
            TradeLabel(dialog.transform, (memorial==null?definition.Name:memorial.Player.Name+" "+definition.Name) + " · Lv." + level + "/" + FacilityData.MaxLevel, 36, _white, 0.045f, 0.85f, 0.95f, 0.98f, true);
            float condition = facilities.ConditionAt(kind, date);
            var last = facilities.LastRenewal(kind, date);
            TradeLabel(dialog.transform, definition.Description + " · 상태 " + condition.ToString("0.0") + "% / 최근 정비 " + last.ToString("yyyy.MM"), 22, _muted, 0.045f, 0.75f, 0.95f, 0.84f);
            var current = RuntimeUI.Panel(dialog.transform, "CurrentFacility", _panel2,
                new Vector2(0.045f, 0.38f), new Vector2(0.47f, 0.73f), Vector2.zero, Vector2.zero);
            TradeLabel(current.transform, "현재 Lv." + level, 25, _muted, 0.07f, 0.76f, 0.94f, 0.94f, true);
            TradeLabel(current.transform, facilities.EffectLabel(kind, level), 28, _white, 0.07f, 0.43f, 0.94f, 0.75f, true);
            TradeLabel(current.transform, "추가 월 유지비 " + Money2(definition.Maintenance[level - 1] * FacilityData.MaintenanceFactor(facilities.MaintenancePolicyAt(date)) * LeagueEconomy.CostIndex(date.Year)), 22, _muted, 0.07f, 0.12f, 0.94f, 0.41f);
            var next = RuntimeUI.Panel(dialog.transform, "NextFacility", _panel2, new Vector2(0.50f, 0.38f), new Vector2(0.95f, 0.73f), Vector2.zero, Vector2.zero);
            int target = project != null ? project.TargetLevel : quote != null ? quote.TargetLevel : level;
            TradeLabel(next.transform, project != null && project.FromLevel == project.TargetLevel ? "개보수 후 Lv." + target : quote == null ? "정비 후 최대 성능" : "완공 후 Lv." + target, 25, _muted, 0.07f, 0.76f, 0.94f, 0.94f, true);
            TradeLabel(next.transform, facilities.EffectLabel(kind, target, true), 28, _green, 0.07f, 0.43f, 0.94f, 0.75f, true);
            TradeLabel(next.transform, "추가 월 유지비 " + Money2(definition.Maintenance[target - 1] * FacilityData.MaintenanceFactor(facilities.MaintenancePolicyAt(date)) * LeagueEconomy.CostIndex(date.Year)), 22, _muted, 0.07f, 0.12f, 0.94f, 0.41f);
            string status;
            if (project != null) status = "공사 진행률 " + (project.Progress(date) * 100f).ToString("0") + "%  /  착공 " + project.Start.ToString("yyyy.MM.dd") +
                "  /  완공 " + project.Finish.ToString("yyyy.MM.dd") + "\n지급 완료 " + Money2(project.CostEok);
            else if (quote == null) status = "최고 단계 · 개보수로 시설 성능을 회복할 수 있습니다.";
            else status = "착공비 " + Money2(quote.CostEok) + " / 소요 기간 " + quote.BuildDays + "일 / 월 유지비 +" + Money2(quote.ExtraMonthlyEok) +
                "\n오늘 착공 시 " + date.AddDays(quote.BuildDays).ToString("yyyy.MM.dd") + " 완공";
            var repair = facilities.RenovationQuote(kind, date);
            if (project == null) status += "\n개보수 " + Money2(repair.CostEok) + " / " + repair.BuildDays + "일 · 완공 시 100%";
            TradeLabel(dialog.transform, status, 20, _white, 0.045f, 0.23f, 0.95f, 0.36f, true);
            string failure = facilities.CanStart(kind, date);
            TradeLabel(dialog.transform, project != null ? "공사 중에도 기존 시설은 운영됩니다." : failure ?? "착공비는 즉시 지급하며 공사 시작 후 취소할 수 없습니다.",
                20, failure == null ? _muted : project != null ? _muted : new Color(0.95f, 0.68f, 0.52f), 0.045f, 0.15f, 0.95f, 0.23f);
            if (kind == FacilityKind.Medical)
                RuntimeUI.Button(dialog.transform, "부상·재활 관리", _panel2, _white,
                    new Vector2(0.045f, 0.045f), new Vector2(0.27f, 0.13f), Vector2.zero, Vector2.zero, ShowInjuryCenter);
            string repairProblem = facilities.CanRenovate(kind, date);
            RuntimeUI.Button(dialog.transform, "개보수", _session.ClubColor, _white,
                new Vector2(.31f,.045f), new Vector2(.58f,.13f),Vector2.zero,Vector2.zero,
                () => ConfirmFacilityRenovation(kind)).interactable = repairProblem == null;
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.60f, 0.045f), new Vector2(0.77f, 0.13f), Vector2.zero, Vector2.zero, CloseModal);
            var start = RuntimeUI.Button(dialog.transform, "착공", _session.ClubColor, _white,
                new Vector2(0.79f, 0.045f), new Vector2(0.95f, 0.13f), Vector2.zero, Vector2.zero,
                () => ConfirmFacilityProject(kind));
            start.interactable = failure == null && quote != null;
        }

        private void ConfirmFacilityProject(FacilityKind kind)
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var quote = facilities.Quote(kind, date);
            string failure = facilities.CanStart(kind, date);
            if (failure != null || quote == null) { ShowModal("착공 불가", failure ?? "최고 단계입니다.", "닫기"); return; }
            ShowConfirmModal(facilities.Definition(kind).Name + " 증축", "Lv." + quote.TargetLevel + " 공사비 " + Money2(quote.CostEok) +
                "\n완공 예정 " + date.AddDays(quote.BuildDays).ToString("yyyy.MM.dd") + "\n완공 후 월 유지비 +" + Money2(quote.ExtraMonthlyEok) +
                "\n공사비는 즉시 지급됩니다.", "착공", () =>
                {
                    bool success = facilities.TryStart(kind, _session.Calendar.CurrentDate, out FacilityProject project, out string reason);
                    if (success) AutoSaveReport();
                    ShowFacilities();
                    ShowModal(success ? "착공 완료" : "착공 불가", success ? facilities.Definition(kind).Name + " Lv." + project.TargetLevel +
                        " 공사가 시작되었습니다.\n완공 " + project.Finish.ToString("yyyy.MM.dd") : reason, "확인");
                });
        }

        private void ConfirmFacilityRenovation(FacilityKind kind)
        {
            var f = _session.Facilities; var date = _session.Calendar.CurrentDate;
            var q = f.RenovationQuote(kind,date);
            ShowConfirmModal(f.Definition(kind).Name + " 개보수", "공사비 " + Money2(q.CostEok) +
                "\n완공 " + date.AddDays(q.BuildDays).ToString("yyyy.MM.dd") + " · 시설 등급 유지 / 상태 100% 회복",
                "착공", () => {
                    bool success = f.TryRenovate(kind,_session.Calendar.CurrentDate,out string reason);
                    if (success) AutoSaveReport();
                    ShowFacilities();
                    ShowModal(success ? "개보수 착공" : "착공 불가", success ? "완공일부터 성능이 회복됩니다." : reason,"확인");
                });
        }

        private void ShowMaintenancePolicy()
        {
            var f = _session.Facilities; var date = _session.Calendar.CurrentDate;
            var selected = f.MaintenancePolicyAt(date);
            var dialog = RosterDialog("MaintenancePolicy",.18f,.15f);
            TradeLabel(dialog.transform,"시설 유지관리 정책",34,_white,.045f,.85f,.955f,.97f,true);
            TradeLabel(dialog.transform,"설정 이후 날짜부터 유지비와 노후화가 반영됩니다.",22,_muted,.045f,.73f,.955f,.83f);
            var choices = new[] { FacilityMaintenancePolicy.Economy, FacilityMaintenancePolicy.Standard, FacilityMaintenancePolicy.Enhanced };
            float normal = _session.Finance.GetFacilityMonthlyExpense(date) / FacilityData.MaintenanceFactor(selected);
            for (int i=0;i<choices.Length;i++)
            {
                var p=choices[i]; float top=.67f-i*.17f;
                string label=FacilityData.MaintenanceLabel(p)+(p==selected?" (선택)":"")+
                    "  · 월 "+Money2(normal*FacilityData.MaintenanceFactor(p))+
                    " / 연간 상태 -"+FacilityData.DeteriorationPerYear(p).ToString("0.#")+"%p";
                RuntimeUI.Button(dialog.transform,label,p==selected?_session.ClubColor:_panel2,_white,
                    new Vector2(.045f,top-.13f),new Vector2(.955f,top),Vector2.zero,Vector2.zero,
                    ()=>{if(f.SetMaintenancePolicy(p,date))AutoSaveReport();ShowFacilities();});
            }
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.78f,.045f),new Vector2(.955f,.13f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowStadiumBusiness(int clubId=0,AmenityCategory category=AmenityCategory.Stadium)
        {
            var f=_session.Facilities;var b=f.StadiumBusiness;var date=_session.Calendar.CurrentDate;
            var year=_session.Business.YearTotals(date.Year,clubId);
            var dialog=RosterDialog("StadiumBusiness",.055f,.075f);
            string club=_session.League.Clubs[clubId].Name(_session.ClubName);
            var defs=StadiumBusinessData.Definitions.Where(d=>StadiumBusinessData.Category(d.Kind)==category).ToArray();
            int installed=StadiumBusinessData.Definitions.Count(d=>b.LevelAt(d.Kind,date,clubId)>0);
            float maintenance=b.Maintenance(date,clubId)*LeagueEconomy.CostIndex(date.Year)*(clubId==0?FacilityData.MaintenanceFactor(f.MaintenancePolicyAt(date)):1f);
            TradeLabel(dialog.transform,club+" · 부대시설  "+installed+"/"+StadiumBusinessData.Definitions.Length,34,_white,.035f,.91f,.965f,.98f,true);
            TradeLabel(dialog.transform,"올해 부대시설 수익 "+Money2(year.VenueRevenueEok)+" / 사업 운영비 "+Money2(year.VenueServiceExpenseEok)+
                " / 월 유지비 "+Money2(maintenance),21,_muted,.035f,.85f,.965f,.91f);
            foreach(AmenityCategory c in Enum.GetValues(typeof(AmenityCategory)))
            {
                var selected=c;float x=.035f+(int)c*.157f;
                RuntimeUI.Button(dialog.transform,StadiumBusinessData.CategoryLabel(c),c==category?_session.ClubColor:_panel2,_white,
                    new Vector2(x,.78f),new Vector2(x+.148f,.84f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness(clubId,selected));
            }
            var support=f.SupportAt(date,clubId);
            string summary;
            switch(category)
            {
                case AmenityCategory.Commercial: summary="연중 수익 · 성수기 수요 / 운영비와 유지비 별도";break;
                case AmenityCategory.Development: summary="현재 비시즌 성장 +"+(support.CampGrowth*100f).ToString("0.#")+"% / 2군 성장 +"+(support.FarmGrowth*100f).ToString("0.#")+"%";break;
                case AmenityCategory.Community: summary="유소년 성장 +"+(support.YouthGrowth*100f).ToString("0.#")+"% / 멘토링 진행 +"+(support.MentorSpeed*100f).ToString("0.#")+"% / 징계 위험 -"+(support.DisciplineReduction*100f).ToString("0.#")+"%";break;
                case AmenityCategory.Medical: summary="전체 의료·연구 효과: 부상 위험 -"+(support.InjuryReduction*100f).ToString("0.#")+"% / 재활 속도 +"+(support.RehabSpeed*100f).ToString("0.#")+"% / 불만 완화 "+support.UnrestRelief.ToString("0.#")+"/월";break;
                case AmenityCategory.Research: summary="월 훈련 피로 회복 +"+support.Recovery.ToString("0.#")+" / 경기 준비 +"+support.Preparation.ToString("0.##")+" / 선수 평가 +"+support.Evaluation.ToString("0.#");break;
                default: summary="일반 입장권과 별도 추가 수익 · 좌석 수 중복 증가 없음";break;
            }
            TradeLabel(dialog.transform,summary,19,_muted,.035f,.725f,.965f,.775f);
            for(int i=0;i<defs.Length;i++)
            {
                var d=defs[i];float top=.718f-i*.084f;
                int level=b.LevelAt(d.Kind,date,clubId);var project=b.Active(d.Kind,date,clubId);var q=b.Quote(d.Kind,date,clubId);
                float upkeep=level==0?0f:d.Monthly[level-1]*LeagueEconomy.CostIndex(date.Year)*(clubId==0?FacilityData.MaintenanceFactor(f.MaintenancePolicyAt(date)):1f);
                var row=RuntimeUI.Panel(dialog.transform,"Amenity_"+d.Kind,i%2==0?_panel2:_panel,new Vector2(.035f,top-.078f),new Vector2(.965f,top),Vector2.zero,Vector2.zero);
                float condition=f.ConditionAt(StadiumBusinessData.ParentFacility(d.Kind),date,clubId);
                TradeLabel(row.transform,d.Name+"  ·  "+(level==0?"미설치":"Lv."+level+" / 상태 "+condition.ToString("0")+"%"),22,_white,.02f,.45f,.51f,.98f,true);
                string effect=d.Effect;
                if(category==AmenityCategory.Commercial)
                {
                    float revenue=d.Kind==StadiumAmenityKind.ThemePark?year.VenueThemeParkEok:d.Kind==StadiumAmenityKind.ShoppingMall?year.VenueMallEok:d.Kind==StadiumAmenityKind.Hotel?year.VenueHotelEok:year.VenueResortEok;
                    effect+=" · 올해 "+Money2(revenue);
                }
                TradeLabel(row.transform,effect,18,_muted,.02f,.01f,.53f,.45f);
                string state=project!=null?"Lv."+project.TargetLevel+" 공사 · "+project.Finish.ToString("yy.MM.dd"):
                    q==null?"최고 단계": "다음 Lv."+q.TargetLevel+"  "+Money2(q.CostEok);
                TradeLabel(row.transform,state+"\n월 유지비 "+Money2(upkeep),19,_white,.54f,.04f,.80f,.96f);
                if(clubId==0&&q!=null&&project==null)
                    RuntimeUI.Button(row.transform,level==0?"설치":"증축",_session.ClubColor,_white,new Vector2(.82f,.12f),new Vector2(.98f,.88f),Vector2.zero,Vector2.zero,()=>ConfirmStadiumAmenity(d.Kind));
            }
            if(clubId!=0)
            {
                RuntimeUI.Button(dialog.transform,"이전 구단",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.20f,.10f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness((clubId+9)%10,category));
                RuntimeUI.Button(dialog.transform,"다음 구단",_panel2,_white,new Vector2(.22f,.025f),new Vector2(.39f,.10f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness((clubId+1)%10,category));
            }
            else
            {
                RuntimeUI.Button(dialog.transform,"다른 구단",_panel2,_white,new Vector2(.035f,.025f),new Vector2(.22f,.10f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness(1,category));
                RuntimeUI.Button(dialog.transform,"역사관·기념시설",_panel2,_white,new Vector2(.24f,.025f),new Vector2(.48f,.10f),Vector2.zero,Vector2.zero,ShowStadiumMuseum);
            }
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.82f,.025f),new Vector2(.965f,.10f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ConfirmStadiumAmenity(StadiumAmenityKind kind)
        {
            var f=_session.Facilities;var b=f.StadiumBusiness;var date=_session.Calendar.CurrentDate;
            var reason=b.CanBuild(f,_session.Finance,kind,date);
            if(reason!=null){ShowModal("착공 불가",reason,"확인");return;}
            var q=b.Quote(kind,date);var d=StadiumBusinessData.Definition(kind);
            ShowConfirmModal(d.Name+" Lv."+q.TargetLevel,d.Effect+"\n착공비 "+Money2(q.CostEok)+" / 완공 "+q.Finish.ToString("yyyy.MM.dd")+
                "\n공사비 즉시 지출 · 완공 후 "+f.Definition(StadiumBusinessData.ParentFacility(kind)).Name+" 상태에 따라 효과 적용","착공",()=>{
                    if(b.TryBuild(f,_session.Finance,kind,_session.Calendar.CurrentDate,out string error))
                    {AutoSaveReport();ShowStadiumBusiness(0,StadiumBusinessData.Category(kind));}
                    else ShowModal("착공 불가",error,"확인");
                });
        }

        private void ShowStadiumMuseum()
        {
            var date=_session.Calendar.CurrentDate;var b=_session.Facilities.StadiumBusiness;
            var h=ClubHistorySummary.Build(_session.League,0);
            var dialog=RosterDialog("StadiumMuseum",.08f,.075f);
            int lv=b.LevelAt(StadiumAmenityKind.Museum,date);
            TradeLabel(dialog.transform,_session.ClubName+" · 역사관 "+(lv==0?"미설치":"Lv."+lv),35,_white,.035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform,h.Seasons+"시즌 · "+h.Wins+"승 "+h.Losses+"패 "+h.Ties+"무   |   우승 "+h.Championships+"회 / 준우승 "+h.RunnersUp+"회",25,_white,.035f,.81f,.965f,.90f,true);
            TradeLabel(dialog.transform,"우승 연도: "+(h.TitleYears.Count==0?"없음":string.Join(" · ",h.TitleYears.Skip(Math.Max(0,h.TitleYears.Count-10))))+
                (h.TitleYears.Count>10?" (최근 10회)":"")+"\n영구결번 "+_session.Career.JerseyHonors.Count(x=>x.ClubId==0)+"명",20,_muted,.035f,.70f,.965f,.81f);
            TradeLabel(dialog.transform,"레전드 기념시설",25,_white,.035f,.63f,.965f,.70f,true);
            var memorials=b.Memorials.Where(m=>m.ClubId==0).OrderByDescending(m=>m.Date).ToList();
            var content=RuntimeUI.ScrollArea(dialog.transform,"Memorials",new Vector2(.035f,.16f),new Vector2(.965f,.62f),Vector2.zero,Vector2.zero,Mathf.Max(270f,memorials.Count*59f));
            int i=0;
            foreach(var m in memorials)
            {
                var row=LeagueRow(content,i++,false);
                LeagueColumns(row.transform,new[]{DisplayPlayerName(m.Player),StadiumBusinessData.MemorialLabel(m.Kind),m.Date.ToString("yyyy.MM.dd"),Money2(m.CostEok)},new[]{0f,.34f,.65f,.84f,1f},false,_green);
            }
            if(memorials.Count==0)TradeLabel(dialog.transform,"지정된 레전드 기념시설이 없습니다.",22,_muted,.05f,.35f,.95f,.44f);
            RuntimeUI.Button(dialog.transform,"구단 역사 전체",_panel2,_white,new Vector2(.035f,.035f),new Vector2(.23f,.12f),Vector2.zero,Vector2.zero,()=>OpenClubHistory(0));
            RuntimeUI.Button(dialog.transform,"기념시설 지정",_session.ClubColor,_white,new Vector2(.25f,.035f),new Vector2(.49f,.12f),Vector2.zero,Vector2.zero,ShowMemorialKinds);
            RuntimeUI.Button(dialog.transform,"역사관 투자",_panel2,_white,new Vector2(.51f,.035f),new Vector2(.72f,.12f),Vector2.zero,Vector2.zero,()=>ShowStadiumBusiness());
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.80f,.035f),new Vector2(.965f,.12f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowMemorialKinds()
        {
            var b=_session.Facilities.StadiumBusiness;var date=_session.Calendar.CurrentDate;
            var dialog=RosterDialog("MemorialKinds",.17f,.09f);
            TradeLabel(dialog.transform,"레전드 기념시설 지정",33,_white,.035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform,"은퇴 레전드 1인당 1개 · 동상 최대 10개 · 명명은 시설 Lv.2 이상",20,_muted,.035f,.82f,.965f,.90f);
            foreach(MemorialKind kind in Enum.GetValues(typeof(MemorialKind)))
            {
                int i=(int)kind;float top=.80f-i*.096f;var k=kind;
                var existing=kind==MemorialKind.Statue?null:b.NamedFacility((FacilityKind)(i-1));
                string label=StadiumBusinessData.MemorialLabel(kind)+"  ·  "+(existing!=null?existing.Player.Name:
                    kind==MemorialKind.Statue?b.Memorials.Count(m=>m.ClubId==0&&m.Kind==kind)+"/"+StadiumBusinessData.MaxStatues:
                    "Lv."+_session.Facilities.LevelAt((FacilityKind)(i-1),date));
                RuntimeUI.Button(dialog.transform,label+"  /  "+Money2(StadiumBusinessData.MemorialCost(kind,date.Year)),existing==null?_panel2:_panel,_white,
                    new Vector2(.035f,top-.083f),new Vector2(.965f,top),Vector2.zero,Vector2.zero,()=>ShowMemorialCandidates(k));
            }
            RuntimeUI.Button(dialog.transform,"뒤로",_panel2,_white,new Vector2(.80f,.025f),new Vector2(.965f,.105f),Vector2.zero,Vector2.zero,ShowStadiumMuseum);
        }

        private void ShowMemorialCandidates(MemorialKind kind)
        {
            var b=_session.Facilities.StadiumBusiness;var date=_session.Calendar.CurrentDate;
            var entries=ClubLegacyPlayers(0).Where(x=>x.Level==2&&x.Player.Retired&&!b.Memorials.Any(m=>m.ClubId==0&&m.Player==x.Player)).ToList();
            var dialog=RosterDialog("MemorialCandidates",.10f,.085f);
            TradeLabel(dialog.transform,StadiumBusinessData.MemorialLabel(kind)+" · 대상 선택",34,_white,.035f,.90f,.965f,.98f,true);
            TradeLabel(dialog.transform,"영구결번 / 대표 구단 명예의 전당 / 구단 8시즌·WAR 기준 충족 은퇴 선수",21,_muted,.035f,.81f,.965f,.90f);
            var content=RuntimeUI.ScrollArea(dialog.transform,"Rows",new Vector2(.035f,.13f),new Vector2(.965f,.79f),Vector2.zero,Vector2.zero,Mathf.Max(400f,entries.Count*59f));
            int i=0;
            foreach(var x in entries)
            {
                var player=x.Player;var row=LeagueRow(content,i++,false);
                TradeLabel(row.transform,DisplayPlayerName(player)+" · "+player.PrimaryPosition+"  |  구단 WAR "+(x.Performance?.War??0f).ToString("0.0"),22,_white,.02f,0f,.78f,1f,true);
                RuntimeUI.Button(row.transform,"선택",_session.ClubColor,_white,new Vector2(.81f,.10f),new Vector2(.98f,.90f),Vector2.zero,Vector2.zero,()=>{
                    var reason=b.MemorialProblem(_session,kind,player,date);
                    if(reason!=null){ShowModal("지정 불가",reason,"확인");return;}
                    ShowConfirmModal(player.Name+" "+StadiumBusinessData.MemorialLabel(kind),
                        "비용 "+Money2(StadiumBusinessData.MemorialCost(kind,date.Year))+"\n구단의 역사에 영구 기록 · 팬 충성도 상승","지정",()=>{
                            if(b.TryMemorial(_session,kind,player,_session.Calendar.CurrentDate,out string error))
                            {AutoSaveReport();ShowStadiumMuseum();}
                            else ShowModal("지정 불가",error,"확인");
                        });
                });
            }
            if(entries.Count==0)TradeLabel(dialog.transform,"지정 가능한 은퇴 레전드가 없습니다.",23,_muted,.05f,.40f,.95f,.50f);
            RuntimeUI.Button(dialog.transform,"뒤로",_panel2,_white,new Vector2(.80f,.035f),new Vector2(.965f,.11f),Vector2.zero,Vector2.zero,ShowMemorialKinds);
        }

        private void ShowLeagueFacilities()
        {
            var f=_session.Facilities;var date=_session.Calendar.CurrentDate;
            var dialog=RosterDialog("LeagueFacilities",.055f,.095f);
            TradeLabel(dialog.transform,"리그 구단별 시설 · 등급 / 상태",34,_white,.035f,.88f,.965f,.98f,true);
            string[] headers={"구단","홈구장","훈련","아카데미","메디컬","스카우팅","전력분석"};
            float[] bounds={0f,.23f,.36f,.49f,.62f,.74f,.87f,1f};
            var header=RuntimeUI.Panel(dialog.transform,"Header",_panel2,new Vector2(.035f,.79f),new Vector2(.965f,.86f),Vector2.zero,Vector2.zero);
            LeagueColumns(header.transform,headers,bounds,true);
            var content=RuntimeUI.ScrollArea(dialog.transform,"Rows",new Vector2(.035f,.13f),new Vector2(.965f,.78f),Vector2.zero,Vector2.zero,590f);
            int i=0;
            foreach(var club in _session.League.Clubs)
            {
                var row=LeagueRow(content,i++,club.Id==0);
                string[] cells=new string[7];cells[0]=club.Name(_session.ClubName);
                for(int k=0;k<6;k++)cells[k+1]="Lv."+f.LevelAt((FacilityKind)k,date,club.Id)+" / "+f.ConditionAt((FacilityKind)k,date,club.Id).ToString("0")+"%";
                LeagueColumns(row.transform,cells,bounds);
            }
            RuntimeUI.Button(dialog.transform,"닫기",_panel2,_white,new Vector2(.82f,.035f),new Vector2(.965f,.11f),Vector2.zero,Vector2.zero,CloseModal);
        }

        private void ShowFacilityHistory()
        {
            var facilities = _session.Facilities;
            var date = _session.Calendar.CurrentDate;
            var dialog = RosterDialog("FacilityHistory", 0.10f, 0.10f);
            TradeLabel(dialog.transform, "시설 투자 및 공사 이력", 34, _white, 0.035f, 0.88f, 0.965f, 0.98f, true);
            TradeLabel(dialog.transform, "누적 투자 " + Money2(facilities.TotalInvestedEok) + " / 공사비는 착공 시 지급", 21, _muted, 0.035f, 0.80f, 0.965f, 0.88f);
            string[] headers = { "시설", "단계", "착공일", "완공일", "비용", "진행" };
            float[] bounds = { 0f, .22f, .34f, .51f, .68f, .84f, 1f };
            var header = RuntimeUI.Panel(dialog.transform, "FacilityHistoryHeader", _panel2, new Vector2(0.035f, 0.725f), new Vector2(0.965f, 0.79f), Vector2.zero, Vector2.zero);
            LeagueColumns(header.transform, headers, bounds, true);
            var rows=new System.Collections.Generic.List<(DateTime Date,string[] Cells,bool Active,Action Open)>();
            foreach(var p in facilities.Projects)
                rows.Add((p.Start,new[]{facilities.Definition(p.Kind).Name,p.FromLevel==p.TargetLevel?"개보수":p.FromLevel+" → "+p.TargetLevel,
                    p.Start.ToString("yy.MM.dd"),p.Finish.ToString("yy.MM.dd"),Money2(p.CostEok),
                    p.Complete(date)?"완공":(p.Progress(date)*100f).ToString("0")+"%"},p.Active(date),()=>ShowFacilityDetail(p.Kind)));
            foreach(var p in facilities.StadiumBusiness.Projects(0))
                rows.Add((p.Start,new[]{StadiumBusinessData.Definition(p.Kind).Name,p.FromLevel+" → "+p.TargetLevel,
                    p.Start.ToString("yy.MM.dd"),p.Finish.ToString("yy.MM.dd"),Money2(p.CostEok),
                    p.Finish<=date?"완공":"공사 중"},p.Active(date),()=>ShowStadiumBusiness(0,StadiumBusinessData.Category(p.Kind))));
            foreach(var p in facilities.Venues)
                rows.Add((p.Start,new[]{p.Name,"신구장",p.Start.ToString("yy.MM.dd"),p.Finish.ToString("yy.MM.dd"),Money2(p.CostEok),
                    p.Finish<=date?"완공":"공사 중"},p.Finish>date,OpenVenueCenter));
            foreach(var m in facilities.StadiumBusiness.Memorials.Where(m=>m.ClubId==0))
                rows.Add((m.Date,new[]{m.Player.Name,StadiumBusinessData.MemorialLabel(m.Kind),m.Date.ToString("yy.MM.dd"),"-",Money2(m.CostEok),"지정"},false,ShowStadiumMuseum));
            var content=RuntimeUI.ScrollArea(dialog.transform,"FacilityHistoryRows",new Vector2(.035f,.13f),new Vector2(.965f,.715f),
                Vector2.zero,Vector2.zero,Mathf.Max(420f,rows.Count*59f));
            int i=0;
            foreach(var entry in rows.OrderByDescending(x=>x.Date))
            {
                var row=LeagueRow(content,i++,entry.Active,entry.Open);
                LeagueColumns(row.transform,entry.Cells,bounds);
            }
            if(rows.Count==0)TradeLabel(content,"아직 착공한 시설이 없습니다.",24,_muted,.025f,.80f,.95f,.98f);
            RuntimeUI.Button(dialog.transform, "닫기", _panel2, _white,
                new Vector2(0.82f, 0.035f), new Vector2(0.965f, 0.11f), Vector2.zero, Vector2.zero, CloseModal);
        }
    }
}
