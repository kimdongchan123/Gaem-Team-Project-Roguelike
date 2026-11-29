using UnityEngine;

// 기존 MonsterData를 상속해 스포너/체력 시스템과 그대로 호환되고, 보스 패턴 수치만 추가함
[CreateAssetMenu(fileName = "BossData", menuName = "ScriptableObjects/BossData", order = 2)]
public class BossData : MonsterData
{
    [Header("패턴 사용 여부")]
    public bool useGroundSlam = true;
    public bool useEyeLaser = true;

    [Header("공격 패턴1 - 지면 내려치기")]
    [Tooltip("경고 표시 후 같은 위치를 내려찍기까지의 선딜레이(초)")]
    public float slamWarningTime = 1f;
    public float slamCooldown = 4f;
    [Tooltip("보스 중심 기준 각 직사각형의 가로 위치. 사이 빈 공간이 안전지대")]
    public float[] slamStripOffsets = { -9.3f, -3f, 3f, 9.3f };
    public float slamStripWidth = 2f;
    [Tooltip("직사각형이 아래로 뻗는 길이")]
    public float slamStripLength = 20f;
    [Tooltip("보스 중심에서 직사각형 윗변까지의 거리(아래 방향)")]
    public float slamStripTopOffset = 3f;

    [Header("공격 패턴2 - 양안 레이저 개방")]
    [Tooltip("조준선 표시 시간(초)")]
    public float laserWarningTime = 0.8f;
    [Tooltip("레이저가 안쪽에서 바깥쪽으로 벌어지는 시간(초)")]
    public float laserSweepDuration = 1.5f;
    public float laserCooldown = 6f;
    [Tooltip("정면(아래) 기준으로 바깥쪽으로 벌어지는 최대 각도. 90 = 수평, 90보다 크면 수평보다 살짝 위까지 쓸어올림")]
    public float laserMaxAngle = 100f;
    [Tooltip("레이저가 시작되는 각도. 두 눈 사이(미간) 아래에 안전지대를 만듦")]
    public float laserStartAngle = 8f;
    public float laserLength = 30f;
    public float laserWidth = 0.6f;

    [Header("공통")]
    [Tooltip("패턴 하나가 끝난 뒤 다음 패턴까지 최소 대기 시간(초)")]
    public float patternInterval = 1f;
}
