# 심야도로 7번 규칙

**Midnight Road: Rule No. 7**

폐터널에서 운전자는 비상등을 세고, 조수석은 지도에서 차선을 찾습니다. 둘이 전조등을 끄고 연결로를 통과하는 2인 협동 공포 주행입니다.

## Mac에서 다운로드하고 원격 참가하기

**현재 GitHub에 다운로드할 macOS 앱은 아직 없습니다.** 원격 테스트용 빌드는 Unity Cloud 프로젝트를 연결한 뒤 macOS 배포용 서명과 Apple 공증을 검증해 [GitHub Releases](https://github.com/s0meri/Midnight-Road-Rule-No.-7/releases)에 올릴 예정입니다. 저장소의 `Code → Download ZIP`과 Releases의 `Source code (zip)`에는 소스 코드가 들어 있습니다. [GitHub 다운로드 안내](https://docs.github.com/en/repositories/working-with-files/using-files/downloading-files-from-github)

### 테스트 빌드가 올라오면

1. 두 사람 모두 [Releases](https://github.com/s0meri/Midnight-Road-Rule-No.-7/releases)의 같은 버전에서 **Assets → `MidnightRoad-macOS-universal.zip`**을 받습니다.
2. Finder의 다운로드 폴더에서 ZIP을 더블클릭해 풀고 `MidnightRoad.app`을 실행합니다. 다운로드 폴더에서 그대로 열어도 됩니다. 플레이어에게 Unity Hub, Unity Editor, Node.js, 관리자 권한은 필요하지 않습니다.
3. 호스트는 **운전석 · 원격 방 열기**를 누르고 표시된 코드를 같이 플레이할 사람에게만 보냅니다. 상대는 코드 입력칸에 붙여넣고 **조수석 · 코드로 참가**를 누릅니다. 서로 다른 인터넷에서도 플레이하는 방식입니다. 게임 안에서는 Unity Relay에 익명으로 접속하며, 음성은 평소 쓰는 통화 앱을 사용합니다.

### macOS 보안

현재 로컬 개발 빌드는 임시 서명(ad hoc) 상태입니다. 이 빌드를 다운로드해 받은 Mac에서는 Gatekeeper가 실행을 차단할 수 있습니다. 배포 전에는 **Developer ID Application으로 서명하고 Apple 공증을 완료한 뒤**, 별도 Mac에서 GitHub에서 내려받은 ZIP으로 실행을 확인합니다. 실행 차단이나 신뢰할 수 없는 개발자 경고가 뜨면 앱을 열지 말고 배포자에게 확인하세요. Gatekeeper를 끄거나 경고를 우회할 필요는 없습니다. [Apple의 앱 실행 안내](https://support.apple.com/en-us/102445) · [Apple의 macOS 앱 공증 안내](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution)

### MacBook 부하 확인

- 현재 테스트 앱은 약 307MB이며 **macOS 12 이상**, Apple Silicon과 Metal을 지원하는 Intel Mac용 실행 파일을 포함합니다. ZIP과 압축을 푼 앱을 함께 두면 추가 저장 공간이 필요합니다. 기종에 따라 실행 중 부하와 성능은 달라질 수 있습니다. [Unity 6.3 시스템 요구 사항](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements)
- 첫 테스트는 작은 창으로 시작하세요. 다운로드 폴더에 앱을 풀어 둔 경우, 아래 명령으로 1280×720 창을 지정할 수 있습니다. 이미 실행 중이면 `⌘Q`로 종료한 뒤 실행하세요. [Unity 플레이어 실행 옵션](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/command-line-arguments/player)

  ```sh
  open "$HOME/Downloads/MidnightRoad.app" --args -screen-fullscreen 0 -screen-width 1280 -screen-height 720
  ```

- 테스트 중에는 활성 상태 보기의 CPU·메모리·에너지 탭을 확인하세요. 시스템 전체가 버벅거리거나 발열이 커지거나 메모리 압력이 지속적으로 노란색·빨간색이면 `⌘Q`로 종료하세요. 현재 앱은 다른 창으로 전환해도 네트워크 연결을 유지하기 위해 계속 실행됩니다.
- Apple M4·16GB Mac에서 현재 개발 빌드의 1280×720 시작 메뉴를 짧게 측정했습니다. CPU는 코어 한 개 기준 약 30~33%, 프로세스 상주 메모리는 약 357~363MiB였습니다. 플레이 중 GPU, 발열, 배터리 사용량은 이 수치에 포함되지 않습니다.
- 배포 전 상대 MacBook에서 작은 창으로 원격 한 판을 끝까지 돌려보고, 지속적인 프레임 저하·발열·배터리 소모가 있는지 확인합니다. 현재 빌드의 목표 프레임은 60fps이며, 상대 MacBook에서의 부하는 아직 검증되지 않았습니다.

## 브라우저 프로토타입 · 같은 Wi-Fi

호스트 Mac에서 이 저장소의 최상위 폴더를 열고 Node.js로 서버를 실행합니다. 처음 실행할 때 `npm ci`로 실시간 연결용 패키지를 설치합니다.

```sh
npm ci
node prototype/server.mjs
```

1. 호스트는 브라우저에서 `http://localhost:8741`을 열고 운전석을 선택합니다.
2. 상대는 같은 Wi-Fi에서 터미널에 표시된 주소를 열고 조수석을 선택합니다. macOS가 로컬 네트워크 접근을 물으면 허용합니다.
3. 운전석에서 **출발**을 누릅니다. `WASD`로 주행하고 `F`로 전조등을 조작합니다. `C`는 정속 주행을 켜고 끕니다.
4. 운전자가 점멸 횟수를 전달하면 조수석은 지도에서 해당 경로를 확정하고 차선을 알려줍니다. 주황 표식 전에 소등하고 유도등 끝까지 정차 없이 같은 차선을 유지하세요.

한 Mac에서 연결만 확인하려면 주소를 서로 다른 브라우저 창에 직접 입력해 두 좌석을 선택하세요. 두 사람이 함께하는 경우 평소 쓰는 통화 수단이나 옆자리 대화로 정보를 전달하면 됩니다. 서버를 끄려면 실행한 터미널에서 `Ctrl+C`를 누릅니다.

## 브라우저 프로토타입 · 서로 다른 장소에서 접속

호스트 Mac에 `cloudflared`가 설치되어 있으면 아래 명령으로 임시 HTTPS 방을 엽니다.

```sh
node prototype/share.mjs
```

두 사람 모두 **두 사람이 열기** 뒤에 출력된 주소 전체를 브라우저에서 여세요. 운전석과 조수석을 하나씩 선택한 후 출발합니다. 링크 전체를 받은 사람이 방에 들어올 수 있으므로 플레이할 상대에게만 공유하세요. 호스트에서 `Ctrl+C`를 누르면 방이 닫힙니다.

```sh
npm test
```

## Unity에서 폐터널 입구 플레이

Unity Hub에서 Unity Personal을 사용한다면 첫 실행 시 계정에 로그인해 라이선스를 활성화합니다. 개발 Editor는 **Unity 6.3 LTS 6000.3.29f1**의 Apple Silicon 버전입니다.

1. Hub의 **Projects → Add → Add project from disk**에서 [Unity 프로젝트 폴더](Unity)를 선택합니다.
2. Editor에서 **Tools → Midnight Road Rule No. 7 → Open Tunnel Entrance**를 선택해 씬을 엽니다.
3. 상단의 **Play**를 누른 뒤 **Game** 화면을 한 번 클릭합니다. `WASD`로 운전하고 마우스나 트랙패드로 고개를 돌립니다. `V` 정면 복귀, `F` 전조등, `R` 재시작, `Esc` 마우스 잠금 해제입니다.
4. 오른쪽 길가의 표지판을 보고, 표지를 지난 뒤 정면을 바라봅니다. 두드림을 들으면 오른쪽 창을 한 번 더 확인해 보세요. 터널 입구에서 전조등을 끈 뒤에는 바닥의 유도등을 따라갑니다.

이 장면은 약 20~30초 분량의 로컬 운전석 테스트입니다. **Tools → Midnight Road Rule No. 7 → Verify Tunnel Knock**으로 두드림의 발동 조건을 확인할 수 있습니다. 기존 주행 연습판은 **Open Tunnel Prototype**에서 열 수 있습니다.

역할별 정보, 호스트 권한, 회차 구성과 다음 Unity 작업은 [개발 설계](docs/tunnel-prototype.md)에 정리했습니다.

## Unity 첫 2인 완주판

Editor에서 **Tools → Midnight Road Rule No. 7 → Open First Co-op Run**으로 새 씬을 엽니다. macOS 테스트 빌드는 `Builds/FirstCoopRun/MidnightRoad.app`에 둡니다.

혼자 시험할 때는 앱을 한 번 열어 **혼자 테스트**를 선택하고 게임 화면 아래쪽을 클릭합니다. `Tab`으로 조수석에 옮겨 오른쪽 아래 종이 지도를 보고 `E`로 펼친 뒤, `Tab`으로 운전석에 돌아와 출발합니다. 조수석으로 옮겨 있는 동안 주행은 멈추고, 부스에 정차했다면 두드림 순서가 진행됩니다. 부스 창문과 검문소 통행증도 조수석에서 `E`로 조작합니다.

같은 Mac에서 두 역할을 서로 다른 창으로 시험하려면 앱을 두 개 실행하거나 앱과 Unity Editor Play를 함께 실행합니다.

```sh
open -n ./Builds/FirstCoopRun/MidnightRoad.app
open -n ./Builds/FirstCoopRun/MidnightRoad.app
```

1. 한 화면은 **운전석 · 로컬 방 열기**, 다른 화면은 **조수석 · 같은 Mac에서 참가**를 고릅니다. 연결 후 각 화면의 가운데나 아래쪽을 클릭해 시야를 움직입니다. `Esc`로 마우스를 풀고 다른 창을 선택할 수 있습니다.
2. 조수석은 대시보드의 종이 지도를 보고 `E`로 펼칩니다. 운전석은 `WASD`로 운전하며 마우스로 둘러보고, `F`로 전조등을 바꿉니다. 양쪽 모두 `V`가 정면 복귀입니다.
3. 삼거리, 폐터널, 간이 부스, 검문소 순서로 진행합니다. 부스와 검문소에는 운전자가 `S`로 정차하고, 조수석이 창 쪽을 바라보며 `E`로 창문을 열거나 통행증을 제시합니다.

원격용 앱을 만드는 개발자는 Unity Cloud 프로젝트를 연결한 상태로 macOS 앱을 다시 빌드합니다. 다운로드 및 원격 참가 절차는 [Mac에서 다운로드하고 원격 참가하기](#mac에서-다운로드하고-원격-참가하기)를 참고하세요. [Unity Relay 설정](https://docs.unity.com/en-us/mps-sdk/tutorials/relay-and-ngo)
