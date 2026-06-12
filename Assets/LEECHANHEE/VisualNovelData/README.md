# Behind Your Words — 대화 시스템 (Visual Novel Dialogue)

AI(Gemini)가 캐릭터로 빙의해 자유 응답을 생성하고, 비주얼 노벨 패널로 보여주는 시스템.
13계층 프롬프트 구조를 유니티에서 편집 가능한 데이터로 옮겨 놓았다.

## 폴더
- `Assets/Scripts/VisualNovel/` — 런타임 코드
  - `GeminiClient` — Google AI Studio(Gemini) generateContent 호출, 구조화 JSON 응답
  - `VisualNovelUI` — 코드로 패널 전체를 런타임 생성(초상화/이름/대사창/신뢰도바/입력칸/선택지3)
  - `TypewriterEffect` — 한 글자씩 타이핑
  - `DialogueManager` — 대화 흐름, 신뢰도, 기록, 프롬프트 조립 호출
  - `VisualNovelBootstrap` — 컴포넌트 하나로 전부 묶는 진입점
  - `Data/` — 데이터 계층
    - `ProtocolLayerSet` — 13계층(전역 규칙) 스택. 우선순위 + on/off 토글
    - `CharacterProfile` — 캐릭터 구조화 데이터(커스텀 에디터로 편집)
    - `DialogueContext` — 런타임 상태(day/phase/repair/trust/티어)
    - `PromptBuilder` — 레이어 + 프로필 + 상태 + 장면지시 → 시스템 프롬프트 조립
  - `Editor/` — 에디터 도구
- `Assets/VisualNovelData/Protocol/` — 13계층 원본 텍스트(00~12)

## 처음 1회 셋업 (유니티에서)
1. **Tools ▸ Visual Novel ▸ 1. Build Protocol Layer Set** → `ProtocolLayerSet.asset` 생성(13계층 자동 연결).
2. **Tools ▸ Visual Novel ▸ 2. Generate Character Profiles** → `Characters/`에 6명 프로필 에셋.
3. **Tools ▸ Visual Novel ▸ 3. Generate Intro Scripts** → `Scripts/`에 6명 인트로 스크립트 에셋.
4. **Tools ▸ Visual Novel ▸ Create Dialogue System** → 씬에 `VisualNovelDialogueSystem` 생성.
5. 그 오브젝트의 `VisualNovelBootstrap`에서:
   - **API Key** 입력(aistudio.google.com/apikey)
   - **Protocol Layers** = ProtocolLayerSet.asset
   - **Profile** = 원하는 캐릭터(예: C01_SOFIA.asset)
   - **Script** = 같은 캐릭터 인트로(예: C01_SOFIA_Intro.asset) ← 선택(없으면 바로 AI 인사)
6. ▶ Play → **Tab** 키로 패널 열기. (Esc 닫기, 타이핑 중 클릭 = 스킵)

## 대화 흐름 (인트로후 AI 모델)
- 스크립트의 **고정 Line 노드**를 순서대로 보여줌 → `계속 ▸`(또는 고정 선택지) 클릭으로 진행.
- 인트로가 끝나면 **AI 자유대화**로 전환(캐릭터가 자연스럽게 이어 말함). 이후 입력/선택지 → Gemini.
- 노드 편집: `Scripts/`의 에셋에서 Line 추가·수정, kind를 AI로 바꾸면 그 지점에서 자유대화 시작.
- (확장: 노드의 `requireTrustMin/Max`로 신뢰 마일스톤 핀 — 트라우마 고백 등 — 나중에 꽂기 가능.)

## 프로필 편집
`Characters/`의 에셋 클릭 → 인스펙터에 ①정체성 ②성격 ③장소/단서 ④트라우마 ⑤감정 ⑥더미풀
⑦말투예시 섹션으로 정리됨. 자유롭게 수정하면 그대로 AI 프롬프트에 반영.

## 신뢰도 티어 (layer 05)
0~30 적대 / 31~70 중립 / 71~84 의존 / 85~100 고백. 트라우마는 신뢰 50에서 미세 영향,
85에서 고백 가능(`CharacterProfile.trauma`의 unlock/confession Tier로 조절).

## 아직 안 한 것 (다음 단계)
- **LocalResponseFilter** — 턴 예산/추방/더미풀/반복 필터(토큰 0, layer 11)
- 신뢰 마일스톤 핀 노드 (트라우마 고백·4일차 추격 고정 연출)

## 완료
- 비주얼 노벨 UI / Gemini 연동 / 타이핑 / 신뢰도
- 13계층 프롬프트(텍스트 블록) + 구조화 프로필 + 커스텀 에디터 + PromptBuilder
- 대화 노드 시스템(인트로 Line → AI 자유대화) + 6명 인트로 대사
- MCP 브릿지/서버 (`mcp_server/`, `.mcp.json`)
- '3초 지연/응시' 연출 전부 제거
