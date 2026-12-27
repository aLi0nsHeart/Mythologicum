using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private static void CaptureAerialLinks(Dictionary<CreatureAgent, SavedActor> actors, List<CreatureAgent> creatures)
        {
            foreach (var entry in actors)
            {
                var hunter = entry.Key.CapturedBy;
                if (hunter?.FlightState?.Cargo != entry.Key || hunter.FlightState.HuntPhase == AerialHuntPhase.None) continue;
                int index = creatures.IndexOf(hunter);
                if (index < 0 || !actors.TryGetValue(hunter, out var saved) || !saved.hasAerialHunt) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
                entry.Value.capturedByAerial = true; entry.Value.captureHunter = index;
            }
        }
        private void ValidateAerialLinks(ParkSaveData data, SquareBuildGrid checkGrid)
        {
            var all = new List<SavedActor>(data.creatures); all.AddRange(data.staff); all.AddRange(data.visitors);
            var claims = new HashSet<int>(); var homes = new HashSet<Vector2Int>();
            foreach (var actor in all)
            {
                if (actor.capturedByAerial && (actor.capturedByAquatic || actor.hasAquaticHunt || actor.hasAerialHunt
                    || actor.captureHunter < 0 || actor.captureHunter >= data.creatures.Count || !claims.Add(actor.captureHunter)
                    || !data.creatures[actor.captureHunter].hasAerialHunt || ReferenceEquals(actor, data.creatures[actor.captureHunter])
                    || actor.sedation > 0 || actor.shelterSleeping || actor.attraction?.insideInterior == true || actor.attraction?.insideViewingRoom == true))
                    throw new InvalidDataException(Loc.Text("flight.save.invalid"));
                if (actor.hasFlightNest)
                {
                    var species = Species(actor.species);
                    if (species == null || !species.Flight.canFly || !homes.Add(actor.flightNest)
                        || species.Flight.requiresTreeNest && !data.trees.Contains(actor.flightNest)
                        || data.shelters == null || !data.shelters.Exists(s => s.kind == ConstructedShelterKind.Nest && s.cell == actor.flightNest))
                        throw new InvalidDataException(Loc.Text("flight.save.invalid"));
                }
                if (actor.flightSleeping && !actor.hasFlightNest) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
            }
            for (int i = 0; i < data.creatures.Count; i++)
            {
                var actor = data.creatures[i]; var hunt = actor.aerialHunt;
                if (!actor.hasAerialHunt) continue;
                var species = Species(actor.species);
                if (hunt == null || species == null || !species.Flight.canFly || !species.HuntsPrey || !species.Flight.swoopHunting
                    || actor.hasAquaticHunt || actor.capturedByAquatic || actor.capturedByAerial || actor.sedation > 0 || actor.flightSleeping
                    || !Enum.IsDefined(typeof(AerialHuntPhase), hunt.phase) || hunt.phase == AerialHuntPhase.None
                    || !Finite(hunt.remaining) || hunt.remaining < 0 || hunt.remaining > 100000
                    || !Finite(hunt.landing.x) || !Finite(hunt.landing.y) || !Finite(hunt.landing.z)
                    || !checkGrid.Contains(checkGrid.WorldToCell(hunt.landing)) || hunt.mealReady == claims.Contains(i))
                    throw new InvalidDataException(Loc.Text("flight.save.invalid"));
            }
            foreach (var actor in data.staff) if (actor.hasAerialHunt || actor.hasFlightNest) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
            foreach (var actor in data.visitors) if (actor.hasAerialHunt || actor.hasFlightNest) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
        }
        private void RestoreAerialLinks(ParkSaveData data, Dictionary<SavedActor, CreatureAgent> restored, List<CreatureAgent> creatures)
        {
            var captured = new Dictionary<int, CreatureAgent>();
            foreach (var entry in restored) if (entry.Key.capturedByAerial) captured.Add(entry.Key.captureHunter, entry.Value);
            for (int i = 0; i < data.creatures.Count; i++)
            {
                var hunt = data.creatures[i].aerialHunt; if (!data.creatures[i].hasAerialHunt) continue;
                captured.TryGetValue(i, out var prey);
                if (!creatureWorld.RestoreAerialHunt(creatures[i], prey, hunt)) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
            }
        }
    }
}
