namespace BotStuckDiagnostics;

internal readonly record struct GazeProbe(float Distance, bool Hit, bool AllSolid, Point? Normal);
internal readonly record struct GazeSample(float Time, Point Position, Point Eye, float Pitch, float Yaw,
    Point? Target, float? TargetDeadline, Point? Goal, bool? EnemyVisible, bool? Attacking,
    bool Defusing, GazeProbe? Probe);

internal sealed class GazeHistory(nint pawn)
{
    private const int Capacity = 10;
    private const float Window = 5;
    private readonly Queue<GazeSample> _samples = new(Capacity);
    public nint Pawn { get; } = pawn;

    public void Add(GazeSample sample)
    {
        if (_samples.Count == Capacity) _samples.Dequeue();
        _samples.Enqueue(sample);
    }

    public GazeSample[] Recent(float now) =>
        _samples.Where(sample => now - sample.Time is >= 0 and <= Window).ToArray();
}
