using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Shared flowing sections and metric cards for handbook articles and live park reports.</summary>
    public sealed class DatabaseArticlePresentation
    {
        private sealed class Item
        {
            internal RectTransform Rect;
            internal Func<float, float> Height;
            internal float Gap;
        }
        public sealed class Metrics
        {
            public Text[] Labels { get; }
            public Text[] Values { get; }
            internal RectTransform Rect;
            internal int Columns;
            internal Metrics(int count) { Labels = new Text[count]; Values = new Text[count]; }
        }
        public ScrollRect Scroll { get; }
        public RectTransform Content => Scroll.content;
        private readonly DatabaseScreen view;
        private readonly List<Item> items = new List<Item>();
        private float measuredWidth = -1, measuredScale = -1;
        public DatabaseArticlePresentation(DatabaseScreen view, string name, Rect area)
        {
            this.view = view; Scroll = view.CreateScrollArea(view.Content, name, area);
            UILayoutElement.Attach((RectTransform)Scroll.transform).RefreshLayout = () => {
                if (!Mathf.Approximately(measuredWidth, Scroll.viewport.rect.width)
                    || !Mathf.Approximately(measuredScale, Scroll.transform.lossyScale.y)) Refresh();
            };
        }
        public void SetVisible(bool visible) => Scroll.gameObject.SetActive(visible);
        public Text Heading(string name, string key)
        {
            var label = view.SectionHeading(Content, name, new Rect(0, 0, 576, 50), key);
            var rect = (RectTransform)label.transform.parent;
            Add(rect, width => { label.font = LocalizationFonts.For(view.Definition.font, label.text); return view.Definition.headingSize + 16; }, view.Definition.articleSectionGap);
            return label;
        }
        public Text Paragraph(string name, string key = null, bool centered = false, int size = 0)
        {
            var label = view.Label(Content, name, new Rect(0, 0, 576, 100), size);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            if (centered) label.alignment = TextAnchor.UpperCenter;
            if (!string.IsNullOrEmpty(key)) Loc.Set(label, key);
            Add(label.rectTransform, width => Fit(label, width), view.Definition.articleParagraphGap);
            return label;
        }
        public Metrics Card(string name, int columns, params string[] labels)
        {
            var card = new Metrics(labels.Length) { Columns = Mathf.Max(1, columns) };
            card.Rect = ManagementWidgets.Rect(Content, name, Vector2.zero, Vector2.one);
            var trim = card.Rect.gameObject.AddComponent<LoadingScreenRoundedGraphic>(); trim.color = view.Definition.gold;
            trim.radius = 16; trim.outline = 2; trim.raycastTarget = false; UIThemeElement.Mark(trim.gameObject, UIThemeRole.Ignore);
            for (int i = 0; i < labels.Length; i++)
            {
                card.Labels[i] = view.Label(card.Rect, name + " label " + i, Rect.zero, view.Definition.smallSize);
                card.Labels[i].color = view.Definition.gold; card.Labels[i].alignment = TextAnchor.MiddleCenter;
                Loc.Set(card.Labels[i], labels[i]);
                card.Values[i] = view.Label(card.Rect, name + " value " + i, Rect.zero);
                card.Values[i].alignment = TextAnchor.UpperCenter; card.Values[i].verticalOverflow = VerticalWrapMode.Overflow;
            }
            Add(card.Rect, width => MeasureCard(card, width), view.Definition.articleParagraphGap); return card;
        }
        public RectTransform Custom(string name, Func<float, float> height)
        {
            var rect = ManagementWidgets.Rect(Content, name, Vector2.zero, Vector2.one);
            Add(rect, height, view.Definition.articleParagraphGap); return rect;
        }
        private void Add(RectTransform rect, Func<float, float> height, float gap)
            => items.Add(new Item { Rect = rect, Height = height, Gap = items.Count == 0 ? 0 : gap });
        public void Refresh(bool reset = false)
        {
            float width = Scroll.viewport.rect.width, y = 0;
            measuredWidth = width; measuredScale = Scroll.transform.lossyScale.y;
            foreach (var item in items)
            {
                if (!item.Rect.gameObject.activeSelf) continue;
                y += item.Gap;
                item.Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                float height = item.Height(width);
                item.Rect.anchoredPosition = new Vector2(0, -y);
                item.Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height); y += height;
            }
            Content.sizeDelta = new Vector2(width, Mathf.Max(Scroll.viewport.rect.height, y + view.Definition.articleParagraphGap));
            view.UpdateScroll(Scroll, reset);
        }
        private float MeasureCard(Metrics card, float width)
        {
            float padding = view.Definition.articleCardPadding, y = padding;
            for (int first = 0; first < card.Values.Length; first += card.Columns)
            {
                int columns = Mathf.Min(card.Columns, card.Values.Length - first);
                float column = (width - (columns + 1) * padding) / columns;
                float row = 0;
                for (int side = 0; side < card.Columns && first + side < card.Values.Length; side++)
                {
                    int i = first + side; float x = padding + side * (column + padding);
                    float labelHeight = Fit(card.Labels[i], column, .5f), valueHeight = Fit(card.Values[i], column, .5f);
                    card.Labels[i].rectTransform.anchoredPosition = new Vector2(x, -y);
                    card.Values[i].rectTransform.anchoredPosition = new Vector2(x, -(y + labelHeight + 4));
                    row = Mathf.Max(row, labelHeight + 4 + valueHeight);
                }
                y += row + padding;
            }
            return y;
        }
        private float Fit(Text label, float width, float paddingLines = 1)
        {
            label.font = LocalizationFonts.For(view.Definition.font, label.text);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float height = Mathf.Ceil(label.preferredHeight) + label.fontSize * paddingLines;
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height); return height;
        }
    }
}
