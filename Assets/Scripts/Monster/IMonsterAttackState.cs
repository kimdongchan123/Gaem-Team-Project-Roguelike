// 몬스터 애니메이션(MonsterSpriteAnimator)이 공격 애니메이션을 재생할 때인지 확인하기 위한 인터페이스
public interface IMonsterAttackState
{
    bool IsAttacking { get; }
}
