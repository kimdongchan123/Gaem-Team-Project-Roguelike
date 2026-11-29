using System.Collections.Generic;
using UnityEngine;

// 일반 몬스터 5마리의 스킬 이펙트 모음 (Resources/MonsterFx의 그림 사용). 연출만 담당하고 피해 판정은 없음
public static class MonsterSkillFx
{
    // 방 암전(50)보다 낮아서 불 꺼진 방에서는 함께 가려짐
    public const int GroundOrder = -1;
    public const int TrailOrder = 8;
    public const int EffectOrder = 12;

    private const float PixelsPerUnit = 32f;

    private static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

    public static Quaternion Rotation(Vector2 direction)
    {
        return Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    // =========================================================
    // 공통
    // =========================================================

    // 정사각형 프레임이 가로로 이어진 시트를 잘라서 사용
    public static Sprite[] Frames(string sheet)
    {
        if (sheets.TryGetValue(sheet, out Sprite[] cached) && cached[0] != null)
        {
            return cached;
        }

        Texture2D texture = Resources.Load<Texture2D>("MonsterFx/" + sheet);
        if (texture == null)
        {
            // 그림이 빠져도 전투가 멈추지 않도록 빈 그림으로 대체
            Debug.LogWarning("[MonsterSkillFx] 이펙트 그림이 없습니다: " + sheet);
            texture = new Texture2D(32, 32);
            texture.SetPixels32(new Color32[32 * 32]);
            texture.Apply();
        }

        int size = texture.height;
        Sprite[] frames = new Sprite[texture.width / size];
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = Sprite.Create(texture, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f),
                PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        sheets[sheet] = frames;
        return frames;
    }

    public static MonsterFxSprite Spawn(string sheet, Vector2 position, float size, float fps,
        bool loop = false, int order = EffectOrder)
    {
        MonsterFxSprite fx = new GameObject("MonsterFx " + sheet).AddComponent<MonsterFxSprite>();
        fx.transform.position = position;
        fx.Play(Frames(sheet), fps, loop, order);
        fx.Size(size, size);
        return fx;
    }

    // 지금 모습 그대로의 잔상을 남김
    public static void Ghost(SpriteRenderer source, Color color, float duration)
    {
        if (source == null || source.sprite == null)
        {
            return;
        }
        MonsterFxSprite fx = new GameObject("MonsterFx ghost").AddComponent<MonsterFxSprite>();
        fx.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        fx.transform.localScale = source.transform.lossyScale;
        fx.Play(new[] { source.sprite }, 1f, false, source.sortingOrder - 1);
        fx.Tint(color, source.flipX).Fade(duration);
    }

    public static void Dust(Vector2 position, float size)
    {
        Vector2 offset = Random.insideUnitCircle * 0.2f;
        Spawn("dust", position + offset, size, 12f, false, TrailOrder).Motion(new Vector3(0f, 0.3f, 0f));
    }

    private static void SkinProjectile(GameObject bullet, string sheet, float size, float fps, string hitSheet, Color trail)
    {
        // 기본 원 그림만 숨기고, 탄의 크기와 판정은 그대로 둠
        SpriteRenderer original = bullet.GetComponent<SpriteRenderer>();
        if (original != null)
        {
            original.enabled = false;
        }

        MonsterFxSprite visual = Spawn(sheet, bullet.transform.position, size, fps, true);
        visual.transform.rotation = bullet.transform.rotation;
        visual.transform.SetParent(bullet.transform, true);
        bullet.AddComponent<MonsterProjectileFx>().Init(visual.GetComponent<SpriteRenderer>(), hitSheet, trail);
    }

    // =========================================================
    // 원거리몬스터1 (마법사): 마법진 조준 → 보라색 광선
    // =========================================================

    public static MonsterFxSprite[] WizardAim(Transform owner, Vector2 target)
    {
        return new[]
        {
            Spawn("circle", owner.position, 1.6f, 6f, true, TrailOrder).BindTo(owner, true),
            Spawn("reticle", target, 0.9f, 4f, true).BindTo(owner, false),
            Spawn("aim", owner.position, 1f, 1f, true, TrailOrder).BindTo(owner, false)
        };
    }

    public static void UpdateWizardAim(MonsterFxSprite[] fx, Vector2 start, Vector2 target, float progress)
    {
        if (fx == null)
        {
            return;
        }
        // 발사가 가까워질수록 선이 굵어지고 표적이 조여듦
        Vector2 line = target - start;
        float circle = Mathf.Lerp(0.8f, 1.8f, progress);
        float reticle = Mathf.Lerp(1.2f, 0.6f, progress);
        fx[0].Size(circle, circle);
        fx[1].Size(reticle, reticle);
        fx[2].Stretch(start, line.normalized, line.magnitude, Mathf.Lerp(0.25f, 0.8f, progress));
        fx[2].SetAlpha(progress > 0.8f && Time.time % 0.1f < 0.05f ? 0.35f : Mathf.Lerp(0.45f, 1f, progress));
    }

    public static void WizardBeam(Vector2 start, Vector2 target, Vector2 direction)
    {
        Spawn("beam", start, 1f, 16f).Stretch(start, direction, 40f, 0.6f);
        Spawn("hit_purple", start, 1.2f, 18f);
        Spawn("hit_purple", target, 1.6f, 16f);
    }

    // =========================================================
    // 원거리몬스터2 (낫 든 망령): 붉은 불꽃 구체
    // =========================================================

    public static void WraithMuzzle(Vector2 origin)
    {
        Spawn("hit_red", origin, 1f, 24f);
    }

    public static void WraithOrb(GameObject bullet)
    {
        SkinProjectile(bullet, "orb", 0.75f, 12f, "hit_red", new Color(1f, 0.4f, 0.3f, 0.35f));
    }

    // =========================================================
    // 빨라지는 근거리 몬스터 (짐승): 할퀴기 + 보라 발톱 탄 + 질주 잔상
    // =========================================================

    public static void BeastSlash(Vector2 origin, Vector2 direction)
    {
        MonsterFxSprite fx = Spawn("slash", origin + direction * 0.6f, 2f, 18f);
        fx.transform.rotation = Rotation(direction);
    }

    public static void BeastClaw(GameObject bullet)
    {
        SkinProjectile(bullet, "claw", 0.7f, 12f, "hit_purple", new Color(0.8f, 0.4f, 1f, 0.3f));
    }

    public static void SprintTrail(MonoBehaviour owner, ref float timer)
    {
        timer += Time.deltaTime;
        if (timer < 0.07f)
        {
            return;
        }
        timer = 0f;
        Ghost(owner.GetComponent<SpriteRenderer>(), new Color(0.8f, 0.3f, 1f, 0.45f), 0.25f);
        Dust((Vector2)owner.transform.position + Vector2.down * 0.35f, 0.5f);
    }

    // =========================================================
    // 돌진형 근거리 몬스터 (골렘): 돌진 경로 → 흙먼지·잔상 → 지면 충격
    // =========================================================

    public static MonsterFxSprite ChargeLane(Transform owner)
    {
        return Spawn("lane", owner.position, 1f, 10f, true, GroundOrder).BindTo(owner, false);
    }

    public static void UpdateChargeLane(MonsterFxSprite lane, Vector2 from, Vector2 to, float maxDistance, float width)
    {
        if (lane == null)
        {
            return;
        }
        Vector2 line = to - from;
        float length = Mathf.Max(0.1f, Mathf.Min(maxDistance, line.magnitude));
        lane.Tile(from, line.sqrMagnitude > 0.0001f ? line.normalized : Vector2.right, length, width);
    }

    public static void ChargeTrail(MonoBehaviour owner, ref float timer)
    {
        timer += Time.deltaTime;
        if (timer < 0.05f)
        {
            return;
        }
        timer = 0f;
        Ghost(owner.GetComponent<SpriteRenderer>(), new Color(1f, 0.5f, 0.2f, 0.5f), 0.25f);
        Dust((Vector2)owner.transform.position + Vector2.down * 0.35f, 0.9f);
    }

    // 원의 지름 = 실제 피해 범위
    public static void ChargeImpact(Vector2 position, float radius)
    {
        Spawn("impact", position, radius * 2f, 14f);
        for (int i = 0; i < 6; i++)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, i * 60f) * Vector2.right;
            Spawn("dust", position + direction * 0.3f, 0.8f, 10f, false, TrailOrder).Motion(direction * 1.6f);
        }
    }

    // =========================================================
    // 자폭몬스터 (악마): 폭발 범위 경고 → 불씨 → 충격파
    // =========================================================

    public static MonsterFxSprite[] BombWarning(Transform owner, float radius)
    {
        return new[]
        {
            Spawn("warn", owner.position, radius * 2f, 10f, true, GroundOrder).BindTo(owner, true),
            Spawn("warnfill", owner.position, 0.01f, 1f, true, GroundOrder - 1).BindTo(owner, true)
        };
    }

    public static void UpdateBombWarning(MonsterFxSprite[] fx, Transform owner, float radius, float progress, ref float emberTimer)
    {
        if (fx == null)
        {
            return;
        }
        // 안쪽 원이 바깥 원에 닿는 순간 폭발
        float size = Mathf.Max(0.01f, radius * 2f * progress);
        fx[1].Size(size, size);

        emberTimer += Time.deltaTime;
        if (emberTimer >= Mathf.Lerp(0.15f, 0.04f, progress))
        {
            emberTimer = 0f;
            Vector2 position = (Vector2)owner.position + Random.insideUnitCircle * 0.5f;
            Spawn("ember", position, 0.3f, 6f).Motion(new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 1.6f), 0f));
        }
    }

    public static void BombExplosion(Vector2 position, float radius)
    {
        Spawn("wave", position, radius * 2f, 16f, false, TrailOrder);
        for (int i = 0; i < 12; i++)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, i * 30f + Random.Range(-10f, 10f)) * Vector2.right;
            Spawn("ember", position, 0.4f, 6f).Motion(direction * Random.Range(1.5f, 3f));
        }
    }
}
