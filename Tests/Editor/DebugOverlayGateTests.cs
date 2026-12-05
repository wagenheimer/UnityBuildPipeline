using NUnit.Framework;
using UnityEngine;
using Wagenheimer.BuildPipeline;

namespace Wagenheimer.BuildPipeline.Tests
{
    public class DebugOverlayGateTests
    {
        // Every Wagenheimer package and Package Hub's menu must agree on these two literals.
        private const string SharedPrefsKey = "Wagenheimer.DebugOverlays.Hidden";
        private const string SharedDefine = "WAGENHEIMER_NO_DEBUG_OVERLAYS";

        private bool _hadKey;
        private int _originalValue;

        [SetUp]
        public void SetUp()
        {
            _hadKey = PlayerPrefs.HasKey(SharedPrefsKey);
            _originalValue = PlayerPrefs.GetInt(SharedPrefsKey, 0);
            Assume.That(DebugOverlayGate.IsStripped, Is.False, SharedDefine + " is set in this project.");
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadKey)
                PlayerPrefs.SetInt(SharedPrefsKey, _originalValue);
            else
                PlayerPrefs.DeleteKey(SharedPrefsKey);

            PlayerPrefs.Save();
            DebugOverlayGate.Refresh();
        }

        [Test]
        public void Contract_MatchesTheSharedKeyAndDefine()
        {
            Assert.That(DebugOverlayGate.PrefsKey, Is.EqualTo(SharedPrefsKey));
            Assert.That(DebugOverlayGate.StripDefine, Is.EqualTo(SharedDefine));
        }

        [Test]
        public void SetHidden_True_HidesAndWritesTheSharedKey()
        {
            DebugOverlayGate.SetHidden(true);

            Assert.That(DebugOverlayGate.IsHidden, Is.True);
            Assert.That(PlayerPrefs.GetInt(SharedPrefsKey, 0), Is.EqualTo(1));
        }

        [Test]
        public void SetHidden_False_ShowsAndRemovesTheKey()
        {
            DebugOverlayGate.SetHidden(true);
            DebugOverlayGate.SetHidden(false);

            Assert.That(DebugOverlayGate.IsHidden, Is.False);
            Assert.That(PlayerPrefs.HasKey(SharedPrefsKey), Is.False);
        }

        [Test]
        public void Refresh_PicksUpAValueWrittenByAnotherPackage()
        {
            DebugOverlayGate.SetHidden(false);

            // Package Hub's menu (or another package's copy of the gate) writes the key directly.
            PlayerPrefs.SetInt(SharedPrefsKey, 1);
            DebugOverlayGate.Refresh();

            Assert.That(DebugOverlayGate.IsHidden, Is.True);
        }
    }
}
