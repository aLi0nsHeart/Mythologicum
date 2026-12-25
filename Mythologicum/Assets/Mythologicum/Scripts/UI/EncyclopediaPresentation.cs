using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Expandable handbook catalogue and research-gated articles with overflow scrolling.</summary>
    public sealed class EncyclopediaPresentation : IDisposable
    {
        private sealed class Entry
        {
            internal readonly string Title, Summary, Article;
            internal readonly CreatureDefinition Species;
            internal Entry(string title, string summary, string article) { Title = title; Summary = summary; Article = article; }
            internal Entry(CreatureDefinition species) { Title = species.displayName; Species = species; }
        }
        private readonly GameObject root;
        private readonly DatabaseScreen view;
        private readonly SpeciesResearch research;
        private readonly List<Entry>[] sections = { new List<Entry>(), new List<Entry>(), new List<Entry>() };
        private readonly List<KeyValuePair<Entry, Button>> entryButtons = new List<KeyValuePair<Entry, Button>>();
        private readonly Text articleTitle, articleSummary, article;
        private readonly RectTransform banner;
        private readonly WeatherGuidePresentation weatherGuide;
        private int section, lastKnowledge = -1, lastStages = -1, lastLocalizationRevision = -1;
        private Entry selected;
        public bool IsOpen => root != null && root.activeSelf;
        public CreatureDefinition SelectedSpecies => selected?.Species;
        public DatabaseScreen View => view;
        public CreatureEncyclopediaPresentation CreatureArticle { get; }
        public HandbookArticlePresentation HandbookArticle { get; }
        public EncyclopediaPresentation(Canvas canvas, CreatureDefinition[] species, SpeciesResearch research)
        {
            this.research = research ?? throw new ArgumentNullException(nameof(research)); AddGuides();
            var included = new HashSet<CreatureDefinition>();
            if (species != null) foreach (var creature in species)
                if (creature != null && creature.active && included.Add(creature)) sections[1].Add(new Entry(creature));
            view = DatabaseScreen.Create(canvas, "Encyclopedia window", "ui.encyclopedia.encyclopedia", Close); root = view.gameObject;
            articleTitle = view.SectionHeading(view.Content, "Encyclopedia article title", new Rect(0, 16, 630, 54));
            articleTitle.alignment = TextAnchor.MiddleCenter;
            banner = view.Banner(view.Content, new Rect(0, 90, 630, 96));
            articleSummary = view.Label(view.Content, "Encyclopedia article summary", new Rect(12, 208, 606, 100), view.Definition.smallSize);
            article = view.Label(view.Content, "Encyclopedia article", new Rect(12, 330, 606, 480));
            weatherGuide = new WeatherGuidePresentation(view);
            CreatureArticle = new CreatureEncyclopediaPresentation(view);
            HandbookArticle = new HandbookArticlePresentation(view);
            selected = sections[0].Count > 0 ? sections[0][0] : null; RebuildNavigation(); RefreshArticle(true);
            Loc.Changed += LanguageChanged;
        }
        public void Open() { view.Open(); RefreshArticle(false); }
        public bool HasSpecies(CreatureDefinition definition)
        { return definition != null && sections[1].Exists(e => e.Species != null && (e.Species == definition || e.Species.name == definition.name)); }
        public bool OpenSpecies(CreatureDefinition definition)
        {
            if (definition == null) return false;
            var entry = sections[1].Find(e => e.Species != null && (e.Species == definition || e.Species.name == definition.name));
            if (entry == null) return false;
            section = 1; selected = entry; view.Open(); RebuildNavigation(); RefreshArticle(true);
            int index = sections[1].IndexOf(entry);
            Canvas.ForceUpdateCanvases();
            float overflow = view.Navigation.rect.height - view.NavigationScroll.viewport.rect.height;
            if (overflow > 0) view.NavigationScroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((52 + index * 46) / overflow);
            return true;
        }
        public bool OpenGuide(string articleId)
        {
            for (int i = 0; i < sections.Length; i++)
            {
                var entry = sections[i].Find(item => item.Article == articleId);
                if (entry == null) continue;
                section = i; selected = entry; view.Open(); RebuildNavigation(); RefreshArticle(true); return true;
            }
            return false;
        }
        public void Close() { if (view != null) view.Close(); }
        public void Dispose() { Loc.Changed -= LanguageChanged; if (root != null) UnityEngine.Object.Destroy(root); }
        private void LanguageChanged() { RebuildNavigation(); RefreshArticle(false); }
        public void Refresh()
        {
            if (!IsOpen) return;
            int knowledge = selected?.Species != null ? Mathf.FloorToInt(research.Progress(selected.Species)) : -1;
            int stages = selected?.Species != null ? research.UnlockedStages(selected.Species) : -1;
            if (lastLocalizationRevision != Loc.Revision || knowledge != lastKnowledge || stages != lastStages) RefreshArticle(false);
        }
        private void RebuildNavigation()
        {
            ManagementWidgets.Clear(view.Navigation); entryButtons.Clear();
            string[] headings = { "ui.encyclopedia.section.park", "ui.encyclopedia.section.creatures", "ui.encyclopedia.section.management" };
            float y = 0;
            for (int i = 0; i < sections.Length; i++)
            {
                int index = i;
                var header = view.Button(view.Navigation, "Encyclopedia section " + i, new Rect(0, y, 250, 48), () =>
                { section = section == index ? -1 : index; selected = section >= 0 && sections[section].Count > 0 ? sections[section][0] : null; RebuildNavigation(); RefreshArticle(true); });
                header.GetComponentInChildren<Text>(true).text = Loc.Text(headings[i]) + (section == i ? "  -" : "  +"); y += 52;
                if (section != i) continue;
                foreach (var entry in sections[i])
                {
                    var item = entry;
                    var button = view.Button(view.Navigation, "Encyclopedia entry " + entry.Title, new Rect(8, y, 242, 44), () => SelectEntry(item));
                    button.GetComponentInChildren<Text>(true).text = Loc.Resolve(item.Title);
                    view.SelectRow(button, selected == item); entryButtons.Add(new KeyValuePair<Entry, Button>(item, button)); y += 46;
                }
            }
            view.NavigationHeight(y + 8);
        }
        private void SelectEntry(Entry entry)
        {
            selected = entry;
            foreach (var row in entryButtons) view.SelectRow(row.Value, row.Key == selected);
            RefreshArticle(true);
        }
        private void RefreshArticle(bool reset)
        {
            lastLocalizationRevision = Loc.Revision;
            lastStages = selected?.Species != null ? research.UnlockedStages(selected.Species) : -1;
            string report;
            if (selected == null)
            {
                Loc.Set(articleTitle, "ui.encyclopedia.no_entries"); Loc.Set(articleSummary, "ui.encyclopedia.new_entries_hint");
                report = Loc.Text("ui.encyclopedia.select_section_hint"); lastKnowledge = -1;
            }
            else if (selected.Species != null)
            {
                var species = selected.Species; lastKnowledge = Mathf.FloorToInt(research.Progress(species));
                Loc.Set(articleTitle, null); articleTitle.text = species.DisplayName;
                report = "";
            }
            else
            {
                Loc.Set(articleTitle, selected.Title); Loc.Set(articleSummary, selected.Summary);
                report = Loc.Format(selected.Article, research.Rules.foodDiscovery, research.Rules.habitatDiscovery, research.Rules.socialDiscovery, research.Rules.containmentDiscovery); lastKnowledge = -1;
            }
            articleTitle.font = LocalizationFonts.For(view.Definition.font, articleTitle.text);
            bool weather = selected?.Article == "weather.guide.article";
            bool creature = selected?.Species != null;
            bool handbook = selected != null && !creature && !weather;
            banner.gameObject.SetActive(false); articleSummary.gameObject.SetActive(false);
            HandbookArticle.SetVisible(handbook);
            CreatureArticle.SetVisible(creature); weatherGuide.SetVisible(weather); view.SetReportVisible(article, selected == null);
            if (creature) CreatureArticle.Refresh(selected.Species, research, reset);
            else if (weather) weatherGuide.Refresh(reset);
            else if (handbook) HandbookArticle.Refresh(selected.Article, selected.Summary, reset,
                research.Rules.foodDiscovery, research.Rules.habitatDiscovery, research.Rules.socialDiscovery, research.Rules.containmentDiscovery);
            else view.SetReport(article, report, reset);
        }
        private void AddGuides()
        {
            sections[0].Add(new Entry("ui.encyclopedia.guide.getting_started.title", "ui.encyclopedia.guide.getting_started.summary", "ui.encyclopedia.guide.getting_started.article"));
            sections[0].Add(new Entry("ui.encyclopedia.guide.paths_building_access.title", "ui.encyclopedia.guide.paths_building_access.summary", "ui.encyclopedia.guide.paths_building_access.article"));
            sections[0].Add(new Entry("ui.encyclopedia.guide.terrain_enclosures.title", "ui.encyclopedia.guide.terrain_enclosures.summary", "ui.encyclopedia.guide.terrain_enclosures.article"));
            sections[0].Add(new Entry("ui.encyclopedia.guide.expeditions.title", "ui.encyclopedia.guide.expeditions.summary", "ui.encyclopedia.guide.expeditions.article"));
            sections[0].Add(new Entry("ui.encyclopedia.guide.research.title", "ui.encyclopedia.guide.research.summary", "ui.encyclopedia.guide.research.article"));
            sections[0].Add(new Entry("weather.guide.title", "weather.guide.summary", "weather.guide.article"));
            sections[0].Add(new Entry("paths.guide.title","paths.guide.summary","paths.guide.article"));
            sections[0].Add(new Entry("urban.guide.title","urban.guide.summary","urban.guide.article"));

            sections[2].Add(new Entry("ui.encyclopedia.guide.economy_prices.title", "ui.encyclopedia.guide.economy_prices.summary", "ui.encyclopedia.guide.economy_prices.article"));
            sections[2].Add(new Entry("ui.encyclopedia.guide.staff.title", "ui.encyclopedia.guide.staff.summary", "ui.encyclopedia.guide.staff.article"));
            sections[2].Add(new Entry("security.guide.title","security.guide.summary","security.guide.article"));
            sections[2].Add(new Entry("ui.encyclopedia.guide.creature_care.title", "ui.encyclopedia.guide.creature_care.summary", "ui.encyclopedia.guide.creature_care.article"));
            sections[2].Add(new Entry("ui.encyclopedia.guide.visitor_welfare.title", "ui.encyclopedia.guide.visitor_welfare.summary", "ui.encyclopedia.guide.visitor_welfare.article"));
        }
    }
}
