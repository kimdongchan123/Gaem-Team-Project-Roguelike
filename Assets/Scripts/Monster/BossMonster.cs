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
    [SerializeField] private Color warningColor = new Color(1f, 0f, 0f, 0.3f);
    [SerializeField] private Color strikeColor = new Color(1f, 0.3f, 0.3f, 0.8f);
    [SerializeField] private Color laserColor = new Color(1f, 0.1f, 0.1f, 0.9f);
    [SerializeField] private float aimLineWidth = 0.05f;
    [SerializeField] private float eyeGlowSize = 0.3f;

    private enum Pattern
    {
        GroundSlam,
        EyeLaser
    }

    private static Sprite pixelSprite;
    private static Sprite circleSprite;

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

        float[] offsets = bossData.slamStripOffsets;
        float width = bossData.slamStripWidth;
        float length = bossData.slamStripLength;

        // 경고 시점의 위치를 고정해서 같은 위치에 내려찍음
        Vector2[] stripTops = new Vector2[offsets.Length];
        GameObject[] fills = new GameObject[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            stripTops[i] = (Vector2)transform.position + new Vector2(offsets[i], -bossData.slamStripTopOffset);

            // 바닥 경고는 플레이어/보스보다 아래에 그림
            GameObject warning = CreateVisual("Slam Warning", GetPixelSprite(), warningColor, -2);
            warning.transform.position = stripTops[i];
            warning.transform.localScale = new Vector3(width, length, 1f);

            // 안쪽이 위에서 아래로 차오르면서 내려찍는 타이밍을 알려줌
            fills[i] = CreateVisual("Slam Fill", GetPixelSprite(), warningColor, -1);
            fills[i].transform.position = stripTops[i];
            fills[i].transform.localScale = new Vector3(width, 0f, 1f);
        }

        float timer = 0f;
        while (timer < bossData.slamWarningTime)
        {
            timer += Time.deltaTime;
            float progress = Mathf.Clamp01(timer / bossData.slamWarningTime);
            foreach (GameObject fill in fills)
            {
                fill.transform.localScale = new Vector3(width, length * progress, 1f);
            }
            yield return null;
        }

        List<Collider2D> hits = new List<Collider2D>();
        Vector2 size = new Vector2(width, length);
        for (int i = 0; i < offsets.Length; i++)
        {
            hits.AddRange(Physics2D.OverlapBoxAll(stripTops[i] + Vector2.down * (length * 0.5f), size, 0f, playerLayer));
            fills[i].GetComponent<SpriteRenderer>().color = strikeColor;
            fills[i].transform.localScale = new Vector3(width, length, 1f);
        }
        DamagePlayers(hits);
        yield return new WaitForSeconds(0.15f);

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

        // 눈에 붉은 안광 점등
        GameObject leftGlow = CreateVisual("Left Eye Glow", GetCircleSprite(), laserColor, 3);
        GameObject rightGlow = CreateVisual("Right Eye Glow", GetCircleSprite(), laserColor, 3);
        leftGlow.transform.localScale = Vector3.one * eyeGlowSize;
        rightGlow.transform.localScale = Vector3.one * eyeGlowSize;

        GameObject leftBeam = CreateVisual("Left Laser", GetPixelSprite(), laserColor, 2);
        GameObject rightBeam = CreateVisual("Right Laser", GetPixelSprite(), laserColor, 2);

        // 선딜레이: 눈앞 정면에 얇은 조준선 2개
        Color aimColor = new Color(laserColor.r, laserColor.g, laserColor.b, 0.5f);
        leftBeam.GetComponent<SpriteRenderer>().color = aimColor;
        rightBeam.GetComponent<SpriteRenderer>().color = aimColor;

        float timer = 0f;
        while (timer < bossData.laserWarningTime)
        {
            timer += Time.deltaTime;
            UpdateEyeGlow(leftGlow, rightGlow);
            UpdateBeam(leftBeam, GetLeftEyePosition(), GetBeamDirection(0f, -1f), aimLineWidth);
            UpdateBeam(rightBeam, GetRightEyePosition(), GetBeamDirection(0f, 1f), aimLineWidth);
            yield return null;
        }

        leftBeam.GetComponent<SpriteRenderer>().color = laserColor;
        rightBeam.GetComponent<SpriteRenderer>().color = laserColor;
        hitPlayers.Clear();

        // 판정: 중앙에서 바깥쪽으로 서서히 벌어지는 레이저. 미간 사이와 맵 양 끝 구석은 안전지대
        timer = 0f;
        while (timer < bossData.laserSweepDuration)
        {
            timer += Time.deltaTime;
            float angle = Mathf.Lerp(0f, bossData.laserMaxAngle, Mathf.Clamp01(timer / bossData.laserSweepDuration));

            UpdateEyeGlow(leftGlow, rightGlow);
            FireBeam(leftBeam, GetLeftEyePosition(), GetBeamDirection(angle, -1f));
            FireBeam(rightBeam, GetRightEyePosition(), GetBeamDirection(angle, 1f));
            yield return null;
        }

        ClearVisuals();
        FinishPattern();
    }

    private void FireBeam(GameObject beam, Vector2 origin, Vector2 direction)
    {
        float rotation = UpdateBeam(beam, origin, direction, bossData.laserWidth);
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
    private float UpdateBeam(GameObject beam, Vector2 origin, Vector2 direction, float width)
    {
        float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
        beam.transform.position = origin;
        beam.transform.rotation = Quaternion.Euler(0f, 0f, rotation);
        beam.transform.localScale = new Vector3(width, bossData.laserLength, 1f);
        return rotation;
    }

    private void UpdateEyeGlow(GameObject leftGlow, GameObject rightGlow)
    {
        leftGlow.transform.position = GetLeftEyePosition();
        rightGlow.transform.position = GetRightEyePosition();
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
        isAttacking = false;
    }

    private void FinishPattern()
    {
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

    private static Sprite GetPixelSprite()
    {
        if (pixelSprite == null)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            pixelSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 1f), 1f);
        }
        return pixelSprite;
    }

    // 지름 1 유닛짜리 원
    private static Sprite GetCircleSprite()
    {
        if (circleSprite == null)
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                    texture.SetPixel(x, y, distance <= radius ? Color.white : Color.clear);
                }
            }
            texture.Apply();
            circleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
        return circleSprite;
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
