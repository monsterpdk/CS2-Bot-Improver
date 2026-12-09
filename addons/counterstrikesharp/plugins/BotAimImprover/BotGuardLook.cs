using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Extensions.Logging;

namespace BotAimImprover;

public partial class BotAimImprover
{
    private bool _guardLookEnabled = true;
    private bool _guardLookFailed;
    private long _guardLookRequests;

    private void UpdateGuardLook(CCSPlayerPawn pawn, CCSBot bot, Awareness state, AimLocation pos,
        float now, bool objectiveOrSmoke, ref int traceBudget)
    {
        if (!_guardLookEnabled || _guardLookFailed) return;
        var watch = state.GuardLook;
        try
        {
            float deadline = bot.LookAtSpotTimestamp + bot.LookAtSpotDuration;
            var goal = Loc(bot.GoalPosition);
            if (objectiveOrSmoke || bot.IsEnemyVisible || bot.IsAttacking || bot.IsStuck ||
                bot.EyeAnglesUnderPathFinderControl || now - bot.LastSawEnemyTimestamp < 2f ||
                state.SteerUntil > now || state.Heard is {} cue && cue.ExpiresAt >= now ||
                pawn.AbsVelocity.Length2D() > 12f || MathF.Abs(pawn.AbsVelocity.Z) > 12f ||
                now - state.LastProgress < 1f || !float.IsFinite(deadline) || now - deadline < 0.5f ||
                !goal.Finite || goal == default || AwarenessPolicy.Distance(pos, goal) > 64f ||
                MathF.Abs(pos.Z - goal.Z) > 32f)
            {
                watch.Reset();
                return;
            }
            if (now < watch.NextProbe || traceBudget <= 0) return;
            watch.NextProbe = now + 0.4f;
            var eyeOffset = pawn.ViewOffset;
            var eye = new AimLocation(pos.X + eyeOffset.X, pos.Y + eyeOffset.Y, pos.Z + eyeOffset.Z);
            float yaw = pawn.EyeAngles.Y;
            float pitch = pawn.EyeAngles.X;
            if (!eye.Finite || !float.IsFinite(yaw) || !float.IsFinite(pitch))
            {
                watch.Reset();
                return;
            }
            traceBudget--;
            var wall = Trace.TraceEndShape(Vec(eye), Vec(GuardLookPolicy.Along(eye, yaw, pitch, 72f)),
                options: AwarenessWorldTrace);
            if (!GuardLookPolicy.CloseVerticalWall(wall.Fraction, wall.Normal.Z, wall.IsAllSolid))
            {
                watch.Reset();
                return;
            }
            if (!watch.ObserveWall(now, yaw)) return;

            var formerTarget = Loc(bot.LookAtSpot);
            foreach (float candidate in GuardLookPolicy.Directions(eye, formerTarget, yaw))
            {
                if (traceBudget < 2) return;
                var target = GuardLookPolicy.Along(eye, candidate, 0, 192f);
                traceBudget--;
                if (Obstructed(eye, target)) continue;

                // Avoid selecting an open direction that only looks over a nearby ledge.
                var ahead = GuardLookPolicy.Along(pos, candidate, 0, 80f);
                traceBudget--;
                var floor = Trace.TraceEndShape(Vec(ahead with { Z = ahead.Z + 24f }),
                    Vec(ahead with { Z = ahead.Z - 48f }), options: AwarenessWorldTrace);
                if (floor.IsAllSolid || !float.IsFinite(floor.Fraction) || floor.Fraction is <= 0 or >= 1 ||
                    !float.IsFinite(floor.Normal.Z) || floor.Normal.Z < 0.7f) continue;

                // Use the same short native look request as hearing. Do not write view angles or inputs.
                SetPoint(bot.LookAtSpot, target);
                bot.LookAtSpotTimestamp = now;
                bot.LookAtSpotDuration = 0.65f;
                bot.LookAtSpotAttack = false;
                bot.LookAtSpotClearIfClose = true;
                bot.LookAtSpotAngleTolerance = 15f;
                watch.Reset();
                watch.NextProbe = now + 3f;
                _guardLookRequests++;
                return;
            }
            watch.NextProbe = now + 1f;
        }
        catch (Exception ex)
        {
            _guardLookFailed = true;
            Logger.LogWarning(ex, "[GuardLook] Wall-facing correction stopped after a probe error");
        }
    }
}
