# 🌫️ 졸업캡스톤 — Behind Your Words *(2026)*

> **안개 섬 심리 호러 + AI 대화 사회추리 게임** · 코드네임 **GAIA**
> 플레이어는 AI NPC와 직접 대화하며, 섬에 숨은 *괴물*이 누구인지 추리하고 탈출한다.

<p>
  <img src="https://img.shields.io/badge/Engine-Unity%202022.3.42f1-black?logo=unity" alt="Unity"/>
  <img src="https://img.shields.io/badge/Language-C%23-239120?logo=csharp" alt="C#"/>
  <img src="https://img.shields.io/badge/AI-Gemini%20Flash%20API-4285F4?logo=google" alt="Gemini"/>
  <img src="https://img.shields.io/badge/Render-URP-blue" alt="URP"/>
  <img src="https://img.shields.io/badge/Status-In%20Development-yellow" alt="Status"/>
  <img src="https://img.shields.io/badge/Year-2026-success" alt="Year"/>
  <img src="https://img.shields.io/badge/License-Academic%20(Capstone)-lightgrey" alt="License"/>
</p>

> 🎓 **캡스톤 디자인 졸업작품** · 팀 **세 얼간이 (10조)** · 지도교수 이항찬
> *이 저장소는 캡스톤 발표 및 외부 공유를 목적으로 공개(Public)되어 있습니다.*

---

## 📑 목차 (Table of Contents)

1. [프로젝트 소개](#-프로젝트-소개)
2. [프로젝트 의의 & 배경](#-프로젝트-의의--배경)
3. [프로젝트 목표](#-프로젝트-목표)
4. [스크린샷](#-스크린샷)
5. [게임플레이 개요](#-게임플레이-개요)
6. [핵심 시스템](#-핵심-시스템)
7. [구현 스택 (Tech Stack)](#-구현-스택-tech-stack)
8. [아키텍처 / 구조](#-아키텍처--구조)
9. [프로젝트 구조 (폴더)](#-프로젝트-구조-폴더)
10. [한계점 (Limitations)](#-한계점-limitations)
11. [향후 과제](#-향후-과제)
12. [참여 인원](#-참여-인원)
13. [실행 / 빌드 메모](#-실행--빌드-메모)

---

## 🎮 프로젝트 소개

**GAIA: Behind Your Words**는 의문의 초대장을 받고 외딴 섬에 도착한 인물이 되어, 섬에 모인 사람들 중 *인간으로 위장한 괴물(모방체)* 을 가려내는 **심리 호러 사회추리 게임**입니다.

기존 호러 게임이 시각·청각적 점프 스케어에 의존하는 것과 달리, GAIA는 **대규모 언어모델(Gemini) 기반의 자유 대화**를 통해 플레이어가 NPC를 직접 *심문*하고, 말의 위화감·트라우마·일관성에서 단서를 찾아 괴물을 추리하는 **지능형 공포 경험**을 지향합니다.

> *"진짜 파티는 이제부터입니다. 괴물은 초대받은 여러분들 중에 있습니다.
> 서로를 의심하고, 무대 위 단두대에서 처형해 나가십시오.
> 괴물을 찾으면, 해안가의 모터보트를 고치고 탈출하십시오.
> 괴물과 함께 배를 탈 수는 없겠지요?"*

낮에는 인물들과 대화하며 추리하고, 밤에는 한 명씩 죽어 나갑니다. 제한된 날(턴) 안에 괴물을 가려내지 못하면 — 누구도 섬을 살아 나갈 수 없습니다.

## 💡 프로젝트 의의 & 배경

- **새로운 공포 전달 방식** — 텍스트 기반 AI 추리를 통해, 단순한 분위기 공포를 넘어 *플레이어가 직접 사고하고 상호작용하는* 지능적 공포를 구현합니다.
- **매번 달라지는 전개** — Gemini가 플레이어의 입력·선택·대화 맥락을 분석해 NPC의 반응과 단서를 동적으로 변화시켜, 플레이마다 예측 불가능한 전개를 만듭니다.
- **짧고 강렬한 몰입** — 장시간 플레이보다 짧은 시간 안의 최대 몰입을 추구하는 콘텐츠 소비 경향에 맞춰, 짧은 플레이타임에 강한 긴장감을 압축했습니다. (캡스톤 설명회에서 더 많은 관객이 직접 체험할 수 있도록 한 설계 의도이기도 합니다.)
- **생성형 AI의 게임 적용 실험** — 대화(Gemini LLM), 2D 아트(Stable Diffusion), 3D 모델(Meshy)에 이르기까지 **생성형 AI를 게임 제작 파이프라인 전반에 통합**한 실험적 프로젝트입니다.

## 🎯 프로젝트 목표

1. **AI 기반 텍스트 추리 시스템 완성** — 플레이어가 NPC와 자유롭게 대화하며 괴물을 식별할 수 있도록 한다.
2. **몰입형 공포 연출** — 직관적인 인터페이스와 공포 분위기를 강화하는 사운드·비주얼을 제작한다.
3. **체계적인 탐색 흐름** — 섬의 여러 지역(저택·병원·부두 등)을 설계하여 *탐색 → 추리 → 추격 → 탈출* 의 흐름을 제공한다.
4. **두 개발 축의 통합** — 팀의 3D 탐험 게임과 AI 2D 대화 시스템을 하나의 완성된 게임으로 병합한다.

## 📸 스크린샷

| 인게임 플레이 (HUD) | 밤의 저택 (SCENE1 허브) |
|:---:|:---:|
| ![Gameplay HUD](docs/screenshots/01_gameplay_hud.png) | ![Mansion Night](docs/screenshots/02_mansion_night.png) |
| *인물 초상화 타이머 · 체력바 · 아이템 슬롯 · 미니맵* | *플레이어가 도착하는 저택 허브* |

| 저택 전경 | 병원 지역 |
|:---:|:---:|
| ![Mansion Wide](docs/screenshots/03_mansion_wide.png) | ![Hospital Region](docs/screenshots/04_hospital_region.png) |
| *안개 낀 섬의 저택* | *탐색 가능한 병원 지역* |

## 🕹️ 게임플레이 개요

```
[StartScene]  타이틀 + 인트로 영상
     ▼
[SCENE1] 저택 허브 — 주최자 '에이바'와 도착 즉시 대화
     ▼  (K: 장소 이동 / 인물 선택)
[SCENE2] 선택한 인물의 장소 — 자동 대화 + 3D 탐방(반경 한정)
     │   · F: 같은 날 재대화(짧은 AI 재인사로 이어감)
     │   · K: 다른 장소 이동  ·  N: 밤(괴물 지목)
     ▼
[밤]  에이바 앞 리스폰 → 괴물 후보 지목(처형) → 다음 날
     ▼  (마지막 날 판정 → 엔딩)
[SCENE3] 괴물에게 쫓기는 추격 클라이맥스
```

**핵심 컨트롤**: `WASD` 이동 · 마우스 시야 · `F` 말 걸기 · `U` 대화 끝/탐방 · `K` 장소 이동 · `N` 밤 지목 · `J` 일지 · `I` 소지품

## ⚙️ 핵심 시스템

### 🗣️ AI 자유 대화 (낮)
- **13계층 프롬프트** 구조로 Gemini Flash API를 호출하여 NPC가 페르소나·기억·트라우마에 맞춰 자유롭게 응답.
- **인물별 3계층 기억**(최근 원문 / 요약 / 노트 + 만남 일차)으로 재방문·다음 날에도 대화 맥락이 이어짐.
- **턴 예산**: 하루에 쓸 수 있는 대화 턴이 전역으로 공유(`DayBudget`). 누구와 얘기하든 차감되며 소진 시 자동으로 밤이 됨.

### 🧩 정답(인간) vs 모방(괴물)
- 생존자 중 단 1명만 *진짜 인간*, 나머지는 *모방체*. 특정 일차에 생존자 중 가중 랜덤으로 정답이 확정.
- 대화에서 드러나는 **위화감·트라우마·일관성**을 단서로 밤에 괴물을 지목·처형.

### 🌍 3D 탐험 & 게임 루프
- 1인칭 이동, 지역 이동(저택/병원/부두/터레인), NavMesh 기반 몬스터 추격 AI.
- 인게임 UI(미니맵 · 아이템 툴팁 · 체력바 · 튜토리얼), 낮/밤 사이클, 밤 투표(지목), 최종 탈출.
- 아이템 수집(F)과 `GameSession` 인벤토리 연동(진행 중).

## 🛠️ 구현 스택 (Tech Stack)

| 구분 | 기술 / 도구 |
|---|---|
| **게임 엔진** | Unity **2022.3.42f1** (URP, 3D) |
| **언어** | C# |
| **AI 대화** | Google **Gemini Flash API** + 자체 **13계층 프롬프트** 빌더 |
| **AI 에셋 생성** | **Meshy** (3D 모델) · **Stable Diffusion** (2D 배경/캐릭터 아트) · `rembg` (배경 제거) |
| **AI 영상** | 인트로/타이틀 영상 (생성형) |
| **내비게이션 AI** | Unity **NavMesh** (몬스터 추격) |
| **입력** | Unity Input System(신) + 레거시 Input(구) — *Active Input Handling = Both* |
| **직렬화** | **Newtonsoft.Json** (대화 컨텍스트/프로토콜 JSON) |
| **데이터** | ScriptableObject 기반 CharacterProfile · GameConfig · Protocol · DialogueScript |
| **버전 관리** | Git / GitHub |
| **협업** | Discord |

## 🏗️ 아키텍처 / 구조

GAIA는 **두 개의 개발 축**을 하나로 병합한 구조입니다. 각 축은 자기 도메인만 책임지고(**높은 응집도**), 서로의 내부를 직접 참조하지 않으며(**낮은 결합도**), 오직 **`GameBridge`** 라는 단일 접점으로만 통신합니다.

```
   ┌─────────── 본체: Unity 2022.3 (3D 프로젝트) ───────────┐
   │  🟦 3D 월드·게임 루프 (주인)                            │
   │   PlayerMovement · GameStateManager · DayNightManager   │
   │   · RegionManager · ItemManager · NightVoteUI           │
   │   · FinalEscapeUI · MonsterAI(NavMesh) · NPCInteraction │
   │                          │                              │
   │                  ┌── GameBridge (유일한 접점) ──┐        │
   │                  │ 3D→ StartDialogue(npcId)      │        │
   │                  │ 2D→ EndDialogue() / 읽기:day·  │        │
   │                  │     phase·생존·아이템(bool)    │        │
   │                  └───────────────────────────────┘        │
   │                          │                              │
   │  🟥 2D AI 대화 모듈 (Assets/LEECHANHEE/) (주인)         │
   │   GeminiClient · PromptBuilder(13계층)                  │
   │   · VisualNovel.DialogueManager · VN UI(스탠딩/배경/일지)│
   │   · ConversationMemory · GameSession · CharacterProfile │
   └─────────────────────────────────────────────────────────┘
```

| 계획서 블록 | 현재 구현 | 담당 |
|---|---|---|
| 인게임 환경: 3D 캐릭터·월드 | PlayerMovement · RegionManager · 3D 에셋 | 🟦 3D |
| 인게임 환경: NavMesh AI | MonsterAI · NavMesh | 🟦 3D |
| 게임 루프(낮밤/단계/밤투표/탈출) | GameStateManager · DayNightManager · NightVoteUI · FinalEscapeUI | 🟦 3D |
| **AI 대화: Gemini + 13계층 프롬프트** | GeminiClient · PromptBuilder · VisualNovel.DialogueManager | 🟥 2D |
| 인게임 UI: 대화창 | VN UI(스탠딩/배경/상황 CG/대사창/일지) | 🟥 2D |
| 생성형 2D 아트(SD) / 3D 모델(Meshy) | 배경·스탠딩 / NPC·오브젝트 3D 모델 | 🟥/🟦 |
| 내부 데이터(JSON 변수) | CharacterProfile · GameConfig · Protocol · DialogueScript | 🟥 2D |

> 클래스명 충돌(`DialogueManager`·`ItemManager`)은 2D 모듈을 `namespace VisualNovel`로 분리해 회피.

## 📂 프로젝트 구조 (폴더)

```
졸업과제_캡스톤_결과물/   (Unity 2022.3 본체)
├─ Assets/
│  ├─ Scenes/          StartScene · SCENE1 · SCENE2 · SCENE3   (🟦 3D)
│  ├─ Scripts/         Player/ · Monster/ · World/ · UI/ · Dialog/  (🟦 3D)
│  ├─ LEECHANHEE/      🟥 2D AI 대화 모듈 (이찬희)
│  │   ├─ Scripts/VisualNovel/   (namespace VisualNovel)
│  │   └─ VisualNovelData/       (CharacterProfile·GameConfig·이미지)
│  ├─ Asset/ NPC/ Objects/ Models/ Meshy/   (3D 에셋 — 생성형 포함)
│  ├─ UI parts/ UI prefabs/ Textures/ Font/ (UI·아트)
│  ├─ Audio/ Video/ AI Video/               (사운드·영상)
│  └─ Dialog/ Data/                         (대화·데이터)
├─ Packages/   (+ Input System, + Newtonsoft.Json)
└─ ProjectSettings/
```

## ⚠️ 한계점 (Limitations)

- **에셋 용량이 매우 큼 (약 22GB+)** — 생성형 3D 모델(Meshy) 라이브러리(≈19GB)와 영상·오디오로 인해, 전체 프로젝트를 그대로 공개 저장소에 올리기 어렵습니다. 본 저장소는 **소스·씬·설정·소형 에셋 위주**로 구성하고, 대용량 원본 에셋은 별도 배포(외부 스토리지/릴리스)를 검토합니다.
- **외부 API 의존** — AI 대화가 Gemini Flash API에 의존하므로 **네트워크/응답 지연/사용량 비용**의 영향을 받으며, 오프라인 대체 경로가 없습니다. 실행에는 `gemini.key`(API 키)가 필요합니다. *(보안상 키는 저장소에서 제외되며, 노출 시 회수·재발급이 필요합니다.)*
- **두 시스템 통합이 진행 중** — 3D/2D 병합의 단일 접점(`GameBridge`)·대화 전용 씬 연결 등 일부 통합 작업이 남아 있습니다.
- **미완 기능** — 아이템 드랍/수집·인벤토리 백업, 4일차 판정·엔딩 화면, SCENE3 추격 컷신, 2D 패널 표시 시 3D 완전 차단 연출 등이 진행/예정 상태입니다.
- **알려진 버그** — 플레이어 모델의 자식 오브젝트(`char1`·`Armature`)에 `Player` 태그가 중복으로 붙어 있어, `FindGameObjectWithTag("Player")`가 자식을 집을 수 있습니다(거리계산·추격 로직 영향 가능). 현재는 우회 처리, 근본 해결은 태그 정리 예정.
- **입력 시스템 이원화** — 2D(신 Input)와 3D(구 Input)가 공존하여 `Active Input Handling = Both` 설정에 의존합니다.
- **짧은 플레이타임** — 설계 의도에 따른 선택이지만, 그만큼 콘텐츠 분량과 추리 깊이에 제약이 있습니다.

## 🚧 향후 과제

1. 아이템 드랍/수집/인벤토리 백업 (3D ↔ `GameSession` 연동)
2. 4일차 판정 + 엔딩 화면 + SCENE3 추격 컷신
3. 2D 패널 표시 시 3D 완전 차단(불투명 연출)
4. F 재대화 시 끊긴 대화 맥락 정밀 이어가기
5. 플레이어 자식 `Player` 태그 정리

## 👥 참여 인원

> 팀 **세 얼간이 (10조)** · 지도교수 **이항찬**

| 이름 | 역할 (담당 파트) |
|---|---|
| **송승원** (팀장) | 프로젝트 매니지먼트 · 배경 구현 · 기본 조작 설계 |
| **김민석** | 에셋 구현 · 추격신(SCENE3) 구현 |
| **이찬희** | LLM 대화 시스템 설계 · 씬별 핵심 동작 검증 · 디버깅 · 테스트 플레이 |

### 💬 팀원 코멘트 *(중간 보고)*

> **송승원 (팀장)**
> 팀을 이끌며 일정과 역할 분담을 조율하고, 섬의 배경 환경과 플레이어의 기본 조작 체계를 설계했다. 서로 다른 두 축(3D 탐험 / AI 대화)을 하나의 게임으로 합치는 과정에서, 충돌을 줄이기 위한 구조 합의와 의사소통에 가장 많은 공을 들였다. 남은 기간에는 후반부 콘텐츠 완성도와 빌드 안정화에 집중할 계획이다.

> **김민석**
> 게임에 필요한 3D 에셋을 수집·가공·배치하고, 클라이맥스인 SCENE3 추격 시퀀스를 구현했다. 생성형 도구(Meshy 등)로 만든 모델을 실제 플레이 환경에 자연스럽게 녹여 넣는 작업의 비중이 컸다. 앞으로는 추격 연출의 긴장감과 성능 최적화를 함께 잡는 것이 목표다.

> **이찬희**
> Gemini 기반 NPC 자유 대화 시스템(13계층 프롬프트 · 인물별 3계층 기억)을 설계·구현하고, 이를 팀의 3D 본체에 `GameBridge`로 병합했다. 더불어 각 씬의 핵심 동작을 점검하고 버그를 잡으며, 테스트 플레이로 전체 흐름을 검증하는 역할을 맡았다. 남은 작업은 아이템·엔딩 연동과 대화 맥락 이어가기 정밀화다.

> 💬 *위 코멘트는 중간 보고 형식의 초안입니다. 각 팀원이 자신의 문장으로 자유롭게 수정·교체해 주세요.*

## 🧪 실행 / 빌드 메모

- **테스트 실행**: `StartScene`을 **열고** Play (Unity는 현재 열린 씬을 실행 — Build Settings 0번이 아님).
- **Active Input Handling = Both** 설정 필수 (2D=신 Input, 3D=구 Input 공존).
- **Gemini API 키**: 프로젝트 루트의 `gemini.key` 파일 필요 *(저장소 미포함 — 직접 발급해 배치)*.
- 씬 세팅 재적용: 메뉴 `Tools/Visual Novel/...` (Play 중에는 불가).

---

<p align="center">
  <i>졸업캡스톤 — Behind Your Words (2026) · 코드네임 GAIA · 팀 세 얼간이(10조)</i><br/>
  <sub>Unity 2022.3.42f1 · Gemini Flash API · 생성형 AI 통합 호러 추리 게임</sub>
</p>
