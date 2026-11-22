using System.Collections;
using UnityEngine;

// 씬이 바뀌어도 유지되는 숨김 오브젝트. 히트스톱/화면 흔들림을 처리하고,
// 플레이어와 카메라에 타격감 컴포넌트를 자동으로 붙여서 다른 스크립트를 수정하지 않아도 동작하게 함
public class CombatFeedbackRunner : MonoBehaviour
{
    private const float HitStopScale = 0.05f;
    private const float AttachInterval = 0.5f;

    private static CombatFeedbackRunner instance;

    private bool isHitStopping;
    private float nextAttachTime;

    public static CombatFeedbackRunner Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject runnerObject = new GameObject("[CombatFeedback]");
                runnerObject.hideFlags = HideFlags.HideInHierarchy;
                DontDestroyOnLoad(runnerObject);
                instance = runnerObject.AddComponent<CombatFeedbackRunner>();
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        _ = Instance;
    }

    private void Update()
    {
        // 히트스톱 중 메뉴가 열렸다 닫히면 느린 시간이 남을 수 있어서, 히트스톱이 끝났는데도 남아 있으면 복구
        if (!isHitStopping && Mathf.Approximately(Time.timeScale, HitStopScale))
        {
            Time.timeScale = 1f;
        }

        if (Time.unscaledTime >= nextAttachTime)
        {
            nextAttachTime = Time.unscaledTime + AttachInterval;
            AttachComponents();
        }
    }

    private static void AttachComponents()
    {
        foreach (PlayerHealth player in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
        {
            if (player.GetComponent<PlayerHitFeedback>() == null) player.gameObject.AddComponent<PlayerHitFeedback>();
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CameraShaker>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraShaker>();
        }
    }

    public void Shake(float amplitude, float duration)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;
        CameraShaker shaker = mainCamera.GetComponent<CameraShaker>();
        if (shaker == null) shaker = mainCamera.gameObject.AddComponent<CameraShaker>();
        shaker.AddShake(amplitude, duration);
    }

    // 아주 짧게 시간을 멈춰서 타격이 묵직하게 느껴지게 함. 메뉴 등으로 이미 멈춰 있으면 건너뜀
    public void HitStop(float duration)
    {
        if (isHitStopping || !Mathf.Approximately(Time.timeScale, 1f)) return;
        StartCoroutine(HitStopRoutine(duration));
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        isHitStopping = true;
        Time.timeScale = HitStopScale;
        yield return new WaitForSecondsRealtime(duration);
        // 그 사이 메뉴가 시간을 바꿨으면 건드리지 않음
        if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
        isHitStopping = false;
    }
}
