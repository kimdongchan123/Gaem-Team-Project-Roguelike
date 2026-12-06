using UnityEngine;

public class MonsterProjectile : MonoBehaviour
{
    public float speed = 8f;

    public float lifeTime = 3f;

    private Vector2 direction;

    private float damage;

    private void Awake()
    {
        // OnTriggerEnter2D가 호출되려면 트리거 콜라이더가 필요함
        if (GetComponent<Collider2D>() == null)
        {
            gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
        }
    }

    public void SetDirection(Vector2 newDirection, float newDamage)
    {
        direction = newDirection.normalized;
        damage = newDamage;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;

        // 이번 프레임에 이동할 경로에 벽(타일맵·문 등)이 있으면 그 자리에서 사라짐
        if (step > 0f && MonsterMovement.CastToWall(transform, transform.position, GetRadius(), direction, step, out RaycastHit2D wallHit))
        {
            transform.position = wallHit.centroid;
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(direction * step);
    }

    // 탄 그림 크기 기준 반경 (판정용 콜라이더 크기와 같음)
    private float GetRadius()
    {
        Collider2D hitCollider = GetComponent<Collider2D>();
        return hitCollider != null ? Mathf.Max(0.02f, Mathf.Min(hitCollider.bounds.extents.x, hitCollider.bounds.extents.y)) : 0.1f;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(Mathf.RoundToInt(damage));
            }

            Destroy(gameObject);
        }
    }
}