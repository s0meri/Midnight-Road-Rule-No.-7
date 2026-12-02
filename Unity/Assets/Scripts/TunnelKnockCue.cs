namespace DawnPassenger
{
    public sealed class TunnelKnockCue
    {
        internal const float SignDistance = 55f;
        private const float SignZoneStart = SignDistance - 11f;
        private const float SignZoneEnd = SignDistance + 3f;
        private bool lookedRight;
        private bool played;

        public bool Sample(float distance, float yawDegrees)
        {
            if (played) return false;
            if (distance >= SignZoneStart && distance < SignZoneEnd && yawDegrees >= 25f)
                lookedRight = true;

            if (!lookedRight || distance < SignZoneEnd || yawDegrees < -12f || yawDegrees > 12f)
                return false;

            played = true;
            return true;
        }

        public void Reset()
        {
            lookedRight = false;
            played = false;
        }
    }
}
