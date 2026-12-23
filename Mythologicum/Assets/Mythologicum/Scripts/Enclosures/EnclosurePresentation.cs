using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    /// <summary>One enclosure dashboard; habitat data remains owned by the enclosure map.</summary>
    public sealed class EnclosurePresentation
    {
        private static readonly HabitatBiome[] Biomes = (HabitatBiome[])Enum.GetValues(typeof(HabitatBiome));
        private readonly EnclosureMap map;
        private readonly SquareBuildGrid grid;
        private readonly GameObject root, panel, overlay;
        private readonly Text title, specialStatus;
        private readonly BuildingPopupPresentation frame;
        private readonly EnclosurePopupDefinition settings;
        private readonly Material material;
        private readonly Dictionary<string, Text> metrics = new Dictionary<string, Text>();
        private readonly Dictionary<HabitatBiome, Text> biomeValues = new Dictionary<HabitatBiome, Text>();
        private readonly Dictionary<HabitatBiome, RectTransform> biomeFills = new Dictionary<HabitatBiome, RectTransform>();
        private CreatureWorld creatures;
        private StaffWorld staff;
        private VisitorWorld visitors;
        private EnclosureRecord populationSelection;
        private double nextCensus;
        private int populationLanguage = -1;
        private float biomeBarWidth;
        private Mesh mesh;
        private Vector2Int? selectedCell;
        private EnclosureRecord selected, renderedSelection;
        private int lastRevision = -1, lastTerrainRevision = -1, lastStatsRevision = -1, lastLanguageRevision = -1, lastGates;
        private bool inspecting = true, lastSecured, lastStaffAccess;
        private SpecialEnclosureMap specialMap;
        private SpecialEnclosureConstruction specialConstruction;
        private string lastSpecialStatus;
        public RectTransform PanelRect => (RectTransform)panel.transform;
        public BuildingPopupPresentation Presentation => frame;
        public EnclosureRecord Selected => selected;
        public EnvironmentStats Stats => selected?.Environment ?? default;
        public IReadOnlyDictionary<string, Text> MetricValues => metrics;
        public IReadOnlyDictionary<HabitatBiome, Text> BiomeValues => biomeValues;
        public Text PerimeterText { get; }
        public Text StaffAccessText { get; }
        public Button CloseButton => frame.CloseButton;

        public void ConfigurePopulation(CreatureWorld creatures, StaffWorld staff, VisitorWorld visitors)
        {
            this.creatures = creatures; this.staff = staff; this.visitors = visitors;
            populationSelection = null; nextCensus = 0;
        }
        public void ConfigureSpecialEnclosures(SpecialEnclosureMap map, SpecialEnclosureConstruction construction)
        { specialMap = map; specialConstruction = construction; renderedSelection = null; }
        public void ConfigureSpace(Func<Vector2Int, bool> occupied, Func<int> revision = null)
        { map.ConfigureSpace(occupied, revision); renderedSelection = null; }

        public EnclosurePresentation(EnclosureMap map, SquareBuildGrid grid, Canvas canvas, Font font, Material groundMaterial)
        {
            this.map = map; this.grid = grid;
            settings = EnclosurePopupDefinition.Current;
            if (settings == null) throw new InvalidOperationException("Missing enclosure popup definition.");
            root = new GameObject("Enclosure inspection", typeof(RectTransform)); root.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)root.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            panel = new GameObject("Enclosure information", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            frame = BuildingPopupPresentation.Attach(panel, () => {
                Select(null); Camera.main?.GetComponent<IsometricCameraController>()?.StopFollowing();
            }, settings.frame);
            CloseButton.name = "Close enclosure information";
            title = Label(frame.Header, "Enclosure name", Vector2.zero, frame.Header.sizeDelta, frame.Definition.titleFontSize);
            title.alignment = TextAnchor.MiddleCenter;
            float gap = Mathf.Max(0, settings.columnGap), width = (frame.Content.rect.width - gap) * .5f;
            float height = frame.Content.rect.height, padding = Mathf.Max(0, settings.cardPadding);
            var overview = Card("Enclosure space and features", new Rect(0, 0, width, height), "enclosure.inspection.population_heading");
            var ground = Card("Enclosure biome composition", new Rect(width + gap, 0, width, height), "enclosure.inspection.biomes_heading");
            string[] keys = { "area", "space", "carnivores", "herbivores", "zookeepers", "mercenaries", "visitors", "gates" };
            float rowWidth = width - padding * 2, labelWidth = rowWidth * settings.metricLabelFraction;
            for (int i = 0; i < keys.Length; i++) {
                float y = settings.headingHeight + i * settings.metricRowHeight;
                var sprite = settings.PopulationIcon(keys[i]);
                float iconSpace = sprite != null ? settings.metricIconSize + settings.metricIconGap : 0;
                if (sprite != null) {
                    var icon = ManagementWidgets.Rect(overview, "Enclosure " + keys[i] + " icon",
                        new Vector2(padding, y + (settings.metricRowHeight - settings.metricIconSize) * .5f), Vector2.one * settings.metricIconSize).gameObject.AddComponent<Image>();
                    icon.sprite = sprite; icon.color = frame.Definition.gold; icon.preserveAspect = true; icon.raycastTarget = false;
                    UIThemeElement.Mark(icon.gameObject, UIThemeRole.Ignore);
                }
                var caption = Label(overview, "Enclosure " + keys[i] + " label", new Vector2(padding + iconSpace, y), new Vector2(labelWidth - iconSpace, settings.metricRowHeight), settings.labelSize);
                Loc.Set(caption, "enclosure.inspection.metric." + keys[i]); caption.color = frame.Definition.gold;
                var value = Label(overview, "Enclosure " + keys[i] + " value", new Vector2(padding + labelWidth, y), new Vector2(rowWidth - labelWidth, settings.metricRowHeight), settings.valueSize);
                value.alignment = TextAnchor.MiddleRight; metrics.Add(keys[i], value);
            }
            biomeBarWidth = rowWidth;
            for (int i = 0; i < Biomes.Length; i++) {
                var biome = Biomes[i]; float y = settings.headingHeight + i * settings.rowHeight;
                var caption = Label(ground, biome + " biome name", new Vector2(padding, y), new Vector2(rowWidth - 80, settings.rowHeight - 8), settings.labelSize);
                Loc.Set(caption, "enum.HabitatBiome." + biome);
                var value = Label(ground, biome + " biome percentage", new Vector2(width - padding - 80, y), new Vector2(80, settings.rowHeight - 8), settings.valueSize);
                value.alignment = TextAnchor.MiddleRight; biomeValues.Add(biome, value);
                var track = Bar(ground, biome + " biome track", new Rect(padding, y + settings.rowHeight - 7, rowWidth, settings.biomeBarHeight), new Color(.5f, .44f, .3f, .25f));
                Color color = settings.biomeColors != null && i < settings.biomeColors.Length ? settings.biomeColors[i] : frame.Definition.gold;
                biomeFills.Add(biome, (RectTransform)Bar(track.transform, biome + " biome fill", new Rect(0, 0, 0, settings.biomeBarHeight), color).transform);
            }
            frame.ProfitContent.name = "Enclosure containment status";
            float footerWidth = frame.ProfitContent.rect.width;
            PerimeterText = Label(frame.ProfitContent, "Enclosure perimeter status", new Vector2(padding, 10), new Vector2(footerWidth * .5f - padding, 34), settings.statusSize);
            StaffAccessText = Label(frame.ProfitContent, "Enclosure staff access", new Vector2(footerWidth * .5f, 10), new Vector2(footerWidth * .5f - padding, 34), settings.statusSize);
            StaffAccessText.alignment = TextAnchor.MiddleRight;
            specialStatus = Label(frame.ProfitContent, "Enclosure special containment", new Vector2(padding, 26), new Vector2(footerWidth - padding * 2, 24), settings.specialStatusSize);
            specialStatus.alignment = TextAnchor.MiddleCenter;
            material = new Material(groundMaterial);
            overlay = new GameObject("Selected enclosure area", typeof(MeshFilter), typeof(MeshRenderer));
            overlay.GetComponent<MeshRenderer>().sharedMaterial = material;
            overlay.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            panel.SetActive(false); overlay.SetActive(false);
        }
        private RectTransform Card(string name, Rect area, string headingId)
        {
            var card = frame.Panel(frame.Content, name, area, null, frame.Definition.recess);
            float padding = settings.cardPadding;
            var heading = Label(card, name + " heading", new Vector2(padding, 2), new Vector2(area.width - padding * 2, settings.headingHeight - 2), settings.headingSize);
            heading.alignment = TextAnchor.MiddleCenter; heading.color = frame.Definition.gold; Loc.Set(heading, headingId);
            Bar(card, name + " heading rule", new Rect(padding, settings.headingHeight - 2, area.width - padding * 2, 1), frame.Definition.gold);
            return card;
        }
        private Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        { var text = ManagementWidgets.Label(parent, name, position, size, fontSize); frame.StyleLabel(text, fontSize); return text; }
        private static LoadingScreenRoundedGraphic Bar(Transform parent, string name, Rect area, Color color)
        {
            var graphic = ManagementWidgets.Rect(parent, name, area.position, area.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            graphic.color = color; graphic.radius = area.height * .5f; graphic.raycastTarget = false;
            UIThemeElement.Mark(graphic.gameObject, UIThemeRole.Ignore); return graphic;
        }
        private void SetText(Text label, string value)
        { if (label.text == value) return; label.text = value; label.font = LocalizationFonts.For(frame.Definition.font, value); }
        public void SetInspecting(bool value)
        {
            if (inspecting != value) nextCensus = 0; inspecting = value;
            if (panel != null) panel.SetActive(value && selected != null);
            if (overlay != null) overlay.SetActive(value && selected != null);
        }
        public void Select(Vector2Int? cell)
        {
            if (selectedCell != cell) renderedSelection = null;
            selectedCell = cell; lastRevision = -1; Refresh();
            if (selected != null) root.transform.SetAsLastSibling();
        }
        public void Refresh()
        {
            EnclosureRecord current = selectedCell.HasValue ? map.At(selectedCell.Value) : null;
            if (current != selected || map.Revision != lastRevision || (grid.Terrain?.Revision ?? 0) != lastTerrainRevision) {
                selected = current; lastRevision = map.Revision; lastTerrainRevision = grid.Terrain?.Revision ?? 0; RebuildHighlight();
            }
            SetInspecting(inspecting); if (selected == null || !inspecting) return;
            frame.RefreshLayout();
            RefreshPopulation();
            string special = SpecialStatus();
            if (renderedSelection == selected && lastStatsRevision == map.StatsRevision && lastLanguageRevision == Loc.Revision
                && lastGates == selected.GateCount && lastSecured == selected.IsSecured && lastStaffAccess == selected.HasStaffAccess && lastSpecialStatus == special) return;
            renderedSelection = selected; lastStatsRevision = map.StatsRevision; lastLanguageRevision = Loc.Revision;
            lastGates = selected.GateCount; lastSecured = selected.IsSecured; lastStaffAccess = selected.HasStaffAccess; lastSpecialStatus = special;
            SetText(title, Loc.Format("enclosure.inspection.title", selected.Id));
            var stats = selected.Environment;
            SetText(metrics["area"], Loc.Format("enclosure.inspection.area_value", stats.Area, stats.Tiles));
            SetText(metrics["space"], Loc.Format("enclosure.inspection.space_value", stats.OpenArea, stats.OpenPercent));
            SetText(metrics["gates"], Loc.Format("enclosure.inspection.count_value", selected.GateCount));
            foreach (var biome in Biomes) {
                float percent = stats.BiomePercent(biome); SetText(biomeValues[biome], Loc.Format("enclosure.inspection.percent_value", percent));
                var fill = biomeFills[biome]; fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, biomeBarWidth * Mathf.Clamp01(percent / 100));
            }
            SetText(PerimeterText, Loc.Text(selected.IsSecured ? "park.enclosure_presentation.secured_perimeter" : "park.enclosure_presentation.unsecured_fence_gap").Trim());
            PerimeterText.color = selected.IsSecured ? frame.Definition.openStatusColor : frame.Definition.closedStatusColor;
            SetText(StaffAccessText, Loc.Text(selected.HasStaffAccess ? "park.enclosure_presentation.staff_access_connected" : "park.enclosure_presentation.staff_access_no_park_path").Trim());
            StaffAccessText.color = selected.HasStaffAccess ? frame.Definition.openStatusColor : frame.Definition.closedStatusColor;
            bool hasSpecial = !string.IsNullOrEmpty(special); specialStatus.gameObject.SetActive(hasSpecial); SetText(specialStatus, special);
            foreach (var text in new[] { PerimeterText, StaffAccessText }) {
                text.rectTransform.anchoredPosition = new Vector2(text.rectTransform.anchoredPosition.x, hasSpecial ? -2 : -10);
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hasSpecial ? 24 : 34);
            }
        }
        private bool IsInside(CreatureAgent actor)
            => actor != null && actor.Alive && actor.Health != null && actor.Health.Alive && actor.gameObject.activeInHierarchy
                && selected.Cells.Contains(grid.WorldToCell(actor.transform.position));
        private void RefreshPopulation()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (populationSelection == selected && populationLanguage == Loc.Revision && now < nextCensus) return;
            populationSelection = selected; populationLanguage = Loc.Revision;
            nextCensus = now + Mathf.Max(.05f, settings.censusInterval);
            int carnivores = 0, herbivores = 0, keepers = 0, mercenaries = 0, guests = 0;
            var animals = creatures?.Agents;
            if (animals != null) for (int i = 0; i < animals.Count; i++) {
                var animal = animals[i];
                if (animal == null || animal.Definition == null || (animal.Definition.tags & (CreatureTags.Staff | CreatureTags.Visitor)) != 0 || !IsInside(animal)) continue;
                // Fish eaters consume animal prey too. Fear feeders and creatures needing no food are separate diets.
                var diet = animal.Definition.DietCategory;
                if (diet == CreatureDiet.Carnivore || diet == CreatureDiet.Pescatarian) carnivores++;
                else if (diet == CreatureDiet.Herbivore) herbivores++;
            }
            var workers = staff?.Staff;
            if (workers != null) for (int i = 0; i < workers.Count; i++) {
                var worker = workers[i]; if (worker == null || !IsInside(worker.Actor)) continue;
                if (worker.Role == StaffRole.Zookeeper) keepers++;
                else if (worker.Role == StaffRole.Mercenary) mercenaries++;
            }
            var publicVisitors = visitors?.Visitors;
            if (publicVisitors != null) for (int i = 0; i < publicVisitors.Count; i++)
                if (publicVisitors[i] != null && IsInside(publicVisitors[i].Actor)) guests++;
            SetText(metrics["carnivores"], Loc.Format("enclosure.inspection.count_value", carnivores));
            SetText(metrics["herbivores"], Loc.Format("enclosure.inspection.count_value", herbivores));
            SetText(metrics["zookeepers"], Loc.Format("enclosure.inspection.count_value", keepers));
            SetText(metrics["mercenaries"], Loc.Format("enclosure.inspection.count_value", mercenaries));
            SetText(metrics["visitors"], Loc.Format("enclosure.inspection.count_value", guests));
        }
        private string SpecialStatus()
        {
            if (!selectedCell.HasValue || specialMap == null) return "";
            var cell = selectedCell.Value;
            if (specialMap.IsAviary(cell)) return Loc.Text("special.enclosure.aviary").Trim();
            if (!specialMap.IsAquarium(cell)) return "";
            string blocked = specialConstruction?.StatusAt(cell);
            return string.IsNullOrEmpty(blocked) ? Loc.Text("special.enclosure.aquarium").Trim() : blocked;
        }
        private void RebuildHighlight()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (selected == null) return;
            if(grid.Terrain!=null)
            {
                mesh=GroundMeshBuilder.Cells(grid,selected.Cells,.115f);
                overlay.GetComponent<MeshFilter>().sharedMesh=mesh;
                material.color=selected.IsSecured?new Color(.25f,.55f,.35f):new Color(.7f,.18f,.12f);return;
            }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector2Int cell in selected.Cells)
            {
                Vector3 center = grid.CellCenter(cell) + Vector3.up * 0.115f;
                float half = grid.CellSize * 0.48f;
                int i = vertices.Count;
                vertices.Add(center + new Vector3(-half, 0f, -half));
                vertices.Add(center + new Vector3(-half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, -half));
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            mesh = new Mesh { name = "Enclosure area", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            overlay.GetComponent<MeshFilter>().sharedMesh = mesh;
            material.color = selected.IsSecured ? new Color(0.25f, 0.55f, 0.35f) : new Color(0.7f, 0.18f, 0.12f);
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            if (overlay != null) Object.Destroy(overlay);
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }
    }
}
