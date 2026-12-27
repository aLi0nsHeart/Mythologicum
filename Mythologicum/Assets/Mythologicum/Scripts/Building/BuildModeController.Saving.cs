using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private readonly List<SavedActor> inactiveCreatures = new List<SavedActor>();

        // Keep disabled animals out of the simulation, including guest sightings, alerts
        // and staff tasks. Restoring them is safe only while their old cell is usable.
        private void RefreshCreatureAvailability()
        {
            if (!DeveloperMode.Enabled)
            {
                for (int i = creatureWorld.Agents.Count - 1; i >= 0; i--)
                {
                    var actor = creatureWorld.Agents[i];
                    if (!actor.Alive || actor.ExternallyControlled || actor.Definition.active) continue;
                    staffWorld.CancelJobsFor(actor);
                    var saved = CaptureActor(actor);
                    // Nests, transport and jobs may change while this animal is off-map.
                    saved.hasMoveDestination = saved.hasTransportContainer = saved.hasFlightNest = false;
                    saved.flightSleeping = false;
                    inactiveCreatures.Add(saved);
                    creatureWorld.SuspendCreature(actor);
                }
            }
            for (int i = inactiveCreatures.Count - 1; i >= 0; i--)
            {
                var saved = inactiveCreatures[i];
                var definition = Species(saved.species);
                if (!definition.active && !DeveloperMode.Enabled) continue;
                if (!creatureWorld.CanOccupy(definition, saved.cell)) continue;
                if (!(DeveloperMode.Enabled ? creatureWorld.TrySpawnForTesting(definition, saved.cell, saved.visualVariant)
                    : creatureWorld.TrySpawn(definition, saved.cell, visualVariant: saved.visualVariant))) continue;
                RestoreActor(creatureWorld.Agents[creatureWorld.Agents.Count-1], saved);
                inactiveCreatures.RemoveAt(i);
            }
        }

        public ParkSaveData CapturePark()
        {
            RefreshSpecialEnclosures();
            Deliveries?.PrepareSnapshot();
            creatureWorld.PrepareAquaticSnapshot();
            creatureWorld.PrepareAerialSnapshot();
            var actorSaves = new Dictionary<CreatureAgent, SavedActor>();
            var savedCreatures = new List<CreatureAgent>();
            var data = new ParkSaveData { hasTutorial = Tutorial != null, tutorial = Tutorial?.Capture(), width = grid.Width, depth = grid.Depth, cellSize = grid.CellSize,
                balance = economy.Balance, income = economy.Income, expenses = economy.Expenses,
                unlimited = economy.UnlimitedFunds, savedAt = DateTime.UtcNow.ToString("O"),
                departedVisitors = visitorWorld.DepartedCount, lostVisitors = visitorWorld.LostCount };
            if (inactiveCreatures.Count > 0) data.inactiveCreatures = new List<SavedActor>(inactiveCreatures);
            data.terrain=grid.Terrain?.Capture();
            data.cityPark=grid.CityPark;
            data.hasConstructionPurchases = true;
            data.constructionPurchases = purchases.Capture();
            data.sceneryAnchors=grid.Scenery.Capture();
            data.hasWeather = true; data.weather = Weather.Capture();
            data.parkAlarmActive=visitorWorld.AlarmActive;
            data.pathKinds=new List<SavedPathKind>();
            data.highwalks=grid.Highwalks.Capture();
            data.hasHabitat = true; data.habitat = grid.Habitat.Capture();
            data.specialEnclosures = specialEnclosures?.Capture();
            data.aquariumTunnels=grid.Tunnels.Capture();
            data.waterTroughs = waterTroughs?.Capture(); data.shelters = shelters?.Capture();
            data.treeVisuals=trees.CaptureVisuals();
            data.enrichmentVisuals = new List<SavedEnrichmentVisual>();
            graves.Variants.Capture(data.enrichmentVisuals);
            scarecrows.Variants.Capture(data.enrichmentVisuals);
            data.generation=mapOptions?.Clone();data.rocks=rocks.Capture();
            data.rockVisuals=rocks.CaptureVisuals();
            data.decorations = decorations?.Capture();
            data.finance=economy.CaptureFinance();data.reputation=visitorWorld.Reputation.Capture();
            data.rejectedAdmissions=visitorWorld.RejectedAdmissions;data.expensiveServiceRefusals=visitorWorld.ExpensiveServiceRefusals;
            var camera = GetComponent<IsometricCameraController>();
            if (camera != null)
            {
                data.focus = camera.SavedFocus;
                data.yaw = camera.SavedYaw;
                data.zoom = camera.SavedZoom;
                data.tilt = camera.SavedTilt;
            }
            for (int x = 0; x < grid.Width; x++) for (int y = 0; y < grid.Depth; y++)
            {
                var cell = new Vector2Int(x,y);
                if (grid.ContentAt(cell) == BuildCellContent.Path && !grid.Tunnels.Contains(cell)&&!grid.Highwalks.Contains(cell)) data.paths.Add(cell);
                if(grid.ContentAt(cell)==BuildCellContent.Path&&grid.PathKindAt(cell)!=PathKind.Basic)data.pathKinds.Add(new SavedPathKind{cell=cell,kind=grid.PathKindAt(cell)});
                if (Environment.TreesAt(cell) > 0) data.trees.Add(cell);
                if (Environment.GravestonesAt(cell) > 0) data.graves.Add(cell);
                if (Environment.ScarecrowsAt(cell) > 0) data.scarecrows.Add(cell);
            }
            var records = buildingConstruction.Network.Records;
            data.progression = Progression.Capture(records);
            data.creatureDeliveries = Deliveries?.Capture(records, CaptureActor);
            data.nextCreatureDeliveryId = Deliveries?.LastDeliveryId ?? 0;
            foreach (var record in records)
            {
                var f = record.Footprint; var d = f.Definition;
                var ride = visitorWorld.CaptureRide(record);
                data.buildings.Add(new SavedBuilding { kind = d.kind, cell = f.Anchor, rotation = f.Rotation,
                    fenceMounted = f.IsFenceMounted,
                    garrisonInitialized=record.GarrisonInitialized,
                    speakerMuted=record.SpeakerMuted,
                    ride = ride, hasRide = ride != null,
                    width = d.width, depth = d.depth, height = d.height, door = d.entranceColumn,
                    price = record.Price, revenue = record.Revenue, expenses = record.Expenses, stock = record.FeedStock,
                    choices = record.CaptureChoices(), hasFinance = true, finance = record.CaptureFinance(),
                    research = staffWorld.ResearchTarget(record)?.name });
            }
            foreach (var edge in fences.Layout.Edges) data.fences.Add(CaptureFence(edge));
            foreach (var actor in creatureWorld.Agents)
            {
                if (!actor.Alive || actor.ExternallyControlled || Deliveries?.IsCargo(actor) == true) continue;
                var saved = CaptureActor(actor); saved.building = IndexOf(records, actor.SourceDispenser);
                var home = creatureWorld.CaptureValidShelterHome(actor);
                saved.hasShelterHome = home.HasValue; saved.shelterHome = home ?? default;
                saved.shelterSleeping = home.HasValue && actor.Activity == CreatureActivity.Sleeping && !actor.IsSedated && actor.CarriedBy == null;
                saved.shelterRetreat = home.HasValue && actor.ShelterRetreat;
                saved.retire = actor.RetirementRequested; saved.sedate = actor.SedationRequested;
                saved.aquaticHunt = creatureWorld.CaptureAquaticHunt(actor);
                saved.hasAquaticHunt = saved.aquaticHunt != null;
                saved.aerialHunt = creatureWorld.CaptureAerialHunt(actor);
                saved.hasAerialHunt = saved.aerialHunt != null;
                actorSaves.Add(actor, saved); savedCreatures.Add(actor);
                data.creatures.Add(saved);
            }
            foreach (var worker in staffWorld.Staff)
                if (worker.Actor.Alive) { var saved = CaptureActor(worker.Actor); saved.building = IndexOf(records, worker.Home); saved.mercenaryType=worker.MercenaryType;data.staff.Add(saved); actorSaves.Add(worker.Actor,saved); }
            foreach(var actor in savedCreatures)if(actor.CarriedBy!=null)
            {
                int index=0;
                foreach(var worker in staffWorld.Staff)if(worker.Actor.Alive)
                {if(worker.Actor==actor.CarriedBy){actorSaves[actor].hasStaffTransport=true;actorSaves[actor].staffCarrier=index;break;}index++;}
            }
            foreach (var guest in visitorWorld.Visitors)
                if (guest.Actor.Alive)
                {
                    var saved = CaptureActor(guest.Actor); saved.age = guest.Mood.Age; saved.satisfaction = guest.Mood.Satisfaction;
                    saved.patience = guest.Mood.VisitProgress; saved.leaving = guest.LeavingPark || guest.Mood.ShouldLeave;
                    saved.visitorType = guest.Type;
                    saved.hasSafetyShelter=guest.SafetyShelter!=null;saved.safetyShelter=IndexOf(records,guest.SafetyShelter);
                    saved.hasCrowdSeed = true; saved.crowdSeed = guest.CrowdSeed;
                    saved.observedSpecies = new List<string>(guest.ObservedSpecies);
                    saved.observedOrigins = new List<string>(guest.ObservedOrigins);
                    saved.observedSpecies.Sort(StringComparer.Ordinal); saved.observedOrigins.Sort(StringComparer.Ordinal);
                    saved.attraction = visitorWorld.CaptureAttraction(guest, records);
                    data.visitors.Add(saved);
                    actorSaves.Add(guest.Actor,saved);
                }
            CaptureAquaticLinks(actorSaves,savedCreatures);
            CaptureAerialLinks(actorSaves,savedCreatures);
            foreach (var species in creatureCatalog) data.research.Add(new SavedResearch { species = species.name, progress = staffWorld.Research.Progress(species) });
            return data;
        }
        private static int IndexOf(IReadOnlyList<ParkBuildingRecord> records, ParkBuildingRecord record)
        { for (int i = 0; i < records.Count; i++) if (records[i] == record) return i; return -1; }
        private SavedFence CaptureFence(FenceEdge edge)
        {
            var window = fences.Layout.WindowAt(edge);
            return new SavedFence { cell = edge.Start, alongX = edge.AlongX, kind = fences.Layout.KindAt(edge),
                gate = fences.Layout.IsGate(edge), health = fences.Layout.HealthAt(edge), window = window != null,
                windowPrice = window?.Price ?? 0, windowRevenue = window?.Revenue ?? 0, windowExpenses = window?.Expenses ?? 0,
                hasWindowFinance = window != null, windowFinance = window?.CaptureFinance() };
        }
        private void RestoreFenceWindow(FenceEdge edge, SavedFence saved, float minimumExpenses = 0)
        {
            if (!saved.window) return;
            if (!fences.Layout.TrySetWindow(edge, saved.windowPrice)) throw new InvalidDataException(Loc.Text("attraction.window.invalid_save"));
            var window = fences.Layout.WindowAt(edge);
            window.RestoreAccounts(saved.windowPrice, saved.windowRevenue, Mathf.Max(saved.windowExpenses, minimumExpenses));
            window.RestoreFinance(saved.hasWindowFinance ? saved.windowFinance : null);
        }
        private SavedActor CaptureActor(CreatureAgent actor) => new SavedActor { species = actor.Definition.name,
            personality = actor.PersonalityId,
            visualVariant = actor.VisualVariant,
            captureRegion=actor.CaptureRegion,
            hasWorldPosition = CaptureWorldPose(actor),
            worldPosition = actor.transform.position,
            cell = actor.CarriedBy != null ? actor.CarriedBy.Cell : CaptureWorldPose(actor) ? grid.WorldToCell(actor.transform.position) : actor.Cell,
            hasMoveDestination=actor.MoveRequestedDestination.HasValue,moveDestination=actor.MoveRequestedDestination??default,
            hasTransportContainer=actor.TransportRig!=null,containerAssembly=actor.TransportRig?.AssemblyProgress??0,
            containerUnpack=actor.TransportRig?.UnpackProgress??0,containerUnpacking=actor.TransportRig?.Unpacking??false,
            containerSource=actor.TransportRig?.SourceCell??actor.Cell,
            hunger = actor.Vitals.Hunger, thirst = actor.Vitals.Thirst, fear = actor.Vitals.Fear, energy = actor.Energy.Energy, health = actor.Health.Current,
            aquariumExposure = actor.AquariumExposure, invalidAquaticExposure = actor.InvalidAquaticExposure,
            happiness = actor.Wellbeing.Happiness, agitation = actor.Wellbeing.Agitation,
            sedation = actor.SedationRemaining, explored = actor.Exploration.AwakeSeconds,
            // In-flight attempts are consumed on load, so saving cannot grant another
            // immediate fence strike. Ordinary cooldowns keep their remaining duration.
            escapeCooldown = actor.EscapeIntent || actor.Activity == CreatureActivity.AttackingFence
                || actor.Activity == CreatureActivity.ClimbingFence || actor.Activity == CreatureActivity.PhasingFence
                || actor.Activity == CreatureActivity.FailedClimb || actor.Activity == CreatureActivity.FailedPhase || actor.Activity == CreatureActivity.FailedFlight
                || actor.Activity == CreatureActivity.BurrowingFence || actor.Activity == CreatureActivity.FailedBurrow
                ? Mathf.Max(actor.Definition.escapeRetrySeconds, actor.EscapeAfter - creatureWorld.SimulationTime)
                : Mathf.Max(0f, actor.EscapeAfter - creatureWorld.SimulationTime),
            fenceRetryCooldown = Mathf.Max(0f, actor.AttemptAfter - creatureWorld.SimulationTime),
            flightAltitude = creatureWorld.FlightAltitude(actor), lureCooldown = creatureWorld.CaptureLureCooldown(actor),
            pounceCooldown = creatureWorld.CapturePounceCooldown(actor),
            hasFlightNest = creatureWorld.CaptureFlightNest(actor).HasValue,
            flightNest = creatureWorld.CaptureFlightNest(actor) ?? default,
            flightSleeping = creatureWorld.CaptureFlightNest(actor).HasValue && actor.Activity == CreatureActivity.Sleeping,
            flightVelocity = actor.Definition.Flight.canFly ? actor.Motion.Velocity : Vector3.zero,
            hasSwimmingState = creatureWorld.HasSwimmingState(actor),
            swimmingBreath = creatureWorld.HasSwimmingState(actor) ? creatureWorld.SwimmingBreath(actor) : 0,
            swimmingVelocity = creatureWorld.HasSwimmingState(actor) ? actor.Motion.Velocity : Vector3.zero,
            scareCooldown = Mathf.Max(actor.Activity == CreatureActivity.Scaring ? actor.Definition.scareCooldownSeconds : 0f,
                actor.ScareAfter - creatureWorld.SimulationTime) };
        private static bool CaptureWorldPose(CreatureAgent actor) => !actor.ExternallyControlled
            && actor.CarriedBy == null && actor.CapturedBy == null
            && actor.Activity != CreatureActivity.ClimbingFence && actor.Activity != CreatureActivity.PhasingFence
            && actor.Activity != CreatureActivity.BurrowingFence;
        private void RestoreActor(CreatureAgent actor, SavedActor saved)
        {
            // Traversals resume on their saved logical safe-side cell. Persistent
            // shelter homes and settled sleep poses are restored after all features.
            actor.Cell = saved.cell;
            actor.CaptureRegion=CreatureTaxonomy.CanonicalCaptureRegion(saved.captureRegion);
            // Older parks have no individual trait and stay neutral instead of rerolling on each load.
            actor.SetPersonality(saved.personality);
            actor.transform.position = creatureWorld.ProjectAquaticPosition(actor,grid.CellCenter(saved.cell));
            if (!actor.ExternallyControlled && saved.hasWorldPosition)
                actor.transform.position = creatureWorld.ProjectAquaticPosition(actor, saved.worldPosition);
            actor.Vitals.Restore(actor.Definition.needsFood ? saved.hunger : actor.Definition.StartingHunger, saved.fear,
                actor.Definition.Thirst.needsWater ? saved.thirst : 0);
            actor.Energy = new CreatureEnergy(saved.energy);
            actor.AquariumExposure = saved.aquariumExposure; actor.InvalidAquaticExposure = saved.invalidAquaticExposure;
            actor.Health.Damage(Mathf.Max(0f, actor.Health.Maximum - Mathf.Max(1f, saved.health)));
            actor.Wellbeing.Restore(saved.happiness, saved.agitation); actor.Exploration.Tick(saved.explored);
            if (!actor.ExternallyControlled && saved.sedation > 0f) creatureWorld.Sedate(actor, saved.sedation);
            if(actor.CarriedBy!=null){actor.IsSedated=true;actor.SedationRemaining=Mathf.Max(.1f,saved.sedation);}
            if(saved.hasMoveDestination)actor.MoveRequestedDestination=saved.moveDestination;
            actor.EscapeAfter = creatureWorld.SimulationTime + Mathf.Max(0f, saved.escapeCooldown);
            actor.AttemptAfter = creatureWorld.SimulationTime + Mathf.Max(0f, saved.fenceRetryCooldown);
            actor.ScareAfter = creatureWorld.SimulationTime + Mathf.Max(0f, saved.scareCooldown);
            creatureWorld.RestoreFlightAltitude(actor, saved.flightAltitude);
            creatureWorld.RestoreLureCooldown(actor, saved.lureCooldown);
            creatureWorld.RestorePounceCooldown(actor, saved.pounceCooldown);
            if (saved.hasFlightNest && !creatureWorld.RestoreFlightNest(actor, saved.flightNest, saved.flightSleeping)) throw new InvalidDataException(Loc.Text("flight.save.invalid"));
            creatureWorld.RestoreFlightVelocity(actor, saved.flightVelocity);
            if (saved.hasSwimmingState) creatureWorld.RestoreSwimmingPose(actor,
                saved.hasWorldPosition ? saved.worldPosition : grid.CellCenter(saved.cell), saved.swimmingVelocity, saved.swimmingBreath);
        }
        public void ValidateSave(ParkSaveData data)
        {
            if (data.hasTutorial) {
                if (data.tutorial == null) throw new InvalidDataException(Loc.Text("tutorial.invalid_save"));
                TutorialController.Validate(data.tutorial);
            }
            if (data.hasWeather) ParkWeather.Validate(data.weather);
            ParkEconomy.ValidateSnapshot(data.finance);ParkReputation.ValidateSnapshot(data.reputation);
            if(data.rejectedAdmissions<0||data.expensiveServiceRefusals<0)throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_visitor_pricing_feedback"));
            if(data.width<1||data.depth<1||data.width>128||data.depth>128||!Finite(data.cellSize)||data.cellSize<.25f||data.cellSize>16f)
                throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.unsupported_saved_map_dimensions"));
            if (data.hasConstructionPurchases) ConstructionPurchases.Validate(data.constructionPurchases, data.width, data.depth);
            if(data.generation!=null&&(!data.generation.Validate(out _)||data.generation.width!=data.width||data.generation.depth!=data.depth))
                throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_generation_settings"));
            GridHeightField checkTerrain=null;
            if(data.version>=3){checkTerrain=new GridHeightField(data.width,data.depth,data.cellSize);checkTerrain.Restore(data.terrain);}
            var checkGrid = new SquareBuildGrid(grid.Origin, data.cellSize, data.width, data.depth,checkTerrain);
            checkGrid.CityPark=data.cityPark;
            SceneryPlacement.Validate(data,checkGrid);
            if (data.hasHabitat && data.habitat == null) throw new InvalidDataException(Loc.Text("habitat.terrain.invalid_save"));
            checkGrid.Habitat.Restore(data.hasHabitat ? data.habitat : null);
            SpecialEnclosureConstruction.ValidateSave(data.specialEnclosures, data.width, data.depth);
            var checkFences = new FenceLayout(checkGrid, fences.Layout.Rules);
            var network = new ParkBuildingNetwork(checkGrid, checkFences);
            network.RestoringSave = true;
            foreach (var saved in data.buildings)
            {
                var definition = SavedDefinition(saved,data.width,data.depth);
                if (saved.hasFinance)
                {
                    if (saved.finance == null) throw new InvalidDataException(Loc.Text("park.park_economy.invalid_saved_financial_window"));
                    ParkEconomy.ValidateSnapshot(saved.finance);
                }
                if (saved.hasRide && (!VisitorWorld.IsBatchRide(definition) || saved.ride == null))
                    throw new InvalidDataException(Loc.Text("attraction.save.invalid"));
                if (saved.hasRide) AttractionRideCycle.ValidateSave(saved.ride, definition.serviceSeconds, definition.attraction.boardingWindowSeconds);
                var footprint=new BuildingFootprint(definition,saved.cell,saved.rotation,saved.fenceMounted);
                if (!definition.requiresWater && checkGrid.Habitat.IsWater(footprint.AccessCell) || footprint.IsFenceMounted && !definition.IsAquariumAttraction && checkGrid.Habitat.IsWater(footprint.RearAccessCell))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_has_an_invalid_footprint"));
                var record=network.TryPlace(footprint);
                if (record == null)
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_has_an_invalid_footprint"));
                if(checkTerrain!=null&&footprint.RequiresFoundation&&!checkTerrain.RegisterFoundation(record,footprint))throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_foundation_is_not_flat"));
            }
            foreach (var cell in data.paths) if (!checkGrid.GroundWalkable(cell,true)||!checkGrid.TryOccupy(cell, BuildCellContent.Path)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_path"));
            if(data.pathKinds!=null)
            {
                var typed=new HashSet<Vector2Int>();
                foreach(var path in data.pathKinds)if(path==null||!data.paths.Contains(path.cell)||!typed.Add(path.cell)||!checkGrid.SetPathKind(path.cell,path.kind))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_path"));
            }
            foreach (var fence in data.fences)
            {
                if (!Enum.IsDefined(typeof(FenceKind), fence.kind) || fence.health <= 0f || !Finite(fence.health)
                    || !checkFences.TryAdd(new FenceEdge(fence.cell, fence.alongX), fence.kind))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_fence"));
                var edge = new FenceEdge(fence.cell, fence.alongX);
                if (fence.gate && !checkFences.TrySetGate(edge)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_fence"));
                if (fence.window && (fence.gate || !Finite(fence.windowPrice) || fence.windowPrice < 0
                    || !Finite(fence.windowRevenue) || fence.windowRevenue < 0 || !Finite(fence.windowExpenses) || fence.windowExpenses < 0
                    || !checkFences.TrySetWindow(edge, fence.windowPrice))) throw new InvalidDataException(Loc.Text("attraction.window.invalid_save"));
                if (fence.hasWindowFinance)
                {
                    if (!fence.window || fence.windowFinance == null) throw new InvalidDataException(Loc.Text("attraction.window.invalid_save"));
                    ParkEconomy.ValidateSnapshot(fence.windowFinance);
                }
            }
            checkGrid.Tunnels.Restore(data.aquariumTunnels);
            if(data.highwalks!=null)foreach(var highwalk in data.highwalks)if(!checkGrid.Highwalks.Add(highwalk,true))throw new InvalidDataException(Loc.Text("paths.highwalk.invalid_save"));
            foreach (var record in network.Records)
                if (record.Footprint.IsFenceMounted)
                {
                    foreach (var edge in record.Footprint.AttachmentEdges())
                        if (checkFences.IsGate(edge) || checkFences.HasWindow(edge))
                            throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_has_an_invalid_footprint"));
                    foreach (var cell in record.Footprint.Cells())
                        if (record.Footprint.Contains(cell + Vector2Int.right) && checkFences.HasFence(new FenceEdge(cell + Vector2Int.right, false))
                            || record.Footprint.Contains(cell + Vector2Int.up) && checkFences.HasFence(new FenceEdge(cell + Vector2Int.up, true)))
                            throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_has_an_invalid_footprint"));
                }
            var enrichment = new HashSet<Vector2Int>();
            foreach (var cell in data.trees)
                if ((!checkGrid.IsAvailable(cell)&&!checkGrid.Highwalks.Contains(cell)) || !enrichment.Add(cell)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_tree"));
            foreach (var cell in data.graves)
                if (!checkGrid.IsAvailable(cell) || !enrichment.Add(cell)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_gravestone"));
            if (data.scarecrows != null) foreach (var cell in data.scarecrows)
            {
                if (!checkGrid.IsAvailable(cell) || !enrichment.Add(cell)) throw new InvalidDataException(Loc.Text("park.save.invalid_scarecrow"));
                foreach (var record in network.Records)
                    if (record.Footprint.AccessCell == cell) throw new InvalidDataException(Loc.Text("park.save.scarecrow_blocks_entrance"));
            }
            if (data.enrichmentVisuals != null)
            {
                var cells = new HashSet<Vector2Int>(data.graves);
                if (data.scarecrows != null) cells.UnionWith(data.scarecrows);
                foreach (var visual in data.enrichmentVisuals)
                    if (visual == null || !cells.Remove(visual.cell) || string.IsNullOrEmpty(visual.prefab))
                        throw new InvalidDataException(Loc.Text("scenery.enrichment.invalid"));
            }
            var rockCells=new HashSet<Vector2Int>();
            if(data.rocks!=null)foreach(var cell in data.rocks)
            {
                if(!checkGrid.IsAvailable(cell)||!rockCells.Add(cell)||!enrichment.Add(cell))throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_rock"));
                foreach(var record in network.Records)if(record.Footprint.AccessCell==cell)throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.rock_blocks_a_saved_entrance"));
            }
            if(data.rockVisuals!=null)
            {
                var ids=new HashSet<Vector2Int>();
                foreach(var item in data.rockVisuals)
                    if(item==null||!rockCells.Contains(item.cell)||!ids.Add(item.cell)||string.IsNullOrEmpty(item.prefab))
                        throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_rock"));
            }
            if(data.treeVisuals!=null)
            {
                var ids=new HashSet<Vector2Int>();var treeCells=new HashSet<Vector2Int>(data.trees);
                foreach(var item in data.treeVisuals)if(item==null||!treeCells.Contains(item.cell)||!ids.Add(item.cell)||!Finite(item.height)||item.height<.1f||item.height>100||!Finite(item.yaw))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_tree_appearance"));
            }
            var troughCells = new HashSet<Vector2Int>();
            if (data.waterTroughs != null) foreach (var trough in data.waterTroughs)
            {
                if (trough == null || !checkGrid.IsAvailable(trough.cell) || !checkGrid.GroundWalkable(trough.cell)
                    || !enrichment.Add(trough.cell) || !troughCells.Add(trough.cell)
                    || !Finite(trough.stock) || trough.stock < 0 || !Finite(trough.expenses) || trough.expenses < 0
                    || SavedAccessReserved(network.Records, trough.cell))
                    throw new InvalidDataException(Loc.Text("habitat.save.invalid_water_trough"));
            }
            CreatureShelterRegistry.ValidateSaved(data.shelters, checkGrid);
            var shelterKinds = new Dictionary<Vector2Int, ConstructedShelterKind>();
            if (data.shelters != null) foreach (var shelter in data.shelters)
            {
                bool treeNest = shelter.kind == ConstructedShelterKind.Nest && data.trees.Contains(shelter.cell);
                if ((!treeNest && !enrichment.Add(shelter.cell)) || shelter.height > 0 && !treeNest || SavedAccessReserved(network.Records, shelter.cell))
                    throw new InvalidDataException(Loc.Text("habitat.shelter.invalid_save"));
                shelterKinds.Add(shelter.cell, shelter.kind);
            }
            var decorationCells = new HashSet<Vector2Int>();
            if (data.decorations != null) foreach (var saved in data.decorations)
            {
                var item = saved == null ? null : decorations.Get(saved.id);
                if (item == null || saved.rotation < 0 || saved.rotation > 3
                    || !Finite(saved.foodRecoveryRemaining) || saved.foodRecoveryRemaining < 0 || saved.foodRecoveryRemaining > 1000000
                    || !checkGrid.IsAvailable(saved.cell, item.aquariumOnly) || !DecorationConstruction.SuitableGround(checkGrid,item,saved.cell)
                    || !enrichment.Add(saved.cell) || checkGrid.Tunnels.BankReserved(saved.cell)
                    || SavedAccessReserved(network.Records, saved.cell)
                    || !checkGrid.TryOccupy(saved.cell, DecorationConstruction.Content(item), item.aquariumOnly))
                    throw new InvalidDataException(Loc.Text("decoration.save.invalid"));
                // Floor scenery does not occupy the swimming water column. Land scenery remains solid.
                if (!item.aquariumOnly && !item.isFoodPlant) decorationCells.Add(saved.cell);
            }
            if (data.inactiveCreatures != null)
                foreach (var saved in data.inactiveCreatures)
                    if (!ValidActor(saved, checkGrid, true, true) || Species(saved.species) == null ||
                        saved.hasFlightNest || saved.hasMoveDestination || saved.hasStaffTransport || saved.hasTransportContainer)
                        throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_creature_is_unavailable_or_invalid"));
            var transportWorkers=new HashSet<int>();
            foreach (var saved in data.creatures)
            {
                var species = saved == null ? null : Species(saved.species);
                if (species == null || !ValidActor(saved, checkGrid, allowBuilding: species.Flight.canFly || saved.capturedByAerial, allowWater: saved.hasStaffTransport||saved.capturedByAquatic || saved.capturedByAerial || species.Aquatic.canSwim || species.Flight.canFly)
                    || !saved.hasStaffTransport&&!saved.capturedByAquatic && !saved.capturedByAerial && (checkGrid.Habitat.IsWater(saved.cell) || species.Aquatic.waterOnly) && !species.Flight.canFly && !species.Aquatic.CanOccupy(checkGrid,saved.cell)
                    || !species.Flight.canFly && !saved.capturedByAerial && (rockCells.Contains(saved.cell) || troughCells.Contains(saved.cell) || decorationCells.Contains(saved.cell)))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_creature_is_unavailable_or_invalid"));
                if(saved.hasMoveDestination&&(!checkGrid.Contains(saved.moveDestination)||saved.sedation<=0||!species.Aquatic.CanOccupy(checkGrid,saved.moveDestination)))
                    throw new InvalidDataException(Loc.Text("transport.save.invalid"));
                if(saved.hasTransportContainer&&!saved.hasStaffTransport)throw new InvalidDataException(Loc.Text("transport.save.invalid"));
                if(saved.hasStaffTransport&&(saved.staffCarrier<0||saved.staffCarrier>=data.staff.Count||!transportWorkers.Add(saved.staffCarrier)
                    ||!saved.hasMoveDestination||!saved.hasTransportContainer||saved.sedation<=0||saved.capturedByAquatic||saved.capturedByAerial
                    ||data.staff[saved.staffCarrier]==null||data.staff[saved.staffCarrier].cell!=saved.cell
                    ||data.staff[saved.staffCarrier].building<0||data.staff[saved.staffCarrier].building>=data.buildings.Count
                    ||data.buildings[data.staff[saved.staffCarrier].building].kind!=BuildingKind.ZookeeperHut))
                    throw new InvalidDataException(Loc.Text("transport.save.invalid"));
                ValidateShelterHome(saved, species, checkGrid, shelterKinds, data.trees, data.graves, rockCells);
                if (saved.hasSwimmingState && (!species.Aquatic.canSwim || species.Flight.canFly)) throw new InvalidDataException(Loc.Text("swimming.save.invalid"));
            }
            var hired = new Dictionary<int,int>();
            foreach (var saved in data.staff)
            {
                if(saved==null||!Enum.IsDefined(typeof(MercenaryType),saved.mercenaryType))throw new InvalidDataException(Loc.Text("security.save.invalid_staff"));
                if(saved.building>=0&&saved.building<data.buildings.Count
                    &&(saved.mercenaryType==MercenaryType.Shotgunner&&data.buildings[saved.building].kind!=BuildingKind.MercenaryHQ
                    ||saved.mercenaryType==MercenaryType.Sniper&&data.buildings[saved.building].kind!=BuildingKind.Watchtower))
                    throw new InvalidDataException(Loc.Text("security.save.invalid_staff"));
                bool swimmingKeeper = saved != null && saved.building >= 0 && saved.building < data.buildings.Count
                    && SavedDefinition(data.buildings[saved.building],data.width,data.depth).kind == BuildingKind.ZookeeperHut
                    && data.progression?.technologies != null && Array.Exists(Progression.Rules.technologies,
                        technology => technology.keepersCanSwim && data.progression.technologies.Contains(technology.id));
                if (!ValidActor(saved, checkGrid, allowBuilding: saved?.capturedByAerial == true, allowWater: saved?.capturedByAquatic == true || saved?.capturedByAerial == true || swimmingKeeper) || saved.building < 0 || saved.building >= data.buildings.Count
                    || !saved.capturedByAerial && (rockCells.Contains(saved.cell)||troughCells.Contains(saved.cell)||decorationCells.Contains(saved.cell)) || saved.hasShelterHome || saved.shelterSleeping || saved.shelterRetreat
                    || !SavedDefinition(data.buildings[saved.building],data.width,data.depth).IsEmployeeBuilding) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_staff_home_or_employee"));
                hired.TryGetValue(saved.building, out int count); hired[saved.building] = count + 1;
                // A lowered hiring limit must not discard employees already hired in an older balance.
                // This is a corrupt-file guard, not the live hiring limit.
                if (count >= 1000000) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.too_many_saved_employees"));
            }
            var passengerSeats = new HashSet<string>();
            foreach (var saved in data.visitors)
            {
                if (saved == null) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_visitor"));
                if(saved.hasSafetyShelter&&(!data.parkAlarmActive||saved.safetyShelter<0||saved.safetyShelter>=data.buildings.Count
                    ||data.buildings[saved.safetyShelter].kind!=BuildingKind.Bunker))throw new InvalidDataException(Loc.Text("security.save.invalid_shelter"));
                VisitorWorld.ValidateAttractionSave(saved.attraction, network.Records, checkGrid, checkFences);
                bool insideRoom = (saved.attraction?.insideViewingRoom == true || saved.attraction?.insideInterior == true) && saved.attraction.building >= 0;
                if (insideRoom && saved.cell != saved.attraction.interior
                    || !ValidActor(saved, checkGrid, insideRoom || saved.capturedByAerial, saved.capturedByAquatic || saved.capturedByAerial || checkGrid.Tunnels.Contains(saved.cell) || insideRoom && saved.attraction?.insideInterior == true && saved.attraction.building>=0 && network.Records[saved.attraction.building].Footprint.Definition.IsAquariumAttraction) || !saved.capturedByAerial && (rockCells.Contains(saved.cell) || troughCells.Contains(saved.cell) || decorationCells.Contains(saved.cell))
                    || saved.hasShelterHome || saved.shelterSleeping || saved.shelterRetreat
                    || !Enum.IsDefined(typeof(VisitorType), saved.visitorType)
                    || !ValidInterestHistory(saved.observedSpecies) || !ValidInterestHistory(saved.observedOrigins))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_visitor"));
                if (saved.attraction?.hasInterior == true && saved.attraction.building >= 0
                    && !passengerSeats.Add(saved.attraction.building + ":" + saved.attraction.seat))
                    throw new InvalidDataException(Loc.Text("attraction.save.invalid"));
            }
            if (data.version < 2 && data.creatureDeliveries != null && data.creatureDeliveries.Count > 0)
                throw new InvalidDataException(Loc.Text("delivery.save.invalid"));
            CreatureDeliveryWorld.ValidateSaved(data.creatureDeliveries, data.nextCreatureDeliveryId, network.Records, checkGrid, id => Species(id) != null,
                actor => ValidActor(actor, checkGrid) && !rockCells.Contains(actor.cell) && !troughCells.Contains(actor.cell) && !decorationCells.Contains(actor.cell),
                actor => ValidActor(actor, checkGrid, allowWater: true) && !rockCells.Contains(actor.cell) && !troughCells.Contains(actor.cell) && !decorationCells.Contains(actor.cell));
            foreach (var saved in data.research) if (Species(saved.species) == null || !Finite(saved.progress)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_species_research"));
            ValidateAquaticLinks(data,checkGrid,checkFences);
            ValidateAerialLinks(data,checkGrid);
            if (!Finite(data.balance) || !Finite(data.income) || !Finite(data.expenses) || !Finite(data.zoom) || !Finite(data.yaw)
                || !Finite(data.focus.x) || !Finite(data.focus.y) || !Finite(data.focus.z)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_saved_finances_or_camera"));
            if(data.version>=2)Progression.Validate(data.progression,network.Records);
            if(data.parkAlarmActive&&(data.progression?.technologies==null||!Array.Exists(Progression.Rules.technologies,
                technology=>technology.unlockParkAlarm&&data.progression.technologies.Contains(technology.id))))
                throw new InvalidDataException(Loc.Text("security.save.invalid_shelter"));
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool SavedAccessReserved(IReadOnlyList<ParkBuildingRecord> records, Vector2Int cell)
        {
            foreach (var record in records)
                if (record.Footprint.AccessCell == cell || record.Footprint.IsFenceMounted && record.Footprint.RearAccessCell == cell) return true;
            return false;
        }
        private static void ValidateShelterHome(SavedActor actor, CreatureDefinition species, SquareBuildGrid checkGrid,
            Dictionary<Vector2Int, ConstructedShelterKind> constructed, List<Vector2Int> trees, List<Vector2Int> graves, HashSet<Vector2Int> rocks)
        {
            if (!actor.hasShelterHome)
            {
                if (actor.shelterSleeping || actor.shelterRetreat) throw new InvalidDataException(Loc.Text("habitat.save.invalid_shelter_home"));
                return;
            }
            var home = actor.shelterHome; var mode = species.Shelter.mode;
            bool valid = checkGrid.Contains(home) && (mode == CreatureShelterMode.Water || !checkGrid.Habitat.IsWater(home))
                && (mode == CreatureShelterMode.TreeCanopy || mode == CreatureShelterMode.TreeShade ? trees.Contains(home)
                    : mode == CreatureShelterMode.Gravestone ? graves.Contains(home)
                    : mode == CreatureShelterMode.StonePerch ? species.Flight.canFly && (rocks.Contains(home) || graves.Contains(home))
                    : mode == CreatureShelterMode.Cave ? constructed.TryGetValue(home, out var cave) && cave == ConstructedShelterKind.Cave
                    : mode == CreatureShelterMode.Burrow ? constructed.TryGetValue(home, out var burrow) && burrow == ConstructedShelterKind.Burrow
                        && CreatureBurrowing.CanDigGround(checkGrid, home)
                    : mode == CreatureShelterMode.Water && species.Aquatic.IsSwimmable(checkGrid,home));
            if (actor.shelterSleeping)
            {
                bool legacyShade = mode == CreatureShelterMode.TreeShade && (species.shelter == null || species.shelter.mode == CreatureShelterMode.Legacy);
                valid &= actor.sedation <= 0 && (mode == CreatureShelterMode.TreeShade
                    ? ConstructionRouteGraph.CellDistance(actor.cell, home) == 1 || legacyShade && actor.cell == home : actor.cell == home);
            }
            if (!valid) throw new InvalidDataException(Loc.Text("habitat.save.invalid_shelter_home"));
        }
        private static bool ValidInterestHistory(List<string> values)
        {
            if (values == null) return true; // Older saves have no observation history.
            if (values.Count > 10000) return false;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in values)
            {
                if (string.IsNullOrWhiteSpace(value) || value.Length > 256 || !unique.Add(value)) return false;
                foreach (char c in value) if (char.IsControl(c)) return false;
            }
            return true;
        }
        private static bool ValidActor(SavedActor saved, SquareBuildGrid checkGrid, bool allowBuilding = false, bool allowWater = false) => saved != null && checkGrid.Contains(saved.cell)
            &&(!saved.hasTransportContainer||checkGrid.Contains(saved.containerSource)&&Finite(saved.containerAssembly)&&saved.containerAssembly>=0&&saved.containerAssembly<=1
                &&Finite(saved.containerUnpack)&&saved.containerUnpack>=0&&saved.containerUnpack<=1)
            && (!saved.hasWorldPosition || Finite(saved.worldPosition.x) && Finite(saved.worldPosition.y) && Finite(saved.worldPosition.z)
                && checkGrid.WorldToCell(saved.worldPosition) == saved.cell)
            && CreatureTaxonomy.ValidCaptureRegion(saved.captureRegion)
            && Finite(saved.aquariumExposure) && saved.aquariumExposure>=0 && saved.aquariumExposure<=1000000
            && Finite(saved.invalidAquaticExposure) && saved.invalidAquaticExposure>=0 && saved.invalidAquaticExposure<=1000000
            && (allowWater || checkGrid.Highwalks.Contains(saved.cell)||!checkGrid.Habitat.IsWater(saved.cell)) && Finite(saved.thirst) && saved.thirst >= 0f && saved.thirst <= 100f
            && (allowBuilding || checkGrid.ContentAt(saved.cell) != BuildCellContent.Building) && Finite(saved.health) && saved.health > 0f
            && Finite(saved.hunger) && Finite(saved.fear) && Finite(saved.energy) && Finite(saved.sedation)
            && Finite(saved.happiness) && Finite(saved.agitation) && Finite(saved.age) && Finite(saved.satisfaction) && Finite(saved.patience) && Finite(saved.explored)
            && Finite(saved.escapeCooldown) && saved.escapeCooldown >= 0f
            && Finite(saved.fenceRetryCooldown) && saved.fenceRetryCooldown >= 0f
            && Finite(saved.scareCooldown) && saved.scareCooldown >= 0f
            && Finite(saved.flightAltitude) && saved.flightAltitude >= 0f
            && Finite(saved.lureCooldown) && saved.lureCooldown >= 0f
            && Finite(saved.pounceCooldown) && saved.pounceCooldown >= 0f
            && Finite(saved.flightVelocity.x) && Finite(saved.flightVelocity.y) && Finite(saved.flightVelocity.z) && saved.flightVelocity.sqrMagnitude <= 1000000
            && Finite(saved.swimmingBreath) && saved.swimmingBreath >= 0 && saved.swimmingBreath <= 1000000
            && Finite(saved.swimmingVelocity.x) && Finite(saved.swimmingVelocity.y) && Finite(saved.swimmingVelocity.z) && saved.swimmingVelocity.sqrMagnitude <= 1000000;
        private CreatureDefinition Species(string name) => Array.Find(creatureCatalog, d => d.name == name);
        private BuildingDefinition SavedDefinition(SavedBuilding saved,int mapWidth=-1,int mapDepth=-1)
        {
            var source = Array.Find(buildingCatalog, d => d.kind == saved.kind);
            if (source == null || saved.width < 1 || saved.depth < 1 || saved.width > (mapWidth<0?grid.Width:mapWidth) || saved.depth > (mapDepth<0?grid.Depth:mapDepth)
                || saved.fenceMounted && saved.kind != BuildingKind.PettingZoo && !source.HasFenceRoom
                || !Finite(saved.height) || saved.height <= 0f || !Finite(saved.price) || !Finite(saved.revenue) || !Finite(saved.expenses))
                throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.a_saved_building_type_is_unavailable_or_invalid"));
            // Clone settings so loading a footprint never changes the player's catalogue.
            var result = JsonUtility.FromJson<BuildingDefinition>(JsonUtility.ToJson(source));
            result.visualPrefab = source.visualPrefab;
            result.width = saved.width; result.depth = saved.depth; result.height = saved.height; result.entranceColumn = saved.door;
            return result;
        }
        private void RestorePark(ParkSaveData data)
        {
            try
            {
                ValidateSave(data);
                if (data.hasWeather) Weather.Restore(data.weather);
                creatureWorld.RestoringSave = true;
                buildingConstruction.Network.RestoringSave = true;
                if(grid.Terrain!=null)
                {
                    if(data.version>=3)grid.Terrain.Restore(data.terrain);
                    else grid.Terrain.ImportHeights(new float[(grid.Width+1)*(grid.Depth+1)]);
                }
                grid.Habitat.Restore(data.hasHabitat ? data.habitat : null);
                SelectTool(Tool.None);
                var restored = new List<ParkBuildingRecord>();
                var restoredCreatures = new List<CreatureAgent>();
                var restoredActors = new Dictionary<SavedActor,CreatureAgent>();
                foreach (var saved in data.buildings)
                {
                    if (!buildingConstruction.TryPlace(new BuildingFootprint(SavedDefinition(saved), saved.cell, saved.rotation, saved.fenceMounted))) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_building"));
                    var record = buildingConstruction.Network.Records[restored.Count]; restored.Add(record);
                    record.RestoreAccounts(saved.price, saved.revenue, saved.expenses, saved.stock);
                    record.SpeakerMuted=saved.speakerMuted;
                    record.RestoreFinance(saved.hasFinance ? saved.finance : null);
                    record.RestoreChoices(saved.choices);
                    if (saved.hasRide) visitorWorld.RestoreRide(record, saved.ride);
                }
                foreach (var cell in data.paths) if (!paths.TryPlace(cell)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_path"));
                if(data.pathKinds!=null)foreach(var path in data.pathKinds)if(path.kind!=PathKind.Basic&&!paths.TryPlace(path.cell,path.kind))
                    throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_path"));
                foreach (var saved in data.fences)
                {
                    var edge = new FenceEdge(saved.cell, saved.alongX);
                    if (!fences.RestoreSegment(edge, saved.kind, saved.gate, saved.health)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_fence"));
                    RestoreFenceWindow(edge, saved);
                }
                foreach (var cell in data.trees) if (!trees.RestoreTree(SceneryPlacement.Saved(data,SceneryKind.Tree,cell),data.treeVisuals?.Find(item=>item.cell==cell))) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_tree"));
                var enrichmentModels = new Dictionary<Vector2Int,string>();
                if (data.enrichmentVisuals != null)
                    foreach (var visual in data.enrichmentVisuals) enrichmentModels.Add(visual.cell, visual.prefab);
                string ModelAt(Vector2Int cell) => enrichmentModels.TryGetValue(cell, out var name) ? name : string.Empty;
                foreach (var cell in data.graves)
                    if (!graves.TryPlace(SceneryPlacement.Saved(data,SceneryKind.Gravestone,cell),ModelAt(cell))) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_gravestone"));
                if (data.scarecrows != null) foreach (var cell in data.scarecrows)
                    if (!scarecrows.TryPlace(SceneryPlacement.Saved(data,SceneryKind.Scarecrow,cell),ModelAt(cell))) throw new InvalidDataException(Loc.Text("park.save.restore_scarecrow_failed"));
                if(data.rocks!=null)
                {
                    var models=new Dictionary<Vector2Int,string>();
                    if(data.rockVisuals!=null)foreach(var item in data.rockVisuals)models.Add(item.cell,item.prefab);
                    foreach(var cell in data.rocks)
                    {
                        models.TryGetValue(cell,out var prefab);
                        if(!rocks.TryPlace(SceneryPlacement.Saved(data,SceneryKind.Rock,cell),prefab))
                            throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_rock"));
                    }
                }
                if (data.shelters != null) foreach (var shelter in data.shelters)
                    if (!shelters.Restore(shelter)) throw new InvalidDataException(Loc.Text("habitat.save.restore_shelter_failed"));
                if (data.waterTroughs != null) foreach (var trough in data.waterTroughs)
                    if (!waterTroughs.Restore(trough)) throw new InvalidDataException(Loc.Text("habitat.save.restore_trough_failed"));
                if (data.decorations != null) foreach (var saved in data.decorations)
                {
                    if (!decorations.TryPlace(decorations.Get(saved.id), SceneryPlacement.Saved(data,SceneryKind.Decoration,saved.cell), saved.rotation))
                        throw new InvalidDataException(Loc.Text("decoration.save.restore_failed"));
                    decorations.RestorePlantFood(decorations.RecordAt(saved.cell),saved.foodRecoveryRemaining);
                }
                buildingConstruction.Network.Refresh();
                specialEnclosures?.Restore(data.specialEnclosures);
                RefreshSpecialEnclosures();
                // Preserve saved animals, staff and couriers even if their cap was
                // lowered. Saved visitors have a separate admission quota.
                int deliveryActors = 0;
                if (data.creatureDeliveries != null) foreach (var delivery in data.creatureDeliveries)
                    deliveryActors += (delivery.hasCourier ? 1 : 0) + (delivery.hasCargo ? 1 : 0);
                creatureWorld.PopulationLimit = Math.Max(creatureWorld.PopulationLimit,
                    data.creatures.Count + data.staff.Count + deliveryActors);
                if(data.aquariumTunnels!=null)foreach(var tunnel in data.aquariumTunnels)if(!paths.TryPlaceTunnel(tunnel,true))throw new InvalidDataException(Loc.Text("aquarium.tunnel.invalid_save"));
                if(data.highwalks!=null)foreach(var highwalk in data.highwalks)if(!paths.TryPlaceHighwalk(highwalk,true))throw new InvalidDataException(Loc.Text("paths.highwalk.invalid_save"));
                // Restore staff without charging hiring fees, including temporarily disconnected homes.
                if(data.version>=2) Progression.Restore(data.progression,restored);
                else Progression.AdoptLegacyPark(restored,fences.Layout.Edges,fences.Layout);
                visitorWorld.SetParkAlarm(data.parkAlarmActive);
                for(int buildingIndex=0;buildingIndex<restored.Count;buildingIndex++)restored[buildingIndex].GarrisonInitialized=data.buildings[buildingIndex].garrisonInitialized;
                foreach (var saved in data.staff)
                {
                    if (saved.building < 0 || saved.building >= restored.Count) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.invalid_staff_home"));
                    var home = restored[saved.building];
                    var worker = staffWorld.RestoreEmployee(home, grid.Highwalks.At(saved.cell)?.firstBank??saved.cell,saved.mercenaryType);
                    if (worker == null) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_employee"));
                    RestoreActor(worker.Actor, saved);
                    if(grid.Highwalks.Contains(saved.cell))worker.Actor.transform.position=grid.Highwalks.Position(saved.cell,worker.Actor.Definition.bodyScale.y);
                    restoredActors.Add(saved,worker.Actor);
                }
                foreach (var saved in data.creatures)
                {
                    var dispenser = saved.building >= 0 && saved.building < restored.Count ? restored[saved.building] : null;
                    CreatureAgent actor;
                    if(saved.hasStaffTransport)
                    {actor=creatureWorld.SpawnCarried(Species(saved.species),staffWorld.Staff[saved.staffCarrier].Actor,saved.visualVariant);if(actor==null)throw new InvalidDataException(Loc.Text("transport.save.invalid"));actor.SourceDispenser=dispenser;}
                    else
                    {if (!creatureWorld.TrySpawn(Species(saved.species), saved.cell, dispenser, visualVariant: saved.visualVariant)) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_creature"));actor=creatureWorld.Agents[creatureWorld.Agents.Count - 1];}
                    RestoreActor(actor, saved);
                    restoredCreatures.Add(actor); restoredActors.Add(saved,actor);
                    if (!creatureWorld.RestoreShelterState(actor, saved.hasShelterHome ? saved.shelterHome : (Vector2Int?)null, saved.shelterSleeping, saved.shelterRetreat))
                        throw new InvalidDataException(Loc.Text("habitat.save.restore_home_failed"));
                    if (saved.retire) staffWorld.RequestRetire(actor);
                    if (saved.sedate) staffWorld.RequestSedate(actor);
                    if(saved.hasStaffTransport)
                    {actor.TransportRig.SourceCell=saved.containerSource;actor.TransportRig.RestoreProgress(saved.containerAssembly,saved.containerUnpack,saved.containerUnpacking);staffWorld.RestoreMove(staffWorld.Staff[saved.staffCarrier],actor,saved.moveDestination);}
                }
                foreach (var saved in data.visitors)
                {
                    // Ordinary spawning keeps building interiors blocked. Restore an authorized
                    // room guest at the public door first, then restore the saved indoor position.
                    var spawnCell = (saved.attraction?.insideViewingRoom == true || saved.attraction?.insideInterior == true)
                        && saved.attraction.building >= 0 ? saved.attraction.access : saved.cell;
                    spawnCell=grid.Highwalks.At(spawnCell)?.firstBank??spawnCell;
                    var guest = visitorWorld.RestoreGuestWithType(spawnCell, saved.visitorType);
                    if (guest == null) throw new InvalidDataException(Loc.Text("park.build_mode_controller__saving.could_not_restore_visitor"));
                    if (saved.hasCrowdSeed) guest.CrowdSeed = saved.crowdSeed;
                    RestoreActor(guest.Actor, saved); guest.Mood.Restore(saved.satisfaction, saved.age, saved.patience, saved.leaving);
                    guest.LeavingPark = saved.leaving;
                    guest.RestoreInterests(saved.observedSpecies, MigratedObservedOrigins(saved));
                    visitorWorld.RestoreAttraction(guest, saved.attraction, restored);
                    if(grid.Highwalks.Contains(saved.cell)){guest.Actor.transform.position=grid.Highwalks.Position(saved.cell,guest.Actor.Definition.bodyScale.y);guest.Actor.Elevation=guest.Actor.transform.position.y-grid.ActorPosition(saved.cell,guest.Actor.Definition.bodyScale.y).y;}
                    if(saved.hasSafetyShelter)visitorWorld.RestoreSafetyShelter(guest,restored[saved.safetyShelter]);
                    restoredActors.Add(saved,guest.Actor);
                }
                RestoreAquaticLinks(data,restoredActors,restoredCreatures);
                RestoreAerialLinks(data,restoredActors,restoredCreatures);
                if (data.inactiveCreatures != null) inactiveCreatures.AddRange(data.inactiveCreatures);
                RefreshCreatureAvailability();
                foreach (var saved in data.research) staffWorld.Research.RestoreProgress(Species(saved.species), saved.progress);
                for (int i = 0; i < restored.Count; i++)
                {
                    var saved = data.buildings[i];
                    var species = Species(saved.research); if (species != null) staffWorld.SetResearchTarget(restored[i], species);
                }
                // A saved sandbox flag is legacy data, never permission to enable developer tools.
                economy.Restore(data.balance, data.income, data.expenses, DeveloperMode.Enabled);
                RestorePurchases(data);
                economy.RestoreFinance(data.finance);
                visitorWorld.Reputation.Restore(data.reputation);visitorWorld.RefreshReputation();
                visitorWorld.RestoreFeedbackCounts(data.rejectedAdmissions,data.expensiveServiceRefusals);
                visitorWorld.RestoreCounts(data.departedVisitors, data.lostVisitors);
                Deliveries?.Restore(data.creatureDeliveries, data.nextCreatureDeliveryId, restored, RestoreActor);
                GetComponent<IsometricCameraController>()?.RestorePose(data.focus, data.yaw, data.zoom, data.tilt);
                RefreshTerrainAttachments();groundVegetation.Refresh();
                creatureWorld.RefreshWellbeing();
                alerts?.ResetBaseline();
                ResetConstructionHistory("park.build_mode_controller__saving.game_loaded_construction_history_starts_here");
                GameSaveMenu.ShowMessage(Loc.Text("park.build_mode_controller__saving.game_loaded"));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                // Never allow play or saving a partially reconstructed park after a failed load.
                ParkSaveStore.Pending = null; ParkSaveStore.LoadError = Loc.Format("park.build_mode_controller__saving.load_failed", error.Message);
                preparationFailed=true;ready=false;enabled=false;
                SceneTransition.FailPreparation(error);
            }
            finally { creatureWorld.RestoringSave = false; buildingConstruction.Network.RestoringSave = false; }
        }
    }
}
