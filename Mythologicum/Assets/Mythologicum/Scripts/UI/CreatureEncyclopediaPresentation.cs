using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>A flowing species profile with public facts and separately research-gated care sections.</summary>
    public sealed class CreatureEncyclopediaPresentation
    {
        public ScrollRect Scroll { get; }
        public Text Overview { get; }
        public Text Knowledge { get; }
        public Text Habitat => bodies[1];
        public int UnlockedStages { get; private set; }
        public string ResearchNotes
        {
            get { var text = new StringBuilder(); for (int i = 0; i < UnlockedStages; i++) text.Append(bodies[i].text).Append('\n'); return text.ToString().Trim(); }
        }
        private readonly DatabaseScreen view;
        private readonly Text overviewHeading, factsHeading, researchHeading, nextDiscovery;
        private readonly Text[] factLabels = new Text[4], factValues = new Text[4];
        private readonly Text[] headings = new Text[SpeciesResearch.StageCount], bodies = new Text[SpeciesResearch.StageCount];
        private readonly RectTransform facts, progress;
        private readonly LoadingScreenRoundedGraphic progressFill;
        private static readonly string[] factIds = { "ui.encyclopedia.creature.territory", "ui.encyclopedia.creature.origin", "ui.encyclopedia.creature.diet", "ui.encyclopedia.creature.habitat" };
        private static readonly string[] sectionIds = { "ui.encyclopedia.creature.food", "ui.encyclopedia.creature.environment", "ui.encyclopedia.creature.social", "ui.encyclopedia.creature.containment" };

        public CreatureEncyclopediaPresentation(DatabaseScreen view)
        {
            this.view = view;
            Scroll = view.CreateScrollArea(view.Content, "Creature encyclopedia profile", view.Definition.creatureArticleRect);
            overviewHeading = Heading("Creature overview heading"); Overview = Body("Creature introduction");
            factsHeading = Heading("Creature facts heading");
            facts = ManagementWidgets.Rect(Scroll.content, "Species facts card", Vector2.zero, Vector2.one);
            var trim = facts.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); trim.color = view.Definition.gold;
            trim.radius = 16; trim.outline = 2; trim.raycastTarget = false; UIThemeElement.Mark(facts.gameObject, UIThemeRole.Ignore);
            for (int i = 0; i < factLabels.Length; i++)
            {
                factLabels[i] = view.Label(facts, "Species fact label " + i, Rect.zero, view.Definition.smallSize);
                factLabels[i].color = view.Definition.gold; factLabels[i].alignment = TextAnchor.MiddleCenter;
                factValues[i] = view.Label(facts, "Species fact value " + i, Rect.zero);
                factValues[i].alignment = TextAnchor.UpperCenter; factValues[i].verticalOverflow = VerticalWrapMode.Overflow;
            }
            researchHeading = Heading("Creature research heading"); Knowledge = Body("Creature research progress", view.Definition.smallSize);
            Knowledge.alignment = TextAnchor.MiddleCenter;
            progress = ManagementWidgets.Rect(Scroll.content, "Creature knowledge bar", Vector2.zero, Vector2.one);
            var track = progress.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); track.color = view.Definition.disabled;
            track.radius = 6; track.raycastTarget = false; UIThemeElement.Mark(progress.gameObject, UIThemeRole.Ignore);
            var fill = ManagementWidgets.Rect(progress, "Knowledge earned", Vector2.zero, Vector2.one);
            progressFill = fill.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); progressFill.color = view.Definition.gold;
            progressFill.radius = 6; progressFill.raycastTarget = false; UIThemeElement.Mark(fill.gameObject, UIThemeRole.Ignore);
            nextDiscovery = Body("Creature next discovery", view.Definition.smallSize); nextDiscovery.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < headings.Length; i++) { headings[i] = Heading("Creature care heading " + i); bodies[i] = Body("Creature care notes " + i); }
            SetVisible(false);
        }
        public void SetVisible(bool visible) => Scroll.gameObject.SetActive(visible);
        public void Refresh(CreatureDefinition species, SpeciesResearch research, bool reset)
        {
            float width = Scroll.viewport.rect.width, y = 0, gap = view.Definition.creatureParagraphGap, sectionGap = view.Definition.creatureSectionGap;
            UnlockedStages = research.UnlockedStages(species);
            Loc.Set(overviewHeading, "ui.encyclopedia.creature.overview"); PlaceHeading(overviewHeading);
            string biography = !string.IsNullOrEmpty(species.biography) ? species.biography : "creature.biography." + species.name.ToLowerInvariant();
            Overview.text = !string.IsNullOrEmpty(species.biography) || Loc.Has(biography) ? Loc.Resolve(biography)
                : Loc.Format("ui.encyclopedia.creature.introduction", species.DisplayName);
            PlaceBody(Overview); y += sectionGap;
            Loc.Set(factsHeading, "ui.encyclopedia.creature.facts"); PlaceHeading(factsHeading);
            float padding = view.Definition.creatureFactsPadding, column = (width - 3 * padding) * .5f, rowY = padding;
            string[] values = { species.Territory, species.Origin, Loc.Enum(species.DietCategory), Loc.Enum(species.HabitatCategory) };
            for (int row = 0; row < 2; row++)
            {
                float height = 0;
                for (int side = 0; side < 2; side++)
                {
                    int i = row * 2 + side; float x = padding + side * (column + padding);
                    Loc.Set(factLabels[i], factIds[i]); factLabels[i].font = LocalizationFonts.For(view.Definition.font, factLabels[i].text);
                    SetRect(factLabels[i].rectTransform, x, rowY, column, view.Definition.smallSize + 12);
                    factValues[i].text = values[i]; Fit(factValues[i], column);
                    SetRect(factValues[i].rectTransform, x, rowY + factLabels[i].rectTransform.rect.height + 4, column, factValues[i].rectTransform.rect.height);
                    height = Mathf.Max(height, factLabels[i].rectTransform.rect.height + 4 + factValues[i].rectTransform.rect.height);
                }
                rowY += height + padding;
            }
            SetRect(facts, 0, y, width, rowY); y += rowY + sectionGap;
            Loc.Set(researchHeading, "ui.encyclopedia.creature.research"); PlaceHeading(researchHeading);
            Loc.Set(Knowledge, "ui.encyclopedia.creature.progress", research.Progress(species), UnlockedStages, SpeciesResearch.StageCount, species.rating);
            PlaceBody(Knowledge);
            SetRect(progress, 0, y, width, view.Definition.creatureProgressHeight);
            SetRect(progressFill.rectTransform, 0, 0, width * Mathf.Clamp01(research.Progress(species) / 100), progress.rect.height);
            progressFill.gameObject.SetActive(research.Progress(species) > 0); y += progress.rect.height + gap;
            Loc.Set(nextDiscovery, UnlockedStages == SpeciesResearch.StageCount ? "ui.encyclopedia.creature.complete" : "ui.encyclopedia.creature.next", research.NextDiscovery(species));
            PlaceBody(nextDiscovery); y += sectionGap;
            for (int i = 0; i < headings.Length; i++)
            {
                Loc.Set(headings[i], sectionIds[i]); PlaceHeading(headings[i]);
                if (i < UnlockedStages) { Loc.Set(bodies[i], null); bodies[i].text = research.DiscoveryDescription(species, i + 1); }
                else Loc.Set(bodies[i], "ui.encyclopedia.creature.locked", research.Rules.Threshold(i + 1));
                bodies[i].color = i < UnlockedStages ? view.Definition.text : view.Definition.disabled;
                PlaceBody(bodies[i]); y += sectionGap;
            }
            Scroll.content.sizeDelta = new Vector2(width, Mathf.Max(Scroll.viewport.rect.height, y)); view.UpdateScroll(Scroll, reset);
            void PlaceHeading(Text heading)
            {
                heading.font = LocalizationFonts.For(view.Definition.font, heading.text);
                var rect = (RectTransform)heading.transform.parent;
                SetRect(rect, 0, y, width, view.Definition.headingSize + 16); y += rect.rect.height + gap;
            }
            void PlaceBody(Text text)
            {
                Fit(text, width); text.rectTransform.anchoredPosition = new Vector2(0, -y); y += text.rectTransform.rect.height + gap;
            }
        }
        private Text Heading(string name) => view.SectionHeading(Scroll.content, name, new Rect(0, 0, 576, 50));
        private Text Body(string name, int size = 0)
        {
            var text = view.Label(Scroll.content, name, new Rect(0, 0, 576, 100), size);
            text.verticalOverflow = VerticalWrapMode.Overflow; return text;
        }
        private void Fit(Text text, float width)
        {
            text.font = LocalizationFonts.For(view.Definition.font, text.text);
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(text.preferredHeight) + text.fontSize * .5f);
        }
        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        { rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); }
    }
}
