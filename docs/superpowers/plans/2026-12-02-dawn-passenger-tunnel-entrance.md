# Unity 폐터널 입구 구현 계획

> **For agentic workers:** Use superpowers:executing-plans for inline execution. Steps use checkbox syntax.

**Goal** 운전석에서 오른쪽 표지를 보고, 정면 복귀 뒤 두드림을 들으며 약 20~30초에 터널에 들어간다.

**Architecture** 별도 Unity 씬에 기존 `TunnelPractice`와 `TunnelEntrance`를 함께 둔다. 기존 이동 컴포넌트가 차량과 카메라를 만들고, 새 컴포넌트가 시야 조작과 장면 효과를 맡는다.

**Tech Stack** Unity 6000.3.29f1, C#, Built-in Render Pipeline, Legacy Input, Unity AudioSource.

**Spec** [폐터널 입구 설계](../specs/2026-12-02-dawn-passenger-tunnel-entrance-design.md)

## 공통 기준

- Unity 로컬 운전석에 한정한다. 브라우저판과 Unity 주행 연습판은 기존 방식으로 실행한다.
- 마우스 시야는 차량 이동 및 전조등과 독립적이다. 두드림은 오른쪽 창 위치에서 재시작당 한 번 재생한다.

## 확인할 입력

- 정면으로만 주행하거나 너무 일찍 오른쪽을 보면 두드림이 재생되지 않는다.
- 표지 구간에서 오른쪽을 본 뒤 정면을 향해도, 표지 구간을 지나기 전에는 두드림이 재생되지 않는다.
- 리셋하면 진행, 소리, 카메라, 전조등을 초기화한다. 포커스를 잃으면 마우스 캡처를 해제한다.
- 소등 후 차선과 유도등이 보이는지, 좌우 고개 돌림이 전조등에 영향을 주지 않는지 실제 Play 모드에서 확인한다.

## 1. 두드림 조건

- [x] `Unity/Assets/Editor/TunnelEntranceChecks.cs`에서 `TunnelKnockCue.Sample(float distance, float yawDegrees)`의 위치 조건, 정면 복귀, 1회 재생과 `Reset()` 후 재생을 비교한다. Editor의 `Tools → Midnight Road Rule No. 7 → Verify Tunnel Knock`에서 실행한다.
- [x] `Unity/Assets/Scripts/TunnelKnockCue.cs`에서 우측 25° 이상으로 표지 구간을 볼 때 이벤트를 준비하고, 구간을 지난 뒤 좌우 12° 이내로 복귀하면 한 번 발생시킨다.

## 2. 운전석 장면 연결

- [x] `TunnelSceneSetup.cs`에 별도 `Open Tunnel Entrance` 메뉴를 추가한다. `TunnelPractice.cs`에서 새 컴포넌트가 있는 씬에 한해 초반 주행 길이와 시야 처리를 연결한다.
- [x] `TunnelEntrance.cs`에 운전석 창틀, 계기판, 밤길의 표지·가드레일·유도등, 공간 음향 두드림, 마우스 입력과 리셋을 연결한다.
- [x] `npm test`로 브라우저판을 확인한다. Unity 제공 C# 컴파일러로 런타임과 Editor 스크립트를 따로 컴파일하고, Mono로 두드림 검사를 실행한다.
- [ ] Unity 라이선스를 활성화한 뒤 Editor Play에서 마우스 시야, 표지 가독성, 두드림 방향, 소등과 재시작을 확인한다.
