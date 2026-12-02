using System;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace DawnPassenger
{
    // Host and Join use separate project copies. Solo runs in one process.
    [InitializeOnLoad]
    public static class CoopRunNetworkChecks
    {
        private const string SessionKey = "DawnPassenger.CoopRunNetworkChecks.Role";
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        private static CoopRunGame game;
        private static bool started, moved, sawLightsOff, sawEscape;
        private static double deadline, nextAction, nextDrive, exitWait;
        private static string result;
        private static bool resultPassed;

        static CoopRunNetworkChecks()
        {
            if (SessionState.GetInt(SessionKey, 0) != 0) EditorApplication.update += Poll;
        }

        public static void Host() => Enter(1);
        public static void Join() => Enter(2);
        public static void Solo() => Enter(3);

        private static void Enter(int role)
        {
            CoopSceneSetup.OpenRun();
            SessionState.SetInt(SessionKey, role);
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            EditorApplication.isPlaying = true;
        }

        private static void Poll()
        {
            if (result != null)
            {
                var net = game == null ? null : Field<NetworkManager>("network");
                if (net != null && (net.IsListening || net.ShutdownInProgress)) return;
                Exit();
                return;
            }
            if (deadline == 0d) deadline = EditorApplication.timeSinceStartup + 60d;
            if (EditorApplication.timeSinceStartup >= deadline) { Finish(false, "timeout"); return; }
            if (!EditorApplication.isPlaying) return;
            if (game == null) game = UnityEngine.Object.FindFirstObjectByType<CoopRunGame>();
            if (game == null || Field<object>("network") == null) return;
            var role = SessionState.GetInt(SessionKey, 0);
            if (role == 3) { CheckSolo(); return; }
            var host = role == 1;
            if (!started)
            {
                Invoke("StartRoom", host);
                started = true;
            }

            var state = Field<CoopRunSnapshot>("state");
            if (host) Drive(state);
            else Ride(state);
        }

        private static void CheckSolo()
        {
            try
            {
                Invoke("StartSolo");
                var net = Field<NetworkManager>("network");
                var rules = Field<CoopRunRules>("rules");
                var view = UnityEngine.Object.FindFirstObjectByType<Camera>();
                Expect(Field<bool>("soloMode") && !net.IsListening && view.transform.localPosition.x < 0f,
                    "Solo opens in the driver seat without starting a network session.");
                UseSoloPassengerItem(25f, 5f);
                Expect(rules.State.HasMap && Field<bool>("mapOpen"), "The solo passenger can aim at and open the map.");
                Invoke("SetSeat", true);
                Expect(!Field<bool>("mapOpen") && view.transform.localPosition.x < 0f, "Returning to the driver seat closes the map.");

                DriveSoloTo(rules, CoopPhase.Booth);
                for (var i = 0; i < 102; i++) rules.Tick(.05f, false, false, 0);
                UseSoloPassengerItem(9f, 63f);
                Expect(rules.State.HasPass, "The solo passenger can open the window after the second knock.");
                Invoke("SetSeat", true);
                DriveSoloTo(rules, CoopPhase.CheckpointStopped);
                UseSoloPassengerItem(9f, 63f);
                Expect(rules.State.Phase == CoopPhase.Escaped && !net.IsListening, "Solo can escape by presenting the pass locally.");

                Invoke("LeaveRoom");
                Expect(!Field<bool>("soloMode") && !rules.State.HasMap && !net.IsListening, "Leaving solo clears its state.");
                Finish(true, "one Unity instance took the map, opened the window, and presented the pass without a network session");
            }
            catch (Exception error) { Finish(false, error.ToString()); }
        }

        private static void UseSoloPassengerItem(float pitch, float yaw)
        {
            Invoke("SetSeat", false);
            Invoke("Update"); // Let the scene present the latest authoritative state.
            var view = UnityEngine.Object.FindFirstObjectByType<Camera>();
            Expect(view != null && view.transform.localPosition.x > 0f, "Switching seats moves the real camera.");
            view.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            Invoke("UsePassengerItem");
        }

        private static void DriveSoloTo(CoopRunRules rules, CoopPhase target)
        {
            for (var i = 0; i < 9000 && rules.State.Phase != target; i++)
            {
                var current = rules.State;
                if (current.Phase == CoopPhase.TunnelApproach && current.Distance >= CoopRunRules.TunnelSignal + 10f && current.LightsOn)
                    rules.ToggleHeadlights();
                var brake = ShouldBrake(current);
                rules.Tick(.05f, !brake, brake, current.Phase == CoopPhase.Junction ? 1 : 0);
            }
            Expect(rules.State.Phase == target, $"Solo could not reach {target}.");
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Drive(CoopRunSnapshot observed)
        {
            var rules = Field<CoopRunRules>("rules");
            if (observed.Phase == CoopPhase.Escaped && !sawEscape)
            {
                sawEscape = true;
                exitWait = EditorApplication.timeSinceStartup + 5d;
            }
            if (sawEscape && (!rules.State.PassengerPresent || EditorApplication.timeSinceStartup >= exitWait))
            {
                Finish(!rules.State.PassengerPresent && rules.State.Speed == 0f, "host reached escape and stopped after the passenger disconnected");
                return;
            }
            if (!rules.State.PassengerPresent || !rules.State.HasMap) return;
            // Accelerate simulation between stops while letting connections and real-time messages run normally.
            if (rules.State.Phase == CoopPhase.Booth || EditorApplication.timeSinceStartup < nextDrive) return;
            nextDrive = EditorApplication.timeSinceStartup + .025d;
            for (var i = 0; i < 15; i++)
            {
                var current = rules.State;
                if (current.Phase == CoopPhase.TunnelApproach && current.Distance >= CoopRunRules.TunnelSignal + 10f && current.LightsOn)
                    rules.ToggleHeadlights();
                if (current.Phase == CoopPhase.BoothApproach && !current.LightsOn) rules.ToggleHeadlights();
                if (current.Phase == CoopPhase.Booth) break;
                var brake = ShouldBrake(current);
                rules.Tick(.05f, !brake, brake, current.Phase == CoopPhase.Junction ? 1 : 0);
            }
        }

        private static bool ShouldBrake(CoopRunSnapshot state)
        {
            var stop = state.Phase == CoopPhase.BoothApproach ? CoopRunRules.BoothStop :
                state.Phase == CoopPhase.Checkpoint ? CoopRunRules.CheckpointStop : float.PositiveInfinity;
            return state.Distance + state.Speed * state.Speed / 16f >= stop - .3f;
        }

        private static void Ride(CoopRunSnapshot state)
        {
            if (!state.PassengerPresent) return;
            moved |= state.Distance > 15f && state.Speed > 0f;
            sawLightsOff |= !state.LightsOn && state.Phase == CoopPhase.Tunnel;
            if (state.Phase == CoopPhase.Escaped)
            {
                var view = UnityEngine.Object.FindFirstObjectByType<Camera>();
                Finish(moved && sawLightsOff && state.HasPass && view != null && view.transform.localPosition.x > .3f,
                    $"guest escape; movement={moved}, lights-off={sawLightsOff}, pass={state.HasPass}, seat={view?.transform.localPosition.x}");
                return;
            }
            if (EditorApplication.timeSinceStartup < nextAction) return;
            if (state.Phase == CoopPhase.Station && !state.HasMap) Invoke("SendInteraction", CoopAction.Map);
            if (state.BoothReady) Invoke("SendInteraction", CoopAction.Window);
            if (state.Phase == CoopPhase.CheckpointStopped && state.HasPass) Invoke("SendInteraction", CoopAction.Pass);
            nextAction = EditorApplication.timeSinceStartup + .2d;
        }

        private static T Field<T>(string name) => (T)typeof(CoopRunGame).GetField(name, PrivateInstance).GetValue(game);

        private static void Invoke(string name, params object[] args) => typeof(CoopRunGame).GetMethod(name, PrivateInstance).Invoke(game, args);

        private static void Finish(bool passed, string text)
        {
            result = text;
            resultPassed = passed;
            var net = game == null ? null : Field<NetworkManager>("network");
            if (net != null && net.IsListening) Invoke("LeaveRoom");
            else Exit();
        }

        private static void Exit()
        {
            SessionState.EraseInt(SessionKey);
            EditorApplication.update -= Poll;
            Debug.Log($"Dawn co-op network check {(resultPassed ? "PASS" : "FAIL")}: {result}");
            EditorApplication.Exit(resultPassed ? 0 : 1);
        }
    }
}
