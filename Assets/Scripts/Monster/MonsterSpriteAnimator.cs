using UnityEngine;

// 몬스터 상태(대기/이동/공격)를 Animator에 전달하고, 플레이어 쪽을 바라보게 하며, 사망 시 사망 애니메이션을 남김
// Animator 파라미터: IsAttacking(bool), IsMoving(bool) - 컨트롤러에 없는 파라미터는 무시함
[RequireComponent(typeof(Animator))]
public class MonsterSpriteAnimator : MonoBehaviour
{
    [Tooltip("원본 그림이 왼쪽을 보고 있으면 체크")]
    public bool spriteFacesLeft = true;

    [Tooltip("플레이어 쪽으로 좌우를 뒤집을지 (정면을 보는 보스는 끔)")]
    public bool facePlayer = true;

    [Tooltip("이 속도(초당 거리) 이상으로 움직이면 이동 애니메이션 재생")]
    public float moveThreshold = 0.1f;

    [Header("Death")]
    [Tooltip("사망 애니메이션만 들어있는 컨트롤러 (비워두면 사망 연출 없음)")]
    public RuntimeAnimatorController deathController;

    public float deathDuration = 0.6f;

    [Header("Self Destruct (자폭 몬스터 전용)")]
    [Tooltip("자폭했을 때 남길 폭발 애니메이션 컨트롤러")]
    public RuntimeAnimatorController explodeController;

    public float explodeDuration = 0.4f;

    [Tooltip("폭발 그림이 크기 1일 때 차지하는 가로 길이 (월드 단위)")]
    public float explosionSpriteWidth = 0.84f;

    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private MonsterHealth health;
    private IMonsterAttackState attackState;
    private SuicideMonster suicideMonster;
    private Transform player;

    private bool hasAttackingParameter;
    private bool hasMovingParameter;
    private Vector3 lastPosition;
    private float moveHoldTimer;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        health = GetComponent<MonsterHealth>();
        attackState = GetComponent<IMonsterAttackState>();
        suicideMonster = GetComponent<SuicideMonster>();
        lastPosition = transform.position;

        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == IsAttackingHash) hasAttackingParameter = true;
                if (parameter.nameHash == IsMovingHash) hasMovingParameter = true;
            }
        }
    }

    private void Update()
    {
        if (hasAttackingParameter && attackState != null)
        {
            animator.SetBool(IsAttackingHash, attackState.IsAttacking);
        }

        // 위치 변화로 이동 여부 판단 (잠깐 멈칫해도 깜빡이지 않도록 0.1초 유지)
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        if (Time.deltaTime > 0f && delta.magnitude / Time.deltaTime > moveThreshold)
        {
            moveHoldTimer = 0.1f;
        }
        else
        {
            moveHoldTimer -= Time.deltaTime;
        }
        if (hasMovingParameter)
        {
            animator.SetBool(IsMovingHash, moveHoldTimer > 0f);
        }

        if (!facePlayer)
        {
            return;
        }

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }

        // 플레이어가 있는 쪽을 바라봄
        if (player != null && spriteRenderer != null)
        {
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
            {
                bool playerOnRight = dx > 0f;
                spriteRenderer.flipX = spriteFacesLeft ? playerOnRight : !playerOnRight;
            }
        }
    }

    // 몬스터 오브젝트는 사망 즉시 삭제되므로, 같은 자리에 사망(또는 폭발) 애니메이션 전용 오브젝트를 남김
    private void OnDestroy()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (health != null && health.IsDead && deathController != null)
        {
            SpawnEffect(" Death", deathController, deathDuration, transform.lossyScale);
        }
        else if (suicideMonster != null && suicideMonster.HasExploded && explodeController != null)
        {
            // 폭발 그림의 지름이 실제 피해 범위(explodeRange × 2)와 같아지도록 크기를 맞춤
            float scale = explosionSpriteWidth > 0f ? suicideMonster.ExplodeRange * 2f / explosionSpriteWidth : 1f;
            SpawnEffect(" Explosion", explodeController, explodeDuration, Vector3.one * scale);
        }
    }

    private void SpawnEffect(string suffix, RuntimeAnimatorController controller, float duration, Vector3 scale)
    {
        GameObject effect = new GameObject(name + suffix);
        effect.transform.position = transform.position;
        effect.transform.localScale = scale;

        SpriteRenderer effectRenderer = effect.AddComponent<SpriteRenderer>();
        effectRenderer.sprite = spriteRenderer.sprite;
        effectRenderer.flipX = spriteRenderer.flipX;
        effectRenderer.sharedMaterial = spriteRenderer.sharedMaterial;
        effectRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        effectRenderer.sortingOrder = spriteRenderer.sortingOrder;

        Animator effectAnimator = effect.AddComponent<Animator>();
        effectAnimator.runtimeAnimatorController = controller;

        Destroy(effect, duration);
    }
}
