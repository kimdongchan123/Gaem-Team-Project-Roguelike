using UnityEngine;

public enum WeaponDamageType
{
    NormalFirepower,
    Magic
}

public enum EliteResistanceType
{
    None,
    NormalFirepower,
    Magic
}

public class EliteMonster : MonoBehaviour
{
    public EliteResistanceType resistanceType = EliteResistanceType.NormalFirepower;

    public float resistancePercent = 70f;

    public Color normalFirepowerAuraColor = new Color(1f, 0.6f, 0.1f, 0.6f);

    public Color magicAuraColor = new Color(0.7f, 0.3f, 1f, 0.6f);

    [Header("Aura Particle")]
    [Tooltip("몬스터 크기 대비 파티클이 퍼지는 반경 배율")]
    public float auraScale = 1.3f;

    public float particlesPerSecond = 40f;

    public Vector2 particleSize = new Vector2(0.1f, 0.25f);

    public Vector2 particleLifetime = new Vector2(0.6f, 1.1f);

    [Tooltip("파티클이 위로 떠오르는 속도")]
    public float riseSpeed = 0.6f;

    private static Texture2D particleTexture;

    private SpriteRenderer bodyRenderer;

    private ParticleSystem auraParticles;

    private Material auraMaterial;

    private void Start()
    {
        bodyRenderer = GetComponent<SpriteRenderer>();
        CreateAura();
    }

    private void OnDestroy()
    {
        if (auraMaterial != null)
        {
            Destroy(auraMaterial);
        }
    }

    public bool IsResistantTo(WeaponDamageType weaponType)
    {
        switch (resistanceType)
        {
            case EliteResistanceType.NormalFirepower:
                return weaponType == WeaponDamageType.NormalFirepower;
            case EliteResistanceType.Magic:
                return weaponType == WeaponDamageType.Magic;
            default:
                return false;
        }
    }

    public int ApplyResistance(int damage, WeaponDamageType weaponType)
    {
        if (!IsResistantTo(weaponType))
        {
            return damage;
        }

        float multiplier = 1f - resistancePercent / 100f;
        return Mathf.Max(1, Mathf.RoundToInt(damage * multiplier));
    }

    // 몬스터 테두리에서 저항 색상의 입자가 피어올라 위로 흩어지는 오라
    private void CreateAura()
    {
        if (bodyRenderer == null || resistanceType == EliteResistanceType.None)
        {
            return;
        }

        GameObject auraObject = new GameObject("EliteAura");
        auraObject.transform.SetParent(transform, false);
        auraObject.transform.position = bodyRenderer.bounds.center;

        auraParticles = auraObject.AddComponent<ParticleSystem>();
        // 설정을 바꾸는 동안 재생되지 않도록 먼저 정지
        auraParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 투명도는 수명에 따른 페이드로만 조절해서 입자가 흐려 보이지 않게 함
        Color color = GetAuraColor();
        color.a = 1f;
        Vector3 bodySize = bodyRenderer.bounds.size;
        float radius = Mathf.Max(bodySize.x, bodySize.y) * 0.5f * auraScale;

        ParticleSystem.MainModule main = auraParticles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime.x, particleLifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize.x, particleSize.y);
        main.startColor = color;
        main.gravityModifier = -riseSpeed * 0.1f;
        // 몬스터가 움직이면 입자가 뒤에 남아 꼬리처럼 보이도록 월드 기준으로 시뮬레이션
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;

        ParticleSystem.EmissionModule emission = auraParticles.emission;
        emission.rateOverTime = particlesPerSecond;

        ParticleSystem.ShapeModule shape = auraParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.3f; // 가운데보다 테두리 쪽에서 주로 생성

        ParticleSystem.VelocityOverLifetimeModule velocity = auraParticles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.5f, riseSpeed);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // 서서히 나타났다가 투명해지며 사라짐
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = auraParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = auraParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        // 몬스터 스프라이트와 같은 셰이더를 써서 렌더 파이프라인과 관계없이 보이도록 함
        ParticleSystemRenderer particleRenderer = auraObject.GetComponent<ParticleSystemRenderer>();
        auraMaterial = new Material(bodyRenderer.sharedMaterial);
        auraMaterial.mainTexture = GetParticleTexture();
        particleRenderer.sharedMaterial = auraMaterial;
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
        particleRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;

        auraParticles.Play();
    }

    // 가장자리가 부드럽게 흐려지는 원형 입자 텍스처
    private static Texture2D GetParticleTexture()
    {
        if (particleTexture == null)
        {
            const int size = 32;
            particleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            particleTexture.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                    float alpha = Mathf.Clamp01(1f - distance);
                    particleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }
            particleTexture.Apply();
        }
        return particleTexture;
    }

    private Color GetAuraColor()
    {
        return resistanceType == EliteResistanceType.Magic ? magicAuraColor : normalFirepowerAuraColor;
    }
}