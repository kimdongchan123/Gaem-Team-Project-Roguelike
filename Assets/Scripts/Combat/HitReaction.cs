using System.Collections;
using UnityEngine;

// 몬스터 피격 반응: 붉게 번쩍임 + 크기 펀치 + 맞은 방향 반대로 살짝 밀려남
public class HitReaction : MonoBehaviour
{
    [SerializeField] private Color flashColor = new Color(1f, 0.15f, 0.15f, 0.75f);
    [SerializeField] private float flashTime = 0.08f;
    [SerializeField] private float punchScale = 1.15f;
    [SerializeField] private float knockbackDistance = 0.25f;
    [SerializeField] private float knockbackTime = 0.08f;

    private SpriteRenderer sprite;
    private SpriteRenderer flashOverlay;
    private Coroutine flashRoutine;
    private Coroutine punchRoutine;
    private bool canBeKnockedBack;

    private void Awake()
    {
        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) flashOverlay = CombatFeedback.CreateFlashOverlay(sprite, flashColor);
        // 고정형 보스는 밀려나지 않음
        canBeKnockedBack = GetComponent<BossMonster>() == null;
    }

    public void Play(Vector2 hitDirection)
    {
        if (sprite != null)
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());
        }

        if (punchRoutine == null) punchRoutine = StartCoroutine(Punch());

        if (canBeKnockedBack && hitDirection.sqrMagnitude > 0.0001f)
        {
            StartCoroutine(Knockback(hitDirection.normalized));
        }
    }

    // 몸 색은 건드리지 않고 덮개만 켰다 끄므로 돌진 예고처럼 색을 바꾸는 패턴과 충돌하지 않음
    private IEnumerator Flash()
    {
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, true);
        yield return new WaitForSeconds(flashTime);
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, false);
        flashRoutine = null;
    }

    private IEnumerator Punch()
    {
        Vector3 baseScale = transform.localScale;
        transform.localScale = baseScale * punchScale;
        yield return new WaitForSeconds(0.06f);
        transform.localScale = baseScale;
        punchRoutine = null;
    }

    private IEnumerator Knockback(Vector2 direction)
    {
        // 경과 시간으로 이동량을 계산해서 프레임이 낮아도 항상 같은 거리만큼 밀림
        float elapsed = 0f;
        float moved = 0f;
        while (moved < knockbackDistance)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / knockbackTime);
            // 처음에 빠르게 밀리고 점점 느려짐
            float target = knockbackDistance * (1f - (1f - t) * (1f - t));
            transform.position += (Vector3)(direction * (target - moved));
            moved = target;
            if (t >= 1f) break;
            yield return null;
        }
    }

    private void OnDisable()
    {
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, false);
        flashRoutine = null;
        punchRoutine = null;
    }
}
