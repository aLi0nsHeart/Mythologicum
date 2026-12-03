using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Measured text pages without changing configured typography or requiring a scroll field.</summary>
    public static class UIReportPages
    {
        private static readonly char[] Whitespace = { ' ', '\n', '\t', '\r' };
        public static string Signature(Text text, string report) => report + "|" + Loc.Revision + "|"
            + (text.font != null ? text.font.GetInstanceID() : 0) + "|" + text.fontSize + "|" + text.fontStyle + "|"
            + text.lineSpacing + "|" + text.rectTransform.rect.size + "|" + text.pixelsPerUnit;

        public static void Split(Text text, string report, List<string> pages, bool includeLineSpacing = false)
        {
            pages.Clear(); string remaining = report ?? "";
            while (remaining.Length > 0)
            {
                int low = 1, high = remaining.Length, count = 1;
                while (low <= high)
                {
                    int middle = (low + high) / 2;
                    string candidate = remaining.Substring(0, middle);
                    if (Fits(text, candidate) && (!includeLineSpacing || FitsLayout(text, candidate))) { count = middle; low = middle + 1; }
                    else high = middle - 1;
                }
                if (count < remaining.Length)
                {
                    int whitespace = remaining.LastIndexOfAny(Whitespace, count - 1, count);
                    if (whitespace > count / 2) count = whitespace;
                    if (count > 1 && char.IsHighSurrogate(remaining[count - 1])) count--;
                    // Keep a surrogate pair intact even in an exceptionally tiny report box.
                    if (count == 1 && char.IsHighSurrogate(remaining[0]) && remaining.Length > 1 && char.IsLowSurrogate(remaining[1])) count = 2;
                }
                pages.Add(remaining.Substring(0, count).TrimEnd()); remaining = remaining.Substring(count).TrimStart();
            }
            if (pages.Count == 0) pages.Add("");
        }

        public static bool Fits(Text text, string value)
        {
            var settings = text.GetGenerationSettings(new Vector2(text.rectTransform.rect.width, 0));
            settings.verticalOverflow = VerticalWrapMode.Overflow; settings.textAnchor = TextAnchor.UpperLeft;
            var generator = text.cachedTextGeneratorForLayout; generator.Populate(value, settings);
            float top = 0, bottom = 0;
            foreach (var vertex in generator.verts) { top = Mathf.Max(top, vertex.position.y); bottom = Mathf.Min(bottom, vertex.position.y); }
            return (top - bottom + 1) / Mathf.Max(.01f, text.pixelsPerUnit) <= text.rectTransform.rect.height;
        }
        private static bool FitsLayout(Text text, string value)
        {
            var settings = text.GetGenerationSettings(new Vector2(text.rectTransform.rect.width, 0));
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            return text.cachedTextGeneratorForLayout.GetPreferredHeight(value, settings) / Mathf.Max(.01f, text.pixelsPerUnit) <= text.rectTransform.rect.height;
        }
    }
}
