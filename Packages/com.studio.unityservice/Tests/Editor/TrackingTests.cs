using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class TrackingTests
    {
        class FakeAtt : IAttPlatform
        {
            public bool Ios = true;
            public TrackingStatus Current = TrackingStatus.NotDetermined;
            public TrackingStatus Answer = TrackingStatus.Authorized;
            public int Prompts;
            public bool IsSupported => Ios;
            public TrackingStatus Status => Ios ? Current : TrackingStatus.NotSupported;
            public void Request(Action<TrackingStatus> onDone) { Prompts++; Current = Answer; onDone(Answer); }
        }

        FakeAtt _att;
        UnityServiceSettings _s;

        [SetUp]
        public void SetUp()
        {
            Services.ResetForTests(); ModuleRegistry.ResetForTests();
            Services.Scheduler = new ManualScheduler();
            _s = ScriptableObject.CreateInstance<UnityServiceSettings>();
            Services.Settings = _s;
            _att = new FakeAtt();
            Services.Tracking.Platform = _att;
        }

        [TearDown] public void TearDown() { Services.ResetForTests(); ModuleRegistry.ResetForTests(); }

        void Enable(params string[] ids) => _s.enabledModules = new List<string>(ids);

        // ---- catalog ----
        [Test]
        public void Catalog_Att_VisibleInternalIosOnly()
        {
            var m = ModuleCatalog.Get("att");
            Assert.IsNotNull(m);
            Assert.IsFalse(m.Hidden);
            Assert.AreEqual(SourceType.Internal, m.Source);
            CollectionAssert.AreEqual(new[] { "iOS" }, m.Platforms);
            CollectionAssert.Contains(ModuleCatalog.Groups, m.Group);
        }

        // ---- consent decision ----
        [Test]
        public void AttOn_RequestOnStart_Prompts_AndUsesAnswer()
        {
            Enable("att");
            bool? allowed = null;
            Services.Tracking.ForConsent(a => allowed = a);
            Assert.AreEqual(1, _att.Prompts);
            Assert.IsTrue(allowed);
        }

        [Test]
        public void AttOn_UserDenies_NotAllowed()
        {
            Enable("att"); _att.Answer = TrackingStatus.Denied;
            bool? allowed = null;
            Services.Tracking.ForConsent(a => allowed = a);
            Assert.IsFalse(allowed);
        }

        [Test]
        public void AttOff_OnIos_NoPrompt_NotAllowed()
        {
            Enable("admob");
            bool? allowed = null;
            Services.Tracking.ForConsent(a => allowed = a);
            Assert.AreEqual(0, _att.Prompts);
            Assert.IsFalse(allowed);
        }

        [Test]
        public void AttOn_NotOnStart_NoPrompt_UsesCurrentStatus()
        {
            Enable("att"); _s.attRequestOnStart = false; _att.Current = TrackingStatus.Authorized;
            bool? allowed = null;
            Services.Tracking.ForConsent(a => allowed = a);
            Assert.AreEqual(0, _att.Prompts);
            Assert.IsTrue(allowed);
        }

        [Test]
        public void NotIos_AlwaysAllowed_NoPrompt()
        {
            _att.Ios = false;
            bool? allowed = null;
            Services.Tracking.ForConsent(a => allowed = a);
            Assert.AreEqual(0, _att.Prompts);
            Assert.IsTrue(allowed);
        }

        // ---- public API ----
        [Test]
        public void Request_AttOff_DoesNotPrompt_WarnsInstead()
        {
            // Without NSUserTrackingUsageDescription in Info.plist the real prompt crashes the app.
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("ATT"));
            TrackingStatus? got = null;
            Services.Tracking.Request(s => got = s);
            Assert.AreEqual(0, _att.Prompts);
            Assert.AreEqual(TrackingStatus.NotDetermined, got);
        }

        [Test]
        public void Request_AttOn_PromptsOnce_ThenReturnsStatus()
        {
            Enable("att");
            TrackingStatus? got = null;
            Services.Tracking.Request(s => got = s);
            Services.Tracking.Request(s => got = s);
            Assert.AreEqual(1, _att.Prompts, "already answered: no second prompt");
            Assert.AreEqual(TrackingStatus.Authorized, got);
            Assert.IsTrue(Services.Tracking.IsAllowed);
        }

        // ---- init flow ----
        [Test]
        public void Init_AttOnly_AsksAndSharesResultWithSinks()
        {
            Enable("att");
            var sink = new FakeSink();
            ModuleRegistry.RegisterAnalyticsSink(() => sink);
            Services.Initialize();
            Assert.AreEqual(1, _att.Prompts);
            Assert.IsTrue(Services.Consent.TrackingAuthorized);
            Assert.IsTrue(sink.Consent.Value.TrackingAuthorized);
        }

        [Test]
        public void Init_NothingPrivacyRelated_NoPrompt()
        {
            Enable("iap");
            Services.Initialize();
            Assert.AreEqual(0, _att.Prompts);
        }
    }
}
