# Unity 첫 2인 완주판 구현 계획

> **For agentic workers:** Use `superpowers:executing-plans` for inline execution. Steps track verification as well as implementation.

**Goal** 두 좌석이 같은 차량으로 주유소부터 검문소까지 달리고, 각자의 필수 행동으로 탈출한다.

**Architecture** `CoopRunRules`가 호스트의 주행과 회차 판정을 맡는다. `CoopRunGame`이 좌석 입력과 NGO 연결을 처리한다. `CoopRunWorld`는 공유 도로와 차량을 그리고 로컬 카메라를 각 좌석에 둔다. 기존 터널 데모는 비교용으로 열 수 있다.

**Tech Stack** Unity 6000.3.29f1, C#, Netcode for GameObjects 2.7.0과 Unity Transport. 로컬 접속을 먼저 검증하고 원격 Relay를 연결한다.

**Spec** [Unity 첫 2인 완주판 설계](../specs/2026-12-02-dawn-passenger-first-coop-run-design.md)

## 기본 기준

- 호스트가 운전석, 게스트가 조수석을 맡고 두 좌석이 있어야 출발한다. 역할별 입력, 차량과 회차 공유 상태, 로컬 카메라 시점을 각각 구분한다.
- 첫 맵은 연속 주행 5~7분을 목표로 한다. 폐터널 소등과 부스·검문소의 실수는 구간 안에서 복구할 수 있다.
- 세션과 역할을 바꿀 때 화면에 남은 지도, 창문, 통행증 및 미처리 입력을 정리한다. 연결이 끊기면 주행을 멈춘다.

## 1. 주행과 회차 판정

- [x] 순수 C#으로 첫 완주, 지도 누락, 터널 실패와 재시도, 조기 개창, 검문소 오답, 연결 종료를 테스트한다.
- [x] `CoopRunRules`에 `Tick(seconds, accelerate, brake, steer)`, `ToggleHeadlights`, `PassengerAction`, `SetPassengerConnected`, `State`를 연결한다. Unity Menu와 Mono에서 회차 테스트를 실행할 수 있게 한다.

## 2. Unity 두 좌석과 연속 도로

- [x] `Tools → Midnight Road Rule No. 7 → Open First Co-op Run`으로 별도 씬을 연다. 운전석 WASD·마우스, 조수석 마우스·E를 연결하고 NGO로 호스트 상태를 공유한다.
- [x] 주유소·삼거리·폐터널·간이 부스·검문소를 같은 도로에 배치한다. 운전석 점멸, 조수석 지도와 통행증을 구분한다. 틀린 방향과 차로에서는 다시 고를 수 있도록 복귀점을 둔다.
- [x] 운전석·조수석·소등 터널 화면을 Unity에서 렌더링해 차선과 실내 물건의 배치를 점검했다. 오른쪽 창의 두드림은 한 판에 한 번 재생된다.
- [x] Unity Editor Play 두 실행에서 출발, 차량·전조등 동기화, 조수석의 메시지 입력, 탈출과 연결 종료를 확인했다. Intel·Apple Silicon을 포함하는 macOS 테스트 앱을 빌드했다.

## 3. 두 MacBook 접속

- [x] Relay 연결 코드로 방을 열고 참가하는 경로를 구현하고 Unity에서 컴파일했다.
- [ ] Unity Cloud 프로젝트를 연결한 상태로 빌드하고 서로 다른 네트워크의 두 MacBook에서 접속·완주를 시험한다.
- [ ] 두 사람의 체감 주행 시간, 첫 막힘, 공포 장면 소리와 표지의 가독성을 기록하고 조정한다.
