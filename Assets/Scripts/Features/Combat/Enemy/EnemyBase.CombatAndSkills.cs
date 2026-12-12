using System;
using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Core.PureLogic;

namespace FeaturesCombat
{
    public partial class EnemyBase
    {
        private static readonly Action<EnemyBase>[] SkillDispatchTable =
        {
            enemy => enemy.StartCoroutine(enemy.RoutineBurrowStrike()),      // 0: TuberMaw
            enemy => enemy.StartCoroutine(enemy.RoutineTrackingBeam()),      // 1: CyclopsTuberMaw
            enemy => enemy.StartCoroutine(enemy.RoutineRootGuard()),         // 2: TaroBrute
            enemy => enemy.ExecuteColossusSlamOrReleaseToken(),              // 3: TaroColossus
            enemy => enemy.StartCoroutine(enemy.RoutineKernelShot()),        // 4: CornMusketeer
            enemy => enemy.StartCoroutine(enemy.RoutineCornHeavensFall())    // 5: TheRanger
        };

        private void ExecuteColossusSlamOrReleaseToken()
        {
            if (_cachedAirborneAbility == null) _cachedAirborneAbility = GetComponent<ColossusAirborneAbility>();
            if (_cachedAirborneAbility == null) StartCoroutine(RoutineAirborneSlam());
            else ReleaseEntityToken(false);
        }

        private static readonly int LaserBaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LaserColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock _laserSightMpb;

        private void SetLaserSightColor(Color color)
        {
            if (laserSightLine == null || laserSightLine.sharedMaterial == null) return;

            laserSightLine.startColor = color;
            laserSightLine.endColor = color;

            if (_laserSightMpb == null)
            {
                _laserSightMpb = new MaterialPropertyBlock();
            }

            laserSightLine.GetPropertyBlock(_laserSightMpb);
            _laserSightMpb.SetColor(LaserBaseColorId, color);
            _laserSightMpb.SetColor(LaserColorId, color);
            laserSightLine.SetPropertyBlock(_laserSightMpb);
        }

        private void CompleteAttackRoutine(bool isRanged, bool clampSkillCooldown, float extraAttackDelay = 0f)
        {
            IsInRecoveryPunishWindow = false;
            IsTrackingLocked = false;
            CurrentWindupProgress = 0f;
            isPerformingSkill = false;
            lastAttackTime = Time.time + extraAttackDelay;
            _combatController.StampAttackTime(lastAttackTime);
            if (clampSkillCooldown)
            {
                _combatController.ClampSkillCooldownAfterAttack(GetSkillCooldown());
                skillCooldownTimer = _combatController.SkillCooldownTimer;
            }
            ReleaseEntityToken(isRanged);
        }

        private void TryPerformAttack(float distToPlayer = -1f)
        {
            if (Time.time - lastAttackTime < (1f / Mathf.Max(0.1f, attackRate))) return;
            if (isPerformingSkill) return;

            if (distToPlayer < 0f && playerTarget != null)
            {
                Vector3 toTarget = playerTarget.position - transform.position;
                toTarget.y = 0f;
                distToPlayer = toTarget.magnitude;
            }

            bool isRanged = EnemyArchetypeCatalog.IsRangedArchetype(enemyType);
            AttackTokenDispatcher dispatcher = ResolveTokenDispatcher();
            if (dispatcher != null)
            {
                AttackTokenPriority priority = isBoss ? AttackTokenPriority.Boss : AttackTokenPriority.Minion;
                if (!dispatcher.TryAcquireToken(gameObject.GetInstanceID(), isRanged, Time.time, 2.8f, priority, distToPlayer, isCommitted: true))
                {
                    return;
                }
            }

            if (enemyType == EnemyType.CornMusketeer) StartCoroutine(RoutineCornMusketeerAttack());
            else if (enemyType == EnemyType.TheRanger) StartCoroutine(RoutineTheRangerAttack());
            else StartCoroutine(RoutineMeleeTelegraphedAttack());
        }

        /// <summary>
        /// Telegraphed melee attack driven by EnemyCombatProfile.
        /// Rotates only during the tracking window; locks strike heading cleanly at TrackingCutoffRatio.
        /// </summary>
        private IEnumerator RoutineMeleeTelegraphedAttack()
        {
            isPerformingSkill = true;
            currentTacticalState = MonsterTacticalState.TelegraphAttack;
            EnsureTelegraphElements();

            EnemyCombatProfile profile = EnemyCombatProfile.GetProfile(enemyType);
            IsTrackingLocked = false;
            IsInRecoveryPunishWindow = false;
            CurrentWindupProgress = 0f;
            Vector3 lockedDir = transform.forward;
            lockedDir.y = 0f;
            LockedStrikeDirection = lockedDir.sqrMagnitude > 0.001f ? lockedDir.normalized : Vector3.forward;

            RequestStopMovement(preserveVerticalVelocity: false);

            PoiseTracker poise = _combatController.Poise;
            if (profile.WindupSuperArmor) poise.IsSuperArmorActive = true;

            float windupDuration = profile.WindupDurationSec;
            float telegraphHitRange = attackRange + 0.55f;
            if (combatTelegraph != null)
            {
                combatTelegraph.SetColors(new Color(1.8f, 0.35f, 0.1f, 0.95f), new Color(1.0f, 0.25f, 0.05f, 0.35f));
                combatTelegraph.StartCharge(windupDuration, telegraphHitRange);
            }

            if (meshRenderer != null) SetRendererColor(new Color(1f, 0.50f, 0.18f));

            float windupTimer = 0f;
            while (windupTimer < windupDuration)
            {
                windupTimer += Time.deltaTime;
                bool stillTracking = EnemyCombatProfile.EvaluateWindupTracking(profile, windupTimer, out bool lockedNow, out float normProg);
                CurrentWindupProgress = normProg;

                if (stillTracking)
                {
                    if (playerTarget != null) LookAtTarget(playerTarget.position);
                    Vector3 flatFwd = transform.forward;
                    flatFwd.y = 0f;
                    if (flatFwd.sqrMagnitude > 0.001f) LockedStrikeDirection = flatFwd.normalized;
                }
                else if (!IsTrackingLocked && lockedNow)
                {
                    IsTrackingLocked = true;
                    if (combatTelegraph != null)
                    {
                        combatTelegraph.SetColors(new Color(2.2f, 0.12f, 0.08f, 1.0f), new Color(1.3f, 0.15f, 0.05f, 0.55f));
                    }
                    if (meshRenderer != null) SetRendererColor(new Color(1.3f, 0.22f, 0.08f));
                }

                yield return null;
            }

            if (LockedStrikeDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(LockedStrikeDirection, Vector3.up);
            }
            if (meshRenderer != null) SetRendererColor(originalColor);
            if (combatTelegraph != null) combatTelegraph.Hide();

            if (playerTarget != null && !NightBrawlManager.IsInsideHouse(playerTarget.position))
            {
                Vector3 toPlayer = playerTarget.position - transform.position;
                toPlayer.y = 0f;
                float currentDist = toPlayer.magnitude;
                float dot = (currentDist > 0.01f) ? Vector3.Dot(LockedStrikeDirection, toPlayer.normalized) : 1f;

                if (currentDist <= telegraphHitRange && (dot >= profile.HitboxConeDot || currentDist <= 0.75f))
                {
                    Vector3 enemyChest = transform.position + Vector3.up * 1f;
                    Vector3 playerChest = playerTarget.position + Vector3.up * 1f;
                    bool isBlockedByWall = NonAllocPhysics.IsLineOfSightBlocked(enemyChest, playerChest, ResolvePlayerCollider(), gameObject, 0);

                    if (isBlockedByWall)
                    {
                        SpawnFloatingText(transform.position + Vector3.up * 1.6f, "Blocked!", new Color(0.7f, 0.7f, 0.7f, 0.85f));
                    }
                    else
                    {
                        IDamageable playerDamageable = ResolvePlayerDamageable();
                        if (playerDamageable != null && !playerDamageable.IsDead)
                        {
                            playerDamageable.TakeDamage(contactDamage, playerTarget.position + Vector3.up * 1f, LockedStrikeDirection);
                        }
                    }
                }
                else
                {
                    SpawnFloatingText(transform.position + Vector3.up * 1.6f, "Miss!", new Color(0.85f, 0.85f, 0.85f, 0.8f));
                }
            }

            IsInRecoveryPunishWindow = true;
            poise.IsSuperArmorActive = poise.HasInnateSuperArmor;
            yield return new WaitForSeconds(profile.RecoveryPunishSec);

            CompleteAttackRoutine(isRanged: false, clampSkillCooldown: true);
        }

        private IEnumerator RoutineCornMusketeerAttack()
        {
            isPerformingSkill = true;
            currentTacticalState = MonsterTacticalState.TelegraphAttack;
            EnsureTelegraphElements();
            RequestStopMovement(preserveVerticalVelocity: false);

            if (laserSightLine != null)
            {
                laserSightLine.enabled = true;
                SetLaserSightColor(new Color(1f, 0.85f, 0.1f, 0.75f));
            }

            Collider myCol = ResolveMyCollider();
            float feetY = myCol != null ? myCol.bounds.min.y : (transform.position.y - 1.4f);
            Vector3 muzzlePos = transform.position + transform.forward * 0.6f;
            muzzlePos.y = feetY + 1.0f;

            Vector3 aimDir = transform.forward;
            aimDir.y = 0f;
            aimDir = aimDir.sqrMagnitude < 0.001f ? Vector3.forward : aimDir.normalized;

            float aimTimer = 0f;
            bool lockApplied = false;
            while (aimTimer < 0.55f)
            {
                aimTimer += Time.deltaTime;
                if (aimTimer <= 0.40f)
                {
                    if (playerTarget != null)
                    {
                        LookAtTarget(playerTarget.position);
                        feetY = myCol != null ? myCol.bounds.min.y : (transform.position.y - 1.4f);
                        muzzlePos = transform.position + transform.forward * 0.6f;
                        muzzlePos.y = feetY + 1.0f;

                        Collider playerCol = ResolvePlayerCollider();
                        Vector3 targetPos = playerCol != null ? playerCol.bounds.center : (playerTarget.position + Vector3.up * 1.0f);
                        Vector3 toTarget = targetPos - muzzlePos;
                        if (toTarget.sqrMagnitude > 0.001f) aimDir = toTarget.normalized;

                        if (laserSightLine != null)
                        {
                            laserSightLine.SetPosition(0, muzzlePos);
                            laserSightLine.SetPosition(1, targetPos);
                        }
                    }
                }
                else if (laserSightLine != null)
                {
                    if (!lockApplied)
                    {
                        lockApplied = true;
                        SetLaserSightColor(new Color(1f, 0.25f, 0.1f, 0.95f));
                    }
                    laserSightLine.SetPosition(0, muzzlePos);
                    laserSightLine.SetPosition(1, muzzlePos + aimDir * attackRange);
                }

                yield return null;
            }

            if (laserSightLine != null) laserSightLine.enabled = false;

            int shotDamage = contactDamage > 0 ? contactDamage : 15;
            FeaturesCombat.Projectiles.CombatProjectile.Spawn(
                gameObject, muzzlePos, aimDir, shotDamage, 13.5f, new Color(1f, 0.85f, 0.15f));

            if (rb != null && !rb.isKinematic) RequestImpulse(-aimDir * 2.5f);

            yield return new WaitForSeconds(0.2f);
            CompleteAttackRoutine(isRanged: true, clampSkillCooldown: true);
        }

        private IEnumerator RoutineTheRangerAttack()
        {
            isPerformingSkill = true;
            currentTacticalState = MonsterTacticalState.TelegraphAttack;
            EnsureTelegraphElements();

            EnemyCombatProfile profile = EnemyCombatProfile.GetProfile(EnemyType.TheRanger);
            IsTrackingLocked = false;
            IsInRecoveryPunishWindow = false;
            CurrentWindupProgress = 0f;
            RequestStopMovement(preserveVerticalVelocity: false);

            if (laserSightLine != null)
            {
                laserSightLine.enabled = true;
                SetLaserSightColor(new Color(1f, 0.85f, 0.1f, 0.8f));
            }

            Collider myCol = ResolveMyCollider();
            float feetY = myCol != null ? myCol.bounds.min.y : (transform.position.y - 1.4f);
            Vector3 muzzlePos = transform.position + transform.forward * 0.8f;
            muzzlePos.y = feetY + 1.2f;

            Vector3 aimDir = transform.forward;
            float aimTimer = 0f;
            while (aimTimer < profile.WindupDurationSec)
            {
                aimTimer += Time.deltaTime;
                bool stillTracking = EnemyCombatProfile.EvaluateWindupTracking(profile, aimTimer, out bool lockedNow, out float normProg);
                CurrentWindupProgress = normProg;

                if (stillTracking)
                {
                    if (playerTarget != null)
                    {
                        LookAtTarget(playerTarget.position);
                        feetY = myCol != null ? myCol.bounds.min.y : (transform.position.y - 1.4f);
                        muzzlePos = transform.position + transform.forward * 0.8f;
                        muzzlePos.y = feetY + 1.2f;

                        Collider playerCol = ResolvePlayerCollider();
                        Vector3 targetPos = playerCol != null ? playerCol.bounds.center : (playerTarget.position + Vector3.up * 1.0f);
                        Vector3 toTarget = targetPos - muzzlePos;
                        if (toTarget.sqrMagnitude > 0.001f)
                        {
                            aimDir = toTarget.normalized;
                            LockedStrikeDirection = aimDir;
                        }

                        if (laserSightLine != null)
                        {
                            laserSightLine.SetPosition(0, muzzlePos);
                            laserSightLine.SetPosition(1, targetPos);
                        }
                    }
                }
                else if (!IsTrackingLocked && lockedNow)
                {
                    IsTrackingLocked = true;
                    if (laserSightLine != null)
                    {
                        SetLaserSightColor(new Color(1f, 0.18f, 0.08f, 0.98f));
                        laserSightLine.SetPosition(0, muzzlePos);
                        laserSightLine.SetPosition(1, muzzlePos + aimDir * attackRange);
                    }
                }
                yield return null;
            }

            if (laserSightLine != null) laserSightLine.enabled = false;

            FeaturesCombat.Projectiles.CombatProjectile.Spawn(
                gameObject, muzzlePos, aimDir, contactDamage, 16.0f, new Color(1f, 0.35f, 0.1f));

            IsInRecoveryPunishWindow = true;
            yield return new WaitForSeconds(profile.RecoveryPunishSec);
            CompleteAttackRoutine(isRanged: true, clampSkillCooldown: true);
        }

        private float GetSkillCooldown() => EnemyArchetypeCatalog.GetSkillCooldown(enemyType);

        private void TryExecuteSkill(float distToPlayer)
        {
            bool isDefensiveSkill = EnemyArchetypeCatalog.IsDefensiveSkillArchetype(enemyType);
            bool isRanged = EnemyArchetypeCatalog.IsRangedArchetype(enemyType);
            AttackTokenDispatcher dispatcher = ResolveTokenDispatcher();

            if (!isDefensiveSkill && dispatcher != null)
            {
                AttackTokenPriority priority = isBoss ? AttackTokenPriority.Boss : AttackTokenPriority.Minion;
                if (!dispatcher.TryAcquireToken(gameObject.GetInstanceID(), isRanged, Time.time, 3.2f, priority, distToPlayer, isCommitted: true))
                {
                    return;
                }
            }

            _combatController.ConsumeSkillCooldown();
            skillCooldownTimer = 0f;

            int idx = (int)enemyType;
            if ((uint)idx < (uint)SkillDispatchTable.Length)
            {
                SkillDispatchTable[idx](this);
            }
        }

        private IEnumerator RoutineRetreatAndHeal()
        {
            isRetreatingAndHealing = true;
            isPerformingSkill = true;
            lastRetreatHealTime = Time.time;
            _combatController.StampRetreatHealTime(lastRetreatHealTime);

            float retreatTimer = 0f;
            while (retreatTimer < maxRetreatDuration && !IsDead)
            {
                retreatTimer += Time.deltaTime;
                if (playerTarget == null) FindPlayerTarget();

                if (playerTarget != null)
                {
                    Vector3 awayFromPlayer = transform.position - playerTarget.position;
                    awayFromPlayer.y = 0f;
                    if (awayFromPlayer.magnitude >= retreatSafeDistance) break;

                    Vector3 fleeDir = awayFromPlayer.normalized;
                    if (fleeDir.sqrMagnitude < 0.001f) fleeDir = -transform.forward;

                    Vector3 moveDir = ApplyObstacleAvoidance(fleeDir);
                    if (NightBrawlManager.IsInsideHouse(transform.position + moveDir * 0.5f))
                    {
                        Vector3 safeOutdoor = NightBrawlManager.GetNearestOutdoorPosition(transform.position, 1.5f);
                        moveDir = (safeOutdoor - transform.position).normalized;
                    }

                    if (rb != null)
                    {
                        RequestHorizontalVelocity(new Vector3(moveDir.x * (moveSpeed * 1.35f), 0f, moveDir.z * (moveSpeed * 1.35f)), 0f, instant: true);
                    }

                    if (moveDir.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), Time.deltaTime * 12f);
                    }
                }
                yield return null;
            }

            if (IsDead)
            {
                isRetreatingAndHealing = false;
                isPerformingSkill = false;
                yield break;
            }

            RequestStopMovement(preserveVerticalVelocity: true);

            int healRecovered = Mathf.Max(0, retreatHealTargetHealth - currentHealth);
            SpawnFloatingText(transform.position + Vector3.up * 1.5f, $"+{healRecovered} HP (Recovered)", new Color(0.2f, 1f, 0.4f));

            if (meshRenderer != null) SetRendererColor(new Color(0.25f, 1f, 0.45f));
            yield return new WaitForSeconds(0.7f);
            if (meshRenderer != null) SetRendererColor(originalColor);

            if (!IsDead)
            {
                SyncControllerFromFields();
                if (_combatController.HealToTarget(retreatHealTargetHealth) > 0)
                {
                    SyncFieldsFromController();
                    OnHealthChanged?.Invoke(currentHealth, maxHealth);
                }
            }

            yield return new WaitForSeconds(0.2f);
            isRetreatingAndHealing = false;
            isPerformingSkill = false;
            lastAttackTime = Time.time + 0.5f;
        }

        private IEnumerator RoutineBurrowStrike()
        {
            isPerformingSkill = true;
            isBurrowed = true;
            EnsureTelegraphElements();

            Vector3 startScale = transform.localScale;
            transform.localScale = new Vector3(startScale.x, 0.1f, startScale.z);

            float timer = 0f;
            while (timer < 1.2f)
            {
                timer += Time.deltaTime;
                if (playerTarget != null)
                {
                    Vector3 burrowDest = playerTarget.position;
                    if (NightBrawlManager.IsInsideHouse(burrowDest))
                    {
                        burrowDest = NightBrawlManager.GetNearestOutdoorPosition(burrowDest, 2.0f);
                    }
                    transform.position = Vector3.MoveTowards(transform.position, burrowDest, (moveSpeed * 1.8f) * Time.deltaTime);

                    Vector3 diff = burrowDest - transform.position;
                    diff.y = 0f;
                    if (diff.magnitude <= 1.2f) break;
                }
                yield return null;
            }

            if (rb != null) rb.position = transform.position;
            RequestStopMovement(preserveVerticalVelocity: false);

            const float telegraphDuration = 0.55f;
            const float eruptionRadius = 2.4f;
            if (combatTelegraph != null) combatTelegraph.StartCharge(telegraphDuration, eruptionRadius);

            if (playerTarget != null && Vector3.Distance(transform.position, playerTarget.position) <= 4.0f)
            {
                SpawnFloatingText(transform.position + Vector3.up * 0.5f, "Erupting!", new Color(1f, 0.35f, 0.1f));
            }

            float chargeTimer = 0f;
            while (chargeTimer < telegraphDuration)
            {
                chargeTimer += Time.deltaTime;
                yield return null;
            }

            transform.localScale = startScale;
            isBurrowed = false;
            if (combatTelegraph != null) combatTelegraph.Hide();
            if (rb != null) rb.position = transform.position;
            RequestStopMovement(preserveVerticalVelocity: false);
            Physics.SyncTransforms();

            if (playerTarget != null && !NightBrawlManager.IsInsideHouse(playerTarget.position) && Vector3.Distance(transform.position, playerTarget.position) <= eruptionRadius)
            {
                Vector3 enemyChest = transform.position + Vector3.up * 1f;
                Vector3 playerChest = playerTarget.position + Vector3.up * 1f;
                if (!NonAllocPhysics.IsLineOfSightBlocked(enemyChest, playerChest, ResolvePlayerCollider(), gameObject, 0))
                {
                    IDamageable target = ResolvePlayerDamageable();
                    if (target != null) target.TakeDamage(contactDamage + 10, playerTarget.position, Vector3.up);
                }
            }

            yield return new WaitForSeconds(0.35f);
            CompleteAttackRoutine(isRanged: false, clampSkillCooldown: false, extraAttackDelay: 0.6f);
        }

        private IEnumerator RoutineTrackingBeam()
        {
            isPerformingSkill = true;
            EnsureTelegraphElements();
            IsTrackingLocked = false;
            CurrentWindupProgress = 0f;

            Vector3 eyeOrigin = transform.position + Vector3.up * 0.5f;
            Vector3 shootDir = transform.forward;
            if (laserSightLine != null)
            {
                laserSightLine.enabled = true;
                SetLaserSightColor(new Color(1f, 0.85f, 0.1f, 0.8f));
            }

            float charge = 0f;
            const float totalCharge = 1.0f;
            const float lockTime = 0.65f;
            while (charge < totalCharge)
            {
                charge += Time.deltaTime;
                CurrentWindupProgress = Mathf.Clamp01(charge / totalCharge);
                eyeOrigin = transform.position + Vector3.up * 0.5f;

                if (charge <= lockTime)
                {
                    if (playerTarget != null)
                    {
                        LookAtTarget(playerTarget.position);
                        Vector3 targetChest = playerTarget.position + Vector3.up * 1.0f;
                        Vector3 toTarget = targetChest - eyeOrigin;
                        if (toTarget.sqrMagnitude > 0.001f) shootDir = toTarget.normalized;
                        LockedStrikeDirection = shootDir;
                        if (laserSightLine != null)
                        {
                            laserSightLine.SetPosition(0, eyeOrigin);
                            laserSightLine.SetPosition(1, targetChest);
                        }
                    }
                }
                else if (!IsTrackingLocked)
                {
                    IsTrackingLocked = true;
                    if (laserSightLine != null)
                    {
                        SetLaserSightColor(new Color(1f, 0.18f, 0.08f, 0.98f));
                        laserSightLine.SetPosition(0, eyeOrigin);
                        laserSightLine.SetPosition(1, eyeOrigin + shootDir * 16f);
                    }
                }
                yield return null;
            }

            if (laserSightLine != null) laserSightLine.enabled = false;

            int hitCount = Physics.RaycastNonAlloc(eyeOrigin, shootDir, _beamHitsBuffer, 20f, ~0, QueryTriggerInteraction.Ignore);
            int closestIdx = -1;
            float closestDist = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _beamHitsBuffer[i].collider;
                if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;
                if (_beamHitsBuffer[i].distance < closestDist)
                {
                    closestDist = _beamHitsBuffer[i].distance;
                    closestIdx = i;
                }
            }

            if (closestIdx >= 0)
            {
                RaycastHit hit = _beamHitsBuffer[closestIdx];
                IDamageable target = hit.collider.GetComponent<IDamageable>();
                if (target == null) target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null && hit.collider.CompareTag("Player") && !NightBrawlManager.IsInsideHouse(hit.point))
                {
                    int scaledBeamDamage = Mathf.Max(1, Mathf.RoundToInt(25f * _dayDamageScale));
                    target.TakeDamage(scaledBeamDamage, hit.point, shootDir);
                }
            }

            IsInRecoveryPunishWindow = true;
            yield return new WaitForSeconds(0.5f);
            CompleteAttackRoutine(isRanged: false, clampSkillCooldown: false, extraAttackDelay: 0.6f);
        }

        private IEnumerator RoutineRootGuard()
        {
            isPerformingSkill = true;
            isRootGuarded = true;
            armor = Mathf.RoundToInt(originalArmor * 1.5f);
            SyncControllerFromFields();

            SpawnFloatingText(transform.position + Vector3.up * 1.8f, "Root Guard (+50% Armor)", new Color(0.4f, 0.9f, 0.4f));

            yield return new WaitForSeconds(6f);

            armor = originalArmor;
            isRootGuarded = false;
            isPerformingSkill = false;
            lastAttackTime = Time.time + 0.5f;
            SyncControllerFromFields();
        }

        private IEnumerator RoutineAirborneSlam()
        {
            isPerformingSkill = true;
            EnsureTelegraphElements();
            IsTrackingLocked = false;

            Vector3 groundPos = transform.position;
            transform.position = groundPos + Vector3.up * 12f;

            yield return new WaitForSeconds(0.90f);

            Vector3 slamTarget = playerTarget != null ? playerTarget.position : groundPos;
            if (NightBrawlManager.IsInsideHouse(slamTarget))
            {
                slamTarget = NightBrawlManager.GetNearestOutdoorPosition(slamTarget, 2.5f);
            }
            IsTrackingLocked = true;
            if (combatTelegraph != null)
            {
                combatTelegraph.transform.position = slamTarget + Vector3.up * 0.05f;
                combatTelegraph.SetColors(new Color(2.2f, 0.12f, 0.08f, 1.0f), new Color(1.3f, 0.15f, 0.05f, 0.50f));
                combatTelegraph.StartCharge(0.60f, 4.0f);
            }

            yield return new WaitForSeconds(0.60f);

            if (combatTelegraph != null)
            {
                combatTelegraph.Hide();
                combatTelegraph.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            }

            transform.position = slamTarget;
            if (rb != null) rb.position = slamTarget;
            RequestStopMovement(preserveVerticalVelocity: false);
            Physics.SyncTransforms();

            if (playerTarget != null && !NightBrawlManager.IsInsideHouse(playerTarget.position) && Vector3.Distance(transform.position, playerTarget.position) <= 4f)
            {
                Vector3 enemyChest = transform.position + Vector3.up * 1f;
                Vector3 playerChest = playerTarget.position + Vector3.up * 1f;
                if (!NonAllocPhysics.IsLineOfSightBlocked(enemyChest, playerChest, ResolvePlayerCollider(), gameObject, 0))
                {
                    IDamageable target = ResolvePlayerDamageable();
                    if (target != null)
                    {
                        int scaledSlamDamage = Mathf.Max(1, Mathf.RoundToInt(35f * _dayDamageScale));
                        target.TakeDamage(scaledSlamDamage, slamTarget, Vector3.up);
                    }
                }
            }

            IsInRecoveryPunishWindow = true;
            yield return new WaitForSeconds(0.6f);
            CompleteAttackRoutine(isRanged: false, clampSkillCooldown: false, extraAttackDelay: 0.8f);
        }

        private IEnumerator RoutineKernelShot()
        {
            isPerformingSkill = true;
            EnsureTelegraphElements();
            SpawnFloatingText(transform.position + Vector3.up * 2f, "Kernel Burst!", new Color(1f, 0.8f, 0.2f));

            yield return new WaitForSeconds(0.4f);

            Collider myCol = ResolveMyCollider();
            for (int i = 0; i < 3; i++)
            {
                if (playerTarget != null && !NightBrawlManager.IsInsideHouse(playerTarget.position))
                {
                    LookAtTarget(playerTarget.position);
                    float feetY = myCol != null ? myCol.bounds.min.y : (transform.position.y - 1.4f);
                    Vector3 muzzlePos = transform.position + transform.forward * 0.6f;
                    muzzlePos.y = feetY + 1.0f;

                    Collider playerCol = ResolvePlayerCollider();
                    Vector3 targetPos = playerCol != null ? playerCol.bounds.center : (playerTarget.position + Vector3.up * 1.0f);
                    Vector3 toTarget = targetPos - muzzlePos;
                    Vector3 aimDir = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;

                    int burstDamage = contactDamage > 0 ? contactDamage : 15;
                    FeaturesCombat.Projectiles.CombatProjectile.Spawn(
                        gameObject, muzzlePos, aimDir, burstDamage, 14.5f, new Color(1f, 0.65f, 0.1f));

                    if (rb != null && !rb.isKinematic) RequestImpulse(-aimDir * 1.8f);
                }
                yield return new WaitForSeconds(0.14f);
            }

            yield return new WaitForSeconds(0.3f);
            CompleteAttackRoutine(isRanged: true, clampSkillCooldown: false, extraAttackDelay: 0.6f);
        }

        private IEnumerator RoutineCornHeavensFall()
        {
            isPerformingSkill = true;
            EnsureTelegraphElements();
            IsTrackingLocked = false;
            SpawnFloatingText(transform.position + Vector3.up * 2f, "Heavens Fall!", new Color(1f, 0.6f, 0.2f));

            yield return new WaitForSeconds(0.65f);

            Vector3 impactPos = playerTarget != null ? playerTarget.position : transform.position;
            const float blastRadius = 3.0f;
            IsTrackingLocked = true;
            if (combatTelegraph != null)
            {
                combatTelegraph.transform.position = impactPos + Vector3.up * 0.05f;
                combatTelegraph.SetColors(new Color(2.2f, 0.12f, 0.08f, 1.0f), new Color(1.3f, 0.15f, 0.05f, 0.50f));
                combatTelegraph.StartCharge(0.55f, blastRadius);
            }

            yield return new WaitForSeconds(0.55f);

            if (combatTelegraph != null)
            {
                combatTelegraph.Hide();
                combatTelegraph.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            }

            if (playerTarget != null && !NightBrawlManager.IsInsideHouse(playerTarget.position))
            {
                Vector3 toPlayer = playerTarget.position - impactPos;
                toPlayer.y = 0f;
                if (toPlayer.magnitude <= blastRadius)
                {
                    IDamageable target = ResolvePlayerDamageable();
                    if (target != null)
                    {
                        int scaledAirborneDamage = Mathf.Max(1, Mathf.RoundToInt(30f * _dayDamageScale));
                        target.TakeDamage(scaledAirborneDamage, impactPos, Vector3.down);
                    }
                }
            }

            IsInRecoveryPunishWindow = true;
            yield return new WaitForSeconds(0.5f);
            CompleteAttackRoutine(isRanged: true, clampSkillCooldown: false, extraAttackDelay: 0.8f);
        }
    }
}
