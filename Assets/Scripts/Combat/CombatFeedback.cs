using System.Collections.Generic;
using UnityEngine;

// 타격감 연출 모음. 피격/처치 시 숫자, 파티클, 화면 흔들림, 히트스톱을 한 곳에서 처리함
public static class CombatFeedback
{
    public static readonly Color MonsterDamageColor = new Color(1f, 0.92f, 0.35f);
    public static readonly Color PlayerDamageColor = new Color(1f, 0.25f, 0.25f);
    private static readonly Color HitSparkColor = new Color(1f, 0.85f, 0.5f);
    private static readonly Color DeathBurstColor = new Color(1f, 0.55f, 0.25f);

    private static Texture2D softDotTexture;
    private static Material flashMaterial;
    private static bool flashMaterialLoaded;
    private static readonly Dictionary<Shader, Material> particleMaterials = new Dictionary<Shader, Material>();

    // 몬스터가 맞았을 때 (MonsterHealth에서 호출)
    public static void OnMonsterDamaged(MonsterHealth monster, float damage, bool killed, Vector2 attackerPosition)
    {
        SpriteRenderer sprite = monster.GetComponentInChildren<SpriteRenderer>();
        Vector3 center = sprite != null ? sprite.bounds.center : monster.transform.position;

        // 머리 위 HP바와 겹치지 않도록 그보다 위에서 시작
        float top = sprite != null ? sprite.bounds.max.y : center.y;
        DamagePopup.Spawn(new Vector3(center.x, top + 0.45f, center.z), Mathf.Max(1, Mathf.RoundToInt(damage)).ToString(),
            MonsterDamageColor, killed ? 1.4f : 1f);

        if (killed)
        {
            // 처치는 크게: 파편 폭발 + 강한 흔들림 + 짧은 정지
            SpawnBurst(center, DeathBurstColor, 30, 5f, 0.4f, sprite);
            CombatFeedbackRunner.Instance.Shake(0.1f, 0.15f);
            CombatFeedbackRunner.Instance.HitStop(0.06f);
            return;
        }

        SpawnBurst(center, HitSparkColor, 10, 3.5f, 0.25f, sprite);
        CombatFeedbackRunner.Instance.Shake(0.03f, 0.06f);

        HitReaction reaction = monster.GetComponent<HitReaction>();
        if (reaction == null) reaction = monster.gameObject.AddComponent<HitReaction>();
        reaction.Play((Vector2)monster.transform.position - attackerPosition);
    }

    // 플레이어가 맞았을 때 (PlayerHitFeedback에서 호출)
    public static void OnPlayerDamaged(PlayerHealth player, int damage)
    {
        SpriteRenderer sprite = player.GetComponent<SpriteRenderer>();
        Vector3 center = sprite != null ? sprite.bounds.center : player.transform.position;

        DamagePopup.Spawn(center + Vector3.up * 0.35f, "-" + damage, PlayerDamageColor, 1.2f);
        SpawnBurst(center, PlayerDamageColor, 16, 4f, 0.3f, sprite);
        CombatFeedbackRunner.Instance.Shake(0.17f, 0.2f);
        CombatFeedbackRunner.Instance.HitStop(0.05f);
    }

    // 스프라이트 위에 같은 모양의 단색 레이어를 덮어 번쩍이게 함.
    // 색을 곱하는 방식은 파란 플레이어가 어두워지고 흰 몬스터는 티가 안 나서,
    // 텍스처의 모양(알파)만 쓰고 색은 단색으로 채우는 머티리얼(Resources/HitFlashMaterial)을 씀
    public static SpriteRenderer CreateFlashOverlay(SpriteRenderer source, Color color)
    {
        GameObject overlayObject = new GameObject("Hit Flash");
        overlayObject.transform.SetParent(source.transform, false);
        SpriteRenderer overlay = overlayObject.AddComponent<SpriteRenderer>();
        overlay.sharedMaterial = GetFlashMaterial() ?? source.sharedMaterial;
        overlay.color = color;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + 1;
        overlay.enabled = false;
        return overlay;
    }

    private static Material GetFlashMaterial()
    {
        if (!flashMaterialLoaded)
        {
            flashMaterialLoaded = true;
            flashMaterial = Resources.Load<Material>("HitFlashMaterial");
        }
        return flashMaterial;
    }

    public static void ShowFlashOverlay(SpriteRenderer overlay, SpriteRenderer source, bool show)
    {
        if (overlay == null) return;
        if (show)
        {
            // 애니메이션 등으로 바뀐 현재 모양을 따라감
            overlay.sprite = source.sprite;
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
        }
        overlay.enabled = show;
    }

    // 한 번 터지고 스스로 사라지는 파티클
    public static void SpawnBurst(Vector3 position, Color color, int count, float speed, float size, SpriteRenderer materialSource)
    {
        GameObject burstObject = new GameObject("Hit Burst");
        burstObject.transform.position = position;
        ParticleSystem particles = burstObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.duration = 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.3f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ParticleSystemRenderer renderer = burstObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = GetParticleMaterial(materialSource);
        renderer.sortingLayerID = materialSource != null ? materialSource.sortingLayerID : 0;
        renderer.sortingOrder = (materialSource != null ? materialSource.sortingOrder : 0) + 5;

        particles.Play();
    }

    // 대상 스프라이트와 같은 셰이더를 써서 렌더 파이프라인과 관계없이 보이도록 함 (셰이더별로 하나만 생성)
    private static Material GetParticleMaterial(SpriteRenderer source)
    {
        Material baseMaterial = source != null ? source.sharedMaterial : null;
        if (baseMaterial == null) return null;
        if (!particleMaterials.TryGetValue(baseMaterial.shader, out Material material) || material == null)
        {
            material = new Material(baseMaterial);
            material.mainTexture = GetSoftDotTexture();
            particleMaterials[baseMaterial.shader] = material;
        }
        return material;
    }

    public static Texture2D GetSoftDotTexture()
    {
        if (softDotTexture == null)
        {
            const int size = 32;
            softDotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softDotTexture.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                    float alpha = Mathf.Clamp01(1f - distance);
                    softDotTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }
            softDotTexture.Apply();
        }
        return softDotTexture;
    }
}
