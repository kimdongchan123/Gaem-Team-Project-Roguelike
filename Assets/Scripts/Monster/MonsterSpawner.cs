using System.Collections.Generic;
using UnityEngine;

public class MonsterSpawner : MonoBehaviour
{
    public MonsterData[] monsterDataList;
    public Vector2 spawnAreaSize = new Vector2(10f, 10f);
    public Transform spawnAreaCenter;
    public float minSpawnDistance = 1.5f;
    public int maxSpawnAttempts = 30;
    [Tooltip("플레이어가 방에 들어온 뒤(방이 없으면 스폰 영역에 들어온 뒤) 몬스터가 움직이고 공격하기까지의 대기 시간(초)")]
    public float activationDelay = 1f;

    [Header("벽 겹침 방지")]
    [Tooltip("스폰 위치 주변에 이 반경만큼 벽·문 같은 막힌 콜라이더가 없어야 소환함 (몬스터 몸 크기 정도)")]
    public float wallClearance = 0.7f;

    [Header("보스")]
    [Tooltip("보스는 무작위가 아니라 방(방이 없으면 스폰 영역) 위쪽 가운데에 고정 소환됨. 위쪽 끝에서 보스 중심까지의 거리")]
    public float bossTopMargin = 2.5f;

    private readonly List<GameObject> spawnedMonsters = new List<GameObject>();
    private Transform player;
    private bool activated;
    private bool playerDetected;
    private float activateTime;
    private RoomSystem owningRoom;
    private bool hasSpawned;
    public void BindRoom(RoomSystem room) { owningRoom = room; }

    // 연결된 방이 없거나 이미 들어간 방이면 공격 가능
    private bool CanBeDamaged => owningRoom == null || owningRoom.HasBeenEntered;

    private void Start()
    {
        if (owningRoom != null)
        {
            owningRoom.Entered += OnRoomEntered;
            // 이미 들어와 있는 방이면 바로 활성화 대기 시작
            if (owningRoom.HasBeenEntered) StartActivationCountdown();
        }
        SpawnAllOnce();
    }

    // 방 입장(또는 스폰 영역 진입) 시점부터 activationDelay 뒤에 몬스터를 깨움
    private void StartActivationCountdown()
    {
        if (activated || playerDetected) return;
        playerDetected = true;
        activateTime = Time.time + activationDelay;
    }

    private void OnDestroy()
    {
        if (owningRoom != null) owningRoom.Entered -= OnRoomEntered;
    }

    private void OnRoomEntered(RoomSystem room)
    {
        foreach (GameObject monster in spawnedMonsters)
        {
            MonsterHealth health = monster != null ? monster.GetComponent<MonsterHealth>() : null;
            if (health != null) health.SetDamageable(true);
        }

        // 방 문턱을 넘는 순간부터 1초 뒤 활성화 (몬스터 근처까지 걸어갈 필요 없음)
        StartActivationCountdown();
    }

    private void Update()
    {
        if (activated)
        {
            if (owningRoom != null && !owningRoom.IsCleared && hasSpawned && spawnedMonsters.TrueForAll(m => m == null ||
                (m.GetComponent<MonsterHealth>() != null && m.GetComponent<MonsterHealth>().IsDead)))
                owningRoom.ClearRoom();
            return;
        }

        if (playerDetected)
        {
            if (Time.time >= activateTime)
            {
                ActivateMonsters();
            }
            return;
        }

        // 방에 연결된 스포너는 방 입장 이벤트로만 활성화함 (아래 영역 검사는 방이 없는 스포너용)
        if (owningRoom != null)
        {
            return;
        }

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject == null)
            {
                return;
            }
            player = playerObject.transform;
        }

        Vector2 center = spawnAreaCenter != null
            ? (Vector2)spawnAreaCenter.position
            : (Vector2)transform.position;
        Vector2 offset = (Vector2)player.position - center;

        if (Mathf.Abs(offset.x) <= spawnAreaSize.x / 2f && Mathf.Abs(offset.y) <= spawnAreaSize.y / 2f)
        {
            StartActivationCountdown();
        }
    }

    private void ActivateMonsters()
    {
        activated = true;

        foreach (GameObject monster in spawnedMonsters)
        {
            if (monster != null)
            {
                SetMonsterAI(monster, true);
            }
        }
    }

    private static void SetMonsterAI(GameObject monster, bool enabled)
    {
        foreach (MonoBehaviour behaviour in monster.GetComponents<MonoBehaviour>())
        {
            if (behaviour is MonsterChase || behaviour is MonsterAttack || behaviour is MonsterRangedAttack
                || behaviour is RangeMonster || behaviour is ChargeMonster || behaviour is SuicideMonster
                || behaviour is AcceleratingMonster || behaviour is EliteMonster || behaviour is MonsterLaser
                || behaviour is BossMonster)
            {
                behaviour.enabled = enabled;
            }
        }
    }

    public void SpawnAllOnce()
    {
        if (monsterDataList == null || monsterDataList.Length == 0)
        {
            Debug.LogWarning("[MonsterSpawner] 몬스터 데이터 목록이 비어있습니다.");
            return;
        }

        foreach (MonsterData data in monsterDataList)
        {
            SpawnMonster(data);
        }
    }

    public GameObject SpawnMonster(MonsterData data)
    {
        if (data == null || data.monsterPrefab == null)
        {
            Debug.LogWarning($"[MonsterSpawner] {(data != null ? data.monsterName : "null")}에 프리팹이 지정되지 않았습니다.");
            return null;
        }

        // 보스 패턴(아래로 내려치기, 아래쪽으로 쓸어내리는 레이저)은 보스가 방 위쪽에 있어야 자연스러움
        Vector2 spawnPos = data is BossData ? GetBossSpawnPosition() : GetNonOverlappingPosition();
        GameObject monster = Instantiate(data.monsterPrefab, spawnPos, Quaternion.identity);
        monster.name = data.monsterName;
        spawnedMonsters.Add(monster);
        hasSpawned = true;

        MonsterHealth health = monster.GetComponent<MonsterHealth>();
        if (health != null)
        {
            health.Init(data);
            health.SetDamageable(CanBeDamaged);
        }

        MonsterChase chase = monster.GetComponent<MonsterChase>();
        if (chase != null)
        {
            chase.monsterData = data;
        }

        BossMonster boss = monster.GetComponent<BossMonster>();
        if (boss != null && data is BossData bossData)
        {
            boss.bossData = bossData;
        }

        if (!activated)
        {
            SetMonsterAI(monster, false);
        }

        return monster;
    }

    private Vector2 GetNonOverlappingPosition()
    {
        spawnedMonsters.RemoveAll(m => m == null);
        Physics2D.SyncTransforms();

        // 벽과 겹치지 않는 후보 중에서 다른 몬스터와 가장 멀리 떨어진 위치를 고름
        bool foundFree = false;
        Vector2 bestPosition = GetAreaCenter();
        float bestDistance = -1f;

        for (int i = 0; i < maxSpawnAttempts; i++)
        {
            Vector2 candidate = GetRandomPositionInArea();
            if (IsBlockedByWall(candidate))
            {
                continue;
            }

            float nearestDistance = GetNearestMonsterDistance(candidate);
            if (nearestDistance >= minSpawnDistance)
            {
                return candidate;
            }

            if (nearestDistance > bestDistance)
            {
                foundFree = true;
                bestDistance = nearestDistance;
                bestPosition = candidate;
            }
        }

        if (!foundFree)
        {
            Debug.LogWarning($"[MonsterSpawner] {name}: 벽과 겹치지 않는 위치를 찾지 못해 스폰 영역 중앙에 소환합니다. spawnAreaSize나 wallClearance를 확인하세요.");
        }
        else
        {
            Debug.LogWarning("[MonsterSpawner] 겹치지 않는 위치를 찾지 못해 가장 여유 있는 위치에 소환합니다. minSpawnDistance를 줄이거나 스폰 영역을 넓혀보세요.");
        }
        return bestPosition;
    }

    // 벽·문처럼 막힌(트리거가 아닌) 콜라이더가 주변에 있으면 소환하지 않음
    private bool IsBlockedByWall(Vector2 position)
    {
        int playerLayer = LayerMask.NameToLayer("Player");
        int monsterLayer = LayerMask.NameToLayer("Monster");
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(position, wallClearance))
        {
            if (hit.isTrigger) continue;
            int layer = hit.gameObject.layer;
            if (layer == playerLayer || layer == monsterLayer) continue;
            return true;
        }
        return false;
    }

    // 방 위쪽 가운데 (방이 연결되어 있으면 방 크기 기준, 없으면 스폰 영역 기준)
    private Vector2 GetBossSpawnPosition()
    {
        BoxCollider2D roomBox = owningRoom != null ? owningRoom.GetComponent<BoxCollider2D>() : null;
        if (roomBox != null)
        {
            Bounds bounds = roomBox.bounds;
            return new Vector2(bounds.center.x, bounds.max.y - bossTopMargin);
        }

        Vector2 center = GetAreaCenter();
        return new Vector2(center.x, center.y + spawnAreaSize.y / 2f - bossTopMargin);
    }

    private Vector2 GetAreaCenter()
    {
        return spawnAreaCenter != null
            ? (Vector2)spawnAreaCenter.position
            : (Vector2)transform.position;
    }

    private float GetNearestMonsterDistance(Vector2 position)
    {
        float nearest = float.MaxValue;

        foreach (GameObject spawned in spawnedMonsters)
        {
            float distance = Vector2.Distance(position, spawned.transform.position);
            if (distance < nearest)
            {
                nearest = distance;
            }
        }

        return nearest;
    }

    private Vector2 GetRandomPositionInArea()
    {
        Vector2 center = GetAreaCenter();

        // 영역 가장자리에서 몸 크기만큼 안쪽에서만 뽑아 몬스터가 영역 밖(벽 쪽)으로 삐져나오지 않게 함
        float halfWidth = Mathf.Max(0f, spawnAreaSize.x / 2f - wallClearance);
        float halfHeight = Mathf.Max(0f, spawnAreaSize.y / 2f - wallClearance);

        float randomX = Random.Range(center.x - halfWidth, center.x + halfWidth);
        float randomY = Random.Range(center.y - halfHeight, center.y + halfHeight);

        return new Vector2(randomX, randomY);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = spawnAreaCenter != null ? spawnAreaCenter.position : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(center, new Vector3(spawnAreaSize.x, spawnAreaSize.y, 0f));
    }
}
