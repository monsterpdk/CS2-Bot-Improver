namespace BotState;

internal readonly record struct RecoveryPoint(float X,float Y,float Z)
{
    public bool Finite=>float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(Z);
    public float HorizontalDistance(RecoveryPoint other)=>MathF.Sqrt((X-other.X)*(X-other.X)+(Y-other.Y)*(Y-other.Y));
}
internal readonly record struct RecoveryHit(float Fraction,bool StartSolid,float NormalZ,bool ActorOrDoor)
{
    public bool Clear=>float.IsFinite(Fraction)&&!StartSolid&&Fraction>=0.99f&&Fraction<=1;
}
internal readonly record struct CrouchJumpPlan(RecoveryPoint Target,float DirX,float DirY,float Rise);
internal readonly record struct RecoveryWalk(CrouchJumpPlan First, CrouchJumpPlan? Second);

internal static class CrouchJumpPolicy
{
    internal const float StandingHeight=72,CrouchingHeight=54,MaxRise=54;
    internal const int MaxAttempts=3;

    internal static bool ShouldRecover(RecoveryPoint position, RecoveryPoint goal, float stationaryFor,
        bool stuck, bool followingPath)
    {
        if (!position.Finite || !goal.Finite) return false;
        float distance = position.HorizontalDistance(goal);
        return distance <= 2048 && (stuck
            ? stationaryFor >= 3 && distance >= MinimumGoalDistance(position, goal)
            : followingPath && stationaryFor >= 4 && distance >= 32);
    }

    internal static bool HasLeftBlockage(RecoveryPoint anchor, RecoveryPoint goal, RecoveryPoint position,
        RecoveryPoint currentGoal)
    {
        float distance = anchor.HorizontalDistance(goal);
        float progress = distance > 0
            ? ((position.X - anchor.X) * (goal.X - anchor.X) + (position.Y - anchor.Y) * (goal.Y - anchor.Y)) / distance
            : 0;
        return progress >= 48 || MathF.Abs(position.Z - anchor.Z) > 32 ||
            (anchor.HorizontalDistance(position) > 160 && goal.HorizontalDistance(currentGoal) > 96);
    }

    // Raised close goals can be the top of the obstacle blocking the bot.
    internal static float MinimumGoalDistance(RecoveryPoint origin,RecoveryPoint goal)
        =>goal.Z-origin.Z>8?8:32;
    internal static float LeaseSeconds(CrouchJumpPlan plan)=>plan.Rise==0?1.8f:0.9f;
    internal static float ForwardProgress(RecoveryPoint start,RecoveryPoint position,CrouchJumpPlan plan)
        =>(position.X-start.X)*plan.DirX+(position.Y-start.Y)*plan.DirY;
    internal static bool IsStalled(float elapsed,RecoveryPoint start,RecoveryPoint position,CrouchJumpPlan plan)
        =>plan.Rise==0&&elapsed>=0.7f&&ForwardProgress(start,position,plan)<2;
    internal static RecoveryWalk? FindBackoff(RecoveryPoint origin, RecoveryPoint goal, int attempt,
        Func<RecoveryPoint, RecoveryPoint, float, RecoveryHit> sweep)
    {
        if (!origin.Finite || !goal.Finite || attempt is < 0 or >= MaxAttempts) return null;
        float distance = origin.HorizontalDistance(goal);
        if (distance < 8) return null;
        float dx = (goal.X - origin.X) / distance, dy = (goal.Y - origin.Y) / distance;
        // A step here is 16 game units. Geometry may shorten or remove either leg.
        float reach = 32 << attempt;
        var back = FindAvailableLeg(origin, -dx, -dy, reach, sweep);
        var sideOrigin = back?.Target ?? origin;
        var side = FindAwayFromWall(sideOrigin, dx, dy, reach, sweep);
        return back is { } first ? new(first, side) : side is { } only ? new(only, null) : null;
    }

    internal static CrouchJumpPlan? FindAlternate(RecoveryPoint origin, RecoveryPoint goal,
        Func<RecoveryPoint, RecoveryPoint, float, RecoveryHit> sweep)
    {
        float distance = origin.HorizontalDistance(goal);
        if (!origin.Finite || !goal.Finite || distance < 8) return null;
        return FindAwayFromWall(origin, (goal.X - origin.X) / distance, (goal.Y - origin.Y) / distance, 96, sweep);
    }

    private static CrouchJumpPlan? FindAwayFromWall(RecoveryPoint origin, float dx, float dy, float reach,
        Func<RecoveryPoint, RecoveryPoint, float, RecoveryHit> sweep)
    {
        var start = new RecoveryPoint(origin.X, origin.Y, origin.Z + 2);
        var left = sweep(start, new(start.X - dy * 48, start.Y + dx * 48, start.Z), StandingHeight);
        var right = sweep(start, new(start.X + dy * 48, start.Y - dx * 48, start.Z), StandingHeight);
        float sign = left.Fraction >= right.Fraction ? 1 : -1;
        return FindAvailableLeg(origin, -dy * sign, dx * sign, reach, sweep)
            ?? FindAvailableLeg(origin, dy * sign, -dx * sign, reach, sweep);
    }

    private static CrouchJumpPlan? FindAvailableLeg(RecoveryPoint origin, float dx, float dy, float reach,
        Func<RecoveryPoint, RecoveryPoint, float, RecoveryHit> sweep)
    {
        var start = new RecoveryPoint(origin.X, origin.Y, origin.Z + 2);
        var hit = sweep(start, new(start.X + dx * reach, start.Y + dy * reach, start.Z), StandingHeight);
        if (hit.StartSolid || !float.IsFinite(hit.Fraction)) return null;
        float clearDistance = hit.Clear ? reach : reach * hit.Fraction - 4;
        return clearDistance >= 16 ? FindSupportedAdvance(origin, dx, dy, clearDistance, sweep) : null;
    }

    private static CrouchJumpPlan? FindSupportedAdvance(RecoveryPoint origin, float dx, float dy, float reach,
        Func<RecoveryPoint, RecoveryPoint, float, RecoveryHit> sweep)
    {
        var start=new RecoveryPoint(origin.X,origin.Y,origin.Z+2);
        var end=new RecoveryPoint(start.X+dx*reach,start.Y+dy*reach,start.Z);
        if(!sweep(start,end,StandingHeight).Clear)return null;
        float landing=origin.Z;
        for(int sample=0;sample<=4;sample++)
        {
            var top=new RecoveryPoint(start.X+(end.X-start.X)*sample/4,start.Y+(end.Y-start.Y)*sample/4,start.Z);
            var floor=sweep(top,new(top.X,top.Y,origin.Z-8),StandingHeight);
            if(floor.StartSolid||floor.ActorOrDoor||!float.IsFinite(floor.Fraction)||floor.Fraction<0||floor.Fraction>=1||!float.IsFinite(floor.NormalZ)||floor.NormalZ<0.7f)return null;
            landing=top.Z-10*floor.Fraction;
        }
        return new(new(end.X,end.Y,landing),dx,dy,0);
    }
    // The trace delegate uses a full player-width hull and ignores only the owning pawn.
    internal static CrouchJumpPlan? Find(RecoveryPoint origin,RecoveryPoint goal,
        Func<RecoveryPoint,RecoveryPoint,float,RecoveryHit> sweep)
    {
        if(!origin.Finite||!goal.Finite)return null;
        float distance=origin.HorizontalDistance(goal);
        if(distance<MinimumGoalDistance(origin,goal)||distance>2048||MathF.Abs(goal.Z-origin.Z)>256)return null;
        float dx=(goal.X-origin.X)/distance,dy=(goal.Y-origin.Y)/distance;
        var start=new RecoveryPoint(origin.X,origin.Y,origin.Z+2);
        var obstruction=sweep(start,new(start.X+dx*48,start.Y+dy*48,start.Z),StandingHeight);
        if(obstruction.Clear||obstruction.StartSolid||obstruction.ActorOrDoor||!float.IsFinite(obstruction.Fraction))return null;
        foreach(float rise in new[]{16f,24,32,40,48,54})
        {
            var raised=new RecoveryPoint(start.X,start.Y,start.Z+rise);
            if(!sweep(start,raised,CrouchingHeight).Clear)continue;
            foreach(float reach in new[]{48f,72,96})
            {
                var end=new RecoveryPoint(raised.X+dx*reach,raised.Y+dy*reach,raised.Z);
                if(!sweep(raised,end,CrouchingHeight).Clear)continue;
                var down=new RecoveryPoint(end.X,end.Y,origin.Z-8);
                var floor=sweep(end,down,CrouchingHeight);
                if(!float.IsFinite(floor.Fraction)||floor.StartSolid||floor.ActorOrDoor||floor.Fraction<0||floor.Fraction>=1||!float.IsFinite(floor.NormalZ)||floor.NormalZ<0.7f)continue;
                float landingZ=end.Z+(down.Z-end.Z)*floor.Fraction;
                if(landingZ<origin.Z-4||landingZ>origin.Z+MaxRise)continue;
                return new(new(end.X,end.Y,landingZ),dx,dy,rise);
            }
        }
        return null;
    }
}
