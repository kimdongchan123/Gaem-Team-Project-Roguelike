using System.Collections;
using UnityEngine;

// 플레이어 체력이 줄어드는 순간을 감지해서 타격감을 줌 (PlayerHealth를 수정하지 않기 위해 체력 변화를 관찰)
// 피격 시 붉게 번쩍이고, 무적 시간 동안 깜빡여서 지금 무적이라는 걸 보여줌
public class PlayerHitFeedback : MonoBehaviour
{
    [SerializeField] private Color flashColor = new Color(1f, 0.15f, 0.15f, 0.8f);
    [SerializeField] private float flashTime = 0.1f;
    [SerializeField] private float blinkInterval = 0.06f;

    private PlayerHealth health;
    private SpriteRenderer sprite;
    private SpriteRenderer flashOverlay;
    private int lastHealth;
    private Coroutine feedbackRoutine;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        sprite = GetComponent<SpriteRenderer>();
        if (sprite != null) flashOverlay = CombatFeedback.CreateFlashOverlay(sprite, flashColor);
        lastHealth = health != null ? health.CurrentHealth : 0;
    }

    private void Update()
    {
        if (health == null) return;

        int current = health.CurrentHealth;
        if (current < lastHealth)
        {
            CombatFeedback.OnPlayerDamaged(health, lastHealth - current);
            if (sprite != null)
            {
                if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
                feedbackRoutine = StartCoroutine(FlashAndBlink());
            }
        }
        lastHealth = current;
    }

    private IEnumerator FlashAndBlink()
    {
        // 몸 색은 덮개로만 번쩍여서, 사망 시 회색 처리(PlayerHealth)와 섞이지 않게 함
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, true);
        yield return new WaitForSeconds(flashTime);
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, false);

        // 무적 시간 동안은 투명도만 바꿔서 깜빡임
        bool visible = true;
        while (health.IsInvincible && !health.IsDead)
        {
            visible = !visible;
            SetAlpha(visible ? 1f : 0.3f);
            yield return new WaitForSeconds(blinkInterval);
        }

        SetAlpha(1f);
        feedbackRoutine = null;
    }

    private void SetAlpha(float alpha)
    {
        Color color = sprite.color;
        color.a = alpha;
        sprite.color = color;
    }

    private void OnDisable()
    {
        if (sprite != null) SetAlpha(1f);
        CombatFeedback.ShowFlashOverlay(flashOverlay, sprite, false);
        feedbackRoutine = null;
    }
}
