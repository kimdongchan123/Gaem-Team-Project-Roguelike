using UnityEngine;

// 일반 몬스터 스킬 이펙트 한 개. 프레임을 재생하고, 주인이 사라지면 함께 사라짐 (피해 판정 없음)
public class MonsterFxSprite : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Sprite[] frames;
    private float fps;
    private bool loop;
    private float age;
    private float lifeTime;
    private float startAlpha = 1f;
    private bool fadeOut;
    private bool hasOwner;
    private Transform owner;
    private bool followOwner;
    private Vector3 velocity;

    public void Play(Sprite[] newFrames, float newFps, bool newLoop, int sortingOrder)
    {
        frames = newFrames;
        fps = newFps;
        loop = newLoop;
        lifeTime = loop ? float.MaxValue : frames.Length / fps;
        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = frames[0];
        spriteRenderer.sortingOrder = sortingOrder;
    }

    public MonsterFxSprite Fade(float duration)
    {
        lifeTime = duration;
        fadeOut = true;
        return this;
    }

    // 주인이 죽으면 같이 사라짐. follow가 true면 주인 위치를 따라다님
    public MonsterFxSprite BindTo(Transform newOwner, bool follow)
    {
        hasOwner = true;
        owner = newOwner;
        followOwner = follow;
        return this;
    }

    public MonsterFxSprite Motion(Vector3 newVelocity)
    {
        velocity = newVelocity;
        return this;
    }

    public MonsterFxSprite Tint(Color color, bool flipX)
    {
        spriteRenderer.color = color;
        spriteRenderer.flipX = flipX;
        startAlpha = color.a;
        return this;
    }

    public void SetAlpha(float alpha)
    {
        startAlpha = alpha;
        Color color = spriteRenderer.color;
        color.a = alpha;
        spriteRenderer.color = color;
    }

    // 그림의 가로·세로를 월드 단위 크기로 맞춤
    public MonsterFxSprite Size(float width, float height)
    {
        Vector2 size = frames[0].bounds.size;
        transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        return this;
    }

    // from에서 direction 방향으로 길게 늘임 (빔, 조준선)
    public void Stretch(Vector2 from, Vector2 direction, float length, float width)
    {
        transform.position = from + direction * (length * 0.5f);
        transform.rotation = MonsterSkillFx.Rotation(direction);
        Size(length, width);
    }

    // 무늬를 늘이지 않고 길이만큼 반복함 (돌진 경로)
    public void Tile(Vector2 from, Vector2 direction, float length, float width)
    {
        float tile = frames[0].bounds.size.y;
        transform.position = from + direction * (length * 0.5f);
        transform.rotation = MonsterSkillFx.Rotation(direction);
        transform.localScale = Vector3.one * (width / tile);
        spriteRenderer.drawMode = SpriteDrawMode.Tiled;
        spriteRenderer.size = new Vector2(length * tile / width, tile);
    }

    public void Release()
    {
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (hasOwner && owner == null)
        {
            Release();
            return;
        }

        age += Time.deltaTime;
        if (age >= lifeTime)
        {
            Release();
            return;
        }

        int index = (int)(age * fps);
        spriteRenderer.sprite = frames[loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1)];

        if (followOwner)
        {
            transform.position = owner.position;
        }
        transform.position += velocity * Time.deltaTime;
        if (fadeOut)
        {
            Color color = spriteRenderer.color;
            color.a = startAlpha * (1f - age / lifeTime);
            spriteRenderer.color = color;
        }
    }
}
