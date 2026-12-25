using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private sealed class ConstructionSnapshot
        {
            public readonly Dictionary<Vector2Int,PathKind> pathKinds=new Dictionary<Vector2Int,PathKind>();
            public readonly HashSet<Vector2Int> paths = new HashSet<Vector2Int>(), trees = new HashSet<Vector2Int>(), graves = new HashSet<Vector2Int>(), rocks = new HashSet<Vector2Int>(), scarecrows = new HashSet<Vector2Int>();
            public readonly Dictionary<FenceEdge, SavedFence> fences = new Dictionary<FenceEdge, SavedFence>();
            public readonly HashSet<ParkBuildingRecord> buildings = new HashSet<ParkBuildingRecord>();
            public SavedTerrain terrain;
            public SavedHabitatTerrain habitat;
            public SavedSpecialEnclosures specialEnclosures;
            public readonly HashSet<Vector2Int> caves = new HashSet<Vector2Int>();
            public readonly Dictionary<Vector2Int, WaterTroughSave> troughs = new Dictionary<Vector2Int, WaterTroughSave>();
            public readonly Dictionary<Vector2Int, DecorationRecord> decorations = new Dictionary<Vector2Int, DecorationRecord>();
        }
        private sealed class ConstructionUndo
        {
            public StatusMessage label;
            public override string ToString() => label?.Value??"";
            public ConstructionSnapshot before, after;
            public TerrainUndoPatch terrain;
            public HabitatUndoPatch habitat;
            public List<Vector2Int> paths, trees, graves, rocks, scarecrows;
            public List<Vector2Int> repaved=new List<Vector2Int>();
            public List<Vector2Int> caves, troughs;
            public List<FenceEdge> fences;
            public List<ParkBuildingRecord> buildings;
            public List<DecorationRecord> decorations;
            public float cost;
            public bool charged;
            public double purchasedAt;
            public FinanceWindowBucket receipt;
            public List<ConstructionPurchase> previousPurchases;
            public bool Changed => terrain.Count > 0 || habitat.Count > 0 || repaved.Count>0 || paths.Count + trees.Count + graves.Count + rocks.Count + scarecrows.Count + fences.Count + buildings.Count + caves.Count + troughs.Count + decorations.Count > 0;
        }
        private readonly List<ConstructionUndo> constructionHistory = new List<ConstructionUndo>();
        private ConstructionSnapshot pendingConstruction;
        private StatusMessage pendingConstructionLabel;
        private bool pendingConstructionCharged;
        private double pendingConstructionTime;
        private Button undoConstructionButton;
        public int UndoCount => constructionHistory.Count;
        private readonly StatusMessage undoMessage=new StatusMessage("park.build_mode_controller__history.build_something_to_enable_construction_undo");
        public string UndoMessage { get=>undoMessage.Value;private set=>undoMessage.Set(value); }

        private void InitializeConstructionHistory(Canvas canvas)
        {
            if (undoConstructionButton != null) return;
            undoConstructionButton = ManagementWidgets.Button(canvas.transform, "park.build_mode_controller__history.undo_construction", Vector2.zero, new Vector2(205, 32), () => UndoLastConstruction(), 16);
            var rect = (RectTransform)undoConstructionButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 62);
            UpdateConstructionHistoryUI();
        }
        private void BeginConstructionAction(string label)
        {
            if (pendingConstruction != null || grid == null || creatureWorld.RestoringSave) return;
            pendingConstruction = CaptureConstruction(); pendingConstructionLabel = new StatusMessage(label);
            pendingConstructionCharged = !economy.UnlimitedFunds; pendingConstructionTime = economy.ClockSeconds;
        }
        private void BeginLocalizedConstructionAction(string labelId,params object[] arguments)
        {
            if(pendingConstruction!=null)return;
            BeginConstructionAction(labelId);
            if(pendingConstruction!=null)pendingConstructionLabel.Set(labelId,arguments);
        }
        private void CancelConstructionAction() => pendingConstruction = null;
        private void CommitConstructionAction(float constructionCost = 0f)
        {
            if (pendingConstruction == null) return;
            var before = pendingConstruction; pendingConstruction = null;
            var after = CaptureConstruction();
            // This journal reverses placements, not destructive demolition or simulation damage.
            if (before.buildings.Any(item => !after.buildings.Contains(item)) || before.paths.Any(cell => !after.paths.Contains(cell))
                || before.trees.Any(cell => !after.trees.Contains(cell)) || before.graves.Any(cell => !after.graves.Contains(cell))
                || before.rocks.Any(cell => !after.rocks.Contains(cell)) || before.scarecrows.Any(cell => !after.scarecrows.Contains(cell))
                || before.caves.Any(cell => !after.caves.Contains(cell)) || before.troughs.Keys.Any(cell => !after.troughs.ContainsKey(cell))
                || before.decorations.Any(pair => !after.decorations.TryGetValue(pair.Key, out var current) || current != pair.Value)
                || before.fences.Keys.Any(edge => !after.fences.ContainsKey(edge)))
            { ResetConstructionHistory("park.build_mode_controller__history.destructive_changes_clear_construction_undo_history"); return; }
            var action = new ConstructionUndo
            {
                label = pendingConstructionLabel, before = before, after = after,
                terrain = new TerrainUndoPatch(before.terrain?.heights, after.terrain?.heights),
                habitat = new HabitatUndoPatch(before.habitat, after.habitat),
                paths = after.paths.Except(before.paths).ToList(), trees = after.trees.Except(before.trees).ToList(),
                repaved=after.pathKinds.Keys.Where(cell=>before.pathKinds.TryGetValue(cell,out var old)&&old!=after.pathKinds[cell]).ToList(),
                graves = after.graves.Except(before.graves).ToList(), rocks = after.rocks.Except(before.rocks).ToList(),
                scarecrows = after.scarecrows.Except(before.scarecrows).ToList(),
                caves = after.caves.Except(before.caves).ToList(), troughs = after.troughs.Keys.Except(before.troughs.Keys).ToList(),
                buildings = after.buildings.Except(before.buildings).ToList(),
                decorations = after.decorations.Where(pair => !before.decorations.ContainsKey(pair.Key)).Select(pair => pair.Value).ToList(),
                // Combat damage during a multi-frame terrain stroke is simulation state, not construction.
                fences = after.fences.Keys.Where(edge => !before.fences.TryGetValue(edge, out var previous)
                    || previous.kind != after.fences[edge].kind || previous.gate != after.fences[edge].gate
                    || previous.window != after.fences[edge].window).ToList(),
                cost = Math.Max(0f, constructionCost), charged = pendingConstructionCharged, purchasedAt = pendingConstructionTime,
                receipt = constructionCost > 0 ? economy.CurrentExpenseBucket : null
            };
            if (!action.Changed) return;
            RecordPurchases(action);
            constructionHistory.Add(action);
            int limit = ParkOperationsDefinition.Current.undoCapacity;
            while (constructionHistory.Count > limit) constructionHistory.RemoveAt(0);
            undoMessage.Set("park.build_mode_controller__history.undo_creature_activity_visitors_and_operating_expenses_con", action);
            UpdateConstructionHistoryUI();
        }
        private void ResetConstructionHistory(string reason = "park.build_mode_controller__history.loaded_history")
        { pendingConstruction = null; constructionHistory.Clear(); UndoMessage = reason; UpdateConstructionHistoryUI(); }

        private ConstructionSnapshot CaptureConstruction()
        {
            RefreshSpecialEnclosures();
            var result = new ConstructionSnapshot { terrain = grid.Terrain?.Capture(), habitat = grid.Habitat.Capture(), specialEnclosures = specialEnclosures?.Capture() };
            for (int x = 0; x < grid.Width; x++) for (int y = 0; y < grid.Depth; y++)
            {
                var cell = new Vector2Int(x, y);
                if (grid.ContentAt(cell) == BuildCellContent.Path) result.paths.Add(cell);
                if(grid.ContentAt(cell)==BuildCellContent.Path)result.pathKinds[cell]=grid.PathKindAt(cell);
                if (trees.Occupies(cell)) result.trees.Add(cell);
                if (graves.Occupies(cell)) result.graves.Add(cell);
                if (scarecrows != null && scarecrows.Occupies(cell)) result.scarecrows.Add(cell);
            }
            if (rocks != null) result.rocks.UnionWith(rocks.Capture());
            if (shelters != null) foreach (var item in shelters.Capture()) if (item.kind == ConstructedShelterKind.Cave) result.caves.Add(item.cell);
            if (waterTroughs != null) foreach (var item in waterTroughs.Capture()) result.troughs.Add(item.cell, item);
            if (decorations != null) foreach (var item in decorations.Records) result.decorations.Add(item.Cell, item);
            foreach (var record in buildingConstruction.Network.Records) result.buildings.Add(record);
            foreach (var edge in fences.Layout.Edges) result.fences.Add(edge, CaptureFence(edge));
            return result;
        }
        private static bool SameFence(SavedFence a, SavedFence b) => a.kind == b.kind && a.gate == b.gate
            && a.window == b.window && Math.Abs(a.health - b.health) < .0001f
            && (!a.window || Math.Abs(a.windowPrice - b.windowPrice) < .0001f && Math.Abs(a.windowRevenue - b.windowRevenue) < .0001f);

        public bool CanUndoLastConstruction(out string reason)
        {
            bool allowed=CanUndoLastConstructionKey(out reason);
            reason=string.IsNullOrEmpty(reason)?UndoMessage:Loc.Resolve(reason);
            return allowed;
        }
        private bool CanUndoLastConstructionKey(out string reason)
        {
            reason = "";
            if (constructionHistory.Count == 0 || pendingConstruction != null) return false;
            if (GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput)
            { reason = "park.build_mode_controller__history.close_the_menu_or_finish_changing_a_shortcut_before_undoin"; return false; }
            return ValidateConstructionUndo(constructionHistory[constructionHistory.Count - 1], out _, out reason);
        }
        private bool ValidateConstructionUndo(ConstructionUndo action, out SavedTerrain targetTerrain, out string reason)
        {
            targetTerrain = grid.Terrain?.Capture(); reason = "";
            foreach(var cell in action.repaved)if(grid.ContentAt(cell)!=BuildCellContent.Path||grid.PathKindAt(cell)!=action.after.pathKinds[cell])
            {reason="park.build_mode_controller__history.a_path_in_this_action_has_changed_undo_cannot_replace_newe";return false;}
            if (!action.habitat.TryRevert(grid.Habitat.Capture(), out var targetHabitat))
            { reason = "habitat.undo.changed"; return false; }
            foreach (var cell in action.caves)
                if (shelters?.Registry.Contains(cell, ConstructedShelterKind.Cave) != true) { reason = "habitat.undo.feature_removed"; return false; }
            foreach (var cell in action.troughs)
            {
                var record = waterTroughs?.RecordAt(cell);
                if (record == null) { reason = "habitat.undo.feature_removed"; return false; }
                var original = action.after.troughs[cell];
                if (Math.Abs(record.Stock - original.stock) > .0001f || Math.Abs(record.Expenses - original.expenses) > .0001f)
                { reason = "habitat.undo.trough_used"; return false; }
            }
            foreach (var cell in action.paths) if (grid.ContentAt(cell) != BuildCellContent.Path)
            { reason = "park.build_mode_controller__history.a_path_in_this_action_has_changed_undo_cannot_replace_newe"; return false; }
            foreach (var cell in action.trees) if (!trees.Occupies(cell)) { reason = "park.build_mode_controller__history.a_tree_in_this_action_was_removed"; return false; }
            foreach (var cell in action.graves) if (!graves.Occupies(cell)) { reason = "park.build_mode_controller__history.a_gravestone_in_this_action_was_removed"; return false; }
            foreach (var cell in action.scarecrows) if (!scarecrows.Occupies(cell)) { reason = "enclosure.scarecrow.undo_removed"; return false; }
            foreach (var cell in action.rocks) if (!rocks.Occupies(cell)) { reason = "park.build_mode_controller__history.a_rock_in_this_action_was_removed"; return false; }
            foreach (var record in action.decorations)
                if (decorations.RecordAt(record.Cell) != record) { reason = "decoration.undo.changed"; return false; }
            foreach (var edge in action.fences)
            {
                if (visitorWorld.Visitors.Any(guest => guest.Actor != null && guest.Actor.Alive
                    && guest.Attraction?.Window != null && guest.Attraction.Window.Edge.Equals(edge)))
                { reason = "attraction.window.in_use"; return false; }
                if (!fences.Layout.HasFence(edge) || !SameFence(action.after.fences[edge], CaptureFence(edge)))
                { reason = "park.build_mode_controller__history.a_fence_in_this_action_was_damaged_repaired_or_changed_und"; return false; }
            }
            foreach (var building in action.buildings)
            {
                if (!buildingConstruction.Network.Contains(building)) { reason = "park.build_mode_controller__history.a_building_in_this_action_was_demolished"; return false; }
                if (building.HiredCount > 0 || building.Revenue > 0 || Progression?.ActiveProject(building) != null
                    || visitorWorld.Visitors.Any(guest => guest.Service == building || guest.Attraction?.Building == building)
                    || creatureWorld.Agents.Any(actor => actor.Alive && actor.SourceDispenser == building))
                { reason = "park.build_mode_controller__history.this_building_has_personnel_customers_animals_or_active_re"; return false; }
                if (building == buildingConstruction.Network.Entrance && buildingConstruction.Network.Records.Any(other => other != building))
                { reason = "park.build_mode_controller__history.remove_later_construction_before_undoing_the_park_entrance"; return false; }
            }
            if (action.cost > economy.Expenses) { reason = "park.build_mode_controller__history.the_original_construction_transaction_is_no_longer_availab"; return false; }
            var protectedCells = new HashSet<Vector2Int>(action.trees.Concat(action.graves).Concat(action.paths).Concat(action.rocks).Concat(action.scarecrows));
            protectedCells.UnionWith(action.repaved);
            protectedCells.UnionWith(action.habitat.FloorCells);
            protectedCells.UnionWith(action.caves); protectedCells.UnionWith(action.troughs);
            foreach (var record in action.decorations) protectedCells.Add(record.Cell);
            foreach (var edge in action.fences) { protectedCells.Add(edge.CellA); protectedCells.Add(edge.CellB); }
            foreach (var building in action.buildings)
            {
                protectedCells.UnionWith(building.Footprint.Cells());
                if (building.Footprint.IsFenceMounted)
                { protectedCells.Add(building.Footprint.AccessCell); protectedCells.Add(building.Footprint.RearAccessCell); }
            }
            foreach (var actor in creatureWorld.Agents)
                if (actor.Alive && (protectedCells.Contains(actor.Cell)
                    || actor.SleepTree.HasValue && protectedCells.Contains(actor.SleepTree.Value)
                    || actor.ShelterCell.HasValue && protectedCells.Contains(actor.ShelterCell.Value)
                    || actor.ScarecrowTarget.HasValue && protectedCells.Contains(actor.ScarecrowTarget.Value)))
                { reason = "park.build_mode_controller__history.a_creature_or_person_is_using_this_construction_wait_until"; return false; }
            if (action.terrain.Count > 0)
            {
                if (targetTerrain == null || !action.terrain.TryRevert(targetTerrain.heights, out var heights))
                { reason = "park.build_mode_controller__history.the_edited_terrain_has_changed_again_undo_will_not_overwri"; return false; }
                targetTerrain.heights = heights;
                var affected = new HashSet<Vector2Int>();
                foreach (int index in action.terrain.Nodes)
                {
                    int x = index % (grid.Width + 1), y = index / (grid.Width + 1);
                    for (int dx = -1; dx <= 0; dx++) for (int dy = -1; dy <= 0; dy++) affected.Add(new Vector2Int(x + dx, y + dy));
                }
                foreach (var actor in creatureWorld.Agents) if (actor.Alive && affected.Contains(actor.Cell))
                { reason = "park.build_mode_controller__history.a_creature_or_person_is_standing_on_the_edited_ground_wait"; return false; }
                var check = new GridHeightField(grid.Width, grid.Depth, grid.CellSize); check.Restore(targetTerrain);
                foreach (var building in buildingConstruction.Network.Records)
                    if (building.Footprint.RequiresFoundation && !action.buildings.Contains(building) && !check.RegisterFoundation(building, building.Footprint))
                    { reason = "park.build_mode_controller__history.undo_would_disturb_an_existing_building_foundation"; return false; }
                for (int x = 0; x < grid.Width; x++) for (int y = 0; y < grid.Depth; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (grid.ContentAt(cell) == BuildCellContent.Path && !action.paths.Contains(cell) && !check.Walkable(cell, true))
                    { reason = "park.build_mode_controller__history.undo_would_make_an_existing_path_too_steep"; return false; }
                }
            }
            if (action.habitat.Count > 0 || action.terrain.Count > 0)
            {
                GridHeightField terrain = null;
                if (targetTerrain != null) { terrain = new GridHeightField(grid.Width, grid.Depth, grid.CellSize); terrain.Restore(targetTerrain); }
                var checkGrid = new SquareBuildGrid(grid.Origin, grid.CellSize, grid.Width, grid.Depth, terrain);
                checkGrid.Habitat.Restore(targetHabitat);
                foreach (var cell in checkGrid.Habitat.WaterCells)
                    if (!grid.Habitat.IsWater(cell) && !HabitatWaterEditable(cell))
                    { reason = "habitat.undo.water_blocked"; return false; }
            }
            return true;
        }

        public bool UndoLastConstruction()
        {
            if (!CanUndoLastConstructionKey(out string reason)) { if(!string.IsNullOrEmpty(reason))UndoMessage = reason; UpdateConstructionHistoryUI(); return false; }
            var action = constructionHistory[constructionHistory.Count - 1];
            if (SpecialPoolChangedAfterAction(action)) { UndoMessage = "special.enclosure.undo.delayed_pool"; return false; }
            if (!ValidateConstructionUndo(action, out var targetTerrain, out reason)) { UndoMessage = reason; return false; }
            SelectTool(Tool.None);
            bool wasRestoring = creatureWorld.RestoringSave; creatureWorld.RestoringSave = true;
            try
            {
                foreach (var building in action.buildings) buildingConstruction.TryRemove(building);
                foreach (var cell in action.paths) paths.TryRemove(cell);
                foreach(var cell in action.repaved)paths.TryPlace(cell,action.before.pathKinds[cell]);
                foreach (var cell in action.trees) trees.TryRemove(cell);
                foreach (var cell in action.graves) graves.TryRemove(cell);
                foreach (var cell in action.scarecrows) scarecrows.TryRemove(cell);
                foreach (var cell in action.rocks) rocks.TryRemove(cell);
                foreach (var cell in action.caves) shelters.TryRemove(cell);
                foreach (var cell in action.troughs) waterTroughs.TryRemove(cell);
                foreach (var record in action.decorations) decorations.TryRemove(record.Cell);
                var windowExpenses = new Dictionary<FenceEdge, float>();
                foreach (var edge in action.fences) windowExpenses[edge] = fences.Layout.WindowAt(edge)?.Expenses ?? 0;
                foreach (var edge in action.fences) fences.Layout.TryRemove(edge);
                fences.Refresh(view);
                foreach (var edge in action.fences)
                    if (action.before.fences.TryGetValue(edge, out var previous))
                    {
                        fences.RestoreSegment(edge, previous.kind, previous.gate, previous.health);
                        RestoreFenceWindow(edge, previous, windowExpenses[edge]);
                    }
                if (action.terrain.Count > 0)
                {
                    grid.Terrain.Restore(targetTerrain);
                    foreach (var building in buildingConstruction.Network.Records)
                        if (building.Footprint.RequiresFoundation) grid.Terrain.RegisterFoundation(building, building.Footprint);
                }
                if (action.habitat.Count > 0 && action.habitat.TryRevert(grid.Habitat.Capture(), out var restoredHabitat)) grid.Habitat.Restore(restoredHabitat);
                RestoreSpecialConstructionUndo(action);
                purchases.Restore(action.previousPurchases);
                if (action.cost > 0) economy.RefundPurchase(action.cost, ParkTransactionCategory.Construction, action.charged, action.purchasedAt, action.receipt);
                constructionHistory.RemoveAt(constructionHistory.Count - 1);
                grid.NotifyPhysicalChange(); buildingConstruction.Network.Refresh(); RefreshTerrainAttachments();
                undoMessage.Set("park.build_mode_controller__history.undid", action); UpdateConstructionHistoryUI(); return true;
            }
            finally { creatureWorld.RestoringSave = wasRestoring; }
        }
        private bool HandleConstructionUndoInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || GameInput.BlocksGameplayInput || GameSaveMenu.IsOpen || SettingsPresentation.IsOpen) return false;
            if (!(keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) || !keyboard.zKey.wasPressedThisFrame) return false;
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            // A rebuilt menu can leave a destroyed object selected. Unity's null check
            // detects that stale reference; C#'s ?. operator does not.
            if (selected != null && selected.TryGetComponent<InputField>(out var input) && input.isFocused) return false;
            UndoLastConstruction(); return true;
        }
        private void UpdateConstructionHistoryUI()
        {
            if (undoConstructionButton == null) return;
            bool enabled = constructionHistory.Count > 0 && pendingConstruction == null && !GameSaveMenu.IsOpen && !SettingsPresentation.IsOpen && !GameInput.BlocksGameplayInput;
            undoConstructionButton.interactable = enabled;
            undoConstructionButton.GetComponentInChildren<Text>().text = Loc.Text("park.build_mode_controller__history.undo_construction_ctrl_z");
            UIHoverTooltip.Attach(undoConstructionButton, constructionHistory.Count > 0
                ? Loc.Format("park.build_mode_controller__history.undo", constructionHistory[constructionHistory.Count - 1], UndoMessage) : UndoMessage);
        }
    }
}
