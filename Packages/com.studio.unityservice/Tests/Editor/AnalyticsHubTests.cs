using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace UnityService.Tests
{
    public class AnalyticsHubTests
    {
        [Test] public void ToIdentifier_SpacesAndPunctuation() => Assert.AreEqual("level_up", EventNames.ToIdentifier("Level Up!", 40));
        [Test] public void ToIdentifier_LeadingDigit() => Assert.AreEqual("e_1st_win", EventNames.ToIdentifier("1st win", 40));
        [Test] public void ToIdentifier_Empty() => Assert.AreEqual("event", EventNames.ToIdentifier("!!!", 40));
        [Test] public void ToIdentifier_Null() => Assert.AreEqual("event", EventNames.ToIdentifier(null, 40));
        [Test] public void ToIdentifier_Truncates() => Assert.AreEqual(40, EventNames.ToIdentifier(new string('a', 60), 40).Length);
        [Test] public void ToIdentifier_TruncateDoesNotEndWithUnderscore() => Assert.AreEqual("abc", EventNames.ToIdentifier("abc def", 4));

        [Test] public void NormalizeValue_IntBecomesLong() => Assert.IsInstanceOf<long>(EventNames.NormalizeValue(3));
        [Test] public void NormalizeValue_FloatBecomesDouble() => Assert.IsInstanceOf<double>(EventNames.NormalizeValue(1.5f));
        [Test] public void NormalizeValue_Null() => Assert.AreEqual("", EventNames.NormalizeValue(null));
        [Test] public void NormalizeValue_Other() => Assert.IsInstanceOf<string>(EventNames.NormalizeValue(new Dictionary<string, int>()));
        [Test] public void NormalizeValue_BoolKept() => Assert.AreEqual(true, EventNames.NormalizeValue(true));

        [Test]
        public void LogEvent_FansOutToAllSinks()
        {
            var a = new FakeSink { Id = "a" }; var b = new FakeSink { Id = "b" };
            var hub = new AnalyticsHub();
            hub.Attach(new IAnalyticsSink[] { a, b });
            hub.LogEvent("x", new Dictionary<string, object> { { "n", 3 } });
            Assert.AreEqual(1, a.Events.Count);
            Assert.AreEqual(1, b.Events.Count);
            Assert.IsInstanceOf<long>(a.LastParams["n"]);
            CollectionAssert.AreEqual(new[] { "a", "b" }, hub.ActiveSinkIds);
        }

        [Test]
        public void LogEvent_SinkThrows_OthersStillReceive()
        {
            var bad = new FakeSink { Throw = true }; var good = new FakeSink();
            var hub = new AnalyticsHub();
            hub.Attach(new IAnalyticsSink[] { bad, good });
            LogAssert.ignoreFailingMessages = true;
            hub.LogEvent("x");
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(1, good.Events.Count);
        }

        [Test]
        public void LogEvent_NoSinks_DoesNotThrow()
        {
            var hub = new AnalyticsHub();
            hub.Attach(new IAnalyticsSink[0]);
            Assert.DoesNotThrow(() => hub.LogEvent("x", new Dictionary<string, object> { { "k", null } }));
        }

        [Test]
        public void LogEvent_BeforeAttach_BufferedThenFlushed()
        {
            var hub = new AnalyticsHub();
            hub.LogEvent("early");
            var s = new FakeSink();
            hub.Attach(new IAnalyticsSink[] { s });
            CollectionAssert.AreEqual(new[] { "early" }, s.Events);
        }
    }
}
