# Expedition railway

New expedition centres in city parks snap to the decorative boundary, with their
public entrance facing into the park. The inward entrance still needs a public
path. This railway is outside the playable map and does not create visitor paths,
animal passages or enclosure fences. Internal visitor trams are reserved for a
possible Attractions DLC.

## Tracks and city

Each boundary centre creates two independent lines. The outgoing line turns
left along the front boulevard; the incoming line approaches from the right.
They follow different connecting streets and turn along the ring roads where
the next ring's streets are staggered.
Track meshes reveal progressively, with smoke at the
construction fronts. The route extends beyond the generated building rows.
Returning and departing trams use different lines.

Connecting streets are planned when the city is generated, before any stations
exist. Blocks fit between them with pavements at their sides. Each connecting
street runs straight through one row of buildings. Neighbouring rows offset
their connections, creating T junctions; every second row aligns again. Routes
can turn around park corners along the ring roads instead of cutting buildings.
Placing or demolishing a centre never removes buildings or rebuilds city meshes.
The city remains shared through the existing bounded mesh cache, independent of
station locations and railway settings. Only the cast-iron boundary opens around
the station, just as around park entrances.

## Missions and results

A launched expedition creates its departing tram immediately. It leaves the
station on the outward line, remains off-map during the mission, then returns on
the second line. Successful **and** failed expeditions return. Specimens, teams
and the result letter are released only at arrival. The arrival handler places
the tram at its station before the reward and letter are posted.

The existing mission timer is the source of truth for tram motion. Outward and
return travel fit inside that timer; there is no separate delivery countdown or
second reward queue. For very short missions, each leg is capped at 40% of the
mission's base duration so a mission still has time away from the city.

Multiple expeditions reserve departure and arrival spacing at their shared
station. Any queue time is included in the displayed mission duration. The map
reports queued departures and returning trams. The station cannot be demolished
while missions or docking trams still use it.

## Saves and older parks

Mission saves retain the real station reference, travel time and departure delay.
The loader resolves the station against restored building records; tram poses
are reconstructed from the saved timer without replaying launch events or
granting rewards. Capture provenance, acquired stock and the permanent 23-region
schema/migration marker are unchanged.

Existing centres in older saves keep their locations. Interior centres continue
to run ordinary expeditions without an outside railway; replace one with a new
boundary centre to use the tram presentation. Legacy parks without city borders
retain their old placement rules. Tracks restored from a save are fully built;
the visual construction sequence is not restarted on every load. Brief post-arrival
docking effects are visual only and are not persistent specimen deliveries.

## Designer settings / purchased model

Select `Assets/Mythologicum/Resources/Progression/ExpeditionRailway.asset`, or open
**Mythologicum > Gameplay > Balancing Tools > Expedition railway**.

- **Tram Prefab**, **Tram Scale**, **Tram Yaw** replace the temporary tram. The
  model should sit on the rails with its pivot at wheel/ground height and forward
  along local +Z; use yaw/scale to adapt it. Its colliders are disabled because it
  is an outside-world presentation, not a park navigation agent.
- **Travel Seconds**, **Headway Seconds** and **Docking Seconds** control motion
  and spacing. Active missions keep their saved timings after balancing edits.
- **Construction Seconds** controls progressive rail reveal. If a tram leaves
  immediately, construction is kept ahead of it.
- **Minimum Track Length**, **Segment Length**, **Sleeper Spacing**, **Track Gauge**,
  **Lane Separation** (at the station) and **Turn Radius** tune the outside geometry. Junction
  curves are limited by available space. The minimum route length also accounts
  for all city rows. Keep lane separation and gauge within the available roads.
- **Cross Street Spacing**, **Cross Street Width**, **Cross Street Jitter** and
  **Cross Street Stagger** in
  `Resources/Terrain/UrbanPark.asset` tune the city street network. Its seed is
  the city seed; station placement does not change it.
- Colours and smoke size/lifetime/interval are editable here. A single shared
  particle system handles puffs without instantiating an effect object per puff.
  Its shader is a Resources asset so it is included in player builds.

No tram prefab was present in the checkout when this system was implemented.
Assign the purchased prefab here after importing it; no mission code needs to
change. The temporary model is intentionally simple.
Geometry and model edits apply to newly created views; restart Play mode or reload
the park to rebuild existing station views with those settings.

## Testing

1. In a new city park, place an entrance and expedition centre on the boundary.
   Connect their inward entrances with paths and watch the tracks build outward.
2. Buy teams/permits and send expeditions to two regions. Watch departure spacing,
   then the returning line. Check that the letter and successful stock arrive
   when each tram docks.
3. Save while a tram is returning, reload and verify that it resumes without an
   early or duplicated reward. Check successful and failed results.
4. Load an older park with an interior centre and verify its original operation.

`Tests/Progression/Unity/ExpeditionRailwayNativeChecks.cs` exercises placement,
actual imported settings, all four park sides, opposite line directions,
staggered street clearance, unchanged city
meshes on station placement, smoke, concurrent missions,
arrival ordering, stock/provenance and production scene save/load. Run only in a
disposable `LocalCache` project using the setup in `Tests/README.md`.

Text results are in `Tests/Progression/RailwayValidation`. A rendered city/station
view is also captured by the native fixture for visual inspection.
