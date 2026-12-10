using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Park reports and editable prices in the common database frame.</summary>
    public sealed class ParkManagementPresentation : IDisposable
    {
        private readonly GameObject root, pricePageRoot, bannerRoot, sourceRoot;
        private readonly DatabaseScreen view;
        private readonly ParkBuildingNetwork buildings;
        private readonly VisitorWorld visitors;
        private readonly CreatureWorld creatures;
        private readonly ParkEconomy economy;
        private readonly Text summary, statistics, finances, breakdown, budget, rating, priceMessage, parkStatistics, financeNotes, ratingGuide;
        private readonly Text report, heading, visibleBudget;
        private readonly RectTransform priceContent;
        private readonly ScrollRect priceScroll;
        private readonly StarRatingGraphic stars;
        private readonly Button[] tabs = new Button[5];
        private readonly string[] names = { "park.park_management_presentation.statistics", "park.park_management_presentation.finances", "park.park_management_presentation.prices_budget", "park.park_management_presentation.star_rating", "weather.report.title" };
        private ParkWeather weather;
        private readonly WeatherReportPresentation weatherReport;
        private int weatherSeconds = -1, weatherLanguage = -1;
        private WeatherKind shownWeather = (WeatherKind)(-1);
        private readonly List<KeyValuePair<ParkBuildingRecord, InputField>> prices = new List<KeyValuePair<ParkBuildingRecord, InputField>>();
        private readonly List<ParkBuildingRecord> priceBuildings = new List<ParkBuildingRecord>();
        private readonly int[] visitorTypes = new int[Enum.GetValues(typeof(VisitorType)).Length];
        private Func<int> viewingWindowCount;
        private string buildingSignature;
        private int page;
        private bool resetReport;
        public bool IsOpen => root != null && root.activeSelf;
        public DatabaseScreen View => view;
        public void ConfigureViewingWindows(Func<int> count) => viewingWindowCount = count;
        public void ConfigureWeather(ParkWeather value) => weather = value;
        public void OpenWeather() { view.Open(); ShowPage(4); }
        // Compatibility for callers from older integrations. These actions now live on the HUD.
        public void ConfigureOverlays(Action<ParkOverlayMode> choose) { }
        public void ConfigureProgression(Action expeditions, Action research) { }
        public ParkManagementPresentation(Canvas canvas, ParkBuildingNetwork buildings, VisitorWorld visitors, CreatureWorld creatures, ParkEconomy economy)
        {
            this.buildings = buildings; this.visitors = visitors; this.creatures = creatures; this.economy = economy;
            view = DatabaseScreen.Create(canvas, "Park management window", "park.park_management_presentation.park_management", Close); root = view.gameObject;
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i; tabs[i] = view.Button(view.Navigation, Loc.English(names[i]), new Rect(0, i * 58, 250, 52), () => ShowPage(index));
                Loc.Set(tabs[i].GetComponentInChildren<Text>(true), names[i]);
            }
            view.NavigationHeight(tabs.Length * 58 + 8);
            heading = view.Label(view.Content, "Park report heading", new Rect(0, 16, 630, 54), view.Definition.headingSize); heading.alignment = TextAnchor.MiddleCenter;
            bannerRoot = ManagementWidgets.Rect(view.Content, "Park report banner", Vector2.zero, new Vector2(630, 200)).gameObject;
            view.Banner(bannerRoot.transform, new Rect(0, 90, 630, 96));
            summary = view.Label(view.Content, "Park management summary", new Rect(12, 208, 606, 72), view.Definition.smallSize);
            report = view.Label(view.Content, "Park management report", new Rect(12, 304, 606, 504));
            sourceRoot = ManagementWidgets.Rect(view.Content, "Report source values", Vector2.zero, Vector2.one).gameObject; sourceRoot.SetActive(false);
            statistics = Source("Park statistics"); parkStatistics = Source("Exhibition statistics"); finances = Source("Recent finances"); breakdown = Source("Cash flow breakdown");
            budget = Source("Pricing and budget"); rating = Source("Rating explanation"); financeNotes = Source("Finance period"); ratingGuide = Source("Rating guide");
            pricePageRoot = ManagementWidgets.Rect(view.Content, "Price management", Vector2.zero, new Vector2(630, 836)).gameObject;
            visibleBudget = view.Label(pricePageRoot.transform, "Current pricing budget", new Rect(12, 92, 606, 100), view.Definition.smallSize);
            priceScroll = view.CreateScrollArea(pricePageRoot.transform, "Revenue building prices", new Rect(12, 214, 606, 510));
            priceContent = priceScroll.content;
            priceMessage = view.Label(pricePageRoot.transform, "Pricing result", new Rect(12, 756, 606, 70), view.Definition.smallSize);
            Loc.Set(priceMessage, "park.park_management_presentation.prices_apply_to_new_admissions_and_new_service_orders");
            stars = ManagementWidgets.Rect(view.Content, "Park stars", new Vector2(160, 240), new Vector2(300, 50)).gameObject.AddComponent<StarRatingGraphic>(); stars.raycastTarget = false;
            weatherReport = new WeatherReportPresentation(view);
            ShowPage(0);
        }
        private Text Source(string name) => view.Label(sourceRoot.transform, name, new Rect(0, 0, 606, 504));
        public void Open() { view.Open(); ShowPage(0); Refresh(); }
        public void Close() { if (view != null) view.Close(); }
        private void ShowPage(int index)
        {
            page = Mathf.Clamp(index, 0, tabs.Length - 1); buildingSignature = null; resetReport = true;
            priceScroll.content.anchoredPosition = Vector2.zero;
            for (int i = 0; i < tabs.Length; i++) view.SelectRow(tabs[i], i == page);
            Loc.Set(heading, names[page]); Refresh();
        }
        private void RenderPage()
        {
            weatherReport.SetVisible(false);
            bool pricing = page == 2;
            pricePageRoot.SetActive(pricing); bannerRoot.SetActive(!pricing); summary.gameObject.SetActive(!pricing); view.SetReportVisible(report, !pricing);
            stars.gameObject.SetActive(page == 3);
            if (pricing) { visibleBudget.text = budget.text; return; }
            string text = page == 0 ? statistics.text + "\n\n" + parkStatistics.text : page == 1 ? finances.text + "\n\n" + breakdown.text + "\n\n" + financeNotes.text : rating.text + "\n\n" + ratingGuide.text;
            view.SetReport(report, text, resetReport); resetReport = false;
        }
        public void Refresh()
        {
            if (!IsOpen) return;
            if (page == 4 && weather != null) { RefreshWeather(); return; }
            var reputation = visitors.Reputation;
            int employees = 0, living = 0; float upkeep = 0;
            foreach (var building in buildings.Records) { employees += building.HiredCount; upkeep += building.UpkeepPerSecond * 60f; }
            upkeep += (viewingWindowCount?.Invoke() ?? 0) * ViewingWindowDefinition.Current.operatingCostPerSecond * 60f;
            foreach (var creature in creatures.Agents) if (creature.Alive && !creature.ExternallyControlled) living++;
            summary.text = Loc.Format("park.park_management_presentation.funds_park_rating_5_stars_visitors", economy.Balance, reputation.Stars, visitors.Population);
            statistics.text = Loc.Format("park.park_management_presentation.visitors_in_the_park_current_satisfaction_100_departed_vis", visitors.Population, visitors.Definition.maximumVisitors, visitors.AverageSatisfaction, visitors.DepartedCount, visitors.LostCount, visitors.StrandedCount, visitors.RejectedAdmissions, visitors.ExpensiveServiceRefusals);
            Array.Clear(visitorTypes, 0, visitorTypes.Length);
            foreach (var visitor in visitors.Visitors)
                if (visitor != null && visitor.Actor != null && visitor.Actor.Alive && (int)visitor.Type >= 0 && (int)visitor.Type < visitorTypes.Length)
                    visitorTypes[(int)visitor.Type]++;
            statistics.text += Loc.Format("park.visitor_types.summary",
                visitors.Definition.SettingsFor(VisitorType.ThrillSeekers).DisplayName, visitorTypes[(int)VisitorType.ThrillSeekers],
                visitors.Definition.SettingsFor(VisitorType.Wonderlust).DisplayName, visitorTypes[(int)VisitorType.Wonderlust],
                visitors.Definition.SettingsFor(VisitorType.Adventurers).DisplayName, visitorTypes[(int)VisitorType.Adventurers],
                visitors.Definition.SettingsFor(VisitorType.Children).DisplayName, visitorTypes[(int)VisitorType.Children]);
            if (visitorTypes[(int)VisitorType.Legacy] > 0)
                statistics.text += Loc.Format("park.visitor_types.general", visitorTypes[(int)VisitorType.Legacy]);
            parkStatistics.text=Loc.Format("park.park_management_presentation.park_buildings_employees_living_creatures_viewable_exhibit", buildings.Records.Count, employees, living, reputation.DisplayedSpecies, reputation.DisplayedCreatures, visitors.ExpectedArrivalsPerMinute, upkeep);
            finances.text = Loc.Format("park.park_management_presentation.cash_flow_minute_income_expenses_net_cash_flow_operations", economy.IncomePerMinute, economy.ExpensesPerMinute, economy.ProfitPerMinute, economy.OperatingExpensesPerMinute, economy.OperatingProfitPerMinute, economy.InvestmentExpensesPerMinute, economy.Income, economy.Expenses);
            financeNotes.text=Loc.Format("park.park_management_presentation.actual_totals_from_the_last_60_simulation_seconds_recorded", economy.TrackedSeconds);
            var b = new StringBuilder(Loc.Text("park.park_management_presentation.income_minute"));
            Add(b, "park.park_management_presentation.admission", economy.IncomeInWindow(ParkTransactionCategory.Admission));
            Add(b, "park.park_management_presentation.food_sales", economy.IncomeInWindow(ParkTransactionCategory.Food));
            Add(b, "park.park_management_presentation.rest_services", economy.IncomeInWindow(ParkTransactionCategory.Rest));
            Add(b, "attraction.finance.income", economy.IncomeInWindow(ParkTransactionCategory.Attractions));
            Add(b, "park.park_management_presentation.other_income", economy.IncomeInWindow(ParkTransactionCategory.Other));
            b.Append(Loc.Text("park.park_management_presentation.expenses_minute"));
            Add(b, "park.park_management_presentation.building_upkeep", economy.ExpensesInWindow(ParkTransactionCategory.BuildingUpkeep));
            Add(b, "park.park_management_presentation.salaries", economy.ExpensesInWindow(ParkTransactionCategory.Salary));
            Add(b, "park.park_management_presentation.feeder_supplies", economy.ExpensesInWindow(ParkTransactionCategory.Supplies));
            Add(b, "park.park_management_presentation.construction", economy.ExpensesInWindow(ParkTransactionCategory.Construction));
            Add(b, "park.park_management_presentation.hiring", economy.ExpensesInWindow(ParkTransactionCategory.Hiring));
            Add(b, "park.park_management_presentation.research", economy.ExpensesInWindow(ParkTransactionCategory.Research));
            Add(b, "park.park_management_presentation.expeditions_teams_and_permits", economy.ExpensesInWindow(ParkTransactionCategory.Expeditions));
            Add(b, "park.park_management_presentation.other_expenses", economy.OtherExpensesPerMinute);
            breakdown.text = b.ToString().TrimEnd('\n');
            budget.text = Loc.Format("park.park_management_presentation.committed_upkeep_and_salaries_minute_fair_entry_price_admi", upkeep, reputation.RecommendedAdmissionPrice, visitors.AdmissionAcceptance, visitors.ExpectedArrivalsPerMinute);
            if (page == 2) RefreshPrices();
            stars.SetRating(reputation.Stars);
            rating.text = Loc.Format("park.park_management_presentation.park_rating_5_stars_exhibition_appeal_100_visitor_reputati", reputation.Stars, reputation.ExhibitionScore, reputation.GuestScore, reputation.SafetyPenalty, reputation.ReviewedVisitors, reputation.Fatalities, reputation.RecommendedAdmissionPrice, reputation.RecommendedFoodPrice, reputation.RecommendedRestPrice);
            ratingGuide.text=Loc.Text("park.park_management_presentation.exhibition_display_different_species_with_accessible_viewi");
            RenderPage();
        }
        private static void Add(StringBuilder b, string name, float value) => b.Append(Loc.Resolve(name)).Append(": ").Append(value.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
        private void RefreshWeather()
        {
            pricePageRoot.SetActive(false); bannerRoot.SetActive(false); summary.gameObject.SetActive(false);
            view.SetReportVisible(report, false); stars.gameObject.SetActive(false); weatherReport.SetVisible(true);
            int seconds = (int)Math.Ceiling(weather.Remaining);
            if (!resetReport && seconds == weatherSeconds && shownWeather == weather.Current && weatherLanguage == Loc.Revision) return;
            weatherSeconds = seconds; shownWeather = weather.Current; weatherLanguage = Loc.Revision;
            Loc.Set(heading, "weather.report.title"); weatherReport.Refresh(weather, resetReport); resetReport = false;
        }
        private void RefreshPrices()
        {
            priceBuildings.Clear(); foreach (var building in buildings.Records) if (building.Footprint.Definition.CanSetPrice) priceBuildings.Add(building);
            string signature = Loc.Revision.ToString();
            foreach (var building in priceBuildings) signature += ";" + building.RuntimeId + ":" + building.HiredCount;
            if (signature != buildingSignature)
            {
                buildingSignature = signature; prices.Clear(); ManagementWidgets.Clear(priceContent);
                for (int i = 0; i < priceBuildings.Count; i++)
                {
                    var record = priceBuildings[i]; float y = i * 84;
                    view.Label(priceContent, Loc.Format("park.park_management_presentation.format", record.Footprint.Definition.DisplayName, record.Footprint.Anchor.x, record.Footprint.Anchor.y), new Rect(0, y, 576, 30), 23);
                    var box = ManagementWidgets.Box(priceContent, "Price input " + record.RuntimeId, new Vector2(0, y + 34), new Vector2(160, 40), view.Definition.background);
                    UIThemeElement.Mark(box, UIThemeRole.Ignore);
                    var input = box.AddComponent<InputField>(); input.targetGraphic = box.GetComponent<Image>(); input.contentType = InputField.ContentType.Standard; input.characterLimit = 16;
                    var label = view.Label(box.transform, "Entered price", new Rect(8, 2, 144, 36), 25); input.textComponent = label; label.alignment = TextAnchor.MiddleLeft;
                    input.text = record.Price.ToString("0.##", Loc.Culture); prices.Add(new KeyValuePair<ParkBuildingRecord, InputField>(record, input));
                    var apply = view.Button(priceContent, "Apply price " + record.RuntimeId, new Rect(180, y + 34, 390, 40), () =>
                    {
                        bool valid = float.TryParse(input.text, NumberStyles.Float, Loc.Culture, out float value)
                            || float.TryParse(input.text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
                        priceMessage.text = valid && record.SetPrice(value) ? Loc.Format("park.park_management_presentation.price_updated_for_new_customers", record.Footprint.Definition.DisplayName)
                            : Loc.Text("park.park_management_presentation.enter_a_finite_price_of_zero_or_higher"); Refresh();
                    });
                    Loc.Set(apply.GetComponentInChildren<Text>(true), "park.park_management_presentation.apply_price_2");
                }
                if (priceBuildings.Count == 0) view.Label(priceContent, "park.park_management_presentation.place_the_park_entrance_to_manage_admission_prices", new Rect(0, 0, 606, 80));
            }
            foreach (var pair in prices) if (!pair.Value.isFocused) pair.Value.text = pair.Key.Price.ToString("0.##", Loc.Culture);
            priceContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(510, priceBuildings.Count * 84));
            view.UpdateScroll(priceScroll);
        }
        public void Dispose() => UnityEngine.Object.Destroy(root);
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarRatingGraphic : MaskableGraphic
    {
        private float rating;
        private Color filledColor = new Color(1f, .78f, .2f), emptyColor = new Color(.18f, .24f, .25f);
        public void SetRating(float value)
        {
            float next = float.IsNaN(value) ? 0 : Mathf.Clamp(value, 0, 5);
            var theme = UITheme.Current;
            Color filled = theme != null ? theme.starFilledColor : new Color(1f, .78f, .2f);
            Color empty = theme != null ? theme.starEmptyColor : new Color(.18f, .24f, .25f);
            if (next == rating && filled == filledColor && empty == emptyColor) return;
            rating = next; filledColor = filled; emptyColor = empty; SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var rect = rectTransform.rect;
            for (int star = 0; star < 5; star++)
            {
                Vector2 center = new Vector2(rect.xMin + (star + .5f) * rect.width / 5, rect.center.y);
                float radius = Mathf.Min(rect.height * .45f, rect.width / 5 * .43f);
                Color tint = Color.Lerp(emptyColor, filledColor, Mathf.Clamp01(rating - star));
                int first = vh.currentVertCount; vh.AddVert(center, tint, Vector2.zero);
                for (int i = 0; i < 10; i++)
                {
                    float angle = Mathf.PI * .5f + i * Mathf.PI / 5;
                    float r = i % 2 == 0 ? radius : radius * .45f;
                    vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r, tint, Vector2.zero);
                }
                for (int i = 0; i < 10; i++) vh.AddTriangle(first, first + i + 1, first + (i + 1) % 10 + 1);
            }
        }
    }
}
