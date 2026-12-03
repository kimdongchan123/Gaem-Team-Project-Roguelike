using UnityEngine;
using UnityEngine.Serialization;

public class MonsterHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 3;
    [SerializeField] private bool isElite;
    public bool IsElite => isElite;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog;

    private float currentHealth;
    private bool isDead;
    private bool isDamageable = true;
    private Collider2D hurtboxCollider;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = maxHealth;
        EliteMonster elite = GetComponent<EliteMonster>();
        if (elite != null && elite.resistanceType != EliteResistanceType.None) isElite = true;
    }

    public void Init(MonsterData data)
    {
        maxHealth = Mathf.RoundToInt(data.maxHp);
        currentHealth = maxHealth;
    }

    private void Start()
    {
        if (GetComponent<MonsterHealthBar>() == null) gameObject.AddComponent<MonsterHealthBar>();
        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite == null || sprite.sprite == null) return;
        GameObject hurtbox = new GameObject("Damage Hurtbox");
        hurtbox.layer = gameObject.layer;
        hurtbox.transform.SetParent(transform, false);
        hurtbox.transform.localPosition = transform.InverseTransformPoint(sprite.bounds.center);
        Vector3 scale = transform.lossyScale;
        BoxCollider2D collider = hurtbox.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = new Vector2(sprite.bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)) + 0.15f,
            sprite.bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)) + 0.15f);
        hurtboxCollider = collider;
        hurtboxCollider.enabled = isDamageable;
    }

    // 플레이어가 방에 들어오기 전에는 피격 판정을 꺼서 공격이 닿지 않게 함 (MonsterSpawner가 호출)
    public void SetDamageable(bool damageable)
    {
        isDamageable = damageable;
        if (hurtboxCollider != null) hurtboxCollider.enabled = damageable;
    }

    public void TakeDamage(float damageAmount, PlayerRunSession attacker = null)
    {
        if (isDead || !isDamageable || damageAmount <= 0 || float.IsNaN(damageAmount) || float.IsInfinity(damageAmount))
        {
            return;
        }

        currentHealth -= damageAmount;
        Log($"Monster Hit: {currentHealth}/{maxHealth}");

        if (currentHealth <= 0)
        {
            Die(attacker);
        }
    }

    private void Die(PlayerRunSession attacker)
    {
        isDead = true;
        currentHealth = 0;
        Log("Monster Dead");
        if (attacker != null && attacker.State == PlayerRunState.Running)
        {
            attacker.RecordKill(isElite);
            WorldPickup.SpawnCrystals(isElite ? 3 : 1, transform.position);
        }
        PlayDeathSound();
        Destroy(gameObject);
    }

    private const string DeathSoundPath = "Sounds/몬스터 사망 사운드";
    private const float DeathSoundVolume = 1f;
    private static AudioClip deathSound;

    // 몬스터는 바로 삭제되므로 소리가 끊기지 않게 별도 오브젝트에서 재생 (2D 소리라 카메라 거리와 무관)
    private void PlayDeathSound()
    {
        if (deathSound == null)
        {
            deathSound = Resources.Load<AudioClip>(DeathSoundPath);
            if (deathSound == null)
            {
                return;
            }
            // 첫 처치 때 소리가 늦게 나지 않도록 미리 읽어둠 (임포트 설정의 Preload가 꺼져 있음)
            deathSound.LoadAudioData();
        }

        AudioSource source = new GameObject("Monster Death Sound").AddComponent<AudioSource>();
        source.transform.position = transform.position;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.PlayOneShot(deathSound, DeathSoundVolume);
        Destroy(source.gameObject, deathSound.length + 0.1f);
    }

    private void Log(string message)
    {
        if (showDebugLog)
        {
            Debug.Log(message);
        }
    }
}
