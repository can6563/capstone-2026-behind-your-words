using UnityEngine;

// MonsterController = 몸 (이동, 공격, 상태이상 적용)
// MonsterAI        = 뇌 (외부 자극에 어떻게 반응할지 판단)
[RequireComponent(typeof(MonsterController))]
public class MonsterAI : MonoBehaviour, IThrowableTarget
{
    private MonsterController controller;

    private void Awake()
    {
        controller = GetComponent<MonsterController>();
    }

    // =============================================
    // 섬광탄: 무조건 4초 기절
    // =============================================
    public void OnFlashbang(float stunDuration = 4f)
    {
        controller.StunMonster(stunDuration);
    }

    // =============================================
    // 소음폭탄: 플레이어를 아직 추적 중이 아닐 때만 소리 위치로 이동
    // 이미 플레이어를 쫓고 있다면 무시
    // =============================================
    public void OnNoiseBomb(Vector3 noisePosition)
    {
        if (!controller.isChasingPlayer)
            controller.InvestigateNoise(noisePosition);
    }
}