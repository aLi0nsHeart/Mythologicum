using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Localized handbook chapters presented as short, individually headed paragraphs.</summary>
    public sealed class HandbookArticlePresentation
    {
        private readonly DatabaseScreen view;
        private readonly List<Text> bodies = new List<Text>();
        private string current;
        private Text introduction;
        public DatabaseArticlePresentation Article { get; private set; }
        public IReadOnlyList<Text> Bodies => bodies;
        public string Text
        {
            get { var values = new List<string>(); foreach (var body in bodies) values.Add(body.text); return string.Join("\n\n", values); }
        }
        public HandbookArticlePresentation(DatabaseScreen view) => this.view = view;
        public void SetVisible(bool visible) { if (Article != null) Article.SetVisible(visible); }
        public void Refresh(string articleId, string summaryId, bool reset, params object[] arguments)
        {
            if (current != articleId)
            {
                if (Article != null) { Article.SetVisible(false); UnityEngine.Object.Destroy(Article.Scroll.gameObject); }
                current = articleId; bodies.Clear();
                Article = new DatabaseArticlePresentation(view, "Encyclopedia handbook article", view.Definition.handbookArticleRect);
                Article.Heading("Handbook overview heading", "ui.encyclopedia.creature.overview");
                introduction = Article.Paragraph("Handbook introduction");
                for (int i = 0; Loc.Has(articleId + ".section." + i + ".body"); i++)
                {
                    Article.Heading("Handbook section heading " + i, articleId + ".section." + i + ".heading");
                    bodies.Add(Article.Paragraph("Handbook section paragraph " + i));
                }
                // Custom guide entries can still supply an ordinary localized article.
                if (bodies.Count == 0) bodies.Add(Article.Paragraph("Handbook article paragraph"));
            }
            Article.SetVisible(true); Loc.Set(introduction, summaryId);
            for (int i = 0; i < bodies.Count; i++) Loc.Set(bodies[i], Loc.Has(articleId + ".section." + i + ".body")
                ? articleId + ".section." + i + ".body" : articleId, arguments);
            Article.Refresh(reset);
        }
    }
}
