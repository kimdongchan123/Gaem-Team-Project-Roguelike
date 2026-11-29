using UnityEngine;

// 몬스터 탄에 붙는 잔상과 명중 이펙트. 탄의 이동·피해·콜라이더는 건드리지 않음
public class MonsterProjectileFx : MonoBehaviour
{
    private string hitSheet;
    private Color trailColor;
    private float trailTimer;
    private bool hasHit;
    private SpriteRenderer visual;

    public void Init(SpriteRenderer newVisual, string newHitSheet, Color newTrailColor)
    {
        visual = newVisual;
        hitSheet = newHitSheet;
        trailColor = newTrailColor;
    }

    private void Update()
    {
        trailTimer += Time.deltaTime;
        if (trailTimer >= 0.06f)
        {
            trailTimer = 0f;
            MonsterSkillFx.Ghost(visual, trailColor, 0.18f);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || !other.CompareTag("Player"))
        {
            return;
        }
        hasHit = true;
        MonsterSkillFx.Spawn(hitSheet, transform.position, 1.1f, 20f);
    }
}
