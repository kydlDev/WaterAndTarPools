// RuleLogTurnTests.cs - A log line in a loop over thousands of points asks for its turn before its text is built

using System;
using NUnit.Framework;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Tests.Unit;

[TestFixture]
public class RuleLogTurnTests
{
    private const double LongTime = 1000d;

    private Action<string> _oldSink;
    private Func<bool> _oldDebugOn;

    [SetUp]
    public void SwitchOn()
    {
        _oldSink = RuleLog.Sink;
        _oldDebugOn = RuleLog.DebugOn;
        RuleLog.Sink = _ => { };
        RuleLog.DebugOn = () => true;
    }

    [TearDown]
    public void PutBack()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldDebugOn;
    }

    [Test]
    public void IsDue_GivesAKeyOneTurnPerInterval()
    {
        Assert.That(RuleLog.IsDue("turn.once", LongTime), Is.True, "the first call has its turn");
        Assert.That(RuleLog.IsDue("turn.once", LongTime), Is.False, "the next one has to wait");
        Assert.That(RuleLog.IsDue("turn.other", LongTime), Is.True, "another key has a turn of its own");
    }

    [Test]
    public void IsDue_WithoutAnInterval_IsAlwaysDue()
    {
        Assert.That(RuleLog.IsDue("turn.always", 0d), Is.True);
        Assert.That(RuleLog.IsDue("turn.always", 0d), Is.True);
    }

    [Test]
    public void IsDue_WithDebugLoggingOff_IsNeverDue_AndTakesNoTurn()
    {
        RuleLog.DebugOn = () => false;
        Assert.That(RuleLog.IsDue("turn.off", LongTime), Is.False);
        RuleLog.DebugOn = () => true;
        Assert.That(RuleLog.IsDue("turn.off", LongTime), Is.True, "the refused call did not use up the turn");
    }

    [Test]
    public void Every_WritesOnlyWhenTheKeyIsDue()
    {
        int written = 0;
        RuleLog.Sink = _ => written++;
        Assert.That(RuleLog.Every("turn.every", LongTime, "a"), Is.True);
        Assert.That(RuleLog.Every("turn.every", LongTime, "b"), Is.False);
        Assert.That(written, Is.EqualTo(1));
    }
}
