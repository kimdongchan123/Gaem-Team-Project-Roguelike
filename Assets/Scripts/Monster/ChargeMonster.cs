using UnityEngine;

public class ChargeMonster : MonoBehaviour, IMonsterAttackState
{
    private enum State
    {
        Idle,
        Telegraph,
        Charging,
        Cooldown
    }

    public Scanner scanner;

    public MonsterData monsterData;

    public LayerMask playerLayer;

    public float telegraphDuration = 1f;

    public float chargeDistance = 10f;

    public float chargeCooldown = 3f;

    public float approachSpeed = 3f;

    [Tooltip("돌진이 끝났을 때 피해를 주는 반경 (몬스터 몸 크기 정도)")]
    public float hitRadius = 0.8f;

    private Transform playerTransform;

    private State currentState = State.Idle;

    private float stateTimer = 0f;
    private float trailTimer;
    private MonsterFxSprite laneFx;

    // 돌진 준비와 돌진하는 동안 공격 애니메이션 재생
    public bool IsAttacking => currentState == State.Telegraph || currentState == State.Charging;

    private Vector3 chargeEndPosition;

    private float chargeElapsedTime;

    private float chargeMaxDuration;

    private SpriteRenderer spriteRenderer;

    private Color originalColor;

    private void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
        }
        else
        {
            Debug.LogWarning("[ChargeMonster] Player 태그를 가진 오브젝트를 찾지 못했습니다.");
        }
    }

    private void Update()
    {
        switch (currentState)
        {
            case State.Idle:
                UpdateIdle();
                break;
            case State.Telegraph:
                UpdateTelegraph();
                break;
            case State.Charging:
                UpdateCharging();
                break;
            case State.Cooldown:
                UpdateCooldown();
                break;
        }
    }

    private void UpdateIdle()
    {
        if (scanner.nearestTarget != null && scanner.nearestTarget.CompareTag("Player"))
        {
            Debug.Log("[ChargeMonster] 감지됨 -> Telegraph 진입");
            currentState = State.Telegraph;
            stateTimer = 0f;
            laneFx = MonsterSkillFx.ChargeLane(transform);
            return;
        }

        ApproachPlayer();
    }

    private void ApproachPlayer()
    {
        if (playerTransform == null)
        {
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, playerTransform.position, approachSpeed * Time.deltaTime);
    }

    private void UpdateTelegraph()
    {
        stateTimer += Time.deltaTime;

        if (scanner.nearestTarget != null)
        {
            MonsterSkillFx.UpdateChargeLane(laneFx, transform.position, scanner.nearestTarget.position, chargeDistance, hitRadius * 2f);
        }

        if (stateTimer >= telegraphDuration)
        {
            if (laneFx != null)
            {
                laneFx.Release();
            }
            LockChargeTarget();
            Debug.Log("[ChargeMonster] Charging 진입, 목표 좌표: " + chargeEndPosition + ", 내 위치: " + transform.position);
            currentState = State.Charging;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.red;
            }
        }
    }

    private void LockChargeTarget()
    {
        Vector3 targetPosition = scanner.nearestTarget != null ? scanner.nearestTarget.position : transform.position;

        Vector3 direction = (targetPosition - transform.position).normalized;
        float distanceToTarget = Vector3.Distance(transform.position, targetPosition);
        float actualDistance = Mathf.Min(chargeDistance, distanceToTarget);

        chargeEndPosition = transform.position + direction * actualDistance;

        float speed = monsterData != null ? monsterData.moveSpeed : 5f;
        chargeMaxDuration = speed > 0f ? (actualDistance / speed) + 0.2f : 1f;
        chargeElapsedTime = 0f;
    }

    private void UpdateCharging()
    {
        float speed = monsterData != null ? monsterData.moveSpeed : 5f;

        transform.position = Vector3.MoveTowards(transform.position, chargeEndPosition, speed * Time.deltaTime);

        chargeElapsedTime += Time.deltaTime;
        MonsterSkillFx.ChargeTrail(this, ref trailTimer);

        bool reachedByDistance = Vector3.Distance(transform.position, chargeEndPosition) < 0.2f;
        bool reachedByTimeout = chargeElapsedTime >= chargeMaxDuration;

        if (reachedByDistance || reachedByTimeout)
        {
            PerformAttack();
            MonsterSkillFx.ChargeImpact(transform.position, hitRadius);
            currentState = State.Cooldown;
            stateTimer = 0f;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }
        }
    }

    private void PerformAttack()
    {
        // 감지 거리(attackRange)가 아니라 몸 크기 기준으로 판정해야 멀리서 맞는 느낌이 안 남
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, hitRadius, playerLayer);
        foreach (Collider2D hit in hits)
        {
            PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                int damage = monsterData != null ? Mathf.RoundToInt(monsterData.attackPower) : 1;

                try
                {
                    playerHealth.TakeDamage(damage);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[ChargeMonster] TakeDamage 처리 중 에러 발생: " + e.Message);
                }
            }
        }
    }

    private void UpdateCooldown()
    {
        stateTimer += Time.deltaTime;

        if (stateTimer >= chargeCooldown)
        {
            currentState = State.Idle;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, chargeDistance);
    }
}