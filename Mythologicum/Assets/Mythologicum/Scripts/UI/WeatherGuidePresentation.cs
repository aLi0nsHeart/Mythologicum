using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Weather handbook sections with the same four sprites used by the report and HUD.</summary>
    public sealed class WeatherGuidePresentation
    {
        public ScrollRect Scroll { get; }
        private readonly DatabaseScreen view;
        private readonly Text introduction;
        private readonly WeatherIconView[] icons = new WeatherIconView[4];
        private readonly Text[] headings = new Text[4], descriptions = new Text[4];
        private static readonly string[] bodyIds = { "weather.guide.sunny", "weather.guide.rainy", "weather.guide.dry", "weather.guide.foggy" };
        public WeatherGuidePresentation(DatabaseScreen view)
        {
            this.view = view;
            Scroll = view.CreateScrollArea(view.Content, "Weather encyclopedia article", new Rect(12, 330, 606, 480));
            introduction = view.Label(Scroll.content, "Weather overview", new Rect(0, 0, 576, 110));
            // The article viewport clips the flowing paragraphs. Per-label truncation can
            // discard the final wrapped line with fonts whose baseline exceeds preferredHeight.
            introduction.verticalOverflow = VerticalWrapMode.Overflow;
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i] = WeatherIconView.Create(Scroll.content, "Weather guide icon " + i, new Rect(0, 0, 48, 48), view.Definition.gold, (WeatherKind)i);
                headings[i] = view.Label(Scroll.content, "Weather guide heading " + i, new Rect(72, 0, 504, 36), view.Definition.headingSize);
                descriptions[i] = view.Label(Scroll.content, "Weather guide explanation " + i, new Rect(72, 0, 504, 160));
                descriptions[i].verticalOverflow = VerticalWrapMode.Overflow;
            }
            SetVisible(false);
        }
        public void SetVisible(bool visible) => Scroll.gameObject.SetActive(visible);
        public void Refresh(bool reset)
        {
            float width = Scroll.viewport.rect.width;
            Loc.Set(introduction, "weather.guide.overview");
            introduction.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(60, Mathf.Ceil(introduction.preferredHeight) + introduction.fontSize));
            float y = introduction.rectTransform.rect.height + 28;
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i].Set((WeatherKind)i); ((RectTransform)icons[i].transform).anchoredPosition = new Vector2(0, -y);
                Loc.Set(headings[i], ParkWeather.NameId((WeatherKind)i));
                headings[i].rectTransform.anchoredPosition = new Vector2(72, -y);
                headings[i].rectTransform.sizeDelta = new Vector2(width - 72, Mathf.Max(54, Mathf.Ceil(headings[i].preferredHeight) + 12));
                float bodyTop = y + headings[i].rectTransform.rect.height + 8;
                Loc.Set(descriptions[i], bodyIds[i]);
                descriptions[i].rectTransform.anchoredPosition = new Vector2(72, -bodyTop);
                descriptions[i].rectTransform.sizeDelta = new Vector2(width - 72, descriptions[i].rectTransform.rect.height);
                float height = Mathf.Max(44, Mathf.Ceil(descriptions[i].preferredHeight) + descriptions[i].fontSize);
                descriptions[i].rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                y = bodyTop + height + 32;
            }
            Scroll.content.sizeDelta = new Vector2(width, Mathf.Max(Scroll.viewport.rect.height, y)); view.UpdateScroll(Scroll, reset);
        }
    }
}
