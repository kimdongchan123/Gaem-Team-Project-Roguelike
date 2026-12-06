using UnityEngine;

// 몬스터 이동 공통 함수. 벽·타일맵·문 같은 막힌 콜라이더에 막히고, 비스듬히 부딪히면 벽을 따라 미끄러짐
// (몬스터는 Rigidbody 없이 위치를 직접 옮기기 때문에 이 함수를 거치지 않으면 지형을 통과함)
public static class MonsterMovement
{
    private const float SkinWidth = 0.02f;
    private const int MaxSlides = 2;

    private static readonly RaycastHit2D[] hits = new RaycastHit2D[8];
    private static int ignoredLayers = -1;

    // Vector3.MoveTowards 대신 사용. 실제로 이동한 뒤의 위치를 돌려줌
    public static Vector3 MoveTowards(Transform mover, Vector3 target, float maxDistance)
    {
        Vector2 start = mover.position;
        Vector2 toTarget = (Vector2)target - start;
        float distance = Mathf.Min(maxDistance, toTarget.magnitude);
        if (distance <= 0.0001f)
        {
            return mover.position;
        }

        float radius = GetBodyRadius(mover);
        Vector2 position = start;
        Vector2 direction = toTarget / toTarget.magnitude;

        for (int i = 0; i <= MaxSlides && distance > 0.0001f; i++)
        {
            if (!CastToWall(mover, position, radius, direction, distance, out RaycastHit2D hit))
            {
                position += direction * distance;
                break;
            }

            // 벽 바로 앞까지 이동
            float move = Mathf.Max(0f, hit.distance - SkinWidth);
            position += direction * move;
            distance -= move;

            // 남은 거리는 벽면을 따라 미끄러지듯 이동
            Vector2 slide = direction - hit.normal * Vector2.Dot(direction, hit.normal);
            if (slide.sqrMagnitude < 0.0001f)
            {
                break;
            }
            distance *= slide.magnitude;
            direction = slide.normalized;
        }

        mover.position = new Vector3(position.x, position.y, mover.position.z);
        return mover.position;
    }

    // origin에서 direction으로 distance만큼 갈 때 처음 닿는 벽(막힌 콜라이더). 몬스터 탄도 이 함수로 벽을 판정함
    // mover: 무시할 자기 자신 (없으면 null)
    public static bool CastToWall(Transform mover, Vector2 origin, float radius, Vector2 direction, float distance, out RaycastHit2D wallHit)
    {
        wallHit = default;

        // 이미 벽과 겹쳐 있으면 그 벽에 붙잡히지 않도록, 시작 지점이 안에 있는 콜라이더는 무시함
        bool startInColliders = Physics2D.queriesStartInColliders;
        Physics2D.queriesStartInColliders = false;
        int count = Physics2D.CircleCastNonAlloc(origin, radius, direction, hits, distance, ~GetIgnoredLayers());
        Physics2D.queriesStartInColliders = startInColliders;

        float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider2D other = hits[i].collider;
            if (other.isTrigger || (mover != null && other.transform.IsChildOf(mover)) || hits[i].distance >= nearest)
            {
                continue;
            }
            nearest = hits[i].distance;
            wallHit = hits[i];
        }
        return nearest < float.MaxValue;
    }

    // 플레이어와 다른 몬스터는 막지 않음 (지금처럼 겹쳐서 공격할 수 있게 유지)
    private static int GetIgnoredLayers()
    {
        if (ignoredLayers == -1)
        {
            ignoredLayers = LayerMask.GetMask("Player", "Monster", "Ignore Raycast");
        }
        return ignoredLayers;
    }

    // 스프라이트 크기 기준의 발밑 충돌 반경 (몬스터마다 한 번만 계산)
    private static float GetBodyRadius(Transform mover)
    {
        MonsterBody body = mover.GetComponent<MonsterBody>();
        if (body == null)
        {
            body = mover.gameObject.AddComponent<MonsterBody>();
            SpriteRenderer sprite = mover.GetComponentInChildren<SpriteRenderer>();
            Vector2 size = sprite != null && sprite.sprite != null ? (Vector2)sprite.bounds.size : Vector2.one * 0.6f;
            body.radius = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.3f, 0.15f, 0.6f);
        }
        return body.radius;
    }
}

// MonsterMovement가 계산한 충돌 반경 저장용 (인스펙터에서 몬스터별로 직접 조절해도 됨)
public class MonsterBody : MonoBehaviour
{
    [Tooltip("벽에 막히는 몸 반경 (월드 단위)")]
    public float radius = 0.3f;
}
