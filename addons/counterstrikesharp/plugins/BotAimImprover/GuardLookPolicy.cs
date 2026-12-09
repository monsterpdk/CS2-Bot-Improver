namespace BotAimImprover;

internal sealed class GuardLookTracker
{
    public float NextProbe { get; set; }
    private float _wallSince = float.NaN;
    private float _lastWall;
    private float _wallYaw;

    public void Reset() => _wallSince = float.NaN;

    public bool ObserveWall(float now, float yaw)
    {
        if (!float.IsFinite(_wallSince) || now < _lastWall || now - _lastWall > 0.9f ||
            GuardLookPolicy.AngularDistance(yaw, _wallYaw) > 20f)
        {
            _wallSince = now;
            _wallYaw = yaw;
        }
        _lastWall = now;
        return now - _wallSince >= 1.2f;
    }
}

internal static class GuardLookPolicy
{
    private static readonly float[] Offsets = [0, -30, 30, -60, 60, -90, 90];
    public static float AngularDistance(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 360f));

    public static bool CloseVerticalWall(float fraction, float normalZ, bool allSolid) =>
        !allSolid && float.IsFinite(fraction) && fraction is > 0 and <= 0.5f &&
        float.IsFinite(normalZ) && MathF.Abs(normalZ) < 0.3f;

    public static AimLocation Along(AimLocation start, float yaw, float pitch, float distance)
    {
        const float radians = MathF.PI / 180f;
        float horizontal = distance * MathF.Cos(pitch * radians);
        return new(start.X + horizontal * MathF.Cos(yaw * radians),
            start.Y + horizontal * MathF.Sin(yaw * radians), start.Z - distance * MathF.Sin(pitch * radians));
    }

    public static IEnumerable<float> Directions(AimLocation eye, AimLocation formerTarget, float yaw)
    {
        float away = yaw + 180f;
        float preferred = away;
        if (formerTarget.Finite && formerTarget != default && AwarenessPolicy.Distance(eye, formerTarget) >= 48f)
        {
            float bearing = MathF.Atan2(formerTarget.Y - eye.Y, formerTarget.X - eye.X) * (180f / MathF.PI);
            if (AngularDistance(bearing, yaw) >= 60f) preferred = bearing;
        }
        foreach (float offset in Offsets)
        {
            float candidate = preferred + offset;
            if (AngularDistance(candidate, yaw) >= 60f) yield return candidate;
        }
        if (Offsets.All(offset => AngularDistance(preferred + offset, away) > 10f))
            yield return away;
    }
}
