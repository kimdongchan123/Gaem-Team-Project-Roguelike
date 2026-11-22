using TMPro;
using UnityEngine;

// 맞은 위치에서 튀어 올랐다가 사라지는 데미지 숫자
public class DamagePopup : MonoBehaviour
{
    private const float Lifetime = 0.7f;
    private const float RiseDistance = 0.9f;
    private const int SortingOrder = 200;

    private TextMeshPro text;
    private Vector3 startPosition;
    private Vector3 baseScale;
    private Color baseColor;
    private float age;

    public static void Spawn(Vector3 position, string value, Color color, float scale)
    {
        GameObject popupObject = new GameObject("Damage Popup");
        // 여러 숫자가 겹치지 않도록 좌우로 살짝 흩뿌림
        popupObject.transform.position = position + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);
        popupObject.transform.localScale = Vector3.one * scale;

        TextMeshPro text = popupObject.AddComponent<TextMeshPro>();
        text.text = value;
        text.fontSize = 4f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.outlineWidth = 0.25f;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.sortingOrder = SortingOrder;

        DamagePopup popup = popupObject.AddComponent<DamagePopup>();
        popup.text = text;
        popup.startPosition = popupObject.transform.position;
        popup.baseScale = popupObject.transform.localScale;
        popup.baseColor = color;
    }

    private void Update()
    {
        // 히트스톱 중에도 숫자는 자연스럽게 움직이도록 실제 시간 기준
        age += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(age / Lifetime);

        float rise = 1f - (1f - t) * (1f - t);
        transform.position = startPosition + Vector3.up * (RiseDistance * rise);

        // 처음에 크게 튀었다가 원래 크기로
        float pop = t < 0.15f ? Mathf.Lerp(1.6f, 1f, t / 0.15f) : 1f;
        transform.localScale = baseScale * pop;

        Color color = baseColor;
        color.a = t < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f);
        text.color = color;

        if (age >= Lifetime) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // outline 설정으로 생긴 머티리얼 인스턴스 정리
        if (text != null && text.fontMaterial != null) Destroy(text.fontMaterial);
    }
}
