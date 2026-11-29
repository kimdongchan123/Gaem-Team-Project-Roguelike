using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 고정형 보스. 이동 없이 두 가지 패턴(지면 내려치기 / 양안 레이저 개방)을 번갈아 사용함
public class BossMonster : MonoBehaviour
{
    public BossData bossData;

    [Header("Eyes")]
    [Tooltip("비워두면 아래 eyeSpacing/eyeHeight로 위치를 계산함")]
    [SerializeField] private Transform leftEye;
    [SerializeField] private Transform rightEye;
    [SerializeField] private float eyeSpacing = 0.6f;
    [SerializeField] private float eyeHeight = 0f;

    [Header("Target")]
    [SerializeField] private LayerMask playerLayer;

    [Header("Visual")]
    [Tooltip("빔 그림 7장. 0~2 조준선(점점 굵어짐), 3 발사 시작, 4~5 최대, 6 소멸")]
    [SerializeField] private Sprite[] beamSprites;
    [Tooltip("지면 내려치기 범위를 채우는 띠 그림")]
    [SerializeField] private Sprite bandSprite;
    [Tooltip("조준선 그림의 전체 폭 (실제 선은 이 폭의 일부만 차지함)")]
    [SerializeField] private float aimBeamWidth = 1f;
    [SerializeField] private float slamStrikeDuration = 0.3f;

    private enum Pattern
    {
        GroundSlam,
        EyeLaser
    }

    // Animator의 BossState 파라미터 값
    private enum BossState
    {
        Idle,
        SlamCharge,
        SlamStrike,
        LaserCharge,
        LaserFire
    }

    private static readonly int BossStateHash = Animator.StringToHash("BossState");

    private Animator animator;

    private Transform playerTransform;
    private PlayerHealth playerHealth;
    private SpriteRenderer bossSprite;
    private bool isAttacking;
    private float nextPatternTime;
    private float slamReadyTime;
    private float laserReadyTime;
    private readonly List<GameObject> activeVisuals = new List<GameObject>();
    private readonly HashSet<PlayerHealth> hitPlayers = new HashSet<PlayerHealth>();

    private void Awake()
    {
        bossSprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponent<Animator>();

        // 스포너 없이 씬에 직접 배치해도 데이터 체력(30)이 적용되도록 함
        MonsterHealth health = GetComponent<MonsterHealth>();
        if (health != null && bossData != null)
        {
            health.Init(bossData);
        }

        if (playerLayer.value == 0)
        {
            playerLayer = LayerMask.GetMask("Player");
        }
    }

    private void OnEnable()
    {
        // 스포너가 활성화한 시점부터 바로 공격하지 않도록 약간의 여유를 둠
        nextPatternTime = Time.time + (bossData != null ? bossData.patternInterval : 1f);
    }

    private void OnDisable()
    {
        StopPattern();
    }

    private void Update()
    {
        if (bossData == null)
        {
            return;
        }

        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                return;
            }
            playerTransform = player.transform;
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        // 플레이어가 사망하면 진행 중인 패턴까지 즉시 멈추고 더 이상 공격하지 않음
        if (playerHealth != null && playerHealth.IsDead)
        {
            if (isAttacking)
            {
                StopPattern();
            }
            return;
        }

        if (isAttacking || Time.time < nextPatternTime)
        {
            return;
        }

        if (Vector2.Distance(transform.position, playerTransform.position) > bossData.attackRange)
        {
            return;
        }

        bool slamReady = bossData.useGroundSlam && Time.time >= slamReadyTime;
        bool laserReady = bossData.useEyeLaser && Time.time >= laserReadyTime;
        if (!slamReady && !laserReady)
        {
            return;
        }

        Pattern pattern;
        if (slamReady && laserReady)
        {
            pattern = Random.value < 0.5f ? Pattern.GroundSlam : Pattern.EyeLaser;
        }
        else
        {
            pattern = slamReady ? Pattern.GroundSlam : Pattern.EyeLaser;
        }

        StartCoroutine(pattern == Pattern.GroundSlam ? GroundSlam() : EyeLaser());
    }

    // =========================================================
    // 패턴1: 지면 내려치기 (긴 직사각형 여러 줄)
    // =========================================================

    private IEnumerator GroundSlam()
    {
        isAttacking = true;
        slamReadyTime = Time.time + bossData.slamCooldown;
        SetState(BossState.SlamCharge);

        float[] offsets = bossData.slamStripOffsets;
        float width = bossData.slamStripWidth;
        float length = bossData.slamStripLength;

        // 경고 시점의 위치를 고정해서 같은 위치에 내려찍음
        Vector2[] stripTops = new Vector2[offsets.Length];
        GameObject[] fills = new GameObject[offsets.Length];
        GameObject[] beams = new GameObject[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            stripTops[i] = (Vector2)transform.position + new Vector2(offsets[i], -bossData.slamStripTopOffset);

            // 바닥 경고는 플레이어/보스보다 아래에 그림
            GameObject warning = CreateVisual("Slam Warning", bandSprite, new Color(1f, 1f, 1f, 0.35f), -3);
            PlaceBeam(warning, stripTops[i], Vector2.down, width, length);

            // 안쪽이 위에서 아래로 차오르면서 내려찍는 타이밍을 알려줌
            fills[i] = CreateVisual("Slam Fill", bandSprite, new Color(1f, 1f, 1f, 0.5f), -2);
            PlaceBeam(fills[i], stripTops[i], Vector2.down, width, 0f);

            // 줄 가운데의 조준선이 점점 굵어지다가 내려찍는 순간 빔으로 바뀜
            beams[i] = CreateVisual("Slam Beam", beamSprites[0], Color.white, -1);
            PlaceBeam(beams[i], stripTops[i], Vector2.down, width, length);
        }

        float timer = 0f;
        while (timer < bossData.slamWarningTime)
        {
            timer += Time.deltaTime;
            float progress = Mathf.Clamp01(timer / bossData.slamWarningTime);
            for (int i = 0; i < offsets.Length; i++)
            {
                PlaceBeam(fills[i], stripTops[i], Vector2.down, width, length * progress);
                SetBeamSprite(beams[i], GetAimFrame(progress));
            }
            yield return null;
        }

        List<Collider2D> hits = new List<Collider2D>();
        Vector2 size = new Vector2(width, length);
        for (int i = 0; i < offsets.Length; i++)
        {
            hits.AddRange(Physics2D.OverlapBoxAll(stripTops[i] + Vector2.down * (length * 0.5f), size, 0f, playerLayer));
        }
        SetState(BossState.SlamStrike);
        DamagePlayers(hits);

        // 발사 시작 → 최대 → 소멸. 피해는 위에서 한 번만 주고 여기는 연출만 함
        timer = 0f;
        while (timer < slamStrikeDuration)
        {
            int frame = Mathf.Min(3 + (int)(timer / slamStrikeDuration * 4f), 6);
            foreach (GameObject beam in beams)
            {
                SetBeamSprite(beam, frame);
            }
            timer += Time.deltaTime;
            yield return null;
        }

        ClearVisuals();
        FinishPattern();
    }

    // =========================================================
    // 패턴2: 양안 레이저 개방 (안 → 밖 쓸기)
    // =========================================================

    private IEnumerator EyeLaser()
    {
        isAttacking = true;
        laserReadyTime = Time.time + bossData.laserCooldown;
        SetState(BossState.LaserCharge);

        GameObject leftBeam = CreateVisual("Left Laser", beamSprites[0], Color.white, 2);
        GameObject rightBeam = CreateVisual("Right Laser", beamSprites[0], Color.white, 2);
        float startAngle = bossData.laserStartAngle;

        // 선딜레이: 조준선 2개가 점점 굵어짐 (실제 발사가 시작되는 방향을 가리킴)
        float timer = 0f;
        while (timer < bossData.laserWarningTime)
        {
            timer += Time.deltaTime;
            int frame = GetAimFrame(timer / bossData.laserWarningTime);
            SetBeamSprite(leftBeam, frame);
            SetBeamSprite(rightBeam, frame);
            PlaceBeam(leftBeam, GetLeftEyePosition(), GetBeamDirection(startAngle, -1f), aimBeamWidth, bossData.laserLength);
            PlaceBeam(rightBeam, GetRightEyePosition(), GetBeamDirection(startAngle, 1f), aimBeamWidth, bossData.laserLength);
            yield return null;
        }

        SetState(BossState.LaserFire);
        hitPlayers.Clear();

        // 판정: 중앙에서 바깥쪽으로 서서히 벌어지는 레이저. 미간 사이와 맵 양 끝 구석은 안전지대
        timer = 0f;
        while (timer < bossData.laserSweepDuration)
        {
            timer += Time.deltaTime;
            float angle = Mathf.Lerp(startAngle, bossData.laserMaxAngle, Mathf.Clamp01(timer / bossData.laserSweepDuration));

            int frame = GetFireFrame(timer, bossData.laserSweepDuration);
            SetBeamSprite(leftBeam, frame);
            SetBeamSprite(rightBeam, frame);
            FireBeam(leftBeam, GetLeftEyePosition(), GetBeamDirection(angle, -1f));
            FireBeam(rightBeam, GetRightEyePosition(), GetBeamDirection(angle, 1f));
            yield return null;
        }

        ClearVisuals();
        FinishPattern();
    }

    private static int GetAimFrame(float progress)
    {
        return Mathf.Clamp((int)(progress * 3f), 0, 2);
    }

    // 처음과 끝은 얇은 빔, 중간은 굵은 빔 두 장을 번갈아 보여줘서 떨리는 느낌을 줌
    private static int GetFireFrame(float time, float duration)
    {
        if (time < 0.08f) return 3;
        if (time > duration - 0.08f) return 6;
        return 4 + (int)(time / 0.06f) % 2;
    }

    private void SetBeamSprite(GameObject beam, int frame)
    {
        beam.GetComponent<SpriteRenderer>().sprite = beamSprites[frame];
    }

    private void SetState(BossState state)
    {
        if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
        {
            animator.SetInteger(BossStateHash, (int)state);
        }
    }

    private void FireBeam(GameObject beam, Vector2 origin, Vector2 direction)
    {
        float rotation = PlaceBeam(beam, origin, direction, bossData.laserWidth, bossData.laserLength);
        Vector2 center = origin + direction * (bossData.laserLength * 0.5f);
        Vector2 size = new Vector2(bossData.laserWidth, bossData.laserLength);

        // 레이저 한 번에 플레이어당 한 번만 데미지
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, rotation, playerLayer))
        {
            PlayerHealth playerHealth = hit.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null && hitPlayers.Add(playerHealth))
            {
                playerHealth.TakeDamage(GetDamage());
            }
        }
    }

    // 스프라이트 피벗이 위쪽 가운데라서 원점(눈)에서 direction 방향으로 길게 뻗음
    private static float PlaceBeam(GameObject beam, Vector2 origin, Vector2 direction, float width, float length)
    {
        float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
        Vector2 spriteSize = beam.GetComponent<SpriteRenderer>().sprite.bounds.size;
        beam.transform.position = origin;
        beam.transform.rotation = Quaternion.Euler(0f, 0f, rotation);
        beam.transform.localScale = new Vector3(width / spriteSize.x, length / spriteSize.y, 1f);
        return rotation;
    }

    // 정면(아래)에서 side 방향(-1 왼쪽, 1 오른쪽)으로 angle만큼 벌어진 방향
    private static Vector2 GetBeamDirection(float angle, float side)
    {
        float radian = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radian) * side, -Mathf.Cos(radian));
    }

    private Vector2 GetLeftEyePosition()
    {
        return leftEye != null
            ? (Vector2)leftEye.position
            : (Vector2)transform.position + new Vector2(-eyeSpacing * 0.5f, eyeHeight);
    }

    private Vector2 GetRightEyePosition()
    {
        return rightEye != null
            ? (Vector2)rightEye.position
            : (Vector2)transform.position + new Vector2(eyeSpacing * 0.5f, eyeHeight);
    }

    // =========================================================
    // 공통
    // =========================================================

    // 진행 중인 패턴을 중단하고 경고/레이저 표시를 지움
    private void StopPattern()
    {
        StopAllCoroutines();
        ClearVisuals();
        SetState(BossState.Idle);
        isAttacking = false;
    }

    private void FinishPattern()
    {
        SetState(BossState.Idle);
        isAttacking = false;
        nextPatternTime = Time.time + bossData.patternInterval;
    }

    private int GetDamage()
    {
        return Mathf.Max(1, Mathf.RoundToInt(bossData.attackPower));
    }

    // 여러 범위가 겹쳐도 플레이어당 한 번만 데미지
    private void DamagePlayers(IEnumerable<Collider2D> hits)
    {
        hitPlayers.Clear();
        foreach (Collider2D hit in hits)
        {
            PlayerHealth playerHealth = hit.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null && hitPlayers.Add(playerHealth))
            {
                playerHealth.TakeDamage(GetDamage());
            }
        }
    }

    // 보스 크기에 영향받지 않도록 부모 없이 생성하고, 보스와 같은 정렬 기준을 사용함
    private GameObject CreateVisual(string visualName, Sprite sprite, Color color, int orderOffset)
    {
        GameObject visual = new GameObject(visualName);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        if (bossSprite != null)
        {
            renderer.sortingLayerID = bossSprite.sortingLayerID;
            renderer.sortingOrder = bossSprite.sortingOrder + orderOffset;
        }
        else
        {
            renderer.sortingOrder = orderOffset;
        }
        activeVisuals.Add(visual);
        return visual;
    }

    private void ClearVisuals()
    {
        foreach (GameObject visual in activeVisuals)
        {
            if (visual != null)
            {
                Destroy(visual);
            }
        }
        activeVisuals.Clear();
    }

    private void OnDestroy()
    {
        ClearVisuals();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetLeftEyePosition(), 0.1f);
        Gizmos.DrawWireSphere(GetRightEyePosition(), 0.1f);
        if (bossData != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, bossData.attackRange);

            // 지면 내려치기 범위 미리보기
            Gizmos.color = new Color(1f, 0.3f, 0f);
            float top = transform.position.y - bossData.slamStripTopOffset;
            foreach (float offset in bossData.slamStripOffsets)
            {
                Vector3 center = new Vector3(transform.position.x + offset, top - bossData.slamStripLength * 0.5f, 0f);
                Gizmos.DrawWireCube(center, new Vector3(bossData.slamStripWidth, bossData.slamStripLength, 0f));
            }
        }
    }
}
