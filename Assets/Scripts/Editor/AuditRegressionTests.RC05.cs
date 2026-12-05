using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC05
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void RC05_EnemyBaseAndBossAbilities_HaveNoRigidbodyVelocityOrForceMutationsInUpdatePath()
        {
            string enemyBasePath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy/EnemyBase.cs");
            string enemySkillsPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy/EnemyBase.CombatAndSkills.cs");
            string summonPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy/BossAbilities/BossSummonAbility.cs");
            string airbornePath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy/BossAbilities/ColossusAirborneAbility.cs");
            string grapplePath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Enemy/BossAbilities/ColossusGrappleAbility.cs");

            string enemyBaseSrc = File.ReadAllText(enemyBasePath);
            Assert.IsTrue(enemyBaseSrc.Contains("void FixedUpdate()"), "EnemyBase.cs must execute Rigidbody mutations inside FixedUpdate().");

            string enemyUpdate = ExtractMethodBody(enemyBaseSrc, "private void Update()");
            Assert.IsFalse(enemyUpdate.Contains("SetLinearVelocity("), "EnemyBase.Update() must not directly mutate rb.linearVelocity via SetLinearVelocity().");
            Assert.IsFalse(enemyUpdate.Contains("SetAngularVelocity("), "EnemyBase.Update() must not directly mutate rb.angularVelocity.");
            Assert.IsFalse(enemyUpdate.Contains(".linearVelocity ="), "EnemyBase.Update() must not assign linearVelocity directly.");
            Assert.IsFalse(enemyUpdate.Contains(".AddForce("), "EnemyBase.Update() must not call AddForce directly.");

            string chaseTarget = ExtractMethodBody(enemyBaseSrc, "private void ChaseTarget(");
            Assert.IsFalse(chaseTarget.Contains("SetLinearVelocity("), "EnemyBase.ChaseTarget() (called from Update) must post a velocity intent instead of calling SetLinearVelocity().");
            Assert.IsFalse(chaseTarget.Contains(".linearVelocity ="), "EnemyBase.ChaseTarget() must not assign linearVelocity directly.");

            string takeDamage = ExtractMethodBody(enemyBaseSrc, "public void TakeDamage(");
            Assert.IsFalse(takeDamage.Contains("rb.AddForce("), "EnemyBase.TakeDamage() must enqueue impulse via HitstopCoordinator or RequestImpulse instead of raw rb.AddForce().");

            string enemySkillsSrc = File.ReadAllText(enemySkillsPath);
            Assert.IsFalse(enemySkillsSrc.Contains("SetLinearVelocity("), "EnemyBase.CombatAndSkills.cs (coroutine Update steps) must use FixedUpdate intent APIs instead of SetLinearVelocity().");
            Assert.IsFalse(enemySkillsSrc.Contains("rb.AddForce("), "EnemyBase.CombatAndSkills.cs must use RequestImpulse() instead of raw rb.AddForce() in Update coroutines.");

            AssertFileDoesNotContain(summonPath, ".linearVelocity =", "BossSummonAbility must request stop intent instead of mutating rb.linearVelocity in coroutine Update.");
            AssertFileDoesNotContain(summonPath, ".AddForce(", "BossSummonAbility must not call AddForce outside FixedUpdate.");
            AssertFileDoesNotContain(airbornePath, ".linearVelocity =", "ColossusAirborneAbility must request stop intent after landing/re-enabling physics instead of mutating rb.linearVelocity in coroutine Update.");
            AssertFileDoesNotContain(airbornePath, ".AddForce(", "ColossusAirborneAbility must not call AddForce outside FixedUpdate.");
            AssertFileDoesNotContain(grapplePath, ".linearVelocity =", "ColossusGrappleAbility must request stop intent instead of mutating rb.linearVelocity in coroutine Update.");
            AssertFileDoesNotContain(grapplePath, ".AddForce(", "ColossusGrappleAbility must not call AddForce outside FixedUpdate.");
        }

        [Test]
        public void RC05_PlayerControl_UpdateHasNoRigidbodyMutationOrFixedDeltaTime_AndCombatFixedLoopUsesFixedDeltaTime()
        {
            string playerControlPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/PlayerControl.cs");
            string playerCombatPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/PlayerControl.Combat.cs");

            string playerSrc = File.ReadAllText(playerControlPath);
            string playerUpdate = ExtractMethodBody(playerSrc, "void Update()");
            Assert.IsFalse(playerUpdate.Contains(".linearVelocity ="), "PlayerControl.Update() must not assign rb.linearVelocity directly.");
            Assert.IsFalse(playerUpdate.Contains(".AddForce("), "PlayerControl.Update() must not call rb.AddForce directly.");
            Assert.IsFalse(playerUpdate.Contains("Time.fixedDeltaTime"), "PlayerControl.Update() (e.g., idleFidgetTimer) must use Time.deltaTime instead of Time.fixedDeltaTime.");

            string playerFixedUpdate = ExtractMethodBody(playerSrc, "void FixedUpdate()");
            Assert.IsFalse(playerFixedUpdate.Contains("Time.deltaTime"), "PlayerControl.FixedUpdate() must use Time.fixedDeltaTime instead of Time.deltaTime.");

            string combatSrc = File.ReadAllText(playerCombatPath);
            int fixedLoopMarker = combatSrc.IndexOf("while (elapsed < impactTime)", StringComparison.Ordinal);
            Assert.Greater(fixedLoopMarker, 0, "Expected skill leap FixedUpdate loop in PlayerControl.Combat.cs.");
            int braceOpen = combatSrc.IndexOf('{', fixedLoopMarker);
            string fixedLoopBody = ExtractBraceBlock(combatSrc, braceOpen);
            Assert.IsTrue(fixedLoopBody.Contains("WaitForFixedUpdate"), "Expected WaitForFixedUpdate inside skill leap loop.");
            Assert.IsTrue(fixedLoopBody.Contains("Time.fixedDeltaTime"), "Skill leap WaitForFixedUpdate loop must accumulate Time.fixedDeltaTime.");
            Assert.IsFalse(fixedLoopBody.Contains("Time.deltaTime"), "Skill leap WaitForFixedUpdate loop must not accumulate Time.deltaTime.");
        }

        [Test]
        public void RC05_HitstopCoordinator_HasFixedUpdateAndNoDirectAddForceInUpdateOrRestoreSlot()
        {
            string hitstopPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Combat/Adapters/HitstopCoordinator.cs");
            string src = File.ReadAllText(hitstopPath);

            Assert.IsTrue(src.Contains("void FixedUpdate()"), "HitstopCoordinator must implement FixedUpdate() to apply queued knockback impulses.");

            string updateBody = ExtractMethodBody(src, "private void Update()");
            string restoreBody = ExtractMethodBody(src, "private void RestoreSlot(");
            string queueBody = ExtractMethodBody(src, "public bool QueueKnockbackOrApply(");

            Assert.IsFalse(updateBody.Contains(".AddForce("), "HitstopCoordinator.Update() must not apply AddForce directly.");
            Assert.IsFalse(restoreBody.Contains(".AddForce("), "HitstopCoordinator.RestoreSlot() must enqueue impulses for FixedUpdate instead of calling AddForce inside Update.");
            Assert.IsFalse(queueBody.Contains(".AddForce("), "HitstopCoordinator.QueueKnockbackOrApply() must enqueue impulses for FixedUpdate instead of calling AddForce on frame Update.");
        }

        private static void AssertFileDoesNotContain(string filePath, string forbiddenToken, string message)
        {
            Assert.IsTrue(File.Exists(filePath), $"Missing source file: {filePath}");
            string src = File.ReadAllText(filePath);
            Assert.IsFalse(src.Contains(forbiddenToken), $"{message} Found '{forbiddenToken}' in {Path.GetFileName(filePath)}.");
        }

        private static string ExtractMethodBody(string source, string methodSignaturePrefix)
        {
            int idx = source.IndexOf(methodSignaturePrefix, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, $"Could not find method signature '{methodSignaturePrefix}'.");
            int openBrace = source.IndexOf('{', idx);
            Assert.Greater(openBrace, idx, $"Could not find opening brace for '{methodSignaturePrefix}'.");
            return ExtractBraceBlock(source, openBrace);
        }

        private static string ExtractBraceBlock(string source, int openBraceIndex)
        {
            int depth = 0;
            bool inString = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                    }
                }
            }

            Assert.Fail("Unbalanced braces while parsing method block.");
            return string.Empty;
        }
    }
}
