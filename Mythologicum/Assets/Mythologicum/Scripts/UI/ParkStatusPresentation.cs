using System;
using UnityEngine;
namespace Mythologicum
{
    /// <summary>Live HUD figures. Actor counts are sampled together at a bounded real-time interval.</summary>
    public sealed class ParkStatusPresentation : IDisposable
    {
        public GameHudPresentation View { get; }
        private readonly ParkEconomy economy;
        private readonly VisitorWorld visitors;
        private readonly CreatureWorld creatures;
        private readonly StaffWorld staff;
        private readonly int[] counts = new int[7], shown = { -1, -1, -1, -1, -1, -1, -1 };
        private float nextCensus, lastBalance = float.NaN;
        private int language = -1;
        public ParkStatusPresentation(Canvas canvas, ParkEconomy economy, VisitorWorld visitors, CreatureWorld creatures = null, StaffWorld staff = null)
        {
            this.economy = economy; this.visitors = visitors; this.creatures = creatures; this.staff = staff;
            View = GameHudPresentation.Attach(canvas); Refresh();
        }
        public void Refresh()
        {
            if (View == null) return;
            bool translated = language != Loc.Revision;
            if (lastBalance != economy.Balance || translated)
            { lastBalance = economy.Balance; Loc.Set(View.Counters[0], "ui.hud.funds_value", economy.Balance); }
            View.Stars.SetRating(visitors.Reputation.Stars);
            if (Time.unscaledTime < nextCensus && !translated) return;
            nextCensus = Time.unscaledTime + View.Definition.censusInterval; language = Loc.Revision;
            Array.Clear(counts, 0, counts.Length);
            foreach (var visitor in visitors.Visitors)
                if (visitor != null && visitor.Actor != null && visitor.Actor.Alive && visitor.Actor.Health != null && visitor.Actor.Health.Alive)
                {
                    int type = (int)visitor.Type;
                    if (type >= 1 && type <= 4) counts[type - 1]++;
                    else counts[4]++;
                }
            int legacy = counts[4]; counts[4] = 0;
            if (staff != null) foreach (var worker in staff.Staff)
                if (worker != null && worker.Actor != null && worker.Actor.Alive && worker.Actor.Health != null && worker.Actor.Health.Alive)
                { if (worker.Role == StaffRole.Zookeeper) counts[4]++; else if (worker.Role == StaffRole.Mercenary) counts[5]++; }
            if (creatures != null) foreach (var creature in creatures.Agents)
                if (creature != null && creature.Alive && creature.Health != null && creature.Health.Alive && !creature.ExternallyControlled) counts[6]++;
            for (int i = 0; i < counts.Length; i++)
                if (translated || shown[i] != counts[i])
                { shown[i] = counts[i]; View.Counters[i + 1].text = counts[i].ToString("N0", Loc.Culture); }
            View.SetVisitorTotal(counts[0] + counts[1] + counts[2] + counts[3] + legacy);
        }
        public void Dispose() { if (View != null) UnityEngine.Object.Destroy(View.gameObject); }
    }
}
