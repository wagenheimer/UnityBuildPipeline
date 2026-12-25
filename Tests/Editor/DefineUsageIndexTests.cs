using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine.TestTools;
using Wagenheimer.BuildPipeline.Editor;

namespace Wagenheimer.BuildPipeline.Tests
{
    /// <summary>The background scan must be stoppable: one that outlives the editor crashes it on quit.</summary>
    public sealed class DefineUsageIndexTests
    {
        [TearDown]
        public void TearDown() => DefineUsageIndex.StopScan();

        [Test]
        public void StopScanEndsARunningScanAndDropsItsCallback()
        {
            DefineUsageIndex.StopScan();
            bool called = false;

            DefineUsageIndex.Scan(() => called = true);
            DefineUsageIndex.StopScan();

            Assert.That(DefineUsageIndex.IsScanning, Is.False);
            Assert.That(called, Is.False);
            Assert.DoesNotThrow(DefineUsageIndex.StopScan, "stopping twice is harmless");
        }

        [UnityTest]
        public IEnumerator ScanWorksAgainAfterAStopAndReusesItsCache()
        {
            DefineUsageIndex.Scan();
            DefineUsageIndex.StopScan();

            // The second pass reads the cache the first one wrote, so both must find the same usages.
            int[] counts = new int[2];
            for (int pass = 0; pass < counts.Length; pass++)
            {
                bool done = false;
                DefineUsageIndex.Scan(() => done = true);
                var clock = Stopwatch.StartNew();
                while (!done && clock.Elapsed.TotalMinutes < 5)
                    yield return null;

                Assert.That(done, Is.True, "the scan did not finish");
                Assert.That(DefineUsageIndex.LastError, Is.Empty);
                counts[pass] = DefineUsageIndex.Usages.Count;
            }

            Assert.That(counts[0], Is.GreaterThan(0));
            Assert.That(counts[1], Is.EqualTo(counts[0]));
        }
    }
}
