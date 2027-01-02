// How often what moves by itself is drawn, on a PC where the processor has to do it. No Godot here.
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class PaceTest
{
    // The app's share of the processor when a draw costs this much: what it takes anyway, and its draws.
    static double After(Pace pace, double least, double cost, int seconds, double rest = .01)
    {
        var used = 0.0;
        for (var now = 0; now < seconds; now++)
        {
            var share = rest + cost / pace.Gap(least);
            pace.Told(now, used += share);
            if (now == seconds - 1) return share;
        }
        return 0;
    }

    [TestCase(.02)]   // as CI's runner was: a fifth of the processor at 10 draws a second
    [TestCase(.05)]
    [TestCase(.1)]
    public void ASlowPcDrawsLessOftenUntilItIsUnderTheTarget(double cost)
    {
        var pace = new Pace();
        AssertThat(After(pace, .1, cost, 60)).IsLess(.1);
        AssertThat(pace.Gap(.1)).IsBetween(.1, Pace.Longest);
    }

    [TestCase]
    public void AFastPcDrawsAsOftenAsItMay()
    {
        var pace = new Pace();
        AssertThat(After(pace, .1, .002, 60)).IsLess(.1);
        AssertThat(pace.Gap(.1)).IsEqual(.1);
    }

    [TestCase]
    public void ItSpeedsUpAgainWhenTheWorkIsOver()
    {
        var pace = new Pace();
        After(pace, .1, .1, 60);
        var slow = pace.Gap(.1);
        After(pace, .1, .001, 60);
        AssertThat(slow).IsGreater(.5);
        AssertThat(pace.Gap(.1)).IsEqual(.1);
    }

    [TestCase]
    public void ItNeverStopsAltogether()
    {
        var pace = new Pace();
        After(pace, .1, 5, 60);
        AssertThat(pace.Gap(.1)).IsEqual(Pace.Longest);
    }

    // The time in the background says nothing about what a draw costs: it's compared with nothing.
    [TestCase]
    public void WhatCameBeforeAPauseDoesNotCount()
    {
        var pace = new Pace();
        pace.Told(0, 0);
        pace.Forget();
        pace.Told(1, 1);
        AssertThat(pace.Gap(.1)).IsEqual(.1);
    }

    // The view follows the taxi, so a taxi that waited for the pace would be drawn where it no longer is.
    [TestCase]
    public void ARideDoesNotWaitHoweverBusyTheAppIs()
    {
        var pace = new Pace();
        for (var n = 0; n < 20; n++) pace.Told(n, n);   // all of the processor
        AssertThat(pace.Gap(.1)).IsEqual(Pace.Longest);
        AssertThat(pace.Gap(.1, true)).IsEqual(Pace.Ride);
    }
}
