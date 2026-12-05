using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class StoragePanelUI : MonoBehaviour
{
    [System.Serializable]
    public class SlotWidgets
    {
        public Button button;
        public Image borderImage;
        public Image iconImage;
    }

    private struct InventoryEntry
    {
        public WeaponData weapon;
        public ConsumableData consumable;
        public int firstIndex;
        public int count;

        public bool IsValid => weapon != null || consumable != null;
    }

    [SerializeField] private TextMeshProUGUI bagWeightLabel;
    [SerializeField] private TextMeshProUGUI selectedInfoLabel;
    [SerializeField] private Button closeButton;
    [SerializeField] private List<SlotWidgets> storageSlots = new List<SlotWidgets>();
    [SerializeField] private List<SlotWidgets> bagSlots = new List<SlotWidgets>();

    private PlayerRunSession session;
    private PlayerInventory inventory;
    private PlayerWeaponController weaponController;

    private readonly List<InventoryEntry> bagEntries = new List<InventoryEntry>();
    private readonly List<InventoryEntry> storageEntries = new List<InventoryEntry>();
    private readonly Dictionary<Button, TextMeshProUGUI> countBadges = new Dictionary<Button, TextMeshProUGUI>();
    private readonly Dictionary<Button, TextMeshProUGUI> equippedBadges = new Dictionary<Button, TextMeshProUGUI>();

    private bool listenersBound;
    private bool toolbarBuilt;
    private bool hasSelection;
    private bool selectionIsStorage;
    private int selectedDisplayIndex = -1;
    private int bagPage;
    private int storagePage;

    private TextMeshProUGUI storageSectionLabel;
    private TextMeshProUGUI bagSectionLabel;
    private Button storagePrevBtn;
    private Button storageNextBtn;
    private TextMeshProUGUI storagePageLabel;
    private Button bagPrevBtn;
    private Button bagNextBtn;
    private TextMeshProUGUI bagPageLabel;
    private Button sortNameBtn;
    private Button sortGradeBtn;

    private bool isDragging;
    private bool dragFromStorage;
    private int dragFromDisplayIndex = -1;
    private Image dragGhostImage;
    private RectTransform dragGhostRect;
    private RectTransform panelRectTransform;

    private static readonly Color EmptyBorderColor = new Color(0.26f, 0.30f, 0.38f, 1f);
    private static readonly Color LockedBorderColor = new Color(0.16f, 0.19f, 0.24f, 0.55f);
    private static readonly Color SelectedBorderColor = new Color(0.30f, 0.95f, 0.55f, 1f);

    public void OpenPanel(PlayerRunSession runSession = null)
    {
        if (runSession != null)
        {
            session = runSession;
        }
        ResolvePlayer();
        ClearSelection();
        EndDragState();
        gameObject.SetActive(true);
        BindAndRefresh();
    }

    public void NotifyClosed()
    {
        ClearSelection();
        EndDragState();
    }

    public void BindAndRefresh()
    {
        ResolvePlayer();

        if (!listenersBound)
        {
            listenersBound = true;
            for (int i = 0; i < storageSlots.Count; i++)
            {
                int idx = i;
                AttachSlotHandlers(storageSlots[i], isStorage: true, idx);
            }
            for (int i = 0; i < bagSlots.Count; i++)
            {
                int idx = i;
                AttachSlotHandlers(bagSlots[i], isStorage: false, idx);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(OnCloseClicked);
            }
        }

        EnsureToolbarWidgets();
        RefreshUI();
    }

    private void OnEnable()
    {
        ResolvePlayer();
        SubscribeInventory(true);
        BindAndRefresh();
    }

    private void OnDisable()
    {
        EndDragState();
        SubscribeInventory(false);
    }

    private void ResolvePlayer()
    {
        if (session == null)
        {
            session = FindAnyObjectByType<PlayerRunSession>();
        }
        if (session != null)
        {
            PlayerInventory resolvedInv = session.GetComponent<PlayerInventory>();
            if (resolvedInv != inventory)
            {
                SubscribeInventory(false);
                inventory = resolvedInv;
                SubscribeInventory(true);
            }
            if (weaponController == null)
            {
                weaponController = session.GetComponent<PlayerWeaponController>();
            }
        }
    }

    private void SubscribeInventory(bool subscribe)
    {
        if (inventory == null)
        {
            return;
        }
        inventory.Changed -= HandleInventoryChanged;
        if (subscribe)
        {
            inventory.Changed += HandleInventoryChanged;
        }
    }

    private void HandleInventoryChanged()
    {
        if (gameObject.activeInHierarchy)
        {
            RefreshUI();
        }
    }

    private void AttachSlotHandlers(SlotWidgets slot, bool isStorage, int slotIndex)
    {
        if (slot == null || slot.button == null)
        {
            return;
        }

        Button btn = slot.button;
        btn.onClick.RemoveAllListeners();
        EnsureSlotBadges(slot);

        EventTrigger trigger = btn.GetComponent<EventTrigger>();
        if (trigger == null)
        {
            trigger = btn.gameObject.AddComponent<EventTrigger>();
        }
        trigger.triggers.Clear();

        var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        clickEntry.callback.AddListener(data =>
        {
            PointerEventData ped = data as PointerEventData;
            if (ped != null && ped.dragging)
            {
                return;
            }
            bool isRightClick = ped != null && ped.button == PointerEventData.InputButton.Right;
            int targetDisplayIdx = ToDisplayIndex(isStorage, slotIndex);
            bool sameAsCurrent = !hasSelection || (selectionIsStorage == isStorage && selectedDisplayIndex == targetDisplayIdx);
            bool isDoubleClick = ped != null && ped.button == PointerEventData.InputButton.Left && ped.clickCount >= 2 && sameAsCurrent;
            Keyboard kb = Keyboard.current;
            bool isShift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            OnSlotClicked(isStorage, slotIndex, quickAction: isRightClick || isShift || isDoubleClick);
        });
        trigger.triggers.Add(clickEntry);

        var beginDragEntry = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
        beginDragEntry.callback.AddListener(data =>
        {
            PointerEventData ped = data as PointerEventData;
            if (ped != null && ped.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            OnSlotBeginDrag(isStorage, slotIndex, ped);
        });
        trigger.triggers.Add(beginDragEntry);

        var dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        dragEntry.callback.AddListener(data =>
        {
            OnSlotDrag(data as PointerEventData);
        });
        trigger.triggers.Add(dragEntry);

        var dropEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drop };
        dropEntry.callback.AddListener(_ =>
        {
            OnSlotDrop(isStorage, slotIndex);
        });
        trigger.triggers.Add(dropEntry);

        var endDragEntry = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
        endDragEntry.callback.AddListener(_ =>
        {
            OnSlotEndDrag();
        });
        trigger.triggers.Add(endDragEntry);
    }

    private void EnsureSlotBadges(SlotWidgets slot)
    {
        if (slot == null || slot.button == null)
        {
            return;
        }

        if (slot.borderImage != null)
        {
            slot.borderImage.raycastTarget = true;
        }
        if (slot.iconImage != null)
        {
            slot.iconImage.raycastTarget = false;
        }

        TMP_FontAsset font = bagWeightLabel != null ? bagWeightLabel.font : null;
        if (!countBadges.ContainsKey(slot.button))
        {
            var countGo = new GameObject("CountBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            countGo.transform.SetParent(slot.button.transform, false);
            var rt = countGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.45f);
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, 0f);
            var txt = countGo.GetComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.fontSize = 13f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.BottomRight;
            txt.color = Color.white;
            txt.raycastTarget = false;
            txt.text = string.Empty;
            countBadges[slot.button] = txt;
        }

        if (!equippedBadges.ContainsKey(slot.button))
        {
            var eqGo = new GameObject("EquippedBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            eqGo.transform.SetParent(slot.button.transform, false);
            var rt = eqGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.55f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(4f, 0f);
            rt.offsetMax = new Vector2(-4f, -2f);
            var txt = eqGo.GetComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.fontSize = 12f;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.TopLeft;
            txt.color = Palette.Accent;
            txt.raycastTarget = false;
            txt.text = string.Empty;
            equippedBadges[slot.button] = txt;
        }
    }

    private void EnsureToolbarWidgets()
    {
        if (toolbarBuilt)
        {
            return;
        }
        toolbarBuilt = true;

        Transform cardTransform = closeButton != null ? closeButton.transform.parent : transform;
        if (cardTransform == null)
        {
            return;
        }

        Transform storageLblTf = cardTransform.Find("StorageSectionLabel");
        if (storageLblTf != null)
        {
            storageSectionLabel = storageLblTf.GetComponent<TextMeshProUGUI>();
        }
        Transform bagLblTf = cardTransform.Find("BagSectionLabel");
        if (bagLblTf != null)
        {
            bagSectionLabel = bagLblTf.GetComponent<TextMeshProUGUI>();
        }

        TMP_FontAsset font = bagWeightLabel != null ? bagWeightLabel.font : null;

        // Storage paging buttons on the right side of StorageSectionLabel row (y = -76)
        storagePrevBtn = CreateMiniButton(cardTransform, "StoragePrevBtn", "<", new Vector2(-116f, -74f), new Vector2(28f, 26f), font, () =>
        {
            if (storagePage > 0)
            {
                storagePage--;
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });
        storagePageLabel = CreateMiniLabel(cardTransform, "StoragePageLabel", "1/1", new Vector2(-62f, -74f), new Vector2(52f, 26f), font);
        storageNextBtn = CreateMiniButton(cardTransform, "StorageNextBtn", ">", new Vector2(-32f, -74f), new Vector2(28f, 26f), font, () =>
        {
            int maxPages = Mathf.Max(1, Mathf.CeilToInt(storageEntries.Count / (float)Mathf.Max(1, storageSlots.Count)));
            if (storagePage + 1 < maxPages)
            {
                storagePage++;
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });

        // Sort & Bag paging buttons on the right side of BagSectionLabel row (y = -420)
        sortNameBtn = CreateMiniButton(cardTransform, "SortNameBtn", "이름순", new Vector2(-248f, -418f), new Vector2(64f, 26f), font, () =>
        {
            if (inventory != null)
            {
                inventory.SortWeapons(false);
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });
        sortGradeBtn = CreateMiniButton(cardTransform, "SortGradeBtn", "등급순", new Vector2(-178f, -418f), new Vector2(64f, 26f), font, () =>
        {
            if (inventory != null)
            {
                inventory.SortWeapons(true);
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });
        bagPrevBtn = CreateMiniButton(cardTransform, "BagPrevBtn", "<", new Vector2(-116f, -418f), new Vector2(28f, 26f), font, () =>
        {
            if (bagPage > 0)
            {
                bagPage--;
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });
        bagPageLabel = CreateMiniLabel(cardTransform, "BagPageLabel", "1/1", new Vector2(-62f, -418f), new Vector2(52f, 26f), font);
        bagNextBtn = CreateMiniButton(cardTransform, "BagNextBtn", ">", new Vector2(-32f, -418f), new Vector2(28f, 26f), font, () =>
        {
            int maxPages = Mathf.Max(1, Mathf.CeilToInt(bagEntries.Count / (float)Mathf.Max(1, bagSlots.Count)));
            if (bagPage + 1 < maxPages)
            {
                bagPage++;
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
            }
        });
    }

    private static Button CreateMiniButton(
        Transform parent,
        string name,
        string label,
        Vector2 anchoredPos,
        Vector2 size,
        TMP_FontAsset font,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        var img = go.GetComponent<Image>();
        img.color = new Color(0.18f, 0.24f, 0.34f, 0.95f);

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        var txt = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null) txt.font = font;
        txt.fontSize = 13f;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
        txt.text = label;
        txt.raycastTarget = false;

        return btn;
    }

    private static TextMeshProUGUI CreateMiniLabel(
        Transform parent,
        string name,
        string text,
        Vector2 anchoredPos,
        Vector2 size,
        TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        var txt = go.GetComponent<TextMeshProUGUI>();
        if (font != null) txt.font = font;
        txt.fontSize = 13f;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = new Color(0.82f, 0.86f, 0.92f, 1f);
        txt.text = text;
        txt.raycastTarget = false;
        return txt;
    }

    private void RebuildEntries()
    {
        bagEntries.Clear();
        storageEntries.Clear();
        if (inventory == null)
        {
            return;
        }

        int bagSlotCount = Mathf.Max(bagSlots.Count, Mathf.Max(inventory.BagSize, inventory.GetHighestOccupiedSlot(false) + 1));
        int bagPerPage = Mathf.Max(1, bagSlots.Count);
        bagSlotCount = Mathf.CeilToInt(bagSlotCount / (float)bagPerPage) * bagPerPage;
        for (int i = 0; i < bagSlotCount; i++)
        {
            bagEntries.Add(BuildSlotEntry(isStorage: false, slotIndex: i));
        }

        int storageSlotCount = Mathf.Max(storageSlots.Count, inventory.GetHighestOccupiedSlot(true) + 1);
        int storagePerPage = Mathf.Max(1, storageSlots.Count);
        storageSlotCount = Mathf.CeilToInt(storageSlotCount / (float)storagePerPage) * storagePerPage;
        for (int i = 0; i < storageSlotCount; i++)
        {
            storageEntries.Add(BuildSlotEntry(isStorage: true, slotIndex: i));
        }
    }

    private InventoryEntry BuildSlotEntry(bool isStorage, int slotIndex)
    {
        if (inventory != null && inventory.TryGetSlotEntry(isStorage, slotIndex, out WeaponData w, out ConsumableData c, out int firstIdx, out int count))
        {
            return new InventoryEntry { weapon = w, consumable = c, firstIndex = firstIdx, count = count };
        }
        return default;
    }

    private static int CountValidEntries(List<InventoryEntry> entries)
    {
        int total = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].IsValid)
            {
                total++;
            }
        }
        return total;
    }

    private int ToDisplayIndex(bool isStorage, int slotIndex)
    {
        return isStorage
            ? storagePage * Mathf.Max(1, storageSlots.Count) + slotIndex
            : bagPage * Mathf.Max(1, bagSlots.Count) + slotIndex;
    }

    private InventoryEntry GetEntry(bool isStorage, int displayIndex)
    {
        List<InventoryEntry> list = isStorage ? storageEntries : bagEntries;
        if (displayIndex < 0 || displayIndex >= list.Count)
        {
            return default;
        }
        return list[displayIndex];
    }

    public void OnSlotClicked(bool isStorage, int slotIndex, bool quickAction = false)
    {
        ResolvePlayer();
        if (inventory == null)
        {
            return;
        }

        int displayIdx = ToDisplayIndex(isStorage, slotIndex);
        InventoryEntry clicked = GetEntry(isStorage, displayIdx);
        bool isLobby = session == null || session.State == PlayerRunState.Lobby;

        if (quickAction)
        {
            if (isLobby)
            {
                QuickTransferEntry(isStorage, displayIdx);
            }
            else
            {
                UseOrEquipInDungeon(isStorage, clicked);
            }
            return;
        }

        if (!isLobby && isStorage)
        {
            ClearSelection();
            RefreshUI();
            SetStatusMessage("보관함 입출고 및 변경은 로비에서만 가능합니다.");
            return;
        }

        if (!isStorage && displayIdx >= inventory.BagSize)
        {
            ClearSelection();
            RefreshUI();
            SetStatusMessage($"가방 확장이 필요한 잠금 칸입니다 (현재 {inventory.BagSize}칸).");
            return;
        }

        if (!hasSelection)
        {
            if (!clicked.IsValid)
            {
                return;
            }
            hasSelection = true;
            selectionIsStorage = isStorage;
            selectedDisplayIndex = displayIdx;
            GameAudioManager.Instance.PlayUiClick();
            RefreshUI();
            return;
        }

        if (selectionIsStorage == isStorage && selectedDisplayIndex == displayIdx)
        {
            // Clicking an already selected bag item equips weapon / uses consumable in dungeon, or equips weapon in lobby.
            if (!isStorage && clicked.IsValid)
            {
                if (!isLobby)
                {
                    UseOrEquipInDungeon(false, clicked);
                }
                else if (clicked.weapon != null && weaponController != null)
                {
                    weaponController.Equip(clicked.firstIndex);
                    ClearSelection();
                    GameAudioManager.Instance.PlayUiClick();
                    RefreshUI();
                    SetStatusMessage($"장착됨: {PlayerUITheme.WeaponDisplayNameWithGrade(clicked.weapon)}");
                }
                else
                {
                    ClearSelection();
                    RefreshUI();
                }
            }
            else
            {
                ClearSelection();
                RefreshUI();
            }
            return;
        }

        if (selectionIsStorage != isStorage)
        {
            if (!isLobby)
            {
                ClearSelection();
                RefreshUI();
                SetStatusMessage("보관함 입출고 및 변경은 로비에서만 가능합니다.");
                return;
            }

            if (TryTransferToDisplaySlot(selectionIsStorage, selectedDisplayIndex, displayIdx, out string feedback))
            {
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
                if (!string.IsNullOrEmpty(feedback))
                {
                    SetStatusMessage(feedback);
                }
            }
            return;
        }

        // Clicked a different slot in the same container -> move or swap into the target slot.
        if (TryMoveOrSwapSlotInContainer(isStorage, selectedDisplayIndex, displayIdx, out string moveFeedback))
        {
            ClearSelection();
            GameAudioManager.Instance.PlayUiClick();
            RefreshUI();
            if (!string.IsNullOrEmpty(moveFeedback))
            {
                SetStatusMessage(moveFeedback);
            }
        }
        else
        {
            ClearSelection();
            RefreshUI();
        }
    }

    private void QuickTransferEntry(bool fromStorage, int displayIdx)
    {
        if (TryTransferEntry(fromStorage, displayIdx))
        {
            ClearSelection();
            GameAudioManager.Instance.PlayUiClick();
            RefreshUI();
        }
    }

    private bool TryMoveOrSwapSlotInContainer(bool isStorage, int fromDisplayIdx, int toDisplayIdx, out string feedback)
    {
        feedback = null;
        if (inventory == null)
        {
            return false;
        }

        bool isLobby = session == null || session.State == PlayerRunState.Lobby;
        if (!isLobby && isStorage)
        {
            feedback = "보관함 입출고 및 변경은 로비에서만 가능합니다.";
            SetStatusMessage(feedback);
            return false;
        }

        if (!isStorage && toDisplayIdx >= inventory.BagSize)
        {
            feedback = $"가방 확장이 필요한 잠금 칸입니다 (현재 {inventory.BagSize}칸).";
            SetStatusMessage(feedback);
            return false;
        }

        bool targetHadItem = GetEntry(isStorage, toDisplayIdx).IsValid;
        if (!inventory.TryMoveSlot(isStorage, fromDisplayIdx, toDisplayIdx))
        {
            feedback = "아이템 위치를 이동할 수 없습니다.";
            SetStatusMessage(feedback);
            return false;
        }

        feedback = targetHadItem ? "두 아이템의 위치를 바꿨습니다." : "아이템을 선택한 칸으로 이동했습니다.";
        return true;
    }

    private bool TryTransferToDisplaySlot(bool fromStorage, int fromDisplayIdx, int toDisplayIdx, out string feedback)
    {
        feedback = null;
        if (inventory == null)
        {
            return false;
        }

        if (session == null || session.State != PlayerRunState.Lobby)
        {
            feedback = "보관함 입출고 및 변경은 로비에서만 가능합니다.";
            SetStatusMessage(feedback);
            return false;
        }

        InventoryEntry srcEntry = GetEntry(fromStorage, fromDisplayIdx);
        if (!srcEntry.IsValid)
        {
            return false;
        }

        if (fromStorage && toDisplayIdx >= inventory.BagSize)
        {
            feedback = $"가방 확장이 필요한 잠금 칸입니다 (현재 {inventory.BagSize}칸).";
            SetStatusMessage(feedback);
            return false;
        }

        InventoryEntry dstEntry = GetEntry(!fromStorage, toDisplayIdx);
        if (fromStorage && !dstEntry.IsValid && inventory.ItemCount >= inventory.BagSize)
        {
            feedback = "가방이 가득 차서 꺼낼 수 없습니다!";
            SetStatusMessage(feedback);
            return false;
        }

        if (!inventory.TryTransferToSlot(fromStorage, fromDisplayIdx, toDisplayIdx))
        {
            feedback = fromStorage ? "가방이 가득 차서 꺼낼 수 없습니다!" : "아이템 이동에 실패했습니다.";
            SetStatusMessage(feedback);
            return false;
        }

        feedback = dstEntry.IsValid ? "창고와 가방 아이템을 교체했습니다." : "아이템을 선택한 칸에 배치했습니다.";
        return true;
    }

    private void UseOrEquipInDungeon(bool isStorage, InventoryEntry entry)
    {
        if (!entry.IsValid)
        {
            return;
        }
        if (isStorage)
        {
            SetStatusMessage("보관함 입출고는 로비에서만 가능합니다.");
            return;
        }

        if (entry.weapon != null)
        {
            if (weaponController != null && weaponController.Equip(entry.firstIndex))
            {
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
                SetStatusMessage($"장착됨: {PlayerUITheme.WeaponDisplayNameWithGrade(entry.weapon)}");
            }
            return;
        }

        if (entry.consumable != null)
        {
            if (inventory.UseConsumable(entry.firstIndex))
            {
                ClearSelection();
                GameAudioManager.Instance.PlayUiClick();
                RefreshUI();
                SetStatusMessage($"사용함: {entry.consumable.DisplayName}");
            }
            else
            {
                SetStatusMessage(entry.consumable.Effect == ConsumableEffect.Heal
                    ? "체력이 이미 가득 차 있습니다."
                    : "마나가 이미 가득 차 있습니다.");
            }
        }
    }

    private bool TryTransferEntry(bool fromStorage, int displayIdx)
    {
        if (session == null || session.State != PlayerRunState.Lobby)
        {
            SetStatusMessage("보관함 입출고는 로비에서만 가능합니다.");
            return false;
        }

        InventoryEntry entry = GetEntry(fromStorage, displayIdx);
        if (!entry.IsValid)
        {
            return false;
        }

        if (fromStorage && inventory.ItemCount >= inventory.BagSize)
        {
            SetStatusMessage("가방이 가득 차서 꺼낼 수 없습니다!");
            return false;
        }

        bool ok = entry.weapon != null
            ? inventory.Transfer(entry.firstIndex, fromStorage)
            : inventory.TransferConsumable(entry.firstIndex, fromStorage);

        if (!ok)
        {
            SetStatusMessage("아이템 이동에 실패했습니다.");
            return false;
        }
        return true;
    }

    public void OnSlotBeginDrag(bool isStorage, int slotIndex, PointerEventData ped = null)
    {
        ResolvePlayer();
        if (inventory == null)
        {
            return;
        }

        bool isLobby = session == null || session.State == PlayerRunState.Lobby;
        if (!isLobby && isStorage)
        {
            return;
        }

        int displayIdx = ToDisplayIndex(isStorage, slotIndex);
        InventoryEntry entry = GetEntry(isStorage, displayIdx);
        if (!entry.IsValid)
        {
            return;
        }

        ClearSelection();
        isDragging = true;
        dragFromStorage = isStorage;
        dragFromDisplayIndex = displayIdx;

        Sprite icon = entry.weapon != null
            ? PlayerUITheme.GetWeaponIcon(entry.weapon)
            : PlayerUITheme.GetConsumableIcon(entry.consumable);

        EnsureDragGhost();
        if (dragGhostImage != null)
        {
            dragGhostImage.sprite = icon;
            dragGhostImage.enabled = icon != null;
            dragGhostImage.color = new Color(1f, 1f, 1f, 0.9f);
            dragGhostImage.gameObject.SetActive(true);
            dragGhostRect.SetAsLastSibling();
            UpdateGhostPosition(ped);
        }

        RefreshUI();
    }

    public void OnSlotDrag(PointerEventData ped)
    {
        if (!isDragging)
        {
            return;
        }
        UpdateGhostPosition(ped);
    }

    public void OnSlotDrop(bool toStorage, int toSlotIndex)
    {
        if (!isDragging)
        {
            return;
        }

        ResolvePlayer();
        bool isLobby = session == null || session.State == PlayerRunState.Lobby;
        int toDisplayIdx = ToDisplayIndex(toStorage, toSlotIndex);
        string feedback = null;

        if (!isLobby && toStorage)
        {
            feedback = "보관함 입출고 및 변경은 로비에서만 가능합니다.";
        }
        else if (dragFromStorage != toStorage)
        {
            if (TryTransferToDisplaySlot(dragFromStorage, dragFromDisplayIndex, toDisplayIdx, out feedback))
            {
                GameAudioManager.Instance.PlayUiClick();
            }
        }
        else if (dragFromDisplayIndex != toDisplayIdx)
        {
            if (TryMoveOrSwapSlotInContainer(toStorage, dragFromDisplayIndex, toDisplayIdx, out feedback))
            {
                GameAudioManager.Instance.PlayUiClick();
            }
        }

        EndDragState();
        RefreshUI();
        if (!string.IsNullOrEmpty(feedback))
        {
            SetStatusMessage(feedback);
        }
    }

    public void OnSlotEndDrag()
    {
        if (!isDragging)
        {
            return;
        }
        EndDragState();
        RefreshUI();
    }

    private void EnsureDragGhost()
    {
        if (dragGhostImage != null)
        {
            return;
        }

        panelRectTransform = transform as RectTransform;
        GameObject ghostGo = new GameObject("DragGhostIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        ghostGo.transform.SetParent(transform, false);
        dragGhostRect = ghostGo.GetComponent<RectTransform>();
        dragGhostRect.sizeDelta = new Vector2(68f, 68f);

        dragGhostImage = ghostGo.GetComponent<Image>();
        dragGhostImage.preserveAspect = true;
        dragGhostImage.raycastTarget = false;
        ghostGo.SetActive(false);
    }

    private void UpdateGhostPosition(PointerEventData ped)
    {
        if (dragGhostRect == null || ped == null)
        {
            return;
        }

        if (panelRectTransform == null)
        {
            panelRectTransform = transform as RectTransform;
        }

        if (panelRectTransform != null &&
            RectTransformUtility.ScreenPointToWorldPointInRectangle(panelRectTransform, ped.position, ped.pressEventCamera, out Vector3 worldPos))
        {
            dragGhostRect.position = worldPos;
        }
    }

    private void EndDragState()
    {
        isDragging = false;
        dragFromDisplayIndex = -1;
        if (dragGhostImage != null)
        {
            dragGhostImage.gameObject.SetActive(false);
        }
    }

    private void ClearSelection()
    {
        hasSelection = false;
        selectedDisplayIndex = -1;
    }

    private void SetStatusMessage(string message)
    {
        if (selectedInfoLabel != null)
        {
            selectedInfoLabel.text = message;
        }
    }

    public void RefreshUI()
    {
        ResolvePlayer();
        RebuildEntries();

        bool isLobby = session == null || session.State == PlayerRunState.Lobby;
        int storagePerPage = Mathf.Max(1, storageSlots.Count);
        int bagPerPage = Mathf.Max(1, bagSlots.Count);
        int storageTotalPages = Mathf.Max(1, Mathf.CeilToInt(storageEntries.Count / (float)storagePerPage));
        int bagTotalPages = Mathf.Max(1, Mathf.CeilToInt(bagEntries.Count / (float)bagPerPage));
        storagePage = Mathf.Clamp(storagePage, 0, storageTotalPages - 1);
        bagPage = Mathf.Clamp(bagPage, 0, bagTotalPages - 1);

        WeaponData equippedWeapon = weaponController != null ? weaponController.CurrentWeapon : null;
        int bagCap = inventory != null ? inventory.BagSize : 6;

        for (int i = 0; i < storageSlots.Count; i++)
        {
            int displayIdx = storagePage * storagePerPage + i;
            InventoryEntry entry = GetEntry(true, displayIdx);
            bool isSel = hasSelection && selectionIsStorage && selectedDisplayIndex == displayIdx;
            bool isDragSrc = isDragging && dragFromStorage && dragFromDisplayIndex == displayIdx;
            UpdateSlotVisual(storageSlots[i], entry, isSel, isDragSrc, isEquipped: false, dimmedContainer: !isLobby, lockedSlot: false);
        }

        for (int i = 0; i < bagSlots.Count; i++)
        {
            int displayIdx = bagPage * bagPerPage + i;
            InventoryEntry entry = GetEntry(false, displayIdx);
            bool isSel = hasSelection && !selectionIsStorage && selectedDisplayIndex == displayIdx;
            bool isDragSrc = isDragging && !dragFromStorage && dragFromDisplayIndex == displayIdx;
            bool isEq = entry.weapon != null && equippedWeapon != null && entry.weapon == equippedWeapon;
            bool isLocked = displayIdx >= bagCap;
            UpdateSlotVisual(bagSlots[i], entry, isSel, isDragSrc, isEq, dimmedContainer: false, lockedSlot: isLocked);
        }

        if (bagWeightLabel != null && inventory != null)
        {
            bagWeightLabel.text = $"가방 용량: {inventory.ItemCount} / {inventory.BagSize}";
        }

        if (storageSectionLabel != null)
        {
            int storageItemTypes = CountValidEntries(storageEntries);
            storageSectionLabel.text = isLobby
                ? $"창고 슬롯 ({storageItemTypes}종)"
                : $"창고 슬롯 ({storageItemTypes}종 · 로비 전용)";
        }

        if (bagSectionLabel != null)
        {
            int used = inventory != null ? inventory.ItemCount : 0;
            bagSectionLabel.text = $"내 가방 ({used} / {bagCap}칸)";
        }

        bool showStoragePaging = storageTotalPages > 1;
        if (storagePrevBtn != null) { storagePrevBtn.gameObject.SetActive(showStoragePaging); storagePrevBtn.interactable = storagePage > 0; }
        if (storagePageLabel != null) { storagePageLabel.gameObject.SetActive(showStoragePaging); storagePageLabel.text = $"{storagePage + 1}/{storageTotalPages}"; }
        if (storageNextBtn != null) { storageNextBtn.gameObject.SetActive(showStoragePaging); storageNextBtn.interactable = storagePage + 1 < storageTotalPages; }

        bool showBagPaging = bagTotalPages > 1;
        if (bagPrevBtn != null) { bagPrevBtn.gameObject.SetActive(showBagPaging); bagPrevBtn.interactable = bagPage > 0; }
        if (bagPageLabel != null) { bagPageLabel.gameObject.SetActive(showBagPaging); bagPageLabel.text = $"{bagPage + 1}/{bagTotalPages}"; }
        if (bagNextBtn != null) { bagNextBtn.gameObject.SetActive(showBagPaging); bagNextBtn.interactable = bagPage + 1 < bagTotalPages; }

        if (sortNameBtn != null)
        {
            ((RectTransform)sortNameBtn.transform).anchoredPosition = showBagPaging ? new Vector2(-248f, -418f) : new Vector2(-102f, -418f);
        }
        if (sortGradeBtn != null)
        {
            ((RectTransform)sortGradeBtn.transform).anchoredPosition = showBagPaging ? new Vector2(-178f, -418f) : new Vector2(-32f, -418f);
        }

        if (selectedInfoLabel != null)
        {
            if (isDragging)
            {
                InventoryEntry dragEntry = GetEntry(dragFromStorage, dragFromDisplayIndex);
                selectedInfoLabel.text = dragEntry.IsValid
                    ? $"이동 중: {FormatEntrySummary(dragEntry)} - 놓을 칸에 드롭하세요"
                    : string.Empty;
            }
            else if (hasSelection)
            {
                InventoryEntry selEntry = GetEntry(selectionIsStorage, selectedDisplayIndex);
                if (selEntry.IsValid)
                {
                    string actionHint = isLobby
                        ? (selectionIsStorage
                            ? "원하는 칸 클릭/드래그: 배치·교체 · 우클릭/더블클릭: 빠른 이동"
                            : "원하는 칸 클릭/드래그: 배치·교체 · 다시 클릭: 장착 · 우클릭/더블클릭: 보관")
                        : (selEntry.weapon != null
                            ? "원하는 가방 칸 클릭/드래그: 위치 이동 · 다시 클릭/우클릭/더블클릭: 장착"
                            : "원하는 가방 칸 클릭/드래그: 위치 이동 · 다시 클릭/우클릭/더블클릭: 사용");
                    selectedInfoLabel.text = $"{FormatEntrySummary(selEntry)}\n{actionHint}";
                }
                else
                {
                    selectedInfoLabel.text = string.Empty;
                }
            }
            else
            {
                selectedInfoLabel.text = isLobby
                    ? "아이템을 드래그하거나 클릭→원하는 칸 클릭으로 창고/가방에 자유롭게 배치하세요. (우클릭·더블클릭: 빠른 이동)"
                    : "가방 아이템은 드래그·클릭으로 칸 이동이 가능하며, 더블클릭·우클릭으로 장착/사용할 수 있습니다.";
            }
        }
    }

    private static string FormatEntrySummary(InventoryEntry entry)
    {
        if (entry.weapon != null)
        {
            WeaponData w = entry.weapon;
            return $"{PlayerUITheme.WeaponDisplayNameWithGrade(w)} x{entry.count}  (피해 {w.Damage}×{w.ProjectileCount} / 마나 {w.ManaCost} / 간격 {w.AttackDelay:0.##}s)";
        }
        if (entry.consumable != null)
        {
            ConsumableData c = entry.consumable;
            string effectStr = c.Effect == ConsumableEffect.Heal ? $"체력 +{c.Amount}" : $"마나 +{c.Amount}";
            return $"{c.DisplayName} [소모품] x{entry.count}  ({effectStr})";
        }
        return string.Empty;
    }

    private void UpdateSlotVisual(
        SlotWidgets slot,
        InventoryEntry entry,
        bool isSelected,
        bool isDragSource,
        bool isEquipped,
        bool dimmedContainer,
        bool lockedSlot)
    {
        if (slot == null)
        {
            return;
        }

        EnsureSlotBadges(slot);

        Sprite icon = entry.weapon != null
            ? PlayerUITheme.GetWeaponIcon(entry.weapon)
            : entry.consumable != null
                ? PlayerUITheme.GetConsumableIcon(entry.consumable)
                : null;

        if (slot.iconImage != null)
        {
            if (icon != null)
            {
                slot.iconImage.enabled = true;
                slot.iconImage.sprite = icon;
                slot.iconImage.preserveAspect = true;
                float alpha = isDragSource ? 0.35f : (dimmedContainer ? 0.5f : 1f);
                slot.iconImage.color = new Color(1f, 1f, 1f, alpha);
            }
            else
            {
                slot.iconImage.enabled = false;
                slot.iconImage.sprite = null;
            }
        }

        if (slot.button != null)
        {
            if (countBadges.TryGetValue(slot.button, out TextMeshProUGUI countTxt) && countTxt != null)
            {
                countTxt.text = entry.IsValid && entry.count > 1 ? $"x{entry.count}" : string.Empty;
            }
            if (equippedBadges.TryGetValue(slot.button, out TextMeshProUGUI eqTxt) && eqTxt != null)
            {
                eqTxt.text = isEquipped ? "E" : string.Empty;
            }
        }

        if (slot.borderImage != null)
        {
            if (isSelected || isDragSource)
            {
                slot.borderImage.color = SelectedBorderColor;
            }
            else if (lockedSlot)
            {
                slot.borderImage.color = LockedBorderColor;
            }
            else if (!entry.IsValid)
            {
                slot.borderImage.color = EmptyBorderColor;
            }
            else if (entry.consumable != null)
            {
                slot.borderImage.color = entry.consumable.Effect == ConsumableEffect.Heal
                    ? new Color(0.92f, 0.36f, 0.48f, 1f)
                    : new Color(0.32f, 0.68f, 0.98f, 1f);
            }
            else
            {
                switch (entry.weapon.WeaponGrade)
                {
                    case WeaponGrade.Rare:
                        slot.borderImage.color = new Color(0.25f, 0.58f, 1.0f, 1f);
                        break;
                    case WeaponGrade.Legendary:
                        slot.borderImage.color = new Color(1.0f, 0.82f, 0.18f, 1f);
                        break;
                    case WeaponGrade.Mid:
                        slot.borderImage.color = new Color(0.24f, 0.85f, 0.66f, 1f);
                        break;
                    default:
                        slot.borderImage.color = new Color(0.62f, 0.66f, 0.72f, 1f);
                        break;
                }
            }
        }
    }

    private void OnCloseClicked()
    {
        GameAudioManager.Instance.PlayUiClick();
        if (HudController.Instance != null)
        {
            HudController.Instance.CloseStoragePanel();
        }
    }

    public void AssignReferences(
        TextMeshProUGUI weightLbl,
        TextMeshProUGUI infoLbl,
        Button closeBtn,
        List<SlotWidgets> storageList,
        List<SlotWidgets> bagList)
    {
        bagWeightLabel = weightLbl;
        selectedInfoLabel = infoLbl;
        closeButton = closeBtn;
        storageSlots = storageList;
        bagSlots = bagList;
    }
}
