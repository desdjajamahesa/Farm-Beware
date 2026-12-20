using System.Reflection;
using FeaturesCombat;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    /// <summary>
    /// Deterministic guardrail locking EnemyArchetypeCatalog, EnemyData_*.asset,
    /// and fallback Inspector fields on Resources/Enemies/*.prefab to one source of truth.
    /// </summary>
    [TestFixture]
    public class AuditRegressionTests_EnemySpecSync
    {
        private static readonly (EnemyType type, string dataPath, string prefabPath)[] EnemyEntries =
        {
            (EnemyType.TuberMaw, "Assets/Data/Enemies/EnemyData_TuberMaw.asset", "Assets/Resources/Enemies/Enemy_TuberMaw.prefab"),
            (EnemyType.CyclopsTuberMaw, "Assets/Data/Enemies/EnemyData_CyclopsTuberMaw.asset", "Assets/Resources/Enemies/Boss_CyclopsTuberMaw.prefab"),
            (EnemyType.TaroBrute, "Assets/Data/Enemies/EnemyData_TaroBrute.asset", "Assets/Resources/Enemies/Enemy_TaroBrute.prefab"),
            (EnemyType.TaroColossus, "Assets/Data/Enemies/EnemyData_TaroColossus.asset", "Assets/Resources/Enemies/Boss_TaroColossus.prefab"),
            (EnemyType.CornMusketeer, "Assets/Data/Enemies/EnemyData_CornMusketeer.asset", "Assets/Resources/Enemies/Enemy_CornMusketeer.prefab"),
            (EnemyType.TheRanger, "Assets/Data/Enemies/EnemyData_TheRanger.asset", "Assets/Resources/Enemies/Boss_TheRanger.prefab")
        };

        [Test]
        public void EnemyDataAssets_Match_EnemyArchetypeCatalog()
        {
            foreach (var entry in EnemyEntries)
            {
                EnemyArchetypeSpec spec = EnemyArchetypeCatalog.GetSpec(entry.type);
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>(entry.dataPath);
                Assert.IsNotNull(data, $"Missing EnemyData asset at '{entry.dataPath}'.");

                Assert.AreEqual(entry.type, data.enemyType, $"{entry.dataPath}: enemyType mismatch.");
                Assert.AreEqual(spec.MaxHealth, data.maxHealth, $"{entry.type}: maxHealth drift.");
                Assert.AreEqual(spec.Armor, data.armor, $"{entry.type}: armor drift.");
                Assert.AreEqual(spec.MoveSpeed, data.moveSpeed, 0.001f, $"{entry.type}: moveSpeed drift.");
                Assert.AreEqual(spec.ContactDamage, data.contactDamage, $"{entry.type}: contactDamage drift.");
                Assert.AreEqual(spec.AttackRate, data.attackRate, 0.001f, $"{entry.type}: attackRate drift.");
                Assert.AreEqual(spec.AttackRange, data.attackRange, 0.001f, $"{entry.type}: attackRange drift.");
                Assert.AreEqual(spec.AggroRange, data.aggroRange, 0.001f, $"{entry.type}: aggroRange drift.");
                Assert.AreEqual(spec.KnockbackResistance, data.knockbackResistance, 0.001f, $"{entry.type}: knockbackResistance drift.");
            }
        }

        [Test]
        public void EnemyPrefabs_FallbackFieldsAndDataRef_Match_EnemyArchetypeCatalog()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;

            foreach (var entry in EnemyEntries)
            {
                EnemyArchetypeSpec spec = EnemyArchetypeCatalog.GetSpec(entry.type);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.prefabPath);
                Assert.IsNotNull(prefab, $"Missing enemy prefab at '{entry.prefabPath}'.");

                var enemy = prefab.GetComponent<EnemyBase>();
                Assert.IsNotNull(enemy, $"{entry.prefabPath}: missing EnemyBase component.");

                var dataRef = typeof(EnemyBase).GetField("enemyData", flags)?.GetValue(enemy) as EnemyData;
                if (dataRef != null)
                {
                    Assert.AreEqual(entry.type, dataRef.enemyType, $"{entry.prefabPath}: referenced enemyData type mismatch.");
                }

                Assert.AreEqual(spec.MoveSpeed, enemy.moveSpeed, 0.001f, $"{entry.prefabPath}: prefab fallback moveSpeed drift.");
                Assert.AreEqual(spec.AttackRate, enemy.attackRate, 0.001f, $"{entry.prefabPath}: prefab fallback attackRate drift.");
                Assert.AreEqual(spec.AttackRange, enemy.attackRange, 0.001f, $"{entry.prefabPath}: prefab fallback attackRange drift.");
                Assert.AreEqual(spec.AggroRange, enemy.aggroRange, 0.001f, $"{entry.prefabPath}: prefab fallback aggroRange drift.");
            }
        }
    }
}
