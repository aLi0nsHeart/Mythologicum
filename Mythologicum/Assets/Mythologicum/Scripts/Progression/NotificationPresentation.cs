using System;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Letters use the shared database catalogue; selecting a letter reads it without moving the camera.</summary>
    public sealed class NotificationPresentation : IDisposable
    {
        private readonly GameObject letter, panel;
        private readonly DatabaseScreen view;
        private readonly NotificationInbox inbox;
        private readonly Action<Vector2Int> focus;
        private readonly Action opened;
        private readonly bool externalHud;
        private readonly Text mailLabel, title, summary, article;
        private readonly Button markAll, location;
        private int lastUnread = -1, revision = -1, languageRevision = -1, selectedId = -1;
        private ParkNotice reading;
        private int displayedLetter = -1;
        public bool IsOpen => panel.activeSelf;
        public Button LetterButton => letter.GetComponent<Button>();
        public DatabaseScreen View => view;
        public int SelectedLetterId => selectedId;
        public NotificationPresentation(Canvas canvas, NotificationInbox inbox, Action<Vector2Int> focus, Action opened = null, bool externalHud = false)
        {
            this.inbox = inbox; this.focus = focus; this.opened = opened; this.externalHud = externalHud;
            var button = ManagementWidgets.Button(canvas.transform, "park.notification_presentation.letters", Vector2.zero, new Vector2(64, 64), Toggle);
            letter = button.gameObject; var rect = (RectTransform)letter.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero; rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = new Vector2(266, 90);
            mailLabel = letter.GetComponentInChildren<Text>();
            if (!externalHud) { UIIcon.AttachStandalone(button, UIIconKind.Mail); UILayoutElement.Bind(rect, UILayoutBinding.MailIcon); }
            view = DatabaseScreen.Create(canvas, "Notification inbox", "park.notification_presentation.letters", Close); panel = view.gameObject;
            title = view.Label(view.Content, "Letter title", new Rect(0, 16, 630, 64), view.Definition.headingSize);
            title.alignment = TextAnchor.MiddleCenter; title.resizeTextForBestFit = true; title.resizeTextMaxSize = view.Definition.headingSize; title.resizeTextMinSize = 22;
            view.Banner(view.Content, new Rect(0, 100, 630, 96));
            summary = view.Label(view.Content, "Letter classification", new Rect(12, 214, 606, 48), view.Definition.smallSize);
            article = view.Label(view.Content, "Letter body", new Rect(12, 278, 606, 450));
            location = view.Button(view.Content, "Letter location", new Rect(12, 752, 410, 48), () =>
            { var notice = Selected(); if (notice != null && notice.hasLocation) { focus?.Invoke(notice.location); Close(); } });
            Loc.Set(location.GetComponentInChildren<Text>(true), "ui.database.view_location");
            markAll = view.Button(view.Content, "Mark all read", new Rect(12, 804, 410, 32), () => { inbox.MarkAllRead(); revision = -1; Refresh(); });
            Loc.Set(markAll.GetComponentInChildren<Text>(true), "park.notification_presentation.mark_all_read");
            Refresh();
        }
        public void Toggle()
        {
            if (IsOpen) { Close(); return; }
            opened?.Invoke(); reading = null; selectedId = -1; view.Open(); revision = -1; Refresh();
        }
        public void Close() { if (view != null) view.Close(); }
        private ParkNotice Selected()
        { return reading; }
        public void Refresh()
        {
            if (lastUnread != inbox.UnreadCount)
            {
                lastUnread = inbox.UnreadCount;
                if (lastUnread > 0) Loc.Set(mailLabel, "park.notification_presentation.mail_unread", lastUnread); else Loc.Set(mailLabel, "park.notification_presentation.mail");
                if (!externalHud) UIIcon.AttachStandalone(LetterButton, lastUnread > 0 ? UIIconKind.MailUnread : UIIconKind.Mail);
            }
            if (!IsOpen) return;
            bool changed = revision != inbox.Revision || languageRevision != Loc.Revision;
            if (!changed) return;
            RebuildNavigation(); RefreshLetter(); revision = inbox.Revision; languageRevision = Loc.Revision;
        }
        private void RebuildNavigation()
        {
            ManagementWidgets.Clear(view.Navigation);
            var category = view.Label(view.Navigation, "Unread category", new Rect(10, 0, 240, 44), view.Definition.navigationSize);
            Loc.Set(category, "ui.letters.unread"); category.color = view.Definition.gold;
            float y = 52;
            for (int i = inbox.Entries.Count - 1; i >= 0; i--)
            {
                var notice = inbox.Entries[i]; if (notice.read) continue;
                var entry = view.Button(view.Navigation, "Letter " + notice.id, new Rect(0, y, 250, 64), () =>
                { reading = notice.Copy(); selectedId = notice.id; inbox.MarkRead(notice.id); revision = -1; Refresh(); });
                entry.GetComponentInChildren<Text>(true).text = notice.LocalizedTitle;
                view.SelectRow(entry, selectedId == notice.id); y += 68;
            }
            view.NavigationHeight(y + 8);
        }
        private void RefreshLetter()
        {
            var notice = Selected();
            if (notice == null)
            {
                Loc.Set(title, inbox.UnreadCount > 0 ? "ui.letters.select" : "park.notification_presentation.no_unread_letters"); summary.text = "";
                view.SetReport(article, ""); location.gameObject.SetActive(false);
            }
            else
            {
                title.text = notice.LocalizedTitle;
                summary.text = notice.severity == ParkNoticeSeverity.Critical ? Loc.Text("park.notification.critical") : notice.severity == ParkNoticeSeverity.Warning ? Loc.Text("park.notification.warning") : "";
                view.SetReport(article, notice.LocalizedBody, displayedLetter != notice.id); displayedLetter = notice.id; location.gameObject.SetActive(notice.hasLocation);
            }
            markAll.interactable = inbox.UnreadCount > 0;
        }
        public void Dispose() { UnityEngine.Object.Destroy(letter); UnityEngine.Object.Destroy(panel); }
    }
}
