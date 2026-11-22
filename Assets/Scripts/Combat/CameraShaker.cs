using UnityEngine;

// 카메라 추적 스크립트가 위치를 계산한 뒤에 흔들림을 더하고, 다음 프레임 추적 전에 되돌려서
// 추적 로직(SmoothDamp)에 흔들림이 섞이지 않게 함
[DefaultExecutionOrder(1000)]
public class CameraShaker : MonoBehaviour
{
    private float amplitude;
    private float duration;
    private float remaining;
    private Vector3 appliedOffset;

    public void AddShake(float newAmplitude, float newDuration)
    {
        // 진행 중인 흔들림보다 약하면 무시해서 연타해도 과하게 흔들리지 않게 함
        float currentStrength = duration > 0f ? amplitude * (remaining / duration) : 0f;
        if (newAmplitude < currentStrength) return;
        amplitude = newAmplitude;
        duration = newDuration;
        remaining = newDuration;
    }

    private void Update()
    {
        transform.position -= appliedOffset;
        appliedOffset = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (remaining <= 0f) return;

        // 히트스톱 중에도 흔들리도록 실제 시간 기준
        remaining -= Time.unscaledDeltaTime;
        float strength = amplitude * Mathf.Clamp01(remaining / duration);
        appliedOffset = (Vector3)(Random.insideUnitCircle * strength);
        transform.position += appliedOffset;
    }

    private void OnDisable()
    {
        transform.position -= appliedOffset;
        appliedOffset = Vector3.zero;
        remaining = 0f;
    }
}
