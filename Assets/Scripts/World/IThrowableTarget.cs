using UnityEngine;

/// <summary>던지는 아이템(ThrowableExplosive)이 맞히는 대상 규약.
/// ThrowableExplosive가 괴물 종류를 직접 몰라도 되게 분리 — 새 괴물은 이 인터페이스만 구현하면 던지기 효과를 받는다.
/// 구현체: MonsterAI / EscapingMonsterAI / SwarmMonsterAI / JerkyChase.</summary>
public interface IThrowableTarget
{
    void OnFlashbang(float duration);   // 섬광탄 — 기절
    void OnNoiseBomb(Vector3 position); // 소음폭탄 — 소리 위치로 유인
}
