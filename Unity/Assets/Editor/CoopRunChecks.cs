using System;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace DawnPassenger
{
    public static class CoopRunChecks
    {
#if UNITY_EDITOR
        [MenuItem("Tools/Midnight Road Rule No. 7/Verify First Co-op Run")]
#else
        public static void Main() => Verify();
#endif
        public static void Verify()
        {
            var run = new CoopRunRules();
            run.Tick(0.05f, true, false, 0);
            Expect(run.State.Distance == 0, "A driver alone cannot leave the station.");
            run.SetPassengerConnected(true);
            run.Tick(0.05f, true, false, 0);
            Expect(run.State.Distance == 0, "Both seats still need the passenger to take the map.");
            Expect(!run.PassengerAction(CoopAction.Window), "The booth window cannot be used at the station.");
            Expect(run.PassengerAction(CoopAction.Map), "The passenger can take the map at the station.");

            DriveUntil(run, s => s.Notice == CoopNotice.ClosedRoad);
            Expect(run.State.Phase == CoopPhase.Junction, "Leaving the station without steering must not take the open fork.");
            DriveUntil(run, s => s.Phase == CoopPhase.TunnelApproach, 1);
            DriveUntil(run, s => s.Notice == CoopNotice.TunnelLights);
            Expect(run.State.Phase == CoopPhase.TunnelApproach && run.State.HasMap,
                "A missed lights-off rule rewinds to the tunnel approach and keeps the map.");
            run.ToggleHeadlights();
            DriveUntil(run, s => s.Phase == CoopPhase.BoothApproach);
            DriveUntil(run, s => s.Notice != CoopNotice.None || s.Phase == CoopPhase.Booth);
            Expect(run.State.Phase == CoopPhase.BoothApproach, "Full throttle must overshoot, not satisfy the booth stop.");
            BrakeToStop(run, CoopRunRules.BoothStop, CoopPhase.Booth, 0);
            Expect(run.State.Speed == 0, "The car stops at the booth.");
            Expect(run.PassengerAction(CoopAction.Window) && !run.State.HasPass && run.State.Notice == CoopNotice.EarlyWindow,
                "Opening early resets the booth without issuing a pass.");
            for (var i = 0; i < 120; i++) run.Tick(0.05f, false, false, 0);
            Expect(run.PassengerAction(CoopAction.Window) && run.State.HasPass,
                "The second knock allows the passenger to issue a pass.");

            DriveUntil(run, s => s.Notice == CoopNotice.WrongExit, -1);
            Expect(run.State.HasPass && run.State.Phase == CoopPhase.Checkpoint,
                "A wrong exit retains the pass and allows another approach.");
            Expect(!run.PassengerAction(CoopAction.Pass), "The pass cannot be presented away from the matching window.");
            BrakeToStop(run, CoopRunRules.CheckpointStop, CoopPhase.CheckpointStopped, 1);
            Expect(run.PassengerAction(CoopAction.Pass) && run.State.Phase == CoopPhase.Escaped,
                "The matching lane and passenger presentation finish the round.");

            run.Reset();
            run.PassengerAction(CoopAction.Map);
            run.Tick(0.05f, true, false, 0);
            run.SetPassengerConnected(false);
            var position = run.State.Distance;
            run.Tick(0.05f, true, false, 1);
            Expect(run.State.Distance == position && run.State.Speed == 0, "A lost passenger stops the drive immediately.");
            run.SetPassengerConnected(true);
            Expect(run.State.Distance == 0 && !run.State.HasMap && !run.State.HasPass,
                "A replacement passenger begins a fresh round without the previous person's items.");
            VerifySolo();
#if UNITY_EDITOR
            Debug.Log("First co-op run checks passed.");
#else
            Console.WriteLine("First co-op run checks passed.");
#endif
        }

        private static void VerifySolo()
        {
            var run = new CoopRunRules();
            run.SetPassengerConnected(true);
            run.PassengerAction(CoopAction.Map);
            run.TickSolo(.05f, true, true, false, 0);
            var driving = run.State;
            Expect(driving.Distance > 0 && driving.Speed > 0, "A solo driver can start after taking the map.");
            run.TickSolo(.25f, false, true, true, -1);
            Expect(run.State.Distance == driving.Distance && run.State.Speed == driving.Speed &&
                run.State.Lateral == driving.Lateral && run.State.PhaseTime == driving.PhaseTime,
                "Switching to passenger freezes moving car and driving timers, even with keys held.");
            run.TickSolo(.05f, true, true, false, 0);
            Expect(run.State.Distance > driving.Distance, "Switching back resumes the drive.");

            DriveUntil(run, s => s.Phase == CoopPhase.TunnelApproach, 1);
            run.ToggleHeadlights();
            DriveUntil(run, s => s.Phase == CoopPhase.BoothApproach);
            BrakeToStop(run, CoopRunRules.BoothStop, CoopPhase.Booth, 0);
            for (var i = 0; i < 120; i++) run.TickSolo(.05f, false, true, false, 1);
            Expect(run.State.BoothReady && run.State.Speed == 0 && run.State.Distance == CoopRunRules.BoothStop,
                "A solo passenger can wait for the booth without moving the car.");
            Expect(run.PassengerAction(CoopAction.Window), "A solo passenger can take the pass.");
            BrakeToStop(run, CoopRunRules.CheckpointStop, CoopPhase.CheckpointStopped, 0);
            Expect(run.PassengerAction(CoopAction.Pass) && run.State.Phase == CoopPhase.Escaped,
                "One player can complete all stations of the run.");
        }

        private static void DriveUntil(CoopRunRules run, Func<CoopRunSnapshot, bool> condition, int steer = 0)
        {
            for (var i = 0; i < 9000 && !condition(run.State); i++) run.Tick(0.05f, true, false, steer);
            Expect(condition(run.State), $"Expected next state; got {run.State.Phase}, {run.State.Notice}, {run.State.Distance:0} m.");
        }

        private static void BrakeToStop(CoopRunRules run, float stop, CoopPhase phase, int steer)
        {
            var braking = false;
            for (var i = 0; i < 9000 && run.State.Phase != phase; i++)
            {
                var state = run.State;
                braking |= state.Distance + state.Speed * state.Speed / 16f >= stop;
                run.Tick(.05f, !braking, braking, steer);
            }
            Expect(run.State.Phase == phase && run.State.Speed == 0, $"Braking should stop the car at {phase}.");
        }

        private static void Expect(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }
    }
}
