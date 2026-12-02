using System;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace DawnPassenger
{
    [DisallowMultipleComponent]
    public sealed class CoopRunGame : MonoBehaviour
    {
        private const ushort Port = 8722;
        private const string SnapshotMessage = "DawnPassenger.FirstRun.Snapshot";
        private const string InteractionMessage = "DawnPassenger.FirstRun.Interaction";
        private const int SnapshotSize = sizeof(uint) + 4 * sizeof(float) + 3 * sizeof(byte);
        private const ulong NoPassenger = ulong.MaxValue;
        private readonly CoopRunRules rules = new CoopRunRules();
        private NetworkManager network;
        private UnityTransport transport;
        private CoopRunWorld world;
        private CoopRunSnapshot state;
        private ulong passengerId = NoPassenger;
        private float nextSnapshot;
        private float yaw, pitch;
        private bool mapOpen, readyForPlay, preparingRelay, soloMode, driver = true;
        private string inviteCode = string.Empty, hostCode = string.Empty;
        private string roomStatus = "이 Mac에서 운전석과 조수석을 연결합니다.";
        private GUISkin skin;
        private Font koreanFont;
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        private bool checkStandaloneStartup;
#endif

        private void Start()
        {
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            checkStandaloneStartup = Array.IndexOf(Environment.GetCommandLineArgs(), "-midnightStartupCheck") >= 0;
            if (checkStandaloneStartup) Application.logMessageReceived += FailStartupCheck;
#endif
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            state = rules.State;
            world = new CoopRunWorld(transform);
            world.SetSeat(true);
            koreanFont = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "AppleGothic", "Arial Unicode MS" }, 16);

            var connection = new GameObject("First Run Network");
            transport = connection.AddComponent<UnityTransport>();
            network = connection.AddComponent<NetworkManager>();
            network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                TickRate = 30,
                ProtocolVersion = 1
            };
            network.ConnectionApprovalCallback += ApproveConnection;
            network.OnClientConnectedCallback += Connected;
            network.OnClientDisconnectCallback += Disconnected;
        }

        private void StartSolo()
        {
            if (network == null || network.IsListening || network.ShutdownInProgress || preparingRelay || soloMode) return;
            soloMode = true;
            hostCode = string.Empty;
            readyForPlay = true;
            rules.Reset();
            rules.SetPassengerConnected(true);
            state = rules.State;
            SetSeat(true);
        }

        private void SetSeat(bool asDriver)
        {
            driver = asDriver;
            world.SetSeat(driver);
            ResetLocalView();
        }

        private void StartRoom(bool asDriver)
        {
            if (network == null || network.IsListening || network.ShutdownInProgress || preparingRelay || soloMode) return;
            hostCode = string.Empty;
            transport.SetConnectionData("127.0.0.1", Port);
            BeginRoom(asDriver);
        }

        private async void StartRelayRoom(bool asDriver)
        {
            if (network == null || network.IsListening || network.ShutdownInProgress || preparingRelay || soloMode) return;
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                roomStatus = "원격 방을 열려면 Unity 프로젝트에 Cloud 프로젝트를 연결해야 해요.";
                return;
            }

            var code = inviteCode.Trim().ToUpperInvariant();
            if (!asDriver && code.Length != 6)
            {
                roomStatus = "운전석이 알려준 6자리 연결 코드를 입력하세요.";
                return;
            }

            preparingRelay = true;
            hostCode = string.Empty;
            roomStatus = "원격 연결을 준비하고 있어요…";
            try
            {
                await UnityServices.InitializeAsync();
                if (this == null) return;
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (this == null) return;
                if (asDriver)
                {
                    var allocation = await RelayService.Instance.CreateAllocationAsync(1);
                    var createdCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                    if (this == null) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                    hostCode = createdCode;
                }
                else
                {
                    var allocation = await RelayService.Instance.JoinAllocationAsync(code);
                    if (this == null) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                }
                BeginRoom(asDriver);
            }
            catch (Exception error)
            {
                if (this == null) return;
                hostCode = string.Empty;
                roomStatus = asDriver ? "원격 방을 열지 못했어요. 서비스 연결을 확인해 주세요." : "코드로 연결하지 못했어요. 새 코드를 확인해 주세요.";
                Debug.LogWarning("Could not connect to Relay: " + error.Message);
            }
            finally { preparingRelay = false; }
        }

        private void BeginRoom(bool asDriver)
        {
            SetSeat(asDriver);
            ReleaseCursor();
            passengerId = NoPassenger;
            rules.SetPassengerConnected(false);
            rules.Reset();
            state = rules.State;
            readyForPlay = false;
            nextSnapshot = 0f;
            var started = driver ? network.StartHost() : network.StartClient();
            if (!started)
            {
                hostCode = string.Empty;
                roomStatus = driver ? "방을 열 수 없어요. 다른 운전석 실행을 닫고 다시 시도하세요." : "연결을 시작할 수 없어요.";
                return;
            }
            if (driver)
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(InteractionMessage, ReceiveInteraction);
                roomStatus = "조수석 연결 대기 중";
            }
            else
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(SnapshotMessage, ReceiveSnapshot);
                roomStatus = "운전석에 연결 중";
            }
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }
            response.Approved = passengerId == NoPassenger;
            if (response.Approved) passengerId = request.ClientNetworkId;
            else response.Reason = "조수석이 이미 연결돼 있습니다.";
        }

        private void Connected(ulong peer)
        {
            if (network.IsHost && peer == passengerId)
            {
                rules.SetPassengerConnected(true);
                readyForPlay = true;
                nextSnapshot = 0f;
            }
        }

        private void Disconnected(ulong peer)
        {
            if (driver && peer != passengerId) return;
            if (driver)
            {
                rules.SetPassengerConnected(false);
                passengerId = NoPassenger;
                state = rules.State;
            }
            else
            {
                roomStatus = string.IsNullOrEmpty(network.DisconnectReason) ? "운전석과 연결이 끊겼어요. 방에 다시 연결하세요." : network.DisconnectReason;
                state.PassengerPresent = false;
                state.Speed = 0f;
            }
            readyForPlay = false;
            mapOpen = false;
            ReleaseCursor();
        }

        private void LeaveRoom()
        {
            if (soloMode)
            {
                soloMode = false;
                rules.SetPassengerConnected(false);
                rules.Reset();
                state = rules.State;
                SetSeat(true);
            }
            else network.Shutdown();
            hostCode = string.Empty;
            readyForPlay = false;
            mapOpen = false;
            ReleaseCursor();
            roomStatus = "방에서 나왔어요.";
        }

        private void Update()
        {
            if (network == null) return;
            var captured = readyForPlay && ReadLook();
            if (soloMode)
            {
                if (captured) UpdateSolo();
                state = rules.State;
            }
            else if (network.IsHost)
            {
                if (captured && Input.GetKeyDown(KeyCode.R) && rules.State.Phase == CoopPhase.Escaped)
                    rules.Reset();
                if (captured && Input.GetKeyDown(KeyCode.F)) rules.ToggleHeadlights();
                rules.Tick(Time.deltaTime, captured && Input.GetKey(KeyCode.W),
                    captured && Input.GetKey(KeyCode.S), captured ? SteerInput() : 0);
                if (captured) rules.ObserveDriver(yaw);
                state = rules.State;
                if (readyForPlay && Time.unscaledTime >= nextSnapshot)
                {
                    SendSnapshot();
                    nextSnapshot = Time.unscaledTime + .05f;
                }
            }

            world.Show(state, driver, yaw, pitch, Time.deltaTime);
            if (captured && !driver && Input.GetKeyDown(KeyCode.E)) UsePassengerItem();
        }

        private void UpdateSolo()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                SetSeat(!driver);
                return;
            }
            if (Input.GetKeyDown(KeyCode.R) && rules.State.Phase == CoopPhase.Escaped)
            {
                rules.Reset();
                SetSeat(true);
                return;
            }
            if (driver && Input.GetKeyDown(KeyCode.F)) rules.ToggleHeadlights();
            rules.TickSolo(Time.deltaTime, driver, Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S), SteerInput());
            if (driver) rules.ObserveDriver(yaw);
        }

        private static int SteerInput() => (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);

        private bool ReadLook()
        {
            if (!Application.isFocused || Input.GetKeyDown(KeyCode.Escape))
            {
                ReleaseCursor();
                return false;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                // Keep the utility controls clickable while the mouse is free.
                if (Input.GetMouseButtonDown(0) && Input.mousePosition.y < Screen.height - 182f)
                    Cursor.lockState = CursorLockMode.Locked;
                return false;
            }
            if (Input.GetKeyDown(KeyCode.V)) yaw = pitch = 0f;
            else
            {
                yaw = Mathf.Clamp(yaw + Input.GetAxisRaw("Mouse X") * 3f, -85f, 85f);
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 3f, -15f, 45f);
            }
            return true;
        }

        private void ResetLocalView()
        {
            yaw = pitch = 0f;
            mapOpen = false;
        }

        private void UsePassengerItem()
        {
            if (mapOpen) { mapOpen = false; return; }
            var action = world.LookedAt(state);
            if (!action.HasValue || (!soloMode && !network.IsConnectedClient)) return;
            if (action.Value == CoopAction.Map)
            {
                mapOpen = true;
                if (state.HasMap) return;
            }
            if (soloMode)
            {
                rules.PassengerAction(action.Value);
                state = rules.State;
            }
            else SendInteraction(action.Value);
        }

        private void SendInteraction(CoopAction action)
        {
            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteValueSafe((byte)action);
            network.CustomMessagingManager.SendNamedMessage(InteractionMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        private void ReceiveInteraction(ulong sender, FastBufferReader reader)
        {
            if (sender != passengerId || !reader.TryBeginRead(1)) return;
            reader.ReadValueSafe(out byte value);
            if (value <= (byte)CoopAction.Pass) rules.PassengerAction((CoopAction)value);
        }

        private void SendSnapshot()
        {
            if (passengerId == NoPassenger || !network.ConnectedClients.ContainsKey(passengerId)) return;
            using var writer = new FastBufferWriter(SnapshotSize, Allocator.Temp);
            writer.WriteValueSafe(state.Revision);
            writer.WriteValueSafe((byte)state.Phase);
            writer.WriteValueSafe((byte)state.Notice);
            writer.WriteValueSafe(state.Distance);
            writer.WriteValueSafe(state.Lateral);
            writer.WriteValueSafe(state.Speed);
            writer.WriteValueSafe(state.PhaseTime);
            var flags = (state.PassengerPresent ? 1 : 0) | (state.HasMap ? 2 : 0) | (state.LightsOn ? 4 : 0) |
                        (state.WindowOpen ? 8 : 0) | (state.HasPass ? 16 : 0) | (state.WindowKnocked ? 32 : 0);
            writer.WriteValueSafe((byte)flags);
            network.CustomMessagingManager.SendNamedMessage(SnapshotMessage, passengerId, writer, NetworkDelivery.UnreliableSequenced);
        }

        private void ReceiveSnapshot(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId || !reader.TryBeginRead(SnapshotSize)) return;
            var previous = state;
            reader.ReadValueSafe(out state.Revision);
            reader.ReadValueSafe(out byte phase);
            reader.ReadValueSafe(out byte notice);
            reader.ReadValueSafe(out state.Distance);
            reader.ReadValueSafe(out state.Lateral);
            reader.ReadValueSafe(out state.Speed);
            reader.ReadValueSafe(out state.PhaseTime);
            state.SignalTime = -1f;
            reader.ReadValueSafe(out byte flags);
            state.Phase = (CoopPhase)phase;
            state.Notice = (CoopNotice)notice;
            state.PassengerPresent = (flags & 1) != 0;
            state.HasMap = (flags & 2) != 0;
            state.LightsOn = (flags & 4) != 0;
            state.WindowOpen = (flags & 8) != 0;
            state.HasPass = (flags & 16) != 0;
            state.WindowKnocked = (flags & 32) != 0;
            if (previous.Revision != state.Revision && state.Phase == CoopPhase.Station) ResetLocalView();
            readyForPlay = state.PassengerPresent;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseCursor();
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            if (network == null) return;
            if (skin == null)
            {
                skin = Instantiate(GUI.skin);
                if (koreanFont != null) skin.font = koreanFont;
                skin.label.wordWrap = true;
                skin.label.fontSize = 15;
                skin.button.fontSize = 15;
            }
            var previousSkin = GUI.skin;
            GUI.skin = skin;
            try { DrawRoom(); }
            finally { GUI.skin = previousSkin; }
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if (checkStandaloneStartup && Event.current.type == EventType.Repaint)
            {
                Application.logMessageReceived -= FailStartupCheck;
                checkStandaloneStartup = false;
                Debug.Log("Midnight standalone startup PASS: world and lobby rendered.");
                Application.Quit(0);
            }
#endif
        }

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        private static void FailStartupCheck(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Application.Quit(1);
        }
#endif

        private void DrawRoom()
        {
            if (!readyForPlay || Cursor.lockState != CursorLockMode.Locked)
            {
                GUILayout.BeginArea(new Rect(16, 12, Mathf.Min(Screen.width - 32, 430), network.IsListening || soloMode ? 167 : 278), GUI.skin.box);
                GUILayout.Label("심야도로 7번 규칙");
                if (!network.IsListening && !soloMode)
                {
                    GUILayout.Label(roomStatus);
                    GUI.enabled = !preparingRelay && !network.ShutdownInProgress;
                    if (GUILayout.Button("혼자 테스트")) StartSolo();
                    if (GUILayout.Button("운전석 · 로컬 방 열기")) StartRoom(true);
                    if (GUILayout.Button("조수석 · 같은 Mac에서 참가")) StartRoom(false);
                    if (GUILayout.Button("운전석 · 원격 방 열기")) StartRelayRoom(true);
                    GUILayout.BeginHorizontal();
                    inviteCode = GUILayout.TextField(inviteCode, 6, GUILayout.Width(104));
                    if (GUILayout.Button("조수석 · 코드로 참가")) StartRelayRoom(false);
                    GUILayout.EndHorizontal();
                    GUI.enabled = true;
                }
                else
                {
                    GUILayout.Label(readyForPlay ? "화면 아래쪽을 클릭해 고개를 움직이세요." :
                        state.Notice == CoopNotice.Disconnected ? NoticeText(state.Notice) : roomStatus);
                    if (!string.IsNullOrEmpty(hostCode))
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("연결 코드  " + hostCode);
                        if (GUILayout.Button("복사", GUILayout.Width(78))) GUIUtility.systemCopyBuffer = hostCode;
                        GUILayout.EndHorizontal();
                    }
                    if (GUILayout.Button(soloMode ? "메뉴로 돌아가기" : "방 나가기")) LeaveRoom();
                }
                GUILayout.EndArea();
                return;
            }

            var bottomWidth = Mathf.Min(Screen.width - 30, 460);
            GUILayout.BeginArea(new Rect(15, Screen.height - 126, bottomWidth, 112), GUI.skin.box);
            GUILayout.Label(driver ? $"운전석  ·  {state.Speed * 3.6f:0} km/h  ·  전조등 {(state.LightsOn ? "켜짐" : "꺼짐")}" : "조수석  ·  마우스로 살피고 E로 조작");
            if (soloMode) GUILayout.Label(driver ? "Tab  조수석으로 이동" : "Tab  운전석으로 복귀  ·  주행 일시 정지");
            var notice = NoticeText(state.Notice);
            GUILayout.Label(notice ?? PhaseHint());
            GUILayout.EndArea();

            if (mapOpen && !driver)
            {
                var width = Mathf.Min(Screen.width - 38, 455);
                GUILayout.BeginArea(new Rect((Screen.width - width) / 2f, 28, width, 230), GUI.skin.box);
                GUILayout.Label("서원순환도로 · 야간 통행 안내");
                GUILayout.Label("◇  삼거리 오른쪽이 폐터널\n비상등 두 번 → 오른쪽 차선\n주황 표식부터 유도등 끝까지 소등하고 전진\n부스 표시등이 켜진 뒤 두 번째 두드림에 창문 열기");
                GUILayout.Label(state.HasPass ? "통행증 △  ·  E로 지도 접기" : "영수증: 32가 0197 · 02:17   |   E로 지도 접기");
                GUILayout.EndArea();
            }
            else if (!driver && world.LookedAt(state) is CoopAction action)
            {
                GUI.Label(new Rect(Screen.width / 2f - 63, Screen.height / 2f - 20, 230, 30),
                    action == CoopAction.Map ? "•   E  지도 펼치기" : action == CoopAction.Window ? "•   E  창문 열기" : "•   E  통행증 제시");
            }
        }

        private string PhaseHint()
        {
            switch (state.Phase)
            {
                case CoopPhase.Station: return driver ? state.HasMap ? "W로 출발하세요. WASD 운전 · 마우스 시야" : soloMode ? "Tab으로 옮겨 지도를 펼친 뒤 출발하세요." : "이번에도 두 분이네요. 조수석이 지도를 펼칠 때까지 기다리세요." : "오른쪽 아래 글러브박스에서 지도를 꺼내세요.";
                case CoopPhase.Junction: return driver ? "갈림길 표지를 확인하고 조수석과 방향을 맞추세요." : "지도의 기호와 운전자가 읽는 표지를 대조하세요.";
                case CoopPhase.TunnelApproach: return driver && state.SignalLit ? "[ 비상등 점멸 ]" : "조수석과 터널 통행 규칙을 확인하세요.";
                case CoopPhase.Tunnel: return "바닥 유도등 끝까지 차선과 속도를 유지하세요.";
                case CoopPhase.BoothApproach: return driver ? "전조등을 다시 켜고, 흰 표시 부스 앞에서 S로 제동하세요." : "흰 표시 부스 앞 정차를 기다리세요.";
                case CoopPhase.Booth:
                    if (state.BoothReady) return "[ 두 번째 두드림 ]";
                    if (state.BoothLamp) return "부스의 흰 표시등이 켜졌어요.";
                    if (state.PhaseTime >= state.BoothFirstKnock) return "[ 두드림 ]";
                    return "부스에서 기다리세요.";
                case CoopPhase.Checkpoint: return driver ? "통행증에 맞는 출구 차로의 정차선 앞에서 S로 제동하세요." : "통행증 △  ·  운전자에게 기호를 알려주세요.";
                case CoopPhase.CheckpointStopped: return driver ? "조수석이 통행증을 제시합니다." : "오른쪽 창구를 바라보고 통행증을 제시하세요.";
                case CoopPhase.Escaped: return driver || soloMode ? "탈출  ·  출구 기록: 32가 0197  ·  R 다시 시작" : "탈출  ·  출구 기록: 32가 0197";
                default: return string.Empty;
            }
        }

        private static string NoticeText(CoopNotice notice)
        {
            switch (notice)
            {
                case CoopNotice.ClosedRoad: return "통제된 길이에요. 열린 길을 다시 확인하세요.";
                case CoopNotice.TunnelLights: return "소등 구간에서 전조등이 켜졌어요. 터널 앞에서 다시 시도하세요.";
                case CoopNotice.TunnelLane: return "지정 차선에서 벗어났어요. 터널 앞에서 다시 시도하세요.";
                case CoopNotice.TunnelStopped: return "터널에서 차량이 멈췄어요. 입구에서 다시 시도하세요.";
                case CoopNotice.BoothLane: return "흰 표식이 있는 부스 쪽에 정차하세요.";
                case CoopNotice.BoothBrake: return "부스 정차선을 지나쳤어요. S로 제동해 다시 시도하세요.";
                case CoopNotice.EarlyWindow: return "너무 일찍 창문을 열었어요. 두 번째 두드림을 기다리세요.";
                case CoopNotice.LeftBooth: return "정차선을 벗어났어요. 다시 정차하세요.";
                case CoopNotice.WrongExit: return "통행증과 다른 차로예요. 분기점에서 다시 선택하세요.";
                case CoopNotice.CheckpointBrake: return "검문소 정차선을 지나쳤어요. S로 제동해 다시 시도하세요.";
                case CoopNotice.Disconnected: return "조수석 연결이 끊겼어요. 다시 연결하면 주유소에서 시작합니다.";
                default: return null;
            }
        }

        private void OnDestroy()
        {
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if (checkStandaloneStartup) Application.logMessageReceived -= FailStartupCheck;
#endif
            ReleaseCursor();
            if (network != null)
            {
                network.ConnectionApprovalCallback -= ApproveConnection;
                network.OnClientConnectedCallback -= Connected;
                network.OnClientDisconnectCallback -= Disconnected;
                if (network.IsListening) network.Shutdown();
                Destroy(network.gameObject);
            }
            world?.Dispose();
            if (skin != null) Destroy(skin);
            if (koreanFont != null) Destroy(koreanFont);
        }
    }
}
