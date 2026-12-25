using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mythologicum
{
    internal enum OverviewMood { Calm, Happy, Unhappy, Agitated, Scared }

    /// <summary>Temporary screen-space labels. The game camera and actor simulation are read-only here.</summary>
    internal sealed class ParkOverview
    {
        private const float Width = 194, Height = 56, Gap = 5, Tail = 22;
        private readonly RectTransform root;
        private readonly Canvas canvas;
        private readonly GameHudPresentation hud;
        private readonly List<Subject> visible = new List<Subject>();
        private readonly List<(Rect box, Rect pointer)> occupied = new List<(Rect, Rect)>();
        private readonly Dictionary<CreatureDefinition, CreaturePreview> portraits = new Dictionary<CreatureDefinition, CreaturePreview>();
        private readonly List<Bubble> bubbles = new List<Bubble>();
        private readonly List<OverviewMoodGraphic> markers = new List<OverviewMoodGraphic>();
        private int markerCount;
        private Vector2 area;

        private struct Subject
        {
            public CreatureAgent actor;
            public VisitorAgent visitor;
            public StaffAgent staff;
            public CreaturePreview preview;
            public Vector2 head;
            public OverviewMood mood;
            public int Activity => visitor != null ? (int)visitor.Activity : staff != null ? (int)staff.Task : (int)actor.Activity;
            public string ActivityName => visitor != null ? Loc.Enum(visitor.Activity) : staff != null ? Loc.Enum(staff.Task)
                : actor.Activity == CreatureActivity.SeekingLand ? Loc.Text("ui.overview.seeking_land") : Loc.Enum(actor.Activity);
            public string Identity => visitor != null ? visitor.TypeSettings.DisplayName : staff != null ? staff.DisplayRole : actor.Definition.DisplayName;
            public string Name => visitor != null ? "Visitor bubble" : staff != null ? "Staff bubble" : "Creature bubble";

            public Sprite Icon(GameHudDefinition art)
            {
                if (staff != null) return staff.Role == StaffRole.Mercenary ? art.mercenaries
                    : staff.Role == StaffRole.Zookeeper ? art.zookeepers : art.research;
                if (visitor == null) return art.creatures;
                switch (visitor.Type)
                {
                    case VisitorType.Children: return art.children;
                    case VisitorType.Wonderlust: return art.wonderlust;
                    case VisitorType.Adventurers: return art.adventurers;
                    default: return art.thrillSeekers;
                }
            }
        }

        public ParkOverview(Canvas canvas, GameHudPresentation hud)
        {
            this.canvas = canvas;
            this.hud = hud;
            root = ManagementWidgets.Rect(canvas.transform, "Park status bubbles", Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.SetAsFirstSibling();
            // Isolate moving labels from the static HUD. No raycaster, so inspection and building still work.
            root.gameObject.AddComponent<Canvas>();
        }

        public void Dispose() { if (root != null) Object.Destroy(root.gameObject); }
        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        public void Refresh(Camera camera, CreatureWorld creatures, StaffWorld personnel, VisitorWorld guests)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            var screen = root.rect.size;
            area = screen;
            area.y -= hud.TopBar.rect.height + Gap;
            var mouse = Mouse.current;
            Vector2 cursor = mouse != null ? (Vector2)camera.ScreenToViewportPoint(mouse.position.ReadValue()) * screen : -screen;
            int focus = -1;
            float closest = 24 * 24;
            for (int i = 0; i < creatures.Agents.Count; i++)
            {
                var actor = creatures.Agents[i];
                if (actor == null || !actor.CountsTowardsParkTotal || !actor.gameObject.activeInHierarchy) continue;
                // The shared cache is keyed by asset name. Avoid retrieving a Unity name string per actor per frame.
                if (!portraits.TryGetValue(actor.Definition, out var preview))
                {
                    CreaturePreviewCache.TryGet(actor.Definition, out preview);
                    portraits.Add(actor.Definition, preview);
                }
                Add(new Subject { actor = actor, preview = preview, mood = CreatureMood(actor) });
            }
            for (int i = 0; i < personnel.Staff.Count; i++)
            {
                var worker = personnel.Staff[i];
                if (worker == null || !Present(worker.Actor)) continue;
                var actor = worker.Actor;
                bool afraid = worker.Task == StaffTask.Fleeing || actor.CapturedBy != null
                    || (actor.Vitals.Fear > 0 && actor.Vitals.Fear >= actor.Definition.fleeThreshold);
                Add(new Subject { actor = actor, staff = worker, mood = afraid ? OverviewMood.Scared
                    : worker.Task == StaffTask.Blocked ? OverviewMood.Agitated : OverviewMood.Calm });
            }
            for (int i = 0; i < guests.Visitors.Count; i++)
            {
                var visitor = guests.Visitors[i];
                if (visitor == null || !Present(visitor.Actor)) continue;
                bool afraid = visitor.Activity == VisitorActivity.Fleeing || visitor.Activity == VisitorActivity.Captured
                    || (visitor.Panicked && visitor.Actor.Vitals.Fear >= guests.Definition.panicFearThreshold);
                Add(new Subject { actor = visitor.Actor, visitor = visitor, mood = afraid ? OverviewMood.Scared
                    : Satisfaction(visitor.Mood.Satisfaction, 50) });
            }

            // Give the actor under the pointer first choice of space in a crowd.
            int previousCount = occupied.Count, previousMarkers = markerCount;
            occupied.Clear();
            markerCount = 0;
            if (focus >= 0) Place(visible[focus]);
            for (int i = 0; i < visible.Count; i++)
                if (i != focus) Place(visible[i]);
            for (int i = occupied.Count; i < previousCount; i++) bubbles[i].Root.gameObject.SetActive(false);
            for (int i = markerCount; i < previousMarkers; i++) markers[i].gameObject.SetActive(false);
            visible.Clear();

            void Add(Subject subject)
            {
                float half = subject.actor.Definition.bodyScale.y;
                float rise = subject.preview != null ? Mathf.Max(half, subject.preview.Size.y - half) : half;
                Vector3 point = camera.WorldToViewportPoint(subject.actor.transform.position + Vector3.up * rise);
                if (point.z < camera.nearClipPlane || point.z > camera.farClipPlane
                    || point.x < 0 || point.y < 0 || point.x > 1 || point.y > 1) return;
                subject.head = (Vector2)point * screen;
                float distance = (MarkerPosition(subject.head) - cursor).sqrMagnitude;
                if (distance < closest) { focus = visible.Count; closest = distance; }
                visible.Add(subject);
            }
        }

        private static bool Present(CreatureAgent actor) => actor != null && actor.Alive && actor.Health != null
            && actor.Health.Alive && actor.gameObject.activeInHierarchy;

        private Vector2 MarkerPosition(Vector2 head) => new Vector2(Mathf.Clamp(head.x, 11, area.x - 11),
            Mathf.Min(head.y + 11, area.y - 11));

        private static OverviewMood Satisfaction(float score, float threshold) => score < threshold
            ? OverviewMood.Unhappy : score >= 75 ? OverviewMood.Happy : OverviewMood.Calm;

        private static OverviewMood CreatureMood(CreatureAgent actor)
        {
            if (actor.Activity == CreatureActivity.Fleeing || actor.CapturedBy != null
                || (actor.Vitals.Fear > 0 && actor.Vitals.Fear >= actor.Definition.fleeThreshold)) return OverviewMood.Scared;
            if (actor.Wellbeing.Agitation > 0) return OverviewMood.Agitated;
            return Satisfaction(actor.Wellbeing.Happiness, actor.Definition.happinessThreshold);
        }

        private void Place(Subject subject)
        {
            // Offset a label at most one row. Beyond this, long crossing tails make the park unreadable.
            Vector2 head = subject.head;
            bool below = head.y + Tail + Height > area.y;
            float y = below ? head.y - Tail - Height : head.y + Tail;
            for (int row = 0; row < 2; row++, y += Height + Gap)
            {
                if (y < 0 || y + Height > area.y + .01f || (below && row > 0)) break;
                if (TryPlace(head.x) || TryPlace(head.x - Width * .48f) || TryPlace(head.x + Width * .48f)) return;
            }

            if (markerCount == markers.Count)
            {
                var marker = Graphic<OverviewMoodGraphic>(root, "Crowd mood", Vector2.zero, Vector2.one * 22);
                marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = Vector2.zero;
                marker.rectTransform.pivot = Vector2.one * .5f;
                marker.transform.SetAsFirstSibling();
                markers.Add(marker);
            }
            var badge = markers[markerCount++];
            badge.gameObject.SetActive(true);
            badge.rectTransform.anchoredPosition = MarkerPosition(head);
            badge.Show(subject.mood);

            bool TryPlace(float centre)
            {
                float x = Mathf.Clamp(centre - Width * .5f, Gap, area.x - Width - Gap);
                Rect rect = new Rect(x, y, Width + Gap, Height + Gap);
                // Reserve the leader too, so another label cannot cover it or have a line across its text.
                var pointer = new Rect(head.x - 6, below ? y + Height : head.y, 12, below ? Tail : y - head.y);
                foreach (var other in occupied)
                    if (rect.Overlaps(other.box) || rect.Overlaps(other.pointer) || pointer.Overlaps(other.box)) return false;
                if (occupied.Count == bubbles.Count) bubbles.Add(new Bubble(root, hud.Definition));
                bubbles[occupied.Count].Show(subject, rect.position, canvas.scaleFactor);
                occupied.Add((rect, pointer));
                return true;
            }
        }

        private static T Graphic<T>(Transform parent, string name, Vector2 offset, Vector2 size) where T : Graphic
        {
            var graphic = ManagementWidgets.Rect(parent, name, offset, size).gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore);
            return graphic;
        }

        private sealed class Bubble
        {
            public readonly RectTransform Root;
            private readonly GameHudDefinition art;
            private readonly OverviewBubbleGraphic frame;
            private readonly OverviewMoodGraphic mood;
            private readonly RawImage portrait;
            private readonly Image icon;
            private readonly Text identity, activity;
            private int actorId;
            private float textScale;
            private OverviewMood previousMood;
            private int previousActivity, language = -1;
            private static readonly string[] Moods = { "ui.overview.calm", "ui.overview.happy", "ui.overview.unhappy",
                "ui.overview.agitated", "ui.overview.scared" };

            public Bubble(RectTransform parent, GameHudDefinition art)
            {
                this.art = art;
                frame = Graphic<OverviewBubbleGraphic>(parent, "Actor bubble", Vector2.zero, new Vector2(Width, Height));
                Root = frame.rectTransform;
                Root.anchorMin = Root.anchorMax = Root.pivot = Vector2.zero;
                portrait = Graphic<RawImage>(Root, "Portrait", new Vector2(6, 6), Vector2.one * 44);
                icon = Graphic<Image>(Root, "Role", new Vector2(11, 10), Vector2.one * 32);
                icon.preserveAspect = true;
                icon.color = art.gold;
                mood = Graphic<OverviewMoodGraphic>(Root, "Mood", new Vector2(33, 31), Vector2.one * 26);
                identity = Label("Identity", 3, 21, art.gold);
                activity = Label("Activity", 28, 19, art.text);
            }

            private Text Label(string name, float y, int size, Color colour)
            {
                var label = Graphic<Text>(Root, name, new Vector2(61, y), new Vector2(Width - 68, 24));
                label.alignment = TextAnchor.MiddleLeft;
                label.color = colour;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 11;
                label.resizeTextMaxSize = label.fontSize = size;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.supportRichText = false;
                return label;
            }

            public void Show(Subject subject, Vector2 position, float scale)
            {
                Root.gameObject.SetActive(true);
                Root.anchoredPosition = position;
                frame.PointTo(subject.head - position);
                // Cached labels on a nested canvas can retain a previous resolution's font atlas size.
                if (textScale != scale)
                {
                    textScale = scale;
                    identity.SetVerticesDirty();
                    activity.SetVerticesDirty();
                }
                int id = subject.actor.GetInstanceID();
                bool changed = actorId != id || language != Loc.Revision;
                if (changed)
                {
                    actorId = id;
                    language = Loc.Revision;
                    Root.name = subject.Name;
                    portrait.texture = subject.preview?.Portrait;
                    portrait.gameObject.SetActive(portrait.texture != null);
                    icon.gameObject.SetActive(portrait.texture == null);
                    if (portrait.texture == null) icon.sprite = subject.Icon(art);
                    Caption(identity, subject.Identity);
                }
                if (!changed && previousMood == subject.mood && previousActivity == subject.Activity) return;
                previousMood = subject.mood;
                previousActivity = subject.Activity;
                mood.Show(subject.mood);
                Caption(activity, Loc.Format("ui.overview.state", Loc.Text(Moods[(int)subject.mood]), subject.ActivityName));
            }

            private void Caption(Text label, string text)
            {
                label.font = LocalizationFonts.For(art.font != null ? art.font : UITheme.BodyFont, text);
                label.text = text;
            }
        }
    }
}
