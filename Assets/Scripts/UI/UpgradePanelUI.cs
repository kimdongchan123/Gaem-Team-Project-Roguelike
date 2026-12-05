using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Integer values intentionally mirror PlayerUpgrade so GameHUDCanvas.prefab row bindings stay intact.
public enum PlayerStatType
{
    Health = 0,
    Mana = 1,
    MoveSpeed = 2,
    BagSize = 3,
    AttackMultiplier = 4,
    DashCooldown = 5
}

public class UpgradePanelUI : MonoBehaviour
{
    [System.Serializable]
    public class StatRowWidgets
    {
        public PlayerStatType statType;
        public TextMeshProUGUI nameLabel;
        public TextMeshProUGUI valueLabel;
        public Button upgradeButton;
        public TextMeshProUGUI buttonLabel;
    }

    private struct StatDisplayMeta
    {
        public string displayName;
        public float capValue;
        public string stepText;
        public string format;
        public string suffix;
    }

    [SerializeField] private TextMeshProUGUI crystalCountLabel;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private List<StatRowWidgets> statRows = new List<StatRowWidgets>();

    private bool listenersBound;
    private PlayerRunSession session;
    private PlayerStats stats;
    private int lastStateHash;

    public void BindSession(PlayerRunSession runSession, PlayerStats playerStats)
    {
        session = runSession;
        stats = playerStats;
        RefreshUI();
    }

    public void BindAndRefresh()
    {
        if (!listenersBound)
        {
            listenersBound = true;
            for (int i = 0; i < statRows.Count; i++)
            {
                PlayerStatType capturedStat = statRows[i].statType;
                if (statRows[i].upgradeButton != null)
                {
                    statRows[i].upgradeButton.onClick.RemoveAllListeners();
                    statRows[i].upgradeButton.onClick.AddListener(() => OnUpgradeClicked(capturedStat));
                }
            }

            if (resetButton != null)
            {
                resetButton.onClick.RemoveAllListeners();
                resetButton.onClick.AddListener(OnResetClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(OnCloseClicked);
            }
        }

        ResolveSession();
        RefreshUI();
    }

    private void OnEnable()
    {
        BindAndRefresh();
    }

    private void Update()
    {
        ResolveSession();
        int stateHash = ComputeStateHash();
        if (stateHash != lastStateHash)
        {
            RefreshUI();
        }
    }

    private void ResolveSession()
    {
        if (session == null)
        {
            session = FindAnyObjectByType<PlayerRunSession>();
        }
        if (session != null && stats == null)
        {
            stats = session.GetComponent<PlayerStats>();
        }
    }

    private int ComputeStateHash()
    {
        if (session == null || session.Progression == null)
        {
            return 0;
        }

        PlayerProgressionData data = session.Progression.Data;
        int hash = data.crystals * 397 ^ (int)session.State;
        for (int i = 0; i < data.levels.Length; i++)
        {
            hash = hash * 31 + data.levels[i];
        }
        return hash;
    }

    public void RefreshUI()
    {
        ResolveSession();
        lastStateHash = ComputeStateHash();

        PlayerProgressionData data = session != null && session.Progression != null ? session.Progression.Data : null;
        int crystals = data != null ? data.crystals : 0;
        bool isLobby = session != null && session.State == PlayerRunState.Lobby;

        if (crystalCountLabel != null)
        {
            crystalCountLabel.text = $"보유 블루 크리스탈: {crystals}";
        }

        int totalSpent = 0;
        for (int i = 0; i < statRows.Count; i++)
        {
            StatRowWidgets row = statRows[i];
            int idx = (int)row.statType;
            StatDisplayMeta meta = GetMeta(row.statType);
            int maxLevel = (idx >= 0 && idx < PlayerProgression.MaxLevels.Length) ? PlayerProgression.MaxLevels[idx] : 1;
            int level = (data != null && data.levels != null && idx >= 0 && idx < data.levels.Length) ? data.levels[idx] : 0;
            totalSpent += level;

            float currentVal = GetCurrentValue(row.statType);
            bool isMax = level >= maxLevel;
            bool canUpgrade = isLobby && !isMax && crystals >= 1;

            if (row.nameLabel != null)
            {
                row.nameLabel.text = $"{meta.displayName} (Lv.{level}/{maxLevel})";
            }

            if (row.valueLabel != null)
            {
                string curStr = currentVal.ToString(meta.format) + meta.suffix;
                string maxStr = meta.capValue.ToString(meta.format) + meta.suffix;
                row.valueLabel.text = isMax
                    ? $"{curStr} (최대)"
                    : $"{curStr} / {maxStr}  [{meta.stepText}]";
            }

            if (row.upgradeButton != null)
            {
                row.upgradeButton.interactable = canUpgrade;
            }

            if (row.buttonLabel != null)
            {
                row.buttonLabel.text = isMax ? "MAX" : "강화 (1)";
            }
        }

        if (resetButton != null)
        {
            resetButton.interactable = isLobby && totalSpent > 0;
        }
    }

    private float GetCurrentValue(PlayerStatType statType)
    {
        if (stats == null)
        {
            switch (statType)
            {
                case PlayerStatType.Health: return 8f;
                case PlayerStatType.Mana: return 100f;
                case PlayerStatType.MoveSpeed: return 10f;
                case PlayerStatType.BagSize: return 6f;
                case PlayerStatType.AttackMultiplier: return 1f;
                case PlayerStatType.DashCooldown: return 5f;
                default: return 0f;
            }
        }

        switch (statType)
        {
            case PlayerStatType.Health: return stats.MaxHealth;
            case PlayerStatType.Mana: return stats.MaxMana;
            case PlayerStatType.MoveSpeed: return stats.MoveSpeed;
            case PlayerStatType.BagSize: return stats.BagSize;
            case PlayerStatType.AttackMultiplier: return stats.AttackMultiplier;
            case PlayerStatType.DashCooldown: return stats.DashCooldown;
            default: return 0f;
        }
    }

    private static StatDisplayMeta GetMeta(PlayerStatType statType)
    {
        switch (statType)
        {
            case PlayerStatType.Health:
                return new StatDisplayMeta { displayName = "체력", capValue = 15f, stepText = "+1", format = "0", suffix = "" };
            case PlayerStatType.Mana:
                return new StatDisplayMeta { displayName = "마나", capValue = 200f, stepText = "+1", format = "0", suffix = "" };
            case PlayerStatType.MoveSpeed:
                return new StatDisplayMeta { displayName = "이동 속도", capValue = 20f, stepText = "+1", format = "0.#", suffix = "" };
            case PlayerStatType.BagSize:
                return new StatDisplayMeta { displayName = "가방 크기", capValue = 6f + PlayerProgression.MaxLevels[(int)PlayerUpgrade.BagSize], stepText = "+1", format = "0", suffix = "" };
            case PlayerStatType.AttackMultiplier:
                return new StatDisplayMeta { displayName = "공격력 배수", capValue = 1.5f, stepText = "+0.1", format = "0.0", suffix = "" };
            case PlayerStatType.DashCooldown:
                return new StatDisplayMeta { displayName = "대시 쿨다운", capValue = 2f, stepText = "-0.5초", format = "0.0", suffix = "초" };
            default:
                return new StatDisplayMeta { displayName = statType.ToString(), capValue = 1f, stepText = "+1", format = "0", suffix = "" };
        }
    }

    private void OnUpgradeClicked(PlayerStatType stat)
    {
        ResolveSession();
        if (session != null && session.Upgrade((PlayerUpgrade)(int)stat))
        {
            GameAudioManager.Instance.PlayUiClick();
            RefreshUI();
        }
    }

    private void OnResetClicked()
    {
        ResolveSession();
        if (session != null && session.ResetUpgrades())
        {
            GameAudioManager.Instance.PlayUiClick();
            RefreshUI();
        }
    }

    private void OnCloseClicked()
    {
        GameAudioManager.Instance.PlayUiClick();
        if (HudController.Instance != null)
        {
            HudController.Instance.CloseUpgradePanel();
        }
    }

    public void AssignReferences(
        TextMeshProUGUI crystalLbl,
        Button resetBtn,
        Button closeBtn,
        List<StatRowWidgets> rows)
    {
        crystalCountLabel = crystalLbl;
        resetButton = resetBtn;
        closeButton = closeBtn;
        statRows = rows;
    }
}
