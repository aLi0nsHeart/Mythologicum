using System;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class ParkManagementPresentation
    {
        private readonly DatabaseArticlePresentation[] reportArticles = new DatabaseArticlePresentation[4];
        private DatabaseArticlePresentation.Metrics overviewCard, visitorsCard, typesCard, parkCard, cashCard, operationsCard, incomeCard, expensesCard, lifetimeCard, reputationCard, fairPricesCard;
        private DatabaseArticlePresentation.Metrics entrancesCard;
        private UnityEngine.UI.Text periodNote, legacyVisitors;
        private int reportEmployees, reportLiving, articleLanguage = -1;
        private float reportUpkeep, nextArticleRefresh;
        private void BuildArticles()
        {
            var stats = reportArticles[0] = Article("Park statistics article", "ui.park.article.statistics_intro");
            overviewCard = stats.Card("Park overview", 2, K("funds"), K("stars"));
            stats.Heading("Visitor experience heading", "ui.park.article.visitors");
            visitorsCard = stats.Card("Visitor experience", 2, K("visitors"), K("satisfaction"), K("departed"), K("fatalities"), K("stranded"), K("admission_refusals"), K("service_complaints"));
            stats.Heading("Park entrances heading","urban.management.entrances");
            entrancesCard=stats.Card("Park entrances",3,"urban.management.built","urban.management.open","urban.management.slots");
            stats.Heading("Visitor interests heading", "ui.park.article.visitor_types");
            typesCard = stats.Card("Visitor interests", 2, K("thrill_seekers"), K("wonderlust"), K("adventurers"), K("children"));
            legacyVisitors = stats.Paragraph("Other visitor groups");
            stats.Heading("Exhibition operations heading", "ui.park.article.exhibition");
            parkCard = stats.Card("Exhibition operations", 2, K("buildings"), K("employees"), K("creatures"), K("displayed_species"), K("displayed_creatures"), K("arrivals"), K("upkeep"));

            var finance = reportArticles[1] = Article("Park finance article", "ui.park.article.finance_intro");
            finance.Heading("Cash flow heading", "ui.park.article.cash_flow");
            cashCard = finance.Card("Cash flow", 2, K("funds"), K("income"), K("expenses"), K("net_cash"));
            finance.Heading("Operating results heading", "ui.park.article.operations");
            operationsCard = finance.Card("Operating results", 3, K("operating_expenses"), K("operating_profit"), K("investments"));
            finance.Heading("Income sources heading", "ui.park.article.income_sources");
            incomeCard = finance.Card("Income sources", 2, "park.park_management_presentation.admission", "park.park_management_presentation.food_sales", "park.park_management_presentation.rest_services", "attraction.finance.income", "park.park_management_presentation.other_income");
            finance.Heading("Expense categories heading", "ui.park.article.expense_sources");
            expensesCard = finance.Card("Expense categories", 2, "park.park_management_presentation.building_upkeep", "park.park_management_presentation.salaries", "park.park_management_presentation.feeder_supplies", "park.park_management_presentation.construction", "park.park_management_presentation.hiring", "park.park_management_presentation.research", "park.park_management_presentation.expeditions_teams_and_permits", "park.park_management_presentation.other_expenses");
            finance.Heading("Lifetime accounts heading", "ui.park.article.lifetime");
            lifetimeCard = finance.Card("Lifetime accounts", 2, K("income"), K("expenses"));
            finance.Heading("Reporting period heading", "ui.park.article.reporting_period"); periodNote = finance.Paragraph("Finance reporting explanation");

            var reputation = reportArticles[3] = Article("Park reputation article", "ui.park.article.rating_intro");
            var starArea = reputation.Custom("Rating star display", width => {
                stars.rectTransform.anchoredPosition = new Vector2((width - stars.rectTransform.rect.width) * .5f, 0); return 64; });
            stars.transform.SetParent(starArea, false); stars.rectTransform.anchoredPosition = new Vector2(120, 0);
            reputationCard = reputation.Card("Reputation measures", 2, K("stars"), K("exhibition_score"), K("guest_score"), K("safety_penalty"), K("reviews"), K("fatalities"));
            reputation.Heading("Fair price heading", "ui.park.article.fair_prices");
            fairPricesCard = reputation.Card("Fair service prices", 3, "park.park_management_presentation.admission", "park.park_management_presentation.food_sales", "park.park_management_presentation.rest_services");
            foreach (string part in new[] { "appeal", "safety", "value" })
            {
                reputation.Heading("Rating " + part + " heading", "ui.park.article.rating_" + part + "_heading");
                reputation.Paragraph("Rating " + part + " explanation", "ui.park.article.rating_" + part + "_body");
            }
        }
        private DatabaseArticlePresentation Article(string name, string introduction)
        {
            var result = new DatabaseArticlePresentation(view, name, view.Definition.managementArticleRect);
            result.Heading(name + " overview", "ui.encyclopedia.creature.overview"); result.Paragraph(name + " introduction", introduction); return result;
        }
        private static string K(string suffix) => "ui.park.metric." + suffix;
        private static string Money(float value) => Loc.Format("ui.park.value.money", value);
        private static string Count(int value) => value.ToString(Loc.Culture);
        private static string Percent(float value) => Loc.Format("ui.park.value.percent", value);
        private static void Values(DatabaseArticlePresentation.Metrics card, params string[] values)
        { for (int i = 0; i < values.Length; i++) card.Values[i].text = values[i]; }
        private void RenderArticle()
        {
            var article = reportArticles[page]; article.SetVisible(true);
            if (!resetReport && Time.unscaledTime < nextArticleRefresh && articleLanguage == Loc.Revision) return;
            nextArticleRefresh = Time.unscaledTime + .25f; articleLanguage = Loc.Revision;
            var reputation = visitors.Reputation;
            if (page == 0)
            {
                Values(overviewCard, Money(economy.Balance), Loc.Format("ui.park.value.stars", reputation.Stars));
                Values(visitorsCard, Loc.Format("ui.park.value.capacity", visitors.Population, visitors.MaximumVisitors), Percent(visitors.AverageSatisfaction), Count(visitors.DepartedCount), Count(visitors.LostCount), Count(visitors.StrandedCount), Count(visitors.RejectedAdmissions), Count(visitors.ExpensiveServiceRefusals));
                Values(entrancesCard,Count(buildings.Entrances.Count),Count(buildings.OpenEntranceCount),Count(buildings.EntranceLimit));
                Values(typesCard, Count(visitorTypes[(int)VisitorType.ThrillSeekers]), Count(visitorTypes[(int)VisitorType.Wonderlust]), Count(visitorTypes[(int)VisitorType.Adventurers]), Count(visitorTypes[(int)VisitorType.Children]));
                legacyVisitors.gameObject.SetActive(visitorTypes[(int)VisitorType.Legacy] > 0);
                legacyVisitors.text = Loc.Format("park.visitor_types.general", visitorTypes[(int)VisitorType.Legacy]).Trim();
                Values(parkCard, Count(buildings.Records.Count), Count(reportEmployees), Count(reportLiving), Count(reputation.DisplayedSpecies), Count(reputation.DisplayedCreatures), Loc.Format("ui.park.value.rate", visitors.ExpectedArrivalsPerMinute), Money(reportUpkeep));
            }
            else if (page == 1)
            {
                Values(cashCard, Money(economy.Balance), Money(economy.IncomePerMinute), Money(economy.ExpensesPerMinute), Money(economy.ProfitPerMinute));
                Values(operationsCard, Money(economy.OperatingExpensesPerMinute), Money(economy.OperatingProfitPerMinute), Money(economy.InvestmentExpensesPerMinute));
                Values(incomeCard, Money(economy.IncomeInWindow(ParkTransactionCategory.Admission)), Money(economy.IncomeInWindow(ParkTransactionCategory.Food)), Money(economy.IncomeInWindow(ParkTransactionCategory.Rest)), Money(economy.IncomeInWindow(ParkTransactionCategory.Attractions)), Money(economy.IncomeInWindow(ParkTransactionCategory.Other)));
                Values(expensesCard, Money(economy.ExpensesInWindow(ParkTransactionCategory.BuildingUpkeep)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Salary)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Supplies)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Construction)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Hiring)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Research)), Money(economy.ExpensesInWindow(ParkTransactionCategory.Expeditions)), Money(economy.OtherExpensesPerMinute));
                Values(lifetimeCard, Money(economy.Income), Money(economy.Expenses)); periodNote.text = financeNotes.text;
            }
            else
            {
                Values(reputationCard, Loc.Format("ui.park.value.stars", reputation.Stars), Percent(reputation.ExhibitionScore), Percent(reputation.GuestScore), Percent(reputation.SafetyPenalty), Count(reputation.ReviewedVisitors), Count(reputation.Fatalities));
                Values(fairPricesCard, Money(reputation.RecommendedAdmissionPrice), Money(reputation.RecommendedFoodPrice), Money(reputation.RecommendedRestPrice));
            }
            article.Refresh(resetReport); resetReport = false;
        }
    }
}
