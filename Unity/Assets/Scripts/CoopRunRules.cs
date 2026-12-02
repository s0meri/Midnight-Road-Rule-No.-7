using System;

namespace DawnPassenger
{
    public enum CoopPhase : byte
    {
        Station, Junction, TunnelApproach, Tunnel, BoothApproach, Booth, Checkpoint, CheckpointStopped, Escaped
    }

    public enum CoopNotice : byte
    {
        None, ClosedRoad, TunnelLights, TunnelLane, TunnelStopped, BoothLane, EarlyWindow, LeftBooth, WrongExit, Disconnected,
        BoothBrake, CheckpointBrake
    }

    public enum CoopAction : byte { Map, Window, Pass }

    public struct CoopRunSnapshot
    {
        public uint Revision;
        public CoopPhase Phase;
        public CoopNotice Notice;
        public float Distance, Lateral, Speed, PhaseTime, SignalTime;
        public bool PassengerPresent, HasMap, LightsOn, WindowOpen, HasPass, WindowKnocked;

        public bool BoothLamp => Phase == CoopPhase.Booth && PhaseTime >= 3f;
        public bool BoothReady => Phase == CoopPhase.Booth && PhaseTime >= 5f;
        public float BoothFirstKnock => 1.2f;
        public bool SignalLit => SignalTime >= 0f && SignalTime < 1.6f && SignalTime % .8f < .34f;
    }

    public sealed class CoopRunRules
    {
        public const float Junction = 820f;
        public const float TunnelSign = 1620f;
        public const float TunnelSignal = 1665f;
        public const float TunnelStart = 1700f;
        public const float TunnelEnd = 1870f;
        public const float BoothStop = 2800f;
        public const float CheckpointStop = 4010f;
        public const float LaneOffset = 1.72f;
        private const float MinimumRightLane = .45f;
        private const float StopTolerance = 4f;
        private const float StoppedSpeed = .45f;
        private readonly TunnelKnockCue windowCue = new TunnelKnockCue();
        private CoopRunSnapshot state;
        private float stoppedTime;
        private float laneErrorTime;
        private bool boothReleasedThrottle;
        private bool hadPassenger;
        private float noticeTime;

        public CoopRunRules() => Reset();
        public CoopRunSnapshot State => state;

        public void Reset()
        {
            state = new CoopRunSnapshot
            {
                Revision = state.Revision + 1,
                PassengerPresent = state.PassengerPresent,
                Phase = CoopPhase.Station,
                Lateral = -LaneOffset,
                LightsOn = true,
                SignalTime = -1f
            };
            windowCue.Reset();
            stoppedTime = laneErrorTime = noticeTime = 0f;
            boothReleasedThrottle = false;
        }

        public void SetPassengerConnected(bool connected)
        {
            if (state.PassengerPresent == connected) return;
            state.PassengerPresent = connected;
            if (connected)
            {
                if (hadPassenger) Reset();
                hadPassenger = true;
            }
            else
            {
                state.Speed = 0f;
                Show(CoopNotice.Disconnected);
            }
        }

        public void ToggleHeadlights()
        {
            if (state.PassengerPresent && state.Phase != CoopPhase.Escaped)
                state.LightsOn = !state.LightsOn;
        }

        public void ObserveDriver(float yaw)
        {
            if (state.PassengerPresent && state.Phase == CoopPhase.TunnelApproach &&
                windowCue.Sample(state.Distance - TunnelSign + TunnelKnockCue.SignDistance, yaw))
                state.WindowKnocked = true;
        }

        public bool PassengerAction(CoopAction action)
        {
            if (!state.PassengerPresent) return false;
            switch (action)
            {
                case CoopAction.Map when state.Phase == CoopPhase.Station && !state.HasMap:
                    state.HasMap = true;
                    return true;
                case CoopAction.Window when state.Phase == CoopPhase.Booth:
                    if (!state.BoothReady)
                    {
                        state.PhaseTime = 0f;
                        Show(CoopNotice.EarlyWindow);
                        return true;
                    }
                    state.HasPass = true;
                    state.WindowOpen = true;
                    Enter(CoopPhase.Checkpoint);
                    return true;
                case CoopAction.Pass when state.Phase == CoopPhase.CheckpointStopped && state.HasPass:
                    Enter(CoopPhase.Escaped);
                    return true;
                default:
                    return false;
            }
        }

        public void TickSolo(float seconds, bool driver, bool accelerate, bool brake, int steer)
        {
            if (driver) Tick(seconds, accelerate, brake, steer);
            else if (state.Phase == CoopPhase.Booth) Tick(seconds, false, false, 0);
        }

        public void Tick(float seconds, bool accelerate, bool brake, int steer)
        {
            if (!state.PassengerPresent || state.Phase == CoopPhase.Escaped) return;
            if (seconds <= 0f) return;
            state.PhaseTime += seconds;
            if (noticeTime > 0f && (noticeTime -= seconds) <= 0f) state.Notice = CoopNotice.None;
            if (state.Phase == CoopPhase.Station)
            {
                if (!state.HasMap || !accelerate || brake) return;
                Enter(CoopPhase.Junction);
            }
            if (state.Phase == CoopPhase.CheckpointStopped) return;
            if (state.Phase == CoopPhase.Booth)
            {
                if (!accelerate || brake) boothReleasedThrottle = true;
                if (boothReleasedThrottle && accelerate && !brake)
                    Reposition(CoopPhase.BoothApproach, BoothStop - 16f, CoopNotice.LeftBooth);
                return;
            }

            var oldDistance = state.Distance;
            var speedLimit = oldDistance >= TunnelSign - 30f && oldDistance < TunnelEnd ? 10.5f : 15.0f;
            state.Speed = Limit(state.Speed + (brake ? -8f : accelerate ? 3.8f : -1.35f) * seconds, 0f, speedLimit);
            state.Lateral = Limit(state.Lateral + Limit(steer, -1, 1) * Math.Min(state.Speed * .48f, 3f) * seconds, -2.55f, 2.55f);
            state.Distance += state.Speed * seconds;

            switch (state.Phase)
            {
                case CoopPhase.Junction when state.Distance >= Junction:
                    if (!InRightLane)
                        Reposition(CoopPhase.Junction, Junction - 34f, CoopNotice.ClosedRoad);
                    else
                        Enter(CoopPhase.TunnelApproach);
                    break;
                case CoopPhase.TunnelApproach:
                    if (state.Distance >= TunnelSignal)
                        state.SignalTime = state.SignalTime < 0f ? 0f : state.SignalTime + seconds;
                    if (state.Distance >= TunnelStart)
                    {
                        Enter(CoopPhase.Tunnel);
                        CheckTunnel(seconds);
                    }
                    break;
                case CoopPhase.Tunnel:
                    CheckTunnel(seconds);
                    break;
                case CoopPhase.BoothApproach:
                    if (StoppedAt(BoothStop) && InRightLane)
                    {
                        StopAt(CoopPhase.Booth, BoothStop);
                        boothReleasedThrottle = !accelerate || brake;
                    }
                    else if (StoppedAt(BoothStop) || PassedStop(BoothStop))
                        Reposition(CoopPhase.BoothApproach, BoothStop - 22f,
                            InRightLane ? CoopNotice.BoothBrake : CoopNotice.BoothLane);
                    break;
                case CoopPhase.Checkpoint:
                    if (state.WindowOpen && state.Distance > BoothStop + 14f) state.WindowOpen = false;
                    if (StoppedAt(CheckpointStop) && InRightLane)
                        StopAt(CoopPhase.CheckpointStopped, CheckpointStop);
                    else if (StoppedAt(CheckpointStop) || PassedStop(CheckpointStop))
                        Reposition(CoopPhase.Checkpoint, CheckpointStop - 40f,
                            InRightLane ? CoopNotice.CheckpointBrake : CoopNotice.WrongExit);
                    break;
            }
        }

        private bool InRightLane => state.Lateral >= MinimumRightLane;
        private bool StoppedAt(float stop) => Math.Abs(state.Distance - stop) <= StopTolerance && state.Speed <= StoppedSpeed;
        private bool PassedStop(float stop) => state.Distance > stop + StopTolerance;

        private void CheckTunnel(float seconds)
        {
            laneErrorTime = InRightLane ? 0f : laneErrorTime + seconds;
            stoppedTime = state.Speed > .3f ? 0f : stoppedTime + seconds;
            var failure = state.LightsOn ? CoopNotice.TunnelLights :
                laneErrorTime > .32f ? CoopNotice.TunnelLane :
                stoppedTime > .7f ? CoopNotice.TunnelStopped : CoopNotice.None;
            if (failure != CoopNotice.None)
            {
                Reposition(CoopPhase.TunnelApproach, TunnelSign + 8f, failure);
                state.SignalTime = -1f;
                state.LightsOn = true;
                laneErrorTime = stoppedTime = 0f;
            }
            else if (state.Distance >= TunnelEnd)
            {
                Enter(CoopPhase.BoothApproach);
            }
        }

        private void Reposition(CoopPhase phase, float distance, CoopNotice notice)
        {
            StopAt(phase, distance);
            state.Revision++;
            Show(notice);
        }

        private void StopAt(CoopPhase phase, float distance)
        {
            state.Distance = distance;
            state.Speed = 0f;
            Enter(phase);
        }

        private void Enter(CoopPhase phase)
        {
            state.Phase = phase;
            state.PhaseTime = 0f;
            state.Notice = CoopNotice.None;
            noticeTime = 0f;
        }

        private void Show(CoopNotice notice)
        {
            state.Notice = notice;
            noticeTime = 4.4f;
        }

        private static float Limit(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
