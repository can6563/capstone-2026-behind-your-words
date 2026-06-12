// 메모 입력창 포커스 시 게임 입력 전체를 차단하는 정적 클래스
// CharacterMemoUI에서 Block() / Unblock() 호출
// PlayerMovement, ItemManager, CharacterSkillSystem, CameraManager에서 IsBlocked 체크
public static class InputBlocker
{
    public static bool IsBlocked { get; private set; }

    public static void Block()   => IsBlocked = true;
    public static void Unblock() => IsBlocked = false;
}
