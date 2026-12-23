using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Compact encyclopedia-style fact sections. Built once; changing values reflows existing labels only.</summary>
    public sealed class PortraitInformation
    {
        public sealed class Field
        {
            public Text Heading { get; internal set; }
            public Text Value { get; internal set; }
            public Text Detail { get; internal set; }
            internal RectTransform Root, HeadingRow, Track, Fill, LeftDivider, RightDivider;
            internal int Row, Column, Span;
            internal float Weight, Progress;
            internal bool Visible = true;
        }
        private readonly CreaturePopupPresentation frame;
        private readonly RectTransform root;
        private readonly int columns;
        private readonly Dictionary<string, Field> fields = new Dictionary<string, Field>();
        private readonly List<int> rows = new List<int>();
        private bool dirty = true;
        private Vector2 lastSize;
        private int language = -1;
        public IReadOnlyDictionary<string, Field> Fields => fields;
        public string Text
        {
            get {
                var result = new StringBuilder();
                foreach (var field in fields.Values) if (field.Visible) {
                    result.AppendLine(field.Heading.text).AppendLine(field.Value.text);
                    if (!string.IsNullOrEmpty(field.Detail.text)) result.AppendLine(field.Detail.text);
                }
                return result.ToString();
            }
        }
        public PortraitInformation(CreaturePopupPresentation frame, int columns = 1)
        { this.frame = frame; root = frame.InformationContent; this.columns = Mathf.Max(1, columns); }
        public void Add(string id, string heading, int row, int column = 0, int span = 1, float weight = 1, bool meter = false)
        {
            var field = new Field { Row = row, Column = column, Span = span, Weight = Mathf.Max(.1f, weight) };
            field.Root = ManagementWidgets.Rect(root, "Portrait " + id + " section", Vector2.zero, Vector2.one);
            field.HeadingRow = ManagementWidgets.Rect(field.Root, id + " heading rules", Vector2.zero, Vector2.one);
            field.LeftDivider = Graphic(field.HeadingRow, "Left divider", frame.Definition.gold).rectTransform;
            field.Heading = Label(field.HeadingRow, id + " heading", frame.Definition.factHeadingFontSize);
            field.Heading.color = frame.Definition.gold; Loc.Set(field.Heading, heading);
            field.RightDivider = Graphic(field.HeadingRow, "Right divider", frame.Definition.gold).rectTransform;
            field.Value = Label(field.Root, id + " value", frame.Definition.bodyFontSize);
            field.Detail = Label(field.Root, id + " detail", frame.Definition.factDetailFontSize);
            if (meter) {
                field.Track = (RectTransform)Graphic(field.Root, id + " meter track", new Color(.05f, .025f, .02f, .65f)).transform;
                field.Fill = (RectTransform)Graphic(field.Track, id + " meter fill", frame.Definition.gold).transform;
            }
            fields.Add(id, field);
        }
        private Text Label(Transform parent, string name, int size)
        {
            var text = ManagementWidgets.Label(parent, name, Vector2.zero, Vector2.one, size);
            frame.StyleLabel(text, size); text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true; text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Min(text.fontSize, frame.Definition.factMinimumFontSize); return text;
        }
        private LoadingScreenRoundedGraphic Graphic(Transform parent, string name, Color color)
        {
            var graphic = ManagementWidgets.Rect(parent, name, Vector2.zero, Vector2.one).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            graphic.color = color; graphic.raycastTarget = false; UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore); return graphic;
        }
        public void Set(string id, string value, string detail = null, float progress = 0, bool visible = true)
        {
            var field = fields[id]; value = value ?? ""; detail = detail ?? "";
            if (field.Value.text != value) { field.Value.text = value; dirty = true; }
            if (field.Detail.text != detail) { field.Detail.text = detail; dirty = true; }
            if (field.Visible != visible) { field.Visible = visible; dirty = true; }
            if (!Mathf.Approximately(field.Progress, progress)) {
                field.Progress = progress;
                if (field.Fill != null) field.Fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    field.Track.rect.width * Mathf.Clamp01(progress));
            }
        }
        public void RefreshLayout()
        {
            if (!dirty && lastSize == root.rect.size && language == Loc.Revision) return;
            dirty = false; lastSize = root.rect.size; language = Loc.Revision; rows.Clear();
            var style = frame.Definition; float padding = style.factPadding, width = Mathf.Max(1, root.rect.width - padding * 2);
            foreach (var field in fields.Values) { field.Root.gameObject.SetActive(field.Visible); if (field.Visible && !rows.Contains(field.Row)) rows.Add(field.Row); }
            rows.Sort(); float weight = 0;
            foreach (int row in rows) weight += RowWeight(row);
            float height = Mathf.Max(1, root.rect.height - padding * 2 - style.factRowGap * Mathf.Max(0, rows.Count - 1)), y = padding;
            foreach (int row in rows) {
                float rowHeight = height * RowWeight(row) / Mathf.Max(.1f, weight);
                foreach (var field in fields.Values) if (field.Visible && field.Row == row) {
                    float step = (width + style.factColumnGap) / columns, fieldWidth = step * field.Span - style.factColumnGap;
                    Place(field.Root, new Rect(padding + field.Column * step, y, fieldWidth, rowHeight));
                    float headingHeight = Mathf.Min(style.factHeadingHeight, rowHeight * .45f);
                    Place(field.HeadingRow, new Rect(0, 0, fieldWidth, headingHeight));
                    float captionWidth = Mathf.Min(fieldWidth * .84f, field.Heading.preferredWidth + 12);
                    float captionX = (fieldWidth - captionWidth) * .5f, ruleWidth = Mathf.Max(0, captionX - 6);
                    Place(field.Heading.rectTransform, new Rect(captionX, 0, captionWidth, headingHeight));
                    Place(field.LeftDivider, new Rect(0, (headingHeight - style.factDividerHeight) * .5f, ruleWidth, style.factDividerHeight));
                    Place(field.RightDivider, new Rect(fieldWidth - ruleWidth, (headingHeight - style.factDividerHeight) * .5f, ruleWidth, style.factDividerHeight));
                    float top = headingHeight + style.factValueGap, available = Mathf.Max(1, rowHeight - top);
                    bool details = !string.IsNullOrEmpty(field.Detail.text); field.Detail.gameObject.SetActive(details);
                    float meterHeight = field.Track != null ? 9 : 0;
                    float valueHeight = details ? Mathf.Min(32, available * .4f) : available - meterHeight;
                    Place(field.Value.rectTransform, new Rect(0, top, fieldWidth, Mathf.Max(1, valueHeight)));
                    if (details) Place(field.Detail.rectTransform, new Rect(0, top + valueHeight + style.factValueGap, fieldWidth,
                        Mathf.Max(1, available - valueHeight - style.factValueGap - meterHeight)));
                    if (field.Track != null) {
                        Place(field.Track, new Rect(fieldWidth * .1f, rowHeight - 4, fieldWidth * .8f, 4));
                        Place(field.Fill, new Rect(0, 0, fieldWidth * .8f * Mathf.Clamp01(field.Progress), 4));
                    }
                }
                y += rowHeight + style.factRowGap;
            }
        }
        private float RowWeight(int row)
        { float weight = 0; foreach (var field in fields.Values) if (field.Visible && field.Row == row) weight = Mathf.Max(weight, field.Weight); return weight; }
        private static void Place(RectTransform rect, Rect area)
        { rect.anchoredPosition = new Vector2(area.x, -area.y); rect.sizeDelta = area.size; }
    }
}
