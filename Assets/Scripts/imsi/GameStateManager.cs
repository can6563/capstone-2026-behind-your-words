using UnityEngine;
using System;

// 게임 진행 단계
public enum GamePhase
{
    Intro,            // 인트로 직후 - 주최자 첫 대화 전
    Exploring,        // 섬 탐색 (캐릭터들 모이기 전, 혼자 돌아다님)
    BeforeBriefing,   // 모든 캐릭터 소집 직후 - 전체 브리핑 대화 전
    Investigating,    // 추리 및 탐색 (다른 캐릭터들과 AI 대화 가능)
    Escaping          // 괴물에게서 도망 단계
}

// 전역 싱글톤 - 게임 어디서든 현재 단계 조회/변경 가능
public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    [SerializeField] private GamePhase currentPhase = GamePhase.Intro;
    public GamePhase CurrentPhase => currentPhase;

    // 단계 변경 시 발생하는 이벤트 - 필요한 곳에서 구독해서 사용
    public event Action<GamePhase> OnPhaseChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // 외부에서 단계 변경 호출
    public void SetPhase(GamePhase newPhase)
    {
        if (currentPhase == newPhase) return;

        Debug.Log($"[GameState] {currentPhase} → {newPhase}");
        currentPhase = newPhase;
        OnPhaseChanged?.Invoke(newPhase);
    }
}
