// Decides when a round is stuck on its black screen. Only the timing: RoundStart.cs feeds it and does what it says.
//
// The game shows the intro once every player has a role, and opens the map when the intro is over. A role that never
// arrives, or one player's data breaking the intro, leaves everyone affected on a black screen for the whole round.

namespace HydralumMobile;

internal sealed class RoundWatch
{
    internal enum Do { Nothing, StartIntro, SkipIntro, SayNoRole }

    // The game gives a late role 6 seconds itself, and the host waits about 10 for slow phones before giving them out.
    internal const float RolesWait = 10f, MapWait = 15f, NoRoleWait = 40f;
    // Every step of a healthy intro is far shorter. One that failed doesn't come back, so that needs no waiting.
    internal const float StepWait = 20f, FailedWait = 2f;
    // Hide and Seek shows its seeker for this long and then counts down, all as one step.
    internal const float SeekerShown = 6f;

    internal float SinceMap { get; private set; }
    internal float SinceStep { get; private set; }
    internal bool Intro { get; private set; }
    private float sinceRole, sinceFailed;
    private bool failed, told;

    internal void Reset()
    {
        SinceMap = SinceStep = sinceRole = sinceFailed = 0;
        Intro = failed = told = false;
    }

    // The intro began, or got one step further.
    internal void Step()
    {
        Intro = true;
        SinceStep = 0;
    }

    internal void Failed() => failed = Intro;

    // countdown: how long Hide and Seek counts down for, 0 in a normal game.
    internal Do Tick(float time, bool ownRole, float countdown = 0)
    {
        SinceMap += time;
        if (Intro)
        {
            SinceStep += time;
            if (failed) sinceFailed += time;
            return SinceStep >= (countdown > 0 ? StepWait + SeekerShown + countdown : StepWait) || sinceFailed >= FailedWait ? Do.SkipIntro : Do.Nothing;
        }
        sinceRole = ownRole ? sinceRole + time : 0;
        if (sinceRole >= RolesWait && SinceMap >= MapWait) return Do.StartIntro;
        if (ownRole || told || SinceMap < NoRoleWait) return Do.Nothing;
        told = true;
        return Do.SayNoRole;
    }
}
