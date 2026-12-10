using System.IO;
using System.Text.RegularExpressions;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Wave;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M32bNightBrawlManager
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M32b_NightBrawlWaveOrchestrator_WaveProgression_SpawnPacing_AndNightClear()
        {
            var orchestrator = new NightBrawlWaveOrchestrator();
            Assert.IsFalse(orchestrator.TryStartNight(0), "Day 0 arrival day must not start Night Brawl.");
            Assert.IsTrue(orchestrator.TryStartNight(2), "Day 2 must start cleanly.");
            Assert.IsTrue(orchestrator.IsWaveInProgress);
            Assert.AreEqual(2, orchestrator.CurrentDay);
            int expectedTotalWaves = WaveProgressionEngine.GetTotalWavesForDay(2);
            Assert.AreEqual(expectedTotalWaves, orchestrator.TotalWaves);

            orchestrator.IsOverdriveNightActive = true;
            for (int w = 1; w <= expectedTotalWaves; w++)
            {
                int scheduled = orchestrator.BeginNextWave();
                Assert.Greater(scheduled, 0);
                Assert.IsTrue(orchestrator.IsSpawningWave);

                int spawned = 0;
                while (orchestrator.PendingSpawnCount > 0)
                {
                    if (orchestrator.TickSpawnPacing(0.5f, 0.25f, out _))
                    {
                        orchestrator.RecordEnemySpawned(isSummonedMinion: false);
                        spawned++;
                    }
                }
                Assert.AreEqual(scheduled, spawned);
                Assert.IsFalse(orchestrator.IsSpawningWave);

                // Summoned minion must NOT advance main wave quota
                orchestrator.RecordEnemySpawned(isSummonedMinion: true);
                orchestrator.RecordEnemyDefeated(isSummonedMinion: true);
                Assert.AreEqual(scheduled, orchestrator.ActiveEnemyCount);

                for (int i = 0; i < scheduled; i++)
                {
                    orchestrator.RecordEnemyDefeated(isSummonedMinion: false);
                }

                if (w < expectedTotalWaves)
                {
                    Assert.IsTrue(orchestrator.WaveEngine.HasMoreWaves);
                    orchestrator.BeginIntermission();
                    orchestrator.TickIntermission(0.6f);
                    Assert.IsTrue(orchestrator.CanAcceptIntermissionSkip(false, true, 0.6f));
                    Assert.IsTrue(orchestrator.TryConsumeIntermissionSkip(false, true, 0.6f));
                    Assert.IsFalse(orchestrator.TryConsumeIntermissionSkip(false, true, 0.6f), "Skip gold award must be idempotent.");
                    orchestrator.EndIntermission();
                }
            }

            orchestrator.CompleteAllWavesForNight();
            Assert.IsFalse(orchestrator.IsWaveInProgress);
            Assert.IsTrue(orchestrator.IsOverdriveNightActive, "CompleteAllWavesForNight must preserve Overdrive until dawn/sleep reset.");
        }

        [Test]
        public void M32b_NightBrawlWaveOrchestrator_DawnAbortAndReset_ClearsAllState()
        {
            var orchestrator = new NightBrawlWaveOrchestrator();
            Assert.IsTrue(orchestrator.TryStartNight(15));
            orchestrator.IsOverdriveNightActive = true;
            orchestrator.HasNight1CutscenePlayed = true;

            int spawnedQuota = orchestrator.BeginNextWave();
            Assert.Greater(spawnedQuota, 0);
            Assert.IsTrue(orchestrator.TryConsumeEliteSurgeQuota(15, isBoss: false));
            orchestrator.ClearPendingSpawns();
            orchestrator.BeginIntermission();
            orchestrator.TickIntermission(1.2f);
            Assert.IsTrue(orchestrator.TryConsumeIntermissionSkip(false, true, 0.6f));

            orchestrator.ResetForDawnOrAbort();
            Assert.IsFalse(orchestrator.IsWaveInProgress);
            Assert.IsFalse(orchestrator.IsSpawningWave);
            Assert.IsFalse(orchestrator.IsIntermissionActive);
            Assert.IsFalse(orchestrator.IntermissionSkipAwarded);
            Assert.IsFalse(orchestrator.IsOverdriveNightActive);
            Assert.AreEqual(0, orchestrator.PendingSpawnCount);
            Assert.AreEqual(0, orchestrator.ElitesSpawnedTonight);
            Assert.AreEqual(0, orchestrator.ActiveEnemyCount);

            orchestrator.ResetForLoadOrNewGame();
            Assert.AreEqual(1, orchestrator.CurrentDay);
            Assert.AreEqual(0, orchestrator.CurrentWave);
            Assert.IsFalse(orchestrator.HasNight1CutscenePlayed);
        }

        [Test]
        public void M32b_NightBrawlWaveOrchestrator_ActiveCap_ZeroBudget_AndBossDayIntermissionEdgeCases()
        {
            var orchestrator = new NightBrawlWaveOrchestrator { MaxActiveEnemiesCap = 2 };
            Assert.IsTrue(orchestrator.TryStartNight(40));
            orchestrator.BeginNextWave();

            Assert.IsTrue(orchestrator.TickSpawnPacing(1.0f, 0.2f, out _));
            orchestrator.RecordEnemySpawned(false);
            Assert.IsTrue(orchestrator.TickSpawnPacing(1.0f, 0.2f, out _));
            orchestrator.RecordEnemySpawned(false);

            // At cap=2, spawn pacing must pause cleanly until an enemy dies
            Assert.IsFalse(orchestrator.TickSpawnPacing(1.0f, 0.2f, out _), "Spawn pacing must honor MaxActiveEnemiesCap.");
            orchestrator.RecordEnemyDefeated(false);
            Assert.IsTrue(orchestrator.TickSpawnPacing(1.0f, 0.2f, out _), "Spawn pacing must resume once active enemies drop below cap.");

            // Zero pending budget guard
            orchestrator.LoadPendingSpawns(System.Array.Empty<EnemyType>());
            Assert.IsFalse(orchestrator.IsSpawningWave);
            Assert.IsFalse(orchestrator.TickSpawnPacing(1.0f, 0.2f, out _));

            // Elite surge quota max 2 per night on Surge days (>=15, %5==0, non-boss); bosses & non-surge days exempt
            Assert.IsFalse(orchestrator.TryConsumeEliteSurgeQuota(10, isBoss: false), "Day 10 is not an Elite Surge day.");
            Assert.IsFalse(orchestrator.TryConsumeEliteSurgeQuota(15, isBoss: true), "Bosses cannot consume elite surge quota.");
            Assert.IsTrue(orchestrator.TryConsumeEliteSurgeQuota(15, isBoss: false));
            Assert.IsTrue(orchestrator.TryConsumeEliteSurgeQuota(15, isBoss: false));
            Assert.IsFalse(orchestrator.TryConsumeEliteSurgeQuota(15, isBoss: false), "Elite surge cap is strictly 2 per night.");

            // Day 40 last wave is boss wave -> 30s boss intermission; normal wave -> 15s
            int day40TotalWaves = WaveProgressionEngine.GetTotalWavesForDay(40);
            Assert.AreEqual(WaveProgressionEngine.BossIntermissionSeconds,
                NightBrawlWaveOrchestrator.EvaluateNextWaveIntermissionDelay(40, day40TotalWaves), 0.001f);
            Assert.AreEqual(WaveProgressionEngine.NormalIntermissionSeconds,
                NightBrawlWaveOrchestrator.EvaluateNextWaveIntermissionDelay(2, 1), 0.001f);
        }

        [Test]
        public void M32b_NightBrawlManager_AggregateStaticSolidDipMetaExecutionOrderGuard()
        {
            string combatDir = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat");
            string orchPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Core/PureLogic/NightBrawlWaveOrchestrator.cs");
            string metaPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/NightBrawlManager.cs.meta");
            string[] managerFiles = Directory.GetFiles(combatDir, "NightBrawlManager*.cs", SearchOption.TopDirectoryOnly);

            Assert.AreEqual(1, managerFiles.Length, "Expected 1 NightBrawlManager*.cs file.");
            Assert.IsTrue(File.Exists(orchPath), "Expected NightBrawlWaveOrchestrator.cs.");
            Assert.IsTrue(File.Exists(metaPath), "Expected NightBrawlManager.cs.meta.");
            Assert.IsTrue(File.ReadAllText(metaPath).Contains("executionOrder: -100"),
                "NightBrawlManager.cs.meta MUST retain executionOrder: -100.");

            int totalLoc = 0;
            int totalInstances = 0;
            int totalSwitches = 0;
            int totalCameraMain = 0;
            int totalUnsafeCoalesce = 0;

            foreach (string file in managerFiles)
            {
                string src = File.ReadAllText(file);
                totalLoc += File.ReadAllLines(file).Length;
                totalInstances += Regex.Matches(src, @"\.Instance\b").Count;
                totalSwitches += Regex.Matches(src, @"\bswitch\s*\(").Count;
                totalCameraMain += Regex.Matches(src, @"Camera\.main").Count;
                totalUnsafeCoalesce += Regex.Matches(src, @"FindWithTag\([^)]+\)\s*\?\?|GetComponent<[^>]+>\(\)\s*\?\?").Count;
                Assert.IsFalse(src.Contains("using System.Linq"), $"{Path.GetFileName(file)} must not import System.Linq.");
            }

            Assert.LessOrEqual(totalLoc, 1200, $"Aggregate NightBrawlManager*.cs LOC ({totalLoc}) must decrease substantially from baseline 1,403.");
            Assert.LessOrEqual(totalInstances, 10, $"Aggregate NightBrawlManager*.cs .Instance ({totalInstances}) must be <= 10 (baseline 73).");
            Assert.AreEqual(0, totalSwitches, "NightBrawlManager*.cs must have 0 switch statements.");
            Assert.AreEqual(0, totalCameraMain, "NightBrawlManager*.cs must have 0 Camera.main calls.");
            Assert.AreEqual(0, totalUnsafeCoalesce, "NightBrawlManager*.cs must have 0 UNT0007 ?? object fallbacks.");
            Assert.IsFalse(File.ReadAllText(orchPath).Contains("using System.Linq"));
        }
    }
}
