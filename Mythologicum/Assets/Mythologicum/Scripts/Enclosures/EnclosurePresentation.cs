using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    public sealed class EnclosurePresentation
    {
        private static readonly HabitatBiome[] Biomes = (HabitatBiome[])Enum.GetValues(typeof(HabitatBiome));
        private readonly EnclosureMap map;
        private readonly SquareBuildGrid grid;
        private readonly GameObject root, panel, overlay;
        private readonly Text information, warning, title, pageText;
        private readonly UIFramedPanel frame;
        private readonly Material material;
        private Mesh mesh;
        private Vector2Int? selectedCell;
        private EnclosureRecord selected;
        private int lastRevision = -1;
        private int lastTerrainRevision=-1;
        private bool inspecting = true;
        private SpecialEnclosureMap specialMap;
        private SpecialEnclosureConstruction specialConstruction;
        private bool showingGround;
        private readonly List<string> pages = new List<string>();
        private string reportSignature;
        public RectTransform PanelRect => (RectTransform)panel.transform;
        public EnclosureRecord Selected => selected;
        public EnvironmentStats Stats => selected?.Environment ?? default;
        public Text InformationText => information;
        public Button OverviewButton { get; }
        public Button GroundButton { get; }
        public Button PreviousPageButton { get; }
        public Button NextPageButton { get; }
        public bool ShowingGround => showingGround;
        public int Page { get; private set; }
        public int PageCount => pages.Count;

        public void ConfigureSpecialEnclosures(SpecialEnclosureMap map, SpecialEnclosureConstruction construction)
        { specialMap = map; specialConstruction = construction; reportSignature = null; }

        public void ConfigureSpace(Func<Vector2Int, bool> occupied, Func<int> revision = null)
        { map.ConfigureSpace(occupied, revision); reportSignature = null; }

        public EnclosurePresentation(EnclosureMap map, SquareBuildGrid grid, Canvas canvas, Font font, Material groundMaterial)
        {
            this.map = map;
            this.grid = grid;
            root = new GameObject("Enclosure inspection", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            panel = new GameObject("Enclosure information", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(.5f, 0);
            panelRect.anchoredPosition = new Vector2(0, 24);
            panel.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.09f, 0.95f);
            frame = UIFramedPanel.Attach(panel, false, 800);
            var body = ManagementWidgets.Rect(frame.Content, "Enclosure controls", Vector2.zero, new Vector2(680, 310));
            frame.SetLogicalContent(body, new Vector2(680, 310));
            title = ManagementWidgets.Label(frame.Header, "Enclosure name", Vector2.zero, Vector2.one, 24);
            title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(8, 4); title.rectTransform.offsetMax = new Vector2(-8, -4);
            title.alignment = TextAnchor.MiddleCenter; UIThemeElement.Mark(title.gameObject, UIThemeRole.Heading);
            OverviewButton = ManagementWidgets.Button(body, "Enclosure overview tab", Vector2.zero, new Vector2(224, 34), () => ShowGround(false), 19);
            GroundButton = ManagementWidgets.Button(body, "Enclosure ground tab", new Vector2(236, 0), new Vector2(224, 34), () => ShowGround(true), 19);
            information = ManagementWidgets.Label(body, "Enclosure report", new Vector2(0, 50), new Vector2(680, 212), 20);
            information.alignment = TextAnchor.UpperLeft; information.supportRichText = false;
            information.horizontalOverflow = HorizontalWrapMode.Wrap; information.verticalOverflow = VerticalWrapMode.Overflow;
            PreviousPageButton = ManagementWidgets.Button(body, "Previous enclosure report", new Vector2(0, 278), new Vector2(44, 28), () => ChangePage(-1), 18);
            PreviousPageButton.GetComponentInChildren<Text>().text = "<";
            NextPageButton = ManagementWidgets.Button(body, "Next enclosure report", new Vector2(636, 278), new Vector2(44, 28), () => ChangePage(1), 18);
            NextPageButton.GetComponentInChildren<Text>().text = ">";
            pageText = ManagementWidgets.Label(body, "Enclosure report page", new Vector2(54, 278), new Vector2(572, 28), 18);
            pageText.alignment = TextAnchor.MiddleCenter;
            warning = Label(root.transform, font, 21);
            warning.color = new Color(1f, 0.35f, 0.22f);
            warning.rectTransform.anchorMin = warning.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            warning.rectTransform.anchoredPosition = new Vector2(0f, -135f);
            warning.rectTransform.sizeDelta = new Vector2(1000f, 42f);
            material = new Material(groundMaterial);
            overlay = new GameObject("Selected enclosure area", typeof(MeshFilter), typeof(MeshRenderer));
            overlay.GetComponent<MeshRenderer>().sharedMaterial = material;
            overlay.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            panel.SetActive(false);
            overlay.SetActive(false);
        }

        private static Text Label(Transform parent, Font font, int size)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            Text text = go.GetComponent<Text>();
            text.font = UITheme.BodyFont; text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.94f, 0.86f, 0.66f);
            text.raycastTarget = false;
            return text;
        }

        public void SetInspecting(bool value)
        {
            inspecting = value;
            if (panel != null) panel.SetActive(value && selected != null);
            if (overlay != null) overlay.SetActive(value && selected != null);
        }

        public void Select(Vector2Int? cell)
        {
            if (selectedCell != cell) { showingGround = false; Page = 0; reportSignature = null; }
            selectedCell = cell; lastRevision = -1; Refresh();
        }

        public void Refresh()
        {
            int unsecured = 0;
            foreach (EnclosureRecord record in map.Records) if (!record.IsSecured) unsecured++;
            warning.gameObject.SetActive(unsecured > 0);
            warning.text = Loc.Format("park.enclosure_presentation.warning_enclosure_s_unsecured_repair_the_fence_gaps", unsecured);
            EnclosureRecord current = selectedCell.HasValue ? map.At(selectedCell.Value) : null;
            if (current != selected || map.Revision != lastRevision || (grid.Terrain?.Revision??0)!=lastTerrainRevision)
            {
                selected = current;
                lastRevision = map.Revision;
                lastTerrainRevision=grid.Terrain?.Revision??0;
                RebuildHighlight();
            }
            SetInspecting(inspecting);
            if (selected == null) return;
            frame.Refresh();
            Loc.Set(title, "enclosure.inspection.title", selected.Id);
            Loc.Set(OverviewButton.GetComponentInChildren<Text>(), "enclosure.inspection.overview");
            Loc.Set(GroundButton.GetComponentInChildren<Text>(), "enclosure.inspection.ground_water");
            UIHoverTooltip.Attach(OverviewButton, Loc.Text("enclosure.inspection.open_space_hint"));
            OverviewButton.interactable = showingGround; GroundButton.interactable = !showingGround;
            string report = Report();
            string signature = UIReportPages.Signature(information, report);
            if (reportSignature != signature)
            {
                reportSignature = signature;
                UIReportPages.Split(information, report, pages);
                Page = Mathf.Clamp(Page, 0, pages.Count - 1);
            }
            ShowPage();
        }

        private string Report()
        {
            var stats = selected.Environment;
            if (showingGround)
            {
                var report = new StringBuilder(Loc.Text("enclosure.inspection.ground_heading"));
                foreach (HabitatBiome biome in Biomes)
                    report.Append('\n').Append(Loc.Format("enclosure.inspection.biome", Loc.Enum(biome), stats.BiomePercent(biome)));
                report.Append('\n').Append(Loc.Format("enclosure.inspection.water", stats.WaterArea, stats.WaterPercent));
                report.Append('\n').Append(Loc.Format("enclosure.inspection.dry", stats.DryArea, stats.DryTiles));
                return report.ToString();
            }
            string result = Loc.Format("enclosure.inspection.overview_report",
                Loc.Text(selected.IsSecured ? "park.enclosure_presentation.secured_perimeter" : "park.enclosure_presentation.unsecured_fence_gap").Trim(),
                stats.Area, stats.Tiles, stats.OpenArea, stats.OpenTiles, stats.OpenPercent,
                stats.ForestPercent, stats.TreeCount, stats.GravestoneCount, stats.ScarecrowCount, selected.GateCount,
                Loc.Text(selected.HasStaffAccess ? "park.enclosure_presentation.staff_access_connected" : "park.enclosure_presentation.staff_access_no_park_path").Trim());
            if (selectedCell.HasValue && specialMap != null)
            {
                Vector2Int cell = selectedCell.Value;
                if (specialMap.IsAviary(cell)) result += Loc.Text("special.enclosure.aviary");
                if (specialMap.IsAquarium(cell))
                {
                    string blocked = specialConstruction?.StatusAt(cell);
                    result += string.IsNullOrEmpty(blocked)
                        ? Loc.Text("special.enclosure.aquarium") : "\n" + blocked;
                }
            }
            return result;
        }

        private void ShowGround(bool value)
        { showingGround = value; Page = 0; reportSignature = null; Refresh(); }
        private void ChangePage(int direction)
        { Page = Mathf.Clamp(Page + direction, 0, Math.Max(0, pages.Count - 1)); ShowPage(); }
        private void ShowPage()
        {
            if (pages.Count == 0) return;
            information.text = pages[Page];
            bool paging = pages.Count > 1;
            PreviousPageButton.gameObject.SetActive(paging); NextPageButton.gameObject.SetActive(paging); pageText.gameObject.SetActive(paging);
            PreviousPageButton.interactable = Page > 0; NextPageButton.interactable = Page + 1 < pages.Count;
            Loc.Set(pageText, "amenity.ui.page", Page + 1, pages.Count);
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
