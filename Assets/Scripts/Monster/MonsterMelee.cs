using UnityEngine;

// 근접 몬스터의 기본 공격. 스킬 쿨타임 동안 플레이어를 쫓아가 붙으면 짧게 준비했다가 때림
// (스킬을 쓰는 스크립트가 쿨타임 동안 Tick을 매 프레임 호출함)
[System.Serializable]
public class MonsterMelee
{
    [Tooltip("이 거리 안이면 멈춰서 때림 (몬스터 중심 기준, 월드 단위)")]
    public float range = 0.8f;

    [Tooltip("휘두르기 시작해서 실제로 맞을 때까지의 시간 (이 사이에 피하면 안 맞음)")]
    public float windup = 0.25f;

    [Tooltip("한 번 때린 뒤 다음 공격까지의 시간")]
    public float interval = 1f;

    [Tooltip("쫓아가는 속도")]
    public float chaseSpeed = 3f;

    private float swingTime = -1f;
    private float nextSwingTime;

    // 휘두르는 중인지 (애니메이션용, 이 동안은 다른 행동으로 넘어가지 않음)
    public bool IsSwinging => swingTime >= 0f;

    public void Tick(Transform self, Transform player, LayerMask playerLayer, int damage)
    {
        if (player == null)
        {
            return;
        }

        if (IsSwinging)
        {
            if (Time.time - swingTime >= windup)
            {
                Hit(self, playerLayer, damage);
                swingTime = -1f;
                nextSwingTime = Time.time + interval;
            }
            return;
        }

        float distance = Vector2.Distance(self.position, player.position);
        if (distance > range)
        {
            MonsterMovement.MoveTowards(self, player.position, chaseSpeed * Time.deltaTime);
            return;
        }

        if (Time.time >= nextSwingTime)
        {
            swingTime = Time.time;
        }
    }

    // 스킬로 넘어갈 때 휘두르던 공격은 취소함
    public void Cancel()
    {
        swingTime = -1f;
    }

    private void Hit(Transform self, LayerMask playerLayer, int damage)
    {
        // 준비 동작 동안 플레이어가 벗어났으면 빗나감 (판정 범위를 조금 넉넉하게)
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(self.position, range + 0.2f, playerLayer))
        {
            PlayerHealth playerHealth = hit.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
                return;
            }
        }
    }
}
