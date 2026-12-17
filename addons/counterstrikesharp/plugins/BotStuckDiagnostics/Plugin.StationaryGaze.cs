using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotStuckDiagnostics;

public sealed partial class Plugin
{
    private const float GazeProbeLength = 72;
    private const float StationarySpeed = 12;
    private static readonly TraceOptions GazeWorldTrace = new() { InteractsWith = Masks.SolidBrushOnly };
    private readonly Dictionary<int, GazeHistory> _gazeBySlot = new();
    private bool _gazeEnabled;
    private bool _gazeTraceFailed;

    private void SampleStationaryGaze()
    {
        if (!_gazeEnabled || !_active || !_live || _failed) return;

        try
        {
            var now = Server.CurrentTime;
            foreach (var player in Fairplay.Runtime.LivePlayers.Get())
            {
                if (!Eligible(player)) continue;
                var pawn = player.PlayerPawn.Value!;
                var velocity = Pos(pawn.AbsVelocity);
                if (!velocity.Finite || (pawn.Flags & 1) == 0 ||
                    MathF.Abs(velocity.Z) > StationarySpeed || velocity.HorizontalDistance(default) > StationarySpeed)
                    continue;

                var position = Pos(pawn.AbsOrigin!);
                var offset = pawn.ViewOffset;
                var eye = new Point(position.X + offset.X, position.Y + offset.Y, position.Z + offset.Z);
                var pitch = pawn.EyeAngles.X;
                var yaw = pawn.EyeAngles.Y;
                if (!position.Finite || !eye.Finite || !float.IsFinite(pitch) || !float.IsFinite(yaw)) continue;

                var bot = pawn.Bot;
                Point? target = bot is null ? null : FinitePoint(Pos(bot.LookAtSpot));
                Point? goal = bot is null ? null : FinitePoint(Pos(bot.GoalPosition));
                float? deadline = bot is null ? null : bot.LookAtSpotTimestamp + bot.LookAtSpotDuration;
                if (deadline is float value && !float.IsFinite(value)) deadline = null;
                var sample = new GazeSample(now, position, eye, pitch, yaw, target, deadline, goal,
                    bot?.IsEnemyVisible, bot?.IsAttacking, pawn.IsDefusing, ProbeGaze(eye, pitch, yaw));
                if (!_gazeBySlot.TryGetValue(player.Slot, out var history) || history.Pawn != pawn.Handle)
                    _gazeBySlot[player.Slot] = history = new GazeHistory(pawn.Handle);
                history.Add(sample);
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private static Point? FinitePoint(Point point) => point.Finite ? point : null;

    private GazeProbe? ProbeGaze(Point eye, float pitch, float yaw)
    {
        if (_gazeTraceFailed) return null;
        var pitchRadians = pitch * (MathF.PI / 180);
        var yawRadians = yaw * (MathF.PI / 180);
        var horizontal = GazeProbeLength * MathF.Cos(pitchRadians);
        var start = new Vector(eye.X, eye.Y, eye.Z);
        var end = new Vector(eye.X + horizontal * MathF.Cos(yawRadians),
            eye.Y + horizontal * MathF.Sin(yawRadians), eye.Z - GazeProbeLength * MathF.Sin(pitchRadians));
        try
        {
            var result = Trace.TraceEndShape(start, end, options: GazeWorldTrace);
            if (!float.IsFinite(result.Fraction) || result.Fraction is < 0 or > 1) return null;
            return new GazeProbe(GazeProbeLength * result.Fraction, result.Fraction < 1,
                result.IsAllSolid, FinitePoint(Pos(result.Normal)));
        }
        catch (Exception ex)
        {
            _gazeTraceFailed = true;
            _log?.Error(ex);
            return null;
        }
    }
}
