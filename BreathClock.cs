using System;
using System.Diagnostics;

namespace SquareBreath;
internal enum BreathState { Ready, Running, Paused }
internal sealed class BreathClock
{
    private readonly Stopwatch timer = new();
    private double anchorUnits;
    public double PhaseSeconds { get; private set; }
    public BreathState State { get; private set; } = BreathState.Ready;
    public double Units => Position(anchorUnits, timer.Elapsed.TotalSeconds, PhaseSeconds);
    public BreathClock(double seconds) => PhaseSeconds = Math.Clamp(seconds, 3, 8);
    internal static double Position(double anchor, double elapsed, double seconds) => (anchor + elapsed / seconds) % 4;
    public void Toggle()
    {
        if (State == BreathState.Running) { anchorUnits = Units; timer.Reset(); State = BreathState.Paused; }
        else { timer.Restart(); State = BreathState.Running; }
    }
    public void Restart() { anchorUnits = 0; timer.Restart(); State = BreathState.Running; }
    public void Reset() { anchorUnits = 0; timer.Reset(); State = BreathState.Ready; }
    public void Adjust(double difference) => SetPhaseSeconds(PhaseSeconds + difference);
    public void SetPhaseSeconds(double seconds)
    {
        anchorUnits = Units;
        timer.Reset();
        PhaseSeconds = Math.Clamp(seconds, 3, 8);
        if (State == BreathState.Running) timer.Start();
    }
    public static bool SelfTest()
    {
        var clock = new BreathClock(4);
        bool correct = Position(0, 0, 4) == 0 && Position(0, 4, 4) == 1 && Position(0, 8, 4) == 2 && Position(0, 12, 4) == 3 && Position(0, 16, 4) == 0;
        clock.Restart(); clock.Toggle(); double paused = clock.Units; clock.Adjust(0.5);
        correct &= clock.State == BreathState.Paused && clock.Units == paused && clock.PhaseSeconds == 4.5;
        clock.SetPhaseSeconds(4);
        correct &= clock.State == BreathState.Paused && clock.Units == paused && clock.PhaseSeconds == 4;
        clock.Adjust(-100);
        correct &= clock.PhaseSeconds == 3;
        clock.Adjust(100);
        correct &= clock.PhaseSeconds == 8;
        clock.SetPhaseSeconds(4);
        correct &= clock.PhaseSeconds == 4;
        clock.Reset(); return correct && clock.State == BreathState.Ready && clock.Units == 0;
    }
}
