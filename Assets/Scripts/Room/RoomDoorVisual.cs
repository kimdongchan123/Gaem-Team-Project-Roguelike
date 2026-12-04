
using UnityEngine;

public class RoomDoorVisual : MonoBehaviour
{
    [Header("Door Graphics")]
    [SerializeField] private SpriteRenderer doorRenderer;

    [SerializeField] private Sprite openSprite;
    [SerializeField] private Sprite closedSprite;

    private void OnEnable()
    {
        // 기존 문이 활성화되면 닫힌 문을 표시합니다.
        UpdateDoorVisual(true);
    }

    private void OnDisable()
    {
        // 기존 문이 비활성화되면 열린 문을 표시합니다.
        UpdateDoorVisual(false);
    }

    private void UpdateDoorVisual(bool isLocked)
    {
        if (doorRenderer == null)
        {
            return;
        }

        doorRenderer.sprite =
            isLocked ? closedSprite : openSprite;
    }
}
