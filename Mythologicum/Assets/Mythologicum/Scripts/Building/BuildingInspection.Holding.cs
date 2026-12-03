using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    public sealed class CreatureHoldingRow
    {
        public CreatureDefinition Species { get; internal set; }
        public int AvailableCount { get; internal set; }
        public int DeliveryCount { get; internal set; }
        public Text NameText { get; internal set; }
        public Text CountText { get; internal set; }
        public Button ClaimButton { get; internal set; }
        internal GameObject Root;
    }

    public sealed partial class BuildingInspection
    {
        private GameObject holdingRoot;
        private Text holdingHeader, holdingHint, holdingEmpty, holdingPageText;
        private ParkProgression holdingProgression;
        private CreatureDeliveryWorld holdingDeliveries;
        private Action<ParkBuildingRecord, CreatureDefinition> beginClaim;
        private readonly List<CreatureHoldingRow> holdingRows = new List<CreatureHoldingRow>();
        private readonly List<CreatureDefinition> heldSpecies = new List<CreatureDefinition>();
        private int holdingSignature = int.MinValue, renderedHoldingPage = -1;
        private const int HoldingPageSize = 6;
        public GameObject HoldingRoot => holdingRoot;
        public IReadOnlyList<CreatureHoldingRow> HoldingRows => holdingRows;
        public Button PreviousHoldingButton { get; private set; }
        public Button NextHoldingButton { get; private set; }
        public int HoldingPage { get; private set; }
        public int HoldingPageCount { get; private set; } = 1;

        public void ConfigureCreatureHolding(ParkProgression progression, CreatureDeliveryWorld deliveries,
            Action<ParkBuildingRecord, CreatureDefinition> claim)
        {
            holdingProgression = progression; holdingDeliveries = deliveries; beginClaim = claim;
            holdingSignature = int.MinValue; Refresh();
        }

        private void CreateHoldingUI(Transform parent)
        {
            holdingRoot = ManagementWidgets.Rect(parent, "Expedition creature holding", Vector2.zero, new Vector2(680, 266)).gameObject;
            holdingHeader = Label(holdingRoot.transform, "Creature holding heading", Vector2.zero, new Vector2(520, 26), 20);
            holdingHint = Label(holdingRoot.transform, "Creature holding instructions", new Vector2(0, 28), new Vector2(680, 22), 15);
            holdingEmpty = Label(holdingRoot.transform, "Creature holding empty", new Vector2(40, 100), new Vector2(600, 86), 21);
            holdingEmpty.alignment = TextAnchor.MiddleCenter;
            PreviousHoldingButton = ManagementWidgets.Button(holdingRoot.transform, "Previous held creatures", new Vector2(0, 242),
                new Vector2(44, 24), () => { HoldingPage--; RefreshHolding(); }, 16);
            PreviousHoldingButton.GetComponentInChildren<Text>().text = "<";
            frame.StyleButton(PreviousHoldingButton);
            NextHoldingButton = ManagementWidgets.Button(holdingRoot.transform, "Next held creatures", new Vector2(636, 242),
                new Vector2(44, 24), () => { HoldingPage++; RefreshHolding(); }, 16);
            NextHoldingButton.GetComponentInChildren<Text>().text = ">";
            frame.StyleButton(NextHoldingButton);
            holdingPageText = Label(holdingRoot.transform, "Creature holding page", new Vector2(50, 242), new Vector2(580, 24), 16);
            holdingPageText.alignment = TextAnchor.MiddleCenter;
            holdingRoot.SetActive(false);
        }

        private void RefreshHolding()
        {
            PreviousOptionsButton.gameObject.SetActive(false); NextOptionsButton.gameObject.SetActive(false); optionsPageText.gameObject.SetActive(false);
            heldSpecies.Clear();
            int signature = (selected?.RuntimeId ?? 0) ^ Loc.Revision;
            unchecked
            {
                foreach (var definition in species)
                {
                    int stock = holdingProgression.Stock(definition.name), pending = holdingDeliveries?.PendingCount(definition.name) ?? 0;
                    if (stock <= 0 && pending <= 0) continue;
                    heldSpecies.Add(definition);
                    signature = signature * 397 ^ definition.name.GetHashCode() ^ stock ^ pending * 31;
                }
            }
            HoldingPageCount = Math.Max(1, (heldSpecies.Count + HoldingPageSize - 1) / HoldingPageSize);
            HoldingPage = Mathf.Clamp(HoldingPage, 0, HoldingPageCount - 1);
            if (holdingSignature != signature || renderedHoldingPage != HoldingPage)
            {
                holdingSignature = signature; renderedHoldingPage = HoldingPage;
                foreach (var row in holdingRows) { row.Root.SetActive(false); UnityEngine.Object.Destroy(row.Root); }
                holdingRows.Clear();
                for (int index = HoldingPage * HoldingPageSize; index < Math.Min(heldSpecies.Count, (HoldingPage + 1) * HoldingPageSize); index++)
                {
                    var definition = heldSpecies[index]; int slot = index % HoldingPageSize;
                    var box = ManagementWidgets.Box(holdingRoot.transform, "Held creature " + definition.name,
                        new Vector2(slot % 3 * 228, 54 + slot / 3 * 96), new Vector2(224, 88));
                    var row = new CreatureHoldingRow { Root = box, Species = definition };
                    box.GetComponent<Image>().color = frame.Definition.recess;
                    UIThemeElement.Mark(box, UIThemeRole.Ignore);
                    row.NameText = Label(box.transform, "Held creature name", new Vector2(6, 2), new Vector2(212, 28), 18);
                    row.CountText = Label(box.transform, "Held creature stock", new Vector2(6, 32), new Vector2(212, 22), 15);
                    row.ClaimButton = ManagementWidgets.Button(box.transform, "Claim " + definition.name, new Vector2(6, 58),
                        new Vector2(212, 26), () => { if (selected != null) beginClaim?.Invoke(selected, definition); }, 16);
                    frame.StyleButton(row.ClaimButton);
                    holdingRows.Add(row);
                }
                UIThemeApplicator.ApplyAll(panel.GetComponentInParent<Canvas>());
            }
            holdingHeader.text = Loc.Text("delivery.holding.title");
            holdingHint.text = Loc.Text("delivery.holding.instructions");
            holdingEmpty.gameObject.SetActive(heldSpecies.Count == 0);
            holdingEmpty.text = Loc.Text("delivery.holding.empty");
            foreach (var row in holdingRows)
            {
                row.AvailableCount = holdingProgression.Stock(row.Species.name);
                row.DeliveryCount = holdingDeliveries?.PendingCount(row.Species.name) ?? 0;
                row.NameText.text = row.Species.DisplayName;
                row.CountText.text = row.DeliveryCount > 0
                    ? Loc.Format("delivery.holding.stock_in_transit", row.AvailableCount, row.DeliveryCount)
                    : Loc.Format("delivery.holding.stock", row.AvailableCount);
                string block = holdingDeliveries?.ClaimBlock(selected, row.Species);
                row.ClaimButton.interactable = beginClaim != null && row.AvailableCount > 0 && string.IsNullOrEmpty(block);
                row.ClaimButton.GetComponentInChildren<Text>().text = Loc.Text("delivery.holding.claim");
                UIHoverTooltip.Attach(row.ClaimButton, row.ClaimButton.interactable ? Loc.Text("delivery.holding.instructions") : block);
            }
            bool paging = HoldingPageCount > 1;
            PreviousHoldingButton.gameObject.SetActive(paging); NextHoldingButton.gameObject.SetActive(paging); holdingPageText.gameObject.SetActive(paging);
            PreviousHoldingButton.interactable = HoldingPage > 0; NextHoldingButton.interactable = HoldingPage + 1 < HoldingPageCount;
            holdingPageText.text = Loc.Format("amenity.ui.page", HoldingPage + 1, HoldingPageCount);
        }
    }
}
