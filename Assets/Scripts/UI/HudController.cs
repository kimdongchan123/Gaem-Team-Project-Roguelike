using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudController : MonoBehaviour
{
    public static HudController Instance { get; private set; }

    [Header("HUD Elements")]
    [SerializeField] private TMP_FontAsset koreanFontAsset;
    [SerializeField] private GameObject gameplayHudRoot;
    [SerializeField] private Image hpBarFill;
    [SerializeField] private TextMeshProUGUI hpLabel;
    [SerializeField] private Image energyBarFill;
    [SerializeField] private TextMeshProUGUI energyLabel;
    [SerializeField] private TextMeshProUGUI goldLabel;
    [SerializeField] private TextMeshProUGUI stageLabel;
    [SerializeField] private TextMeshProUGUI weaponLabel;
    [SerializeField] private TextMeshProUGUI interactPromptLabel;

    [Header("Bottom 6-Slot Hotbar")]
    [SerializeField] private RectTransform hotbarPanelRoot;
    [SerializeField] private TextMeshProUGUI hotbarSelectedItemLabel;
    [SerializeField] private List<Button> hotbarSlotButtons = new List<Button>();
    [SerializeField] private List<Image> hotbarSlotBorders = new List<Image>();
    [SerializeField] private List<Image> hotbarSlotIcons = new List<Image>();
    [SerializeField] private List<TextMeshProUGUI> hotbarSlotKeyLabels = new List<TextMeshProUGUI>();

    [Header("Minimap")]
    [SerializeField] private RectTransform minimapContainer;
    [SerializeField] private Image minimapCellPrefab;

    [Header("Milestone & Transition Overlays")]
    [SerializeField] private Image flashOverlay;
    [SerializeField] private TextMeshProUGUI milestoneBannerText;
    [SerializeField] private Image screenFadeOverlay;

    [Header("Shell Panels & Buttons")]
    [SerializeField] private GameObject titlePanel;
    [SerializeField] private TextMeshProUGUI titlePromptText;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Button pauseResumeButton;
    [SerializeField] private Button pauseRestartButton;
    [SerializeField] private Button pauseTitleButton;
    [SerializeField] private GameObject portalChoicePanel;
    [SerializeField] private TextMeshProUGUI portalChoiceDescLabel;
    [SerializeField] private Button portalNextStageButton;
    [SerializeField] private Button portalReturnLobbyButton;
    [SerializeField] private UpgradePanelUI upgradePanel;
    [SerializeField] private StoragePanelUI storagePanel;
    [SerializeField] private GameObject endedPanel;
    [SerializeField] private TextMeshProUGUI endedBannerText;
    [SerializeField] private TextMeshProUGUI endedStatsText;
    [SerializeField] private Button endedRestartButton;
    [SerializeField] private Button endedTitleButton;

    private struct HotbarEntry
    {
        public WeaponData weapon;
        public ConsumableData consumable;
        public int firstIndex;
        public int count;

        public bool IsValid => weapon != null || consumable != null;
    }

    private readonly Dictionary<RoomSystem, Image> minimapCells = new Dictionary<RoomSystem, Image>();
    private readonly List<RoomSystem> sceneRooms = new List<RoomSystem>();
    private readonly List<HotbarEntry> hotbarEntries = new List<HotbarEntry>();
    private readonly Dictionary<int, TextMeshProUGUI> hotbarCountBadges = new Dictionary<int, TextMeshProUGUI>();

    private PlayerRunSession session;
    private PlayerHealth playerHealth;
    private PlayerMana playerMana;
    private PlayerInventory playerInventory;
    private PlayerWeaponController weaponController;
    private PlayerStats playerStats;
    private ShopTestUI shopTestUI;
    private GameObject ownedEventSystem;

    private int lastHp = -1;
    private int lastMaxHp = -1;
    private int lastMana = -1;
    private int lastMaxMana = -1;
    private int lastCrystals = -1;
    private int lastRunCrystals = -1;
    private int lastGoldOrCount = -1;
    private int lastBagSize = -1;
    private int lastWeaponIndex = -1;
    private int lastWeaponCount = -1;
    private WeaponData lastWeaponRef;
    private int lastHotbarSignature = -1;
    private string selectedConsumableKey;
    private int lastHotbarButtonFrame = -1;
    private int worldConsumableClickHandledFrame = -1;
    private int lastMouseTrackFrame = -1;
    private bool wasLeftMouseDownLastFrame;
    private bool attackSuppressedUntilMouseUp;
    private string hotbarFeedbackMessage;
    private float hotbarFeedbackUntil;
    private PlayerRunState lastState = (PlayerRunState)(-1);
    private int lastFloor = -1;
    private string lastLocation;
    private float nextPickupScanTime;
    private bool deathScreenShown;
    private bool shopWasOpenLastFrame;
    private int modalClosedFrame = -1;
    private GameObject minimapPanelRoot;

    private Coroutine hpTweenRoutine;
    private Coroutine energyTweenRoutine;
    private Coroutine milestoneRoutine;
    private Coroutine fadeRoutine;

    public Image HpBarFill => hpBarFill;
    public Image EnergyBarFill => energyBarFill;

    public bool IsUpgradeModalOpen => upgradePanel != null && upgradePanel.gameObject.activeSelf;
    public bool IsStorageModalOpen => storagePanel != null && storagePanel.gameObject.activeSelf;
    public bool IsPauseMenuOpen => pausePanel != null && pausePanel.activeSelf;
    public bool IsAnyHudModalOpen => IsUpgradeModalOpen || IsStorageModalOpen || IsPauseMenuOpen;
    public bool HasSelectedConsumable => TryGetSelectedConsumableEntry(out _, out _);

    public void ClearConsumableSelection()
    {
        if (string.IsNullOrEmpty(selectedConsumableKey))
        {
            return;
        }
        selectedConsumableKey = null;
        RefreshHotbar(force: true);
    }

    public bool ShouldSuppressWeaponAttack()
    {
        return TryHandleSelectedConsumableWorldClick();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
        }

        if (EventSystem.current == null)
        {
            ownedEventSystem = new GameObject("HUD EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        if (minimapContainer != null && minimapContainer.parent != null)
        {
            minimapPanelRoot = minimapContainer.parent.gameObject;
        }

        EnsureInitialPanelStates();
        BindRuntimeUiListeners();
    }

    private void EnsureInitialPanelStates()
    {
        if (upgradePanel != null) upgradePanel.gameObject.SetActive(false);
        if (storagePanel != null) storagePanel.gameObject.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (portalChoicePanel != null) portalChoicePanel.SetActive(false);
        if (endedPanel != null) endedPanel.SetActive(false);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (flashOverlay != null) flashOverlay.gameObject.SetActive(false);
        if (milestoneBannerText != null) milestoneBannerText.gameObject.SetActive(false);
        if (screenFadeOverlay != null) screenFadeOverlay.gameObject.SetActive(false);
        if (interactPromptLabel != null) interactPromptLabel.gameObject.SetActive(false);
        if (gameplayHudRoot != null) gameplayHudRoot.SetActive(true);
    }

    private void BindRuntimeUiListeners()
    {
        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(GameAudioManager.Instance.MusicVolume);
            musicSlider.onValueChanged.RemoveAllListeners();
            musicSlider.onValueChanged.AddListener(val => GameAudioManager.Instance.SetMusicVolume(val));
        }

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(GameAudioManager.Instance.SfxVolume);
            sfxSlider.onValueChanged.RemoveAllListeners();
            sfxSlider.onValueChanged.AddListener(val => GameAudioManager.Instance.SetSfxVolume(val));
        }

        if (pauseResumeButton != null)
        {
            pauseResumeButton.onClick.RemoveAllListeners();
            pauseResumeButton.onClick.AddListener(ClosePauseMenu);
        }

        if (pauseRestartButton != null)
        {
            pauseRestartButton.onClick.RemoveAllListeners();
            pauseRestartButton.onClick.AddListener(RestartActiveScene);
        }

        if (pauseTitleButton != null)
        {
            pauseTitleButton.onClick.RemoveAllListeners();
            pauseTitleButton.onClick.AddListener(ReturnToTitle);
        }

        if (portalNextStageButton != null)
        {
            portalNextStageButton.onClick.RemoveAllListeners();
            portalNextStageButton.onClick.AddListener(() => SelectPortalDestination(goNextStage: true));
        }

        if (portalReturnLobbyButton != null)
        {
            portalReturnLobbyButton.onClick.RemoveAllListeners();
            portalReturnLobbyButton.onClick.AddListener(() => SelectPortalDestination(goNextStage: false));
        }

        if (endedRestartButton != null)
        {
            endedRestartButton.onClick.RemoveAllListeners();
            endedRestartButton.onClick.AddListener(ReturnToLobbyFromDeath);
        }

        if (endedTitleButton != null)
        {
            endedTitleButton.onClick.RemoveAllListeners();
            endedTitleButton.onClick.AddListener(ReturnToTitle);
        }

        for (int i = 0; i < hotbarSlotButtons.Count; i++)
        {
            int capturedSlot = i;
            if (hotbarSlotButtons[i] != null)
            {
                hotbarSlotButtons[i].onClick.RemoveAllListeners();
                hotbarSlotButtons[i].onClick.AddListener(() => ActivateHotbarSlot(capturedSlot));
            }
        }
    }

    private void OnEnable()
    {
        RoomSystem.CurrentRoomChanged += HandleCurrentRoomChanged;
    }

    private void OnDisable()
    {
        RoomSystem.CurrentRoomChanged -= HandleCurrentRoomChanged;
        SubscribePlayerEvents(false);
    }

    private void OnDestroy()
    {
        SubscribePlayerEvents(false);
        if (ownedEventSystem != null)
        {
            Destroy(ownedEventSystem);
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        ResolvePlayer(forceRefresh: true);
        BuildMinimapRooms();
        RefreshAllHud(forceImmediateBars: true);
    }

    private void Update()
    {
        if (session == null)
        {
            ResolvePlayer(forceRefresh: true);
        }

        HandleShortcuts();
        TryHandleSelectedConsumableWorldClick();
        RefreshDynamicHud();

        shopWasOpenLastFrame = shopTestUI != null && shopTestUI.IsOpen;
    }

    private void ResolvePlayer(bool forceRefresh = false)
    {
        if (session == null)
        {
            session = FindAnyObjectByType<PlayerRunSession>();
        }
        if (shopTestUI == null)
        {
            shopTestUI = FindAnyObjectByType<ShopTestUI>();
        }

        if (session == null)
        {
            return;
        }

        PlayerHealth nextHp = session.GetComponent<PlayerHealth>();
        if (nextHp != playerHealth || forceRefresh)
        {
            SubscribePlayerEvents(false);
            playerHealth = nextHp;
            playerMana = session.GetComponent<PlayerMana>();
            playerInventory = session.GetComponent<PlayerInventory>();
            weaponController = session.GetComponent<PlayerWeaponController>();
            playerStats = session.GetComponent<PlayerStats>();
            SubscribePlayerEvents(true);
        }
    }

    private void SubscribePlayerEvents(bool subscribe)
    {
        if (playerInventory != null)
        {
            playerInventory.Changed -= HandleInventoryChanged;
            if (subscribe) playerInventory.Changed += HandleInventoryChanged;
        }
        if (session != null)
        {
            session.RunStarted -= HandleRunStarted;
            session.LobbyEntered -= HandleLobbyEntered;
            if (subscribe)
            {
                session.RunStarted += HandleRunStarted;
                session.LobbyEntered += HandleLobbyEntered;
            }
        }
    }

    private void HandleRunStarted()
    {
        deathScreenShown = false;
        selectedConsumableKey = null;
        attackSuppressedUntilMouseUp = false;
        if (endedPanel != null) endedPanel.SetActive(false);
        BuildMinimapRooms();
        RefreshAllHud(forceImmediateBars: true);
        PlayScreenFadeTransition(0.25f);
    }

    private void HandleLobbyEntered()
    {
        deathScreenShown = false;
        selectedConsumableKey = null;
        attackSuppressedUntilMouseUp = false;
        if (endedPanel != null) endedPanel.SetActive(false);
        ClearMinimapCells();
        RefreshAllHud(forceImmediateBars: true);
    }

    private void HandleInventoryChanged()
    {
        RefreshHotbar(force: true);
        RefreshCurrencyAndStage(force: true);
    }

    private void HandleCurrentRoomChanged(RoomSystem room)
    {
        RefreshMinimapColors();
        RefreshCurrencyAndStage(force: true);
    }

    private void HandleShortcuts()
    {
        if (session == null || session.State == PlayerRunState.Dead)
        {
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (IsUpgradeModalOpen)
                {
                    CloseUpgradePanel();
                    return;
                }
                if (IsStorageModalOpen)
                {
                    CloseStoragePanel();
                    return;
                }
                if (IsPauseMenuOpen)
                {
                    ClosePauseMenu();
                    return;
                }
                bool shopOpen = shopTestUI != null && shopTestUI.IsOpen;
                if (!shopOpen && !shopWasOpenLastFrame && modalClosedFrame != Time.frameCount && !session.MenuOpen)
                {
                    OpenPauseMenu();
                }
                return;
            }

            if (kb.iKey.wasPressedThisFrame)
            {
                if (IsStorageModalOpen)
                {
                    CloseStoragePanel();
                }
                else if (!IsUpgradeModalOpen && !IsPauseMenuOpen && (shopTestUI == null || !shopTestUI.IsOpen))
                {
                    OpenStoragePanel();
                }
                return;
            }
        }

        bool shopModalOpen = shopTestUI != null && shopTestUI.IsOpen;
        if (!session.MenuOpen && !IsAnyHudModalOpen && !shopModalOpen)
        {
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ActivateHotbarSlot(0);
                else if (kb.digit2Key.wasPressedThisFrame) ActivateHotbarSlot(1);
                else if (kb.digit3Key.wasPressedThisFrame) ActivateHotbarSlot(2);
                else if (kb.digit4Key.wasPressedThisFrame) ActivateHotbarSlot(3);
                else if (kb.digit5Key.wasPressedThisFrame) ActivateHotbarSlot(4);
                else if (kb.digit6Key.wasPressedThisFrame) ActivateHotbarSlot(5);
            }

            if (Mouse.current != null)
            {
                float scrollY = Mouse.current.scroll.y.ReadValue();
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    CycleHotbarSlot(scrollY > 0f ? 1 : -1);
                }
            }
        }
    }

    private void CycleHotbarSlot(int direction)
    {
        if (session == null || session.State == PlayerRunState.Dead || session.MenuOpen || IsAnyHudModalOpen)
        {
            return;
        }

        RebuildHotbarEntries();
        if (hotbarEntries.Count == 0)
        {
            return;
        }

        var validSlots = new List<int>(hotbarEntries.Count);
        for (int i = 0; i < hotbarEntries.Count; i++)
        {
            if (hotbarEntries[i].IsValid)
            {
                validSlots.Add(i);
            }
        }
        if (validSlots.Count == 0)
        {
            return;
        }

        int currentPos = -1;
        if (TryGetSelectedConsumableEntry(out _, out int selectedPotionSlotIdx))
        {
            currentPos = validSlots.IndexOf(selectedPotionSlotIdx);
        }
        else if (weaponController != null && weaponController.CurrentWeapon != null)
        {
            WeaponData curWeapon = weaponController.CurrentWeapon;
            for (int i = 0; i < validSlots.Count; i++)
            {
                if (hotbarEntries[validSlots[i]].weapon == curWeapon)
                {
                    currentPos = i;
                    break;
                }
            }
        }

        if (validSlots.Count == 1 && currentPos == 0)
        {
            return;
        }

        int step = direction >= 0 ? 1 : -1;
        int nextPos = currentPos < 0
            ? (step > 0 ? 0 : validSlots.Count - 1)
            : (currentPos + step + validSlots.Count) % validSlots.Count;

        HotbarEntry target = hotbarEntries[validSlots[nextPos]];
        hotbarFeedbackMessage = null;
        hotbarFeedbackUntil = 0f;

        if (target.weapon != null)
        {
            selectedConsumableKey = null;
            if (weaponController != null)
            {
                weaponController.Equip(target.firstIndex);
            }
            RefreshHotbar(force: true);
            return;
        }

        if (target.consumable != null)
        {
            selectedConsumableKey = PlayerInventory.GetSlotKey(target.consumable);
            RefreshHotbar(force: true);
        }
    }

    private void ActivateHotbarSlot(int slotIndex)
    {
        if (session == null || session.State == PlayerRunState.Dead || session.MenuOpen || IsAnyHudModalOpen)
        {
            return;
        }

        lastHotbarButtonFrame = Time.frameCount;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            attackSuppressedUntilMouseUp = true;
        }

        RebuildHotbarEntries();
        WeaponData current = weaponController != null ? weaponController.CurrentWeapon : null;
        int pageStart = GetHotbarPageStart(current);
        int targetIndex = pageStart + slotIndex;

        if (hotbarEntries.Count == 0)
        {
            if (weaponController != null && slotIndex >= 0 && slotIndex < weaponController.WeaponCount && weaponController.Equip(slotIndex))
            {
                selectedConsumableKey = null;
                GameAudioManager.Instance.PlayUiClick();
                RefreshHotbar(force: true);
            }
            return;
        }

        if (targetIndex < 0 || targetIndex >= hotbarEntries.Count)
        {
            return;
        }

        HotbarEntry entry = hotbarEntries[targetIndex];
        if (entry.weapon != null)
        {
            selectedConsumableKey = null;
            hotbarFeedbackMessage = null;
            hotbarFeedbackUntil = 0f;
            if (weaponController != null && weaponController.Equip(entry.firstIndex))
            {
                GameAudioManager.Instance.PlayUiClick();
                RefreshHotbar(force: true);
            }
            return;
        }

        if (entry.consumable == null || playerInventory == null)
        {
            return;
        }

        string key = PlayerInventory.GetSlotKey(entry.consumable);
        if (selectedConsumableKey != key)
        {
            selectedConsumableKey = key;
            hotbarFeedbackMessage = null;
            hotbarFeedbackUntil = 0f;
            GameAudioManager.Instance.PlayUiClick();
            RefreshHotbar(force: true);
            return;
        }

        TryUseSelectedConsumable();
    }

    private bool TryHandleSelectedConsumableWorldClick()
    {
        bool isMouseDown = Mouse.current != null && Mouse.current.leftButton.isPressed;
        bool justPressed = false;
        if (lastMouseTrackFrame != Time.frameCount)
        {
            lastMouseTrackFrame = Time.frameCount;
            bool hwPressedThisFrame = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            justPressed = isMouseDown && (!wasLeftMouseDownLastFrame || hwPressedThisFrame);
            wasLeftMouseDownLastFrame = isMouseDown;
        }

        if (worldConsumableClickHandledFrame == Time.frameCount)
        {
            return HasSelectedConsumable || attackSuppressedUntilMouseUp;
        }

        if (!isMouseDown)
        {
            attackSuppressedUntilMouseUp = false;
            return HasSelectedConsumable;
        }

        if (!HasSelectedConsumable)
        {
            return attackSuppressedUntilMouseUp || lastHotbarButtonFrame == Time.frameCount;
        }

        if (lastHotbarButtonFrame == Time.frameCount || modalClosedFrame == Time.frameCount || IsPointerOverUiElement())
        {
            attackSuppressedUntilMouseUp = true;
            return true;
        }

        if (justPressed &&
            session != null &&
            session.State != PlayerRunState.Dead &&
            !session.MenuOpen &&
            !IsAnyHudModalOpen)
        {
            worldConsumableClickHandledFrame = Time.frameCount;
            attackSuppressedUntilMouseUp = true;
            TryUseSelectedConsumable();
            return true;
        }

        return attackSuppressedUntilMouseUp || HasSelectedConsumable;
    }

    private static bool IsPointerOverUiElement()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private bool TryUseSelectedConsumable()
    {
        if (playerInventory == null || session == null)
        {
            selectedConsumableKey = null;
            return false;
        }

        RebuildHotbarEntries();
        if (!TryGetSelectedConsumableEntry(out HotbarEntry entry, out _))
        {
            selectedConsumableKey = null;
            RefreshHotbar(force: true);
            return false;
        }

        if (session.State != PlayerRunState.Running)
        {
            ShowHotbarFeedback("물약은 던전에서만 사용할 수 있습니다.", 1.6f);
            return false;
        }

        if (playerInventory.UseConsumable(entry.firstIndex))
        {
            GameAudioManager.Instance.PlayUiClick();
            RefreshVitals(forceImmediateBars: false);
            if (!HasConsumableKeyInInventory(selectedConsumableKey))
            {
                selectedConsumableKey = null;
            }
            ShowHotbarFeedback($"{entry.consumable.DisplayName} 사용!", 1.4f);
            return true;
        }

        string reason = playerHealth != null && playerHealth.IsDead
            ? "사망 상태에서는 사용할 수 없습니다."
            : (entry.consumable.Effect == ConsumableEffect.Heal
                ? "체력이 이미 가득 차 있습니다."
                : "마나가 이미 가득 차 있습니다.");
        ShowHotbarFeedback(reason, 1.4f);
        return false;
    }

    private bool HasConsumableKeyInInventory(string key)
    {
        if (playerInventory == null || string.IsNullOrEmpty(key))
        {
            return false;
        }

        IReadOnlyList<ConsumableData> list = playerInventory.Consumables;
        for (int i = 0; i < list.Count; i++)
        {
            if (PlayerInventory.GetSlotKey(list[i]) == key)
            {
                return true;
            }
        }
        return false;
    }

    private bool TryGetSelectedConsumableEntry(out HotbarEntry entry, out int hotbarSlotIndex)
    {
        entry = default;
        hotbarSlotIndex = -1;
        if (string.IsNullOrEmpty(selectedConsumableKey) || playerInventory == null)
        {
            return false;
        }

        int slotCount = Mathf.Max(6, playerInventory.BagSize);
        for (int i = 0; i < slotCount; i++)
        {
            if (playerInventory.TryGetSlotEntry(false, i, out WeaponData w, out ConsumableData c, out int firstIdx, out int count) &&
                c != null &&
                PlayerInventory.GetSlotKey(c) == selectedConsumableKey)
            {
                entry = new HotbarEntry { weapon = w, consumable = c, firstIndex = firstIdx, count = count };
                hotbarSlotIndex = i;
                return true;
            }
        }

        selectedConsumableKey = null;
        return false;
    }

    private void RefreshAllHud(bool forceImmediateBars)
    {
        RefreshVitals(forceImmediateBars);
        RefreshCurrencyAndStage(force: true);
        RefreshHotbar(force: true);
        RefreshMinimapColors();
    }

    private void RefreshDynamicHud()
    {
        if (session == null)
        {
            return;
        }

        RefreshVitals(forceImmediateBars: false);
        RefreshCurrencyAndStage(force: false);
        RefreshHotbar(force: false);
        RefreshInteractPrompt();

        if (session.State == PlayerRunState.Dead && !deathScreenShown)
        {
            deathScreenShown = true;
            ShowDeathEndedScreen();
        }
    }

    private void RefreshVitals(bool forceImmediateBars)
    {
        if (playerHealth != null)
        {
            int curHp = playerHealth.CurrentHealth;
            int maxHp = Mathf.Max(1, playerHealth.MaxHealth);
            if (forceImmediateBars || curHp != lastHp || maxHp != lastMaxHp)
            {
                lastHp = curHp;
                lastMaxHp = maxHp;
                ApplyHealthBar(curHp, maxHp, forceImmediateBars);
            }
        }

        if (playerMana != null)
        {
            int curMp = playerMana.CurrentMana;
            int maxMp = Mathf.Max(1, playerMana.MaxMana);
            if (forceImmediateBars || curMp != lastMana || maxMp != lastMaxMana)
            {
                lastMana = curMp;
                lastMaxMana = maxMp;
                ApplyEnergyBar(curMp, maxMp, forceImmediateBars);
            }
        }
    }

    private void ApplyHealthBar(int current, int max, bool immediate)
    {
        if (hpLabel != null)
        {
            hpLabel.text = $"체력  {current}/{max}";
        }
        float target = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        if (hpBarFill != null)
        {
            if (hpTweenRoutine != null) StopCoroutine(hpTweenRoutine);
            if (immediate || !gameObject.activeInHierarchy)
            {
                hpBarFill.fillAmount = target;
            }
            else
            {
                float start = hpBarFill.fillAmount;
                hpTweenRoutine = StartCoroutine(Ease.Tween(0.25f, t =>
                {
                    if (hpBarFill != null) hpBarFill.fillAmount = Mathf.Lerp(start, target, t);
                }, Ease.OutCubic, unscaled: true));
            }
        }
    }

    private void ApplyEnergyBar(int current, int max, bool immediate)
    {
        if (energyLabel != null)
        {
            energyLabel.text = $"마나  {current}/{max}";
        }
        float target = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        if (energyBarFill != null)
        {
            if (energyTweenRoutine != null) StopCoroutine(energyTweenRoutine);
            if (immediate || !gameObject.activeInHierarchy)
            {
                energyBarFill.fillAmount = target;
            }
            else
            {
                float start = energyBarFill.fillAmount;
                energyTweenRoutine = StartCoroutine(Ease.Tween(0.25f, t =>
                {
                    if (energyBarFill != null) energyBarFill.fillAmount = Mathf.Lerp(start, target, t);
                }, Ease.OutCubic, unscaled: true));
            }
        }
    }

    private void RefreshCurrencyAndStage(bool force)
    {
        if (session == null)
        {
            return;
        }

        int bankCrystals = session.Progression != null ? session.Progression.Data.crystals : 0;
        int runCrystals = session.RunCrystals;
        if (force || bankCrystals != lastCrystals || runCrystals != lastRunCrystals)
        {
            lastCrystals = bankCrystals;
            lastRunCrystals = runCrystals;
            if (weaponLabel != null)
            {
                weaponLabel.text = session.State == PlayerRunState.Running && runCrystals > 0
                    ? $"블루 크리스탈: {bankCrystals} (+{runCrystals})"
                    : $"블루 크리스탈: {bankCrystals}";
            }
        }

        int goldOrCount = shopTestUI != null
            ? shopTestUI.CurrentGold
            : (playerInventory != null ? playerInventory.ItemCount : 0);
        int bagCap = playerInventory != null ? playerInventory.BagSize : 6;
        if (force || goldOrCount != lastGoldOrCount || bagCap != lastBagSize)
        {
            lastGoldOrCount = goldOrCount;
            lastBagSize = bagCap;
            if (goldLabel != null)
            {
                goldLabel.text = shopTestUI != null
                    ? $"골드: {goldOrCount} G"
                    : $"가방: {goldOrCount} / {bagCap}  [I]";
            }
        }

        if (force || session.State != lastState || session.Floor != lastFloor || session.Location != lastLocation)
        {
            lastState = session.State;
            lastFloor = session.Floor;
            lastLocation = session.Location;

            if (stageLabel != null)
            {
                stageLabel.text = session.State == PlayerRunState.Lobby
                    ? "성역 로비"
                    : $"{session.Floor}층 · {session.Location}";
            }

            if (minimapPanelRoot != null)
            {
                minimapPanelRoot.SetActive(session.State == PlayerRunState.Running && sceneRooms.Count > 0);
            }
        }
    }

    private void ShowHotbarFeedback(string message, float duration)
    {
        hotbarFeedbackMessage = message;
        hotbarFeedbackUntil = Time.unscaledTime + duration;
        RefreshHotbar(force: true);
    }

    private void RebuildHotbarEntries()
    {
        hotbarEntries.Clear();
        if (playerInventory != null)
        {
            int slotCount = Mathf.Max(6, playerInventory.BagSize);
            for (int i = 0; i < slotCount; i++)
            {
                if (playerInventory.TryGetSlotEntry(false, i, out WeaponData w, out ConsumableData c, out int firstIdx, out int count))
                {
                    hotbarEntries.Add(new HotbarEntry { weapon = w, consumable = c, firstIndex = firstIdx, count = count });
                }
                else
                {
                    hotbarEntries.Add(default);
                }
            }
        }
        else if (weaponController != null && weaponController.CurrentWeapon != null)
        {
            hotbarEntries.Add(new HotbarEntry { weapon = weaponController.CurrentWeapon, firstIndex = 0, count = 1 });
        }
    }

    private int GetHotbarPageStart(WeaponData current)
    {
        if (hotbarEntries.Count <= 6)
        {
            return 0;
        }
        if (TryGetSelectedConsumableEntry(out _, out int selectedSlotIdx))
        {
            return (selectedSlotIdx / 6) * 6;
        }
        if (current == null)
        {
            return 0;
        }
        for (int i = 0; i < hotbarEntries.Count; i++)
        {
            if (hotbarEntries[i].weapon == current)
            {
                return (i / 6) * 6;
            }
        }
        return 0;
    }

    private int ComputeHotbarSignature(int currentIdx, int weaponCount, WeaponData current, bool hasFeedback)
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + currentIdx;
            hash = hash * 31 + weaponCount;
            hash = hash * 31 + (current != null ? current.GetInstanceID() : 0);
            hash = hash * 31 + (!string.IsNullOrEmpty(selectedConsumableKey) ? selectedConsumableKey.GetHashCode() : 0);
            hash = hash * 31 + (hasFeedback ? 1 : 0);
            hash = hash * 31 + (hasFeedback && hotbarFeedbackMessage != null ? hotbarFeedbackMessage.GetHashCode() : 0);

            if (playerInventory != null)
            {
                IReadOnlyList<string> bagLayout = playerInventory.BagSlotLayout;
                if (bagLayout != null)
                {
                    hash = hash * 31 + bagLayout.Count;
                    for (int i = 0; i < bagLayout.Count; i++)
                    {
                        hash = hash * 31 + (bagLayout[i] != null ? bagLayout[i].GetHashCode() : 0);
                    }
                }

                IReadOnlyList<WeaponData> weapons = playerInventory.Weapons;
                if (weapons != null)
                {
                    hash = hash * 31 + weapons.Count;
                    for (int i = 0; i < weapons.Count; i++)
                    {
                        hash = hash * 31 + (weapons[i] != null ? weapons[i].GetInstanceID() : 0);
                    }
                }

                IReadOnlyList<ConsumableData> consumables = playerInventory.Consumables;
                if (consumables != null)
                {
                    hash = hash * 31 + consumables.Count;
                    for (int i = 0; i < consumables.Count; i++)
                    {
                        hash = hash * 31 + (consumables[i] != null ? consumables[i].GetInstanceID() : 0);
                    }
                }
            }

            return hash;
        }
    }

    private TextMeshProUGUI EnsureHotbarCountBadge(int slotIndex)
    {
        if (hotbarCountBadges.TryGetValue(slotIndex, out TextMeshProUGUI existing) && existing != null)
        {
            return existing;
        }

        Transform parent = (slotIndex < hotbarSlotButtons.Count && hotbarSlotButtons[slotIndex] != null)
            ? hotbarSlotButtons[slotIndex].transform
            : (slotIndex < hotbarSlotBorders.Count && hotbarSlotBorders[slotIndex] != null)
                ? hotbarSlotBorders[slotIndex].transform
                : null;
        if (parent == null)
        {
            return null;
        }

        Transform existingTf = parent.Find("CountBadge");
        if (existingTf != null && existingTf.TryGetComponent(out TextMeshProUGUI foundTxt))
        {
            hotbarCountBadges[slotIndex] = foundTxt;
            return foundTxt;
        }

        TMP_FontAsset font = koreanFontAsset != null
            ? koreanFontAsset
            : (slotIndex < hotbarSlotKeyLabels.Count && hotbarSlotKeyLabels[slotIndex] != null)
                ? hotbarSlotKeyLabels[slotIndex].font
                : (hotbarSelectedItemLabel != null ? hotbarSelectedItemLabel.font : null);

        var countGo = new GameObject("CountBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        countGo.transform.SetParent(parent, false);
        var rt = countGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0.42f);
        rt.offsetMin = new Vector2(4f, 3f);
        rt.offsetMax = new Vector2(-5f, -1f);

        var txt = countGo.GetComponent<TextMeshProUGUI>();
        if (font != null)
        {
            txt.font = font;
        }
        txt.fontSize = 14f;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.BottomRight;
        txt.color = Palette.CharacterSecondary;
        txt.raycastTarget = false;
        txt.text = string.Empty;

        hotbarCountBadges[slotIndex] = txt;
        return txt;
    }

    private void RefreshHotbar(bool force)
    {
        if (weaponController == null && playerInventory == null)
        {
            return;
        }

        int currentIdx = weaponController != null ? weaponController.CurrentWeaponNumber - 1 : -1;
        int count = weaponController != null
            ? weaponController.WeaponCount
            : (playerInventory != null && playerInventory.Weapons != null ? playerInventory.Weapons.Count : 0);
        WeaponData current = weaponController != null ? weaponController.CurrentWeapon : null;

        bool hasFeedback = !string.IsNullOrEmpty(hotbarFeedbackMessage) && Time.unscaledTime < hotbarFeedbackUntil;
        if (!hasFeedback && !string.IsNullOrEmpty(hotbarFeedbackMessage))
        {
            hotbarFeedbackMessage = null;
            hotbarFeedbackUntil = 0f;
        }

        int signature = ComputeHotbarSignature(currentIdx, count, current, hasFeedback);
        if (!force && signature == lastHotbarSignature && currentIdx == lastWeaponIndex && count == lastWeaponCount && current == lastWeaponRef)
        {
            return;
        }

        lastHotbarSignature = signature;
        lastWeaponIndex = currentIdx;
        lastWeaponCount = count;
        lastWeaponRef = current;

        RebuildHotbarEntries();

        bool hasSelectedPotion = TryGetSelectedConsumableEntry(out HotbarEntry selectedPotionEntry, out int selectedPotionSlotIdx);
        int pageStart = GetHotbarPageStart(current);

        if (hotbarSelectedItemLabel != null)
        {
            if (hasFeedback)
            {
                hotbarSelectedItemLabel.text = hotbarFeedbackMessage;
            }
            else if (hasSelectedPotion && selectedPotionEntry.consumable != null)
            {
                ConsumableData c = selectedPotionEntry.consumable;
                string effectStr = c.Effect == ConsumableEffect.Heal ? $"체력 +{c.Amount}" : $"마나 +{c.Amount}";
                string qtyStr = selectedPotionEntry.count > 1 ? $" x{selectedPotionEntry.count}" : string.Empty;
                int keyNum = (selectedPotionSlotIdx % 6) + 1;
                string useHint = session != null && session.State == PlayerRunState.Running
                    ? $"좌클릭 또는 [{keyNum}] 재입력: 사용"
                    : $"던전에서 좌클릭·[{keyNum}] 재입력으로 사용";
                hotbarSelectedItemLabel.text = $"{c.DisplayName}{qtyStr} ({effectStr})  ·  {useHint}";
            }
            else if (current != null)
            {
                int cost = current.IsMagicWeapon ? current.ManaCost : 0;
                int totalPages = Mathf.Max(1, Mathf.CeilToInt(hotbarEntries.Count / 6f));
                string pageInfo = totalPages > 1 ? $"  ({(pageStart / 6) + 1}/{totalPages})" : string.Empty;
                int potionCount = playerInventory != null && playerInventory.Consumables != null ? playerInventory.Consumables.Count : 0;
                string potionHint = potionCount > 0 ? $"  ·  물약 {potionCount} [1-6]" : string.Empty;
                hotbarSelectedItemLabel.text =
                    $"{PlayerUITheme.WeaponDisplayNameWithGrade(current)} (피해 {current.Damage}×{current.ProjectileCount} / 마나 {cost} / 간격 {current.AttackDelay:0.##}s){pageInfo}{potionHint}";
            }
            else
            {
                hotbarSelectedItemLabel.text = "장착한 무기 없음";
            }
        }

        for (int i = 0; i < hotbarSlotBorders.Count; i++)
        {
            int entryIndex = pageStart + i;
            HotbarEntry entry = (entryIndex >= 0 && entryIndex < hotbarEntries.Count) ? hotbarEntries[entryIndex] : default;
            bool isSelected = entry.IsValid && (hasSelectedPotion
                ? (entry.consumable != null && entryIndex == selectedPotionSlotIdx)
                : (entry.weapon != null && entry.weapon == current));

            Image borderImg = hotbarSlotBorders[i];
            Color borderColor = GetHotbarBorderColor(entry);
            if (borderImg != null)
            {
                borderImg.color = borderColor;
                borderImg.rectTransform.localScale = isSelected ? new Vector3(1.12f, 1.12f, 1f) : Vector3.one;
            }

            if (i < hotbarSlotKeyLabels.Count && hotbarSlotKeyLabels[i] != null)
            {
                hotbarSlotKeyLabels[i].text = (i + 1).ToString();
                hotbarSlotKeyLabels[i].color = isSelected
                    ? Palette.Accent
                    : entry.consumable != null
                        ? borderColor
                        : Palette.CharacterSecondary;
            }

            if (i < hotbarSlotIcons.Count && hotbarSlotIcons[i] != null)
            {
                Image iconImg = hotbarSlotIcons[i];
                Sprite icon = entry.weapon != null
                    ? PlayerUITheme.GetWeaponIcon(entry.weapon)
                    : entry.consumable != null
                        ? PlayerUITheme.GetConsumableIcon(entry.consumable)
                        : null;
                if (icon != null)
                {
                    iconImg.enabled = true;
                    iconImg.sprite = icon;
                    iconImg.preserveAspect = true;
                    iconImg.color = Palette.ClearWhite;
                }
                else
                {
                    iconImg.enabled = false;
                    iconImg.sprite = null;
                }
            }

            TextMeshProUGUI countBadge = EnsureHotbarCountBadge(i);
            if (countBadge != null)
            {
                countBadge.text = entry.IsValid && entry.count > 1 ? $"x{entry.count}" : string.Empty;
            }
        }
    }

    private static Color GetHotbarBorderColor(HotbarEntry entry)
    {
        if (!entry.IsValid)
        {
            return Palette.Floor;
        }

        if (entry.consumable != null)
        {
            return entry.consumable.Effect == ConsumableEffect.Heal
                ? Palette.HealthRed
                : Palette.EnergyBlue;
        }

        switch (entry.weapon.WeaponGrade)
        {
            case WeaponGrade.Rare: return Palette.EnergyBlue;
            case WeaponGrade.Legendary: return Palette.Accent;
            case WeaponGrade.Mid: return Palette.CharacterPrimary;
            default: return Palette.Floor;
        }
    }

    private void RefreshInteractPrompt()
    {
        if (interactPromptLabel == null || session == null)
        {
            return;
        }

        if (Time.unscaledTime < nextPickupScanTime)
        {
            return;
        }
        nextPickupScanTime = Time.unscaledTime + 0.15f;

        string prompt = string.Empty;
        if (session.CanAct)
        {
            float nearest = 1.25f;
            foreach (WorldPickup pickup in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
            {
                float distance = Vector2.Distance(session.transform.position, pickup.transform.position);
                if (distance <= nearest)
                {
                    nearest = distance;
                    prompt = "E  줍기 · " + pickup.Label;
                }
            }
        }

        interactPromptLabel.text = prompt;
        interactPromptLabel.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
    }

    private void BuildMinimapRooms()
    {
        ClearMinimapCells();
        sceneRooms.Clear();

        if (minimapContainer == null || minimapCellPrefab == null)
        {
            return;
        }

        RoomSystem[] found = FindObjectsByType<RoomSystem>(FindObjectsSortMode.None);
        if (found == null || found.Length == 0)
        {
            if (minimapPanelRoot != null) minimapPanelRoot.SetActive(false);
            return;
        }

        sceneRooms.AddRange(found);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < sceneRooms.Count; i++)
        {
            Vector2 pos = GetRoomWorldCenter(sceneRooms[i]);
            min = Vector2.Min(min, pos);
            max = Vector2.Max(max, pos);
        }

        Rect rect = minimapContainer.rect;
        float availW = Mathf.Max(40f, rect.width - 36f);
        float availH = Mathf.Max(40f, rect.height - 32f);
        float spanX = Mathf.Max(1f, max.x - min.x);
        float spanY = Mathf.Max(1f, max.y - min.y);
        Vector2 mid = (min + max) * 0.5f;

        for (int i = 0; i < sceneRooms.Count; i++)
        {
            RoomSystem room = sceneRooms[i];
            Vector2 center = GetRoomWorldCenter(room);
            float nx = max.x - min.x > 0.5f ? ((center.x - mid.x) / spanX) * availW : 0f;
            float ny = max.y - min.y > 0.5f ? ((center.y - mid.y) / spanY) * availH : 0f;

            Image cellImg = Instantiate(minimapCellPrefab, minimapContainer);
            cellImg.gameObject.name = $"MinimapCell_{room.RoomId}";
            cellImg.rectTransform.anchoredPosition = new Vector2(nx, ny);
            cellImg.rectTransform.sizeDelta = new Vector2(22f, 16f);
            minimapCells[room] = cellImg;
        }

        if (minimapPanelRoot != null)
        {
            minimapPanelRoot.SetActive(session == null || session.State == PlayerRunState.Running);
        }

        RefreshMinimapColors();
    }

    private static Vector2 GetRoomWorldCenter(RoomSystem room)
    {
        BoxCollider2D col = room.GetComponent<BoxCollider2D>();
        return col != null ? (Vector2)col.bounds.center : (Vector2)room.transform.position;
    }

    public void ClearMinimapCells()
    {
        foreach (KeyValuePair<RoomSystem, Image> kvp in minimapCells)
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value.gameObject);
            }
        }
        minimapCells.Clear();
    }

    private void RefreshMinimapColors()
    {
        foreach (KeyValuePair<RoomSystem, Image> kvp in minimapCells)
        {
            RoomSystem room = kvp.Key;
            Image cell = kvp.Value;
            if (room == null || cell == null)
            {
                continue;
            }

            bool discovered = room.HasBeenEntered || room == RoomSystem.CurrentRoom;
            cell.gameObject.SetActive(discovered);
            if (!discovered)
            {
                continue;
            }

            if (room == RoomSystem.CurrentRoom)
            {
                cell.color = Palette.CharacterPrimary;
            }
            else if (room.name.Contains("Boss"))
            {
                cell.color = Palette.BossPurple;
            }
            else if (room.Type == RoomSystem.RoomType.Shop)
            {
                cell.color = Palette.Accent;
            }
            else if (room.IsCleared)
            {
                cell.color = Palette.WallTop;
            }
            else
            {
                cell.color = Palette.EnemyCrimson;
            }
        }
    }

    public void OpenStoragePanel()
    {
        ResolvePlayer();
        if (storagePanel == null)
        {
            Transform found = transform.Find("StoragePanel");
            if (found != null) storagePanel = found.GetComponent<StoragePanelUI>();
        }
        if (storagePanel == null)
        {
            return;
        }

        if (IsUpgradeModalOpen) upgradePanel.gameObject.SetActive(false);
        if (IsPauseMenuOpen) pausePanel.SetActive(false);

        storagePanel.OpenPanel(session);
        SyncHudVisibilityAndPause();
    }

    public void CloseStoragePanel()
    {
        modalClosedFrame = Time.frameCount;
        if (storagePanel != null)
        {
            storagePanel.NotifyClosed();
            storagePanel.gameObject.SetActive(false);
        }
        SyncHudVisibilityAndPause();
    }

    public void OpenUpgradePanel()
    {
        ResolvePlayer();
        if (upgradePanel == null)
        {
            Transform found = transform.Find("UpgradePanel");
            if (found != null) upgradePanel = found.GetComponent<UpgradePanelUI>();
        }
        if (upgradePanel == null)
        {
            return;
        }

        if (IsStorageModalOpen)
        {
            storagePanel.NotifyClosed();
            storagePanel.gameObject.SetActive(false);
        }
        if (IsPauseMenuOpen) pausePanel.SetActive(false);

        upgradePanel.gameObject.SetActive(true);
        upgradePanel.BindSession(session, playerStats);
        upgradePanel.BindAndRefresh();
        SyncHudVisibilityAndPause();
    }

    public void CloseUpgradePanel()
    {
        modalClosedFrame = Time.frameCount;
        if (upgradePanel != null)
        {
            upgradePanel.gameObject.SetActive(false);
        }
        SyncHudVisibilityAndPause();
    }

    public void OpenPauseMenu()
    {
        if (pausePanel == null)
        {
            return;
        }

        if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameAudioManager.Instance.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameAudioManager.Instance.SfxVolume);
        pausePanel.SetActive(true);
        GameAudioManager.Instance.PlayUiClick();
        SyncHudVisibilityAndPause();
    }

    public void ClosePauseMenu()
    {
        modalClosedFrame = Time.frameCount;
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
        GameAudioManager.Instance.PlayUiClick();
        SyncHudVisibilityAndPause();
    }

    private void SyncHudVisibilityAndPause()
    {
        bool anyModalOpen = IsAnyHudModalOpen;
        bool isDead = session != null && session.State == PlayerRunState.Dead;

        if (session != null && !isDead)
        {
            if (shopTestUI == null || !shopTestUI.IsOpen)
            {
                session.SetMenuOpen(anyModalOpen);
            }
        }

        if (gameplayHudRoot != null)
        {
            gameplayHudRoot.SetActive(!anyModalOpen && !isDead);
        }
    }

    private void ShowDeathEndedScreen()
    {
        if (endedPanel == null || session == null || session.Result == null)
        {
            return;
        }

        if (upgradePanel != null) upgradePanel.gameObject.SetActive(false);
        if (storagePanel != null)
        {
            storagePanel.NotifyClosed();
            storagePanel.gameObject.SetActive(false);
        }
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameplayHudRoot != null) gameplayHudRoot.SetActive(false);
        endedPanel.SetActive(true);

        PlayerRunResult result = session.Result;
        if (endedBannerText != null)
        {
            endedBannerText.text = "전투에서 쓰러졌습니다";
            endedBannerText.color = Palette.EnemyCrimson;
        }

        if (endedStatsText != null)
        {
            int mins = Mathf.FloorToInt(result.survivalSeconds / 60f);
            int secs = Mathf.FloorToInt(result.survivalSeconds % 60f);
            int totalKills = result.normalKills + result.eliteKills;
            string droppedText = result.droppedWeapons.Count == 0
                ? "없음"
                : string.Join(", ", result.droppedWeapons);

            endedStatsText.text =
                $"생존 시간: {mins:00}:{secs:00} ({result.survivalSeconds:F1}초)\n" +
                $"최종 위치: {result.floor}층 · {result.location}\n" +
                $"처치 몬스터: 총 {totalKills}마리 (일반 {result.normalKills} / 엘리트 {result.eliteKills})\n" +
                $"블루 크리스탈: +{result.earnedCrystals}개 (최종 보유 {result.finalCrystals}개)\n" +
                $"남은 무기: {result.retainedWeapons}개  |  잃은 무기: {result.droppedWeapons.Count}개\n" +
                $"사망 드랍 무기: {droppedText}";
        }
    }

    private void ReturnToLobbyFromDeath()
    {
        GameAudioManager.Instance.PlayUiClick();
        Time.timeScale = 1f;
        if (session != null)
        {
            session.ReturnToLobby();
        }
    }

    private void RestartActiveScene()
    {
        GameAudioManager.Instance.PlayUiClick();
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void ReturnToTitle()
    {
        GameAudioManager.Instance.PlayUiClick();
        Time.timeScale = 1f;
        if (Application.CanStreamedLevelBeLoaded("Title"))
        {
            SceneManager.LoadScene("Title");
        }
        else
        {
            Debug.LogWarning("[HudController] 'Title' scene is not in Build Settings.");
        }
    }

    public void SelectPortalDestination(bool goNextStage)
    {
        GameAudioManager.Instance.PlayUiClick();
        if (portalChoicePanel != null)
        {
            portalChoicePanel.SetActive(false);
        }
        SyncHudVisibilityAndPause();
    }

    public void PlayScreenFadeTransition(float duration = 0.3f)
    {
        if (screenFadeOverlay == null)
        {
            return;
        }
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }
        fadeRoutine = StartCoroutine(ScreenFadeRoutine(duration));
    }

    private IEnumerator ScreenFadeRoutine(float duration)
    {
        screenFadeOverlay.gameObject.SetActive(true);
        Color baseCol = Palette.Shadow;
        yield return Ease.Tween(duration, t =>
        {
            if (screenFadeOverlay != null)
            {
                screenFadeOverlay.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - t);
            }
        }, Ease.OutCubic, unscaled: true);

        if (screenFadeOverlay != null)
        {
            screenFadeOverlay.gameObject.SetActive(false);
        }
        fadeRoutine = null;
    }

    public void PlayMilestoneSequence(string title)
    {
        if (milestoneRoutine != null)
        {
            StopCoroutine(milestoneRoutine);
        }
        milestoneRoutine = StartCoroutine(MilestoneRoutine(title));
    }

    private IEnumerator MilestoneRoutine(string title)
    {
        if (flashOverlay != null)
        {
            flashOverlay.gameObject.SetActive(true);
            Color c = Palette.Accent;
            StartCoroutine(Ease.Tween(0.12f, t =>
            {
                if (flashOverlay != null)
                {
                    flashOverlay.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.55f, 0f, t));
                }
            }, Ease.OutCubic, unscaled: true));
        }

        yield return new WaitForSecondsRealtime(0.05f);

        if (milestoneBannerText != null)
        {
            milestoneBannerText.gameObject.SetActive(true);
            milestoneBannerText.text = title;
            RectTransform rt = milestoneBannerText.rectTransform;
            yield return Ease.Tween(0.35f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * t;
            }, Ease.OutBack, unscaled: true);

            yield return new WaitForSecondsRealtime(1.1f);

            yield return Ease.Tween(0.2f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * (1f - t);
            }, Ease.OutCubic, unscaled: true);

            milestoneBannerText.gameObject.SetActive(false);
        }

        if (flashOverlay != null)
        {
            flashOverlay.gameObject.SetActive(false);
        }
        milestoneRoutine = null;
    }
}
