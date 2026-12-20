using System.Collections;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class AuditRegressionTests_EnemyMeleeReach_PlayMode : PlayModeTestBase
    {
        private const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        private sealed class DummyPlayerDamageable : MonoBehaviour, IDamageable
        {
            public int HitsReceived;
            public int TotalDamage;
            public bool IsDead => false;

            public void TakeDamage(int damage, Vector3 hitPoint, Vector3 hitDirection)
            {
                HitsReceived++;
                TotalDamage += damage;
            }
        }

        [SetUp]
        public void SetUp()
        {
            BeginLogCapture();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            DestroyTrackedObjects();
            ServiceLocator.Reset();
            EndLogCapture();
        }

        private GameObject CreateFlatGround(float y = 0f)
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "MR_Ground";
            ground.layer = 0;
            ground.transform.position = new Vector3(0f, y - 0.5f, 0f);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            var col = ground.GetComponent<BoxCollider>();
            var mat = Track(new PhysicsMaterial("MR_GroundDefaultFriction")
            {
                dynamicFriction = 0.6f,
                staticFriction = 0.6f,
                frictionCombine = PhysicsMaterialCombine.Average
            });
            col.sharedMaterial = mat;
            return ground;
        }

        private (GameObject go, DummyPlayerDamageable dmg, CapsuleCollider col) CreateDummyPlayer(Vector3 pos)
        {
            var playerGo = Track(new GameObject("MR_DummyPlayer"));
            playerGo.tag = "Player";
            playerGo.layer = LayerMask.NameToLayer("Player") >= 0 ? LayerMask.NameToLayer("Player") : 0;
            playerGo.transform.position = pos;

            var cap = playerGo.AddComponent<CapsuleCollider>();
            cap.radius = 0.4f;
            cap.height = 2.0f;
            cap.center = new Vector3(0f, 1.0f, 0f);

            var rb = playerGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var dmg = playerGo.AddComponent<DummyPlayerDamageable>();
            return (playerGo, dmg, cap);
        }

        private EnemyBase SpawnEnemy(string resourcePath, Vector3 playerPos, float distanceX)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            Assert.IsNotNull(prefab, $"Missing prefab at Resources/{resourcePath}");

            var inst = Track(Object.Instantiate(prefab, playerPos + new Vector3(distanceX, 5f, 0f), Quaternion.identity));
            var enemy = inst.GetComponent<EnemyBase>();
            Assert.IsNotNull(enemy, $"{resourcePath} missing EnemyBase");

            var col = inst.GetComponent<Collider>();
            Physics.SyncTransforms();
            float bottomOffset = inst.transform.position.y - col.bounds.min.y;
            inst.transform.position = new Vector3(playerPos.x + distanceX, bottomOffset, playerPos.z);

            var rb = inst.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = inst.transform.position;
                rb.linearVelocity = Vector3.zero;
            }

            enemy.aggroRange = 25f;
            typeof(EnemyBase).GetField("skillCooldownTimer", InstanceNonPublic)?.SetValue(enemy, 999f);
            typeof(EnemyBase).GetField("lastAttackTime", InstanceNonPublic)?.SetValue(enemy, Time.time - 10f);
            Physics.SyncTransforms();
            return enemy;
        }

        private static float MeasurePlanarSurfaceGap(Collider a, Collider b)
        {
            Vector3 ca = a.bounds.center;
            Vector3 cb = b.bounds.center;
            Vector3 pa = a.ClosestPoint(new Vector3(cb.x, ca.y, cb.z));
            Vector3 pb = b.ClosestPoint(new Vector3(ca.x, cb.y, ca.z));
            Vector2 d = new Vector2(pa.x - pb.x, pa.z - pb.z);
            return d.magnitude;
        }

        [UnityTest]
        public IEnumerator MeleeEnemies_CloseIntoContactRange_AndHitPlayer_WithoutEarlyStop()
        {
            CreateFlatGround(0f);
            var (playerGo, dmg, playerCol) = CreateDummyPlayer(new Vector3(0f, 0f, 0f));

            var cases = new (string path, float startDist, float maxSeconds)[]
            {
                ("Enemies/Enemy_TuberMaw", 3.0f, 2.5f),
                ("Enemies/Enemy_TaroBrute", 3.5f, 4.5f),
                ("Enemies/Boss_CyclopsTuberMaw", 3.0f, 2.5f),
                ("Enemies/Boss_TaroColossus", 3.5f, 3.5f)
            };

            var skillCdField = typeof(EnemyBase).GetField("skillCooldownTimer", InstanceNonPublic);
            var playerField = typeof(EnemyBase).GetField("playerTarget", InstanceNonPublic);
            var lastAtkField = typeof(EnemyBase).GetField("lastAttackTime", InstanceNonPublic);

            foreach (var c in cases)
            {
                dmg.HitsReceived = 0;
                var enemy = SpawnEnemy(c.path, playerGo.transform.position, c.startDist);
                playerField?.SetValue(enemy, playerGo.transform);
                lastAtkField?.SetValue(enemy, Time.time - 10f);

                var eCol = enemy.GetComponent<Collider>();
                float gapAtAttackStart = -1f;
                float elapsed = 0f;

                while (elapsed < c.maxSeconds && dmg.HitsReceived == 0)
                {
                    skillCdField?.SetValue(enemy, 999f);
                    if (enemy.IsPerformingSkill && gapAtAttackStart < 0f)
                    {
                        gapAtAttackStart = MeasurePlanarSurfaceGap(eCol, playerCol);
                    }
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                Assert.GreaterOrEqual(gapAtAttackStart, 0f, $"{c.path} never initiated a melee attack within {c.maxSeconds:F1}s (final pos={enemy.transform.position:F2}, gap={MeasurePlanarSurfaceGap(eCol, playerCol):F3}m).");
                Assert.LessOrEqual(gapAtAttackStart, 0.35f, $"{c.path} stopped too far from player before attacking (surfaceGap={gapAtAttackStart:F3}m).");
                Assert.GreaterOrEqual(dmg.HitsReceived, 1, $"{c.path} melee attack failed to damage stationary player.");
                Assert.Greater(enemy.transform.position.y, -0.5f, $"{c.path} fell through the ground (y={enemy.transform.position.y:F2}).");

                Object.DestroyImmediate(enemy.gameObject);
                yield return null;
            }

            AssertNoUnexpectedErrorLogs(nameof(MeleeEnemies_CloseIntoContactRange_AndHitPlayer_WithoutEarlyStop));
        }

        [UnityTest]
        public IEnumerator BoxColliderEnemy_MovesSmoothlyAcrossDefaultFrictionGround()
        {
            CreateFlatGround(0f);
            var (playerGo, _, _) = CreateDummyPlayer(new Vector3(0f, 0f, 0f));

            var enemy = SpawnEnemy("Enemies/Enemy_TaroBrute", playerGo.transform.position, 4.0f);
            typeof(EnemyBase).GetField("playerTarget", InstanceNonPublic)?.SetValue(enemy, playerGo.transform);
            typeof(EnemyBase).GetField("skillCooldownTimer", InstanceNonPublic)?.SetValue(enemy, 999f);

            float startX = enemy.transform.position.x;
            float elapsed = 0f;
            while (elapsed < 0.8f)
            {
                typeof(EnemyBase).GetField("skillCooldownTimer", InstanceNonPublic)?.SetValue(enemy, 999f);
                elapsed += Time.deltaTime;
                yield return null;
            }

            float traveled = startX - enemy.transform.position.x;
            Assert.Greater(traveled, 0.35f, $"TaroBrute stalled on default-friction ground (traveled only {traveled:F3}m in 0.8s).");
            Assert.Greater(enemy.transform.position.y, 0.5f, $"TaroBrute sank into ground (y={enemy.transform.position.y:F2}).");

            AssertNoUnexpectedErrorLogs(nameof(BoxColliderEnemy_MovesSmoothlyAcrossDefaultFrictionGround));
        }

        [UnityTest]
        public IEnumerator TuberMaw_BurrowStrike_AfterFlankOrbit_ClosesOntoPlayer_AndHits()
        {
            CreateFlatGround(0f);
            var (playerGo, dmg, _) = CreateDummyPlayer(new Vector3(0f, 0f, 0f));

            var enemy = SpawnEnemy("Enemies/Enemy_TuberMaw", playerGo.transform.position, 2.8f);
            typeof(EnemyBase).GetField("playerTarget", InstanceNonPublic)?.SetValue(enemy, playerGo.transform);
            typeof(EnemyBase).GetField("skillCooldownTimer", InstanceNonPublic)?.SetValue(enemy, 10f);
            typeof(EnemyBase).GetMethod("SyncControllerFromFields", InstanceNonPublic)?.Invoke(enemy, null);

            // Inject lateral FlankOrbit velocity right before Burrow Strike triggers.
            var rb = enemy.GetComponent<Rigidbody>();
            rb.linearVelocity = new Vector3(0f, 0f, 2.5f);
            yield return new WaitForFixedUpdate();

            bool sawBurrow = false;
            float distAtErupt = -1f;
            bool prevBurrowed = false;
            float elapsed = 0f;

            while (elapsed < 3.5f && dmg.HitsReceived == 0)
            {
                bool curBurrowed = enemy.IsBurrowed;
                if (curBurrowed) sawBurrow = true;
                if (prevBurrowed && !curBurrowed)
                {
                    Vector3 d = playerGo.transform.position - enemy.transform.position;
                    d.y = 0f;
                    distAtErupt = d.magnitude;
                }
                prevBurrowed = curBurrowed;
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.IsTrue(sawBurrow, "TuberMaw did not trigger Burrow Strike within 3.5s.");
            if (distAtErupt < 0f)
            {
                Vector3 d = playerGo.transform.position - enemy.transform.position;
                d.y = 0f;
                distAtErupt = d.magnitude;
            }
            Assert.LessOrEqual(distAtErupt, 1.50f, $"TuberMaw erupted too far from player after lateral velocity (dist={distAtErupt:F3}m).");
            Assert.GreaterOrEqual(dmg.HitsReceived, 1, "TuberMaw Burrow Strike failed to hit stationary player.");
            Assert.Greater(enemy.transform.position.y, 0.7f, $"TuberMaw sank into ground after unburrowing (y={enemy.transform.position.y:F2}).");

            AssertNoUnexpectedErrorLogs(nameof(TuberMaw_BurrowStrike_AfterFlankOrbit_ClosesOntoPlayer_AndHits));
        }
    }
}
