using System.Collections;
using FeaturesInteraction;
using UnityEngine;
using UnityEngine.InputSystem;
using FarmBeware.Core.Runtime;
using FeaturesCombat.Core.PureLogic;

public partial class PlayerControl
{
    private readonly CombatInputBuffer _combatInputBuffer = new CombatInputBuffer();
    public PlayerCancelAction CurrentBufferedAction => _combatInputBuffer.PeekValid(Time.time);

    private void SnapFaceMovementOrAimOnAttackStart()
    {
        if (inputVector.sqrMagnitude < 0.01f) return;
        Vector3 moveDir = GetCameraRelativeDirection(inputVector);
        moveDir.y = 0f;
        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion rot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
            transform.rotation = rot;
            if (rb != null) rb.rotation = rot;
        }
    }

    // --- ACTION LOGIC ---

    // Left Mouse / F: 3-hit Light Combo (1-3-4) or Dash Attack while sprinting
    // Right Mouse: Heavy Attack (4-hit chain 1-2-3-4 & branching Heavy Finisher L->H / L->L->H / L->L->L->H)
    private void HandleAttackInput()
    {
        bool hasActiveModal = ResolveHasActiveModal();
        if (isInputLocked || isPlanting || hasActiveModal || UIModalHelper.WasUIInputConsumedThisFrame)
        {
            hasBufferedAttack = false;
            hasBufferedHeavyAttack = false;
            _combatInputBuffer.Clear();
            return;
        }

        bool isPointerOverUI = UnityEngine.EventSystems.EventSystem.current != null &&
                               UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        // 1. Light Attack (Left Click / F) & Heavy Attack (Right Click)
        bool leftPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !isPointerOverUI;
        FeaturesCombat.NightBrawlManager brawlMgr = ResolveNightBrawlManager();
        bool fSkipActive = brawlMgr != null && brawlMgr.CanAcceptIntermissionSkipInput();
        bool fPressed = !fSkipActive && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
        bool lightPressed = leftPressed || fPressed;

        bool heavyPressed = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame && !isPointerOverUI;

        if (playerEquipment == null)
        {
            playerEquipment = GetComponent<PlayerEquipment>();
            if (playerEquipment == null) playerEquipment = gameObject.AddComponent<PlayerEquipment>();
        }

        if (playerEquipment != null && playerEquipment.IsRangedWeaponEquipped)
        {
            HandleRangedSlingshotInput(lightPressed, heavyPressed);
            return;
        }

        // Handle Dodge-End buffered attack cancel (>= 78% dodge completion)
        if (isDodging)
        {
            if (heavyPressed) _combatInputBuffer.Buffer(PlayerCancelAction.HeavyAttack, Time.time);
            else if (lightPressed) _combatInputBuffer.Buffer(PlayerCancelAction.LightAttack, Time.time);

            if (DodgeProgress >= CombatFrameDataSheet.DODGE_END_CANCEL_PROGRESS)
            {
                if (_combatInputBuffer.TryConsume(PlayerCancelAction.HeavyAttack, Time.time) &&
                    playerEquipment != null && playerEquipment.TryPerformHeavyChainAttack())
                {
                    CancelDodgeForCombatTransition();
                    if (attackCoroutine != null) { StopCoroutine(attackCoroutine); }
                    attackCoroutine = StartCoroutine(RoutineHeavyAttack());
                    hasBufferedHeavyAttack = false;
                    hasBufferedAttack = false;
                    return;
                }

                if (_combatInputBuffer.TryConsume(PlayerCancelAction.LightAttack, Time.time) &&
                    playerEquipment != null && playerEquipment.TryPerformAttack())
                {
                    CancelDodgeForCombatTransition();
                    StartLightAttack();
                    hasBufferedAttack = false;
                    hasBufferedHeavyAttack = false;
                    return;
                }
            }
            return;
        }

        // Allow chaining Heavy_Attack1..4 via Right-Click OR Heavy 1-4 -> Light 1 via Left-Click/F
        if (isAttacking && !isLightAttacking)
        {
            if (_currentCombatSubState == PlayerActionState.HeavyAttack && playerEquipment != null)
            {
                BufferAndTryChainAttack(lightPressed, heavyPressed, useBranchingHeavy: false);
                return;
            }

            hasBufferedAttack = false;
            hasBufferedHeavyAttack = false;
            return;
        }

        // --- COMBO ADVANCEMENT / BUFFERING / BRANCHING HEAVY FINISHER DURING LIGHT ATTACK ---
        if (isLightAttacking)
        {
            BufferAndTryChainAttack(lightPressed, heavyPressed, useBranchingHeavy: true);
            return;
        }

        // Clear legacy flags once returned to Idle
        hasBufferedAttack = false;
        hasBufferedHeavyAttack = false;

        bool wantsHeavy = heavyPressed || _combatInputBuffer.TryConsume(PlayerCancelAction.HeavyAttack, Time.time);
        if (wantsHeavy)
        {
            _combatInputBuffer.Clear();
            if (playerEquipment != null && playerEquipment.TryPerformHeavyChainAttack())
            {
                StartCombatAttackCoroutine(MeleeAttackMode.Heavy);
            }
            return;
        }

        bool wantsLight = lightPressed || _combatInputBuffer.TryConsume(PlayerCancelAction.LightAttack, Time.time);
        if (wantsLight)
        {
            _combatInputBuffer.Clear();
            if (isRunning && inputVector.sqrMagnitude >= 0.01f && playerEquipment != null && playerEquipment.TryPerformDashAttack())
            {
                StartCombatAttackCoroutine(MeleeAttackMode.Dash);
                return;
            }

            if (playerEquipment != null && playerEquipment.TryPerformAttack())
            {
                StartLightAttack();
            }
        }
    }

    private void BufferAndTryChainAttack(bool lightPressed, bool heavyPressed, bool useBranchingHeavy)
    {
        if (heavyPressed || lightPressed)
        {
            float bufferWindow = ComputeAttackBufferWindowSec();
            var consume = heavyPressed ? PlayerCancelAction.LightAttack : PlayerCancelAction.HeavyAttack;
            var buffer = heavyPressed ? PlayerCancelAction.HeavyAttack : PlayerCancelAction.LightAttack;
            _combatInputBuffer.TryConsume(consume, Time.time);
            _combatInputBuffer.Buffer(buffer, Time.time, bufferWindow);
            bufferedAttackTime = Time.time;
        }

        hasBufferedAttack = _combatInputBuffer.HasBuffered(PlayerCancelAction.LightAttack, Time.time);
        hasBufferedHeavyAttack = _combatInputBuffer.HasBuffered(PlayerCancelAction.HeavyAttack, Time.time);

        if (hasBufferedHeavyAttack)
        {
            bool started = playerEquipment != null && (useBranchingHeavy
                ? playerEquipment.TryPerformBranchingHeavyFinisher()
                : playerEquipment.TryPerformHeavyChainAttack());
            if (started)
            {
                _combatInputBuffer.TryConsume(PlayerCancelAction.HeavyAttack, Time.time);
                StartCombatAttackCoroutine(MeleeAttackMode.Heavy);
                hasBufferedHeavyAttack = false;
                hasBufferedAttack = false;
                return;
            }
            if (playerEquipment != null && playerEquipment.LastAttackFailedDueToStamina)
            {
                _combatInputBuffer.TryConsume(PlayerCancelAction.HeavyAttack, Time.time);
                hasBufferedHeavyAttack = false;
            }
            else if (useBranchingHeavy)
            {
                return;
            }
        }

        if (hasBufferedAttack)
        {
            if (playerEquipment != null && playerEquipment.TryPerformAttack())
            {
                _combatInputBuffer.TryConsume(PlayerCancelAction.LightAttack, Time.time);
                StartLightAttack();
                hasBufferedAttack = false;
                if (!useBranchingHeavy) hasBufferedHeavyAttack = false;
            }
            else if (playerEquipment != null && playerEquipment.LastAttackFailedDueToStamina)
            {
                _combatInputBuffer.TryConsume(PlayerCancelAction.LightAttack, Time.time);
                hasBufferedAttack = false;
            }
        }
    }

    private void HandleRangedSlingshotInput(bool lightPressed, bool heavyPressed)
    {
        if (isAttacking)
        {
            if (heavyPressed) { hasBufferedHeavyAttack = true; bufferedAttackTime = Time.time; }
            else if (lightPressed) { hasBufferedAttack = true; bufferedAttackTime = Time.time; }
            return;
        }

        bool bufferValid = Time.time - bufferedAttackTime <= 0.35f;
        if (hasBufferedHeavyAttack)
        {
            hasBufferedHeavyAttack = false;
            if (bufferValid && TryFireRangedShot(heavy: true, aimFirst: false)) return;
        }
        if (hasBufferedAttack)
        {
            hasBufferedAttack = false;
            if (bufferValid && TryFireRangedShot(heavy: false, aimFirst: false)) return;
        }

        if (heavyPressed) TryFireRangedShot(heavy: true, aimFirst: true);
        else if (lightPressed) TryFireRangedShot(heavy: false, aimFirst: true);
    }

    private bool TryFireRangedShot(bool heavy, bool aimFirst)
    {
        if (playerEquipment == null) return false;
        if (aimFirst) playerEquipment.ResolveCursorAimDirection(out _);
        bool fired = heavy ? playerEquipment.TryPerformHeavyAttack(1.0f) : playerEquipment.TryPerformAttack();
        if (!fired) return false;
        if (attackCoroutine != null) StopCoroutine(attackCoroutine);
        attackCoroutine = StartCoroutine(RoutineRangedShotRecovery(heavy ? 0.18f : 0.14f));
        return true;
    }

    private IEnumerator RoutineRangedShotRecovery(float lockDuration)
    {
        isAttacking = true;
        isLightAttacking = false;
        _currentCombatSubState = PlayerActionState.RangedRecovery;
        if (animator != null)
        {
            animator.SetBool("IsAttacking", false);
        }

        float elapsed = 0f;
        while (elapsed < lockDuration)
        {
            elapsed += Time.deltaTime;
            if (playerEquipment != null)
            {
                playerEquipment.ResolveCursorAimDirection(out _);
            }
            yield return null;
        }

        isAttacking = false;
        isLightAttacking = false;
        _currentCombatSubState = PlayerActionState.Locomotion;
        attackCoroutine = null;
    }

    private float ComputeAttackBufferWindowSec()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return CombatInputBuffer.DEFAULT_ATTACK_BUFFER_WINDOW;

        var curr = animator.GetCurrentAnimatorStateInfo(0);
        if (!IsAttackState(curr) || curr.normalizedTime < 0.40f)
            return CombatInputBuffer.DEFAULT_ATTACK_BUFFER_WINDOW;

        float targetNorm = playerEquipment != null ? playerEquipment.GetChainReadyNormalizedTime() : PlayerEquipment.EndPoseHoldNormalizedTime;
        float remainingNorm = Mathf.Max(0f, targetNorm - curr.normalizedTime);
        float effectiveSpeed = Mathf.Max(0.5f, animator.speed);
        float remainingSec = (remainingNorm * curr.length) / effectiveSpeed;
        return Mathf.Clamp(remainingSec + 0.18f, CombatInputBuffer.DEFAULT_ATTACK_BUFFER_WINDOW, 0.75f);
    }

    private void SetAnimatorRecoveryBool(bool value)
    {
        isInAttackRecovery = value;
        if (animator != null && HasAnimatorParameter(animator, "InAttackRecovery", AnimatorControllerParameterType.Bool))
        {
            animator.SetBool("InAttackRecovery", value);
        }
    }

    private void SyncAttackRecoveryState(ref bool enteredExpectedState, out bool inRecoveryHold)
    {
        inRecoveryHold = false;
        if (animator == null) return;

        var curr = animator.GetCurrentAnimatorStateInfo(0);
        bool inTrans = animator.IsInTransition(0);
        var next = inTrans ? animator.GetNextAnimatorStateInfo(0) : default;

        float chainReadyNorm = playerEquipment != null ? playerEquipment.GetChainReadyNormalizedTime() : PlayerEquipment.EndPoseHoldNormalizedTime;

        bool expectedNow = playerEquipment != null && playerEquipment.IsAnimatorInExpectedCombatState(curr);
        bool expectedNext = inTrans && playerEquipment != null && playerEquipment.IsAnimatorInExpectedCombatState(next);

        if (expectedNow)
        {
            playerEquipment.NotifyAnimatorEnteredCurrentAttack();
        }

        if (!enteredExpectedState)
        {
            if (expectedNow || expectedNext)
            {
                enteredExpectedState = true;
                if (expectedNow)
                {
                    bool inEndPoseHold = (!inTrans && curr.normalizedTime >= chainReadyNorm) || (inTrans && !IsAttackState(next));
                    SetAnimatorRecoveryBool(inEndPoseHold);
                    inRecoveryHold = inEndPoseHold;
                }
                else
                {
                    SetAnimatorRecoveryBool(false);
                }
            }
            else if (IsAttackState(curr) && curr.normalizedTime >= 0.94f)
            {
                SetAnimatorRecoveryBool(true);
            }
            else if (!IsAttackState(curr))
            {
                SetAnimatorRecoveryBool(false);
            }
            return;
        }

        if (expectedNow)
        {
            bool inEndPoseHold = (!inTrans && curr.normalizedTime >= chainReadyNorm) || (inTrans && !IsAttackState(next));
            SetAnimatorRecoveryBool(inEndPoseHold);
            inRecoveryHold = inEndPoseHold;
        }
        else if (expectedNext)
        {
            SetAnimatorRecoveryBool(false);
        }
        else if (!IsAttackState(curr) && !IsAttackState(next))
        {
            SetAnimatorRecoveryBool(false);
        }
    }

    private bool TryCancelRecoveryIntoMovement(bool inRecoveryHold)
    {
        bool hasValidBufferedAttack = _combatInputBuffer.HasBuffered(PlayerCancelAction.LightAttack, Time.time) ||
                                      _combatInputBuffer.HasBuffered(PlayerCancelAction.HeavyAttack, Time.time);
        if (!hasValidBufferedAttack)
        {
            hasBufferedAttack = false;
            hasBufferedHeavyAttack = false;
        }

        if (!inRecoveryHold || inputVector.magnitude < 0.1f || hasValidBufferedAttack)
        {
            return false;
        }

        playerEquipment?.EndActiveSwingTrailAndHitbox();
        if (animator != null)
        {
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("HeavyAttack");
            SetAnimatorRecoveryBool(false);
            animator.SetBool("IsAttacking", false);
            animator.SetBool("Idle", false);

            bool wantsSprint = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            bool hasStamina = playerStats == null || (!playerStats.IsExhausted && playerStats.currentStamina > 0.5f);
            animator.SetBool("Sprinting", wantsSprint && hasStamina && isGroundedRecently);
        }
        else
        {
            isInAttackRecovery = false;
        }
        return true;
    }

    private enum MeleeAttackMode { Light, Heavy, Dash }

    private void StartCombatAttackCoroutine(MeleeAttackMode mode)
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        attackCoroutine = StartCoroutine(RoutineMeleeAttack(mode));
    }

    private void StartLightAttack() => StartCombatAttackCoroutine(MeleeAttackMode.Light);

    private IEnumerator RoutineHeavyAttack() => RoutineMeleeAttack(MeleeAttackMode.Heavy);

    private IEnumerator RoutineMeleeAttack(MeleeAttackMode mode)
    {
        bool isLight = mode == MeleeAttackMode.Light;
        bool isHeavy = mode == MeleeAttackMode.Heavy;
        bool isDash = mode == MeleeAttackMode.Dash;

        isAttacking = true;
        isLightAttacking = isLight;
        hasBufferedAttack = false;
        if (!isLight) _currentCombatSubState = isDash ? PlayerActionState.DashAttack : PlayerActionState.HeavyAttack;
        if (!isDash) SnapFaceMovementOrAimOnAttackStart();

        bool enteredExpectedState = false;
        if (animator != null)
        {
            animator.SetBool("IsAttacking", true);
            if (!IsAttackState(animator.GetCurrentAnimatorStateInfo(0)))
                SetAnimatorRecoveryBool(false);
        }
        else
        {
            isInAttackRecovery = false;
        }

        float defaultSpeed = isDash ? 1.6f : 1f;
        float atkSpeed = playerEquipment != null ? Mathf.Max(0.5f, playerEquipment.AttackAnimationSpeed) : defaultSpeed;
        CombatActionID defaultAction = isHeavy ? CombatActionID.ChargedThrust : CombatActionID.Light1;
        PlayerMoveFrameData moveData = isDash ? default : CombatFrameDataSheet.GetMove(playerEquipment != null ? playerEquipment.CurrentCombatActionID : defaultAction);
        float startupWait = isDash ? 0f : moveData.StartupSec / atkSpeed;

        bool canceledByMovement = false;
        bool triggeredLunge = false;
        float timer = 0f;

        if (isDash && rb != null)
        {
            rb.linearVelocity = transform.forward * 7.5f + Vector3.up * 0.1f;
        }

        if (isHeavy)
        {
            while (timer < startupWait)
            {
                timer += Time.deltaTime;
                SyncAttackRecoveryState(ref enteredExpectedState, out bool inRecoveryHold);
                if (TryCancelRecoveryIntoMovement(inRecoveryHold))
                {
                    canceledByMovement = true;
                    break;
                }
                yield return null;
            }
            if (!canceledByMovement)
            {
                ApplyAttackMicroLunge(transform.forward, moveData.ForwardLungeSpeed, moveData.LungeDurationSec / atkSpeed);
                triggeredLunge = true;
            }
        }
        else
        {
            yield return null;
        }

        if (!canceledByMovement)
        {
            float maxLock = isDash ? 1.40f / atkSpeed : (isHeavy ? 2.00f / atkSpeed : Mathf.Max(attackLockDuration, 2.10f) / atkSpeed);
            float minLock = isLight ? 0.20f / atkSpeed : 0.25f / atkSpeed;
            while (timer < maxLock)
            {
                timer += Time.deltaTime;
                if (isLight && !triggeredLunge && timer >= startupWait)
                {
                    triggeredLunge = true;
                    ApplyAttackMicroLunge(transform.forward, moveData.ForwardLungeSpeed, moveData.LungeDurationSec / atkSpeed);
                }

                SyncAttackRecoveryState(ref enteredExpectedState, out bool inRecoveryHold);
                if (TryCancelRecoveryIntoMovement(inRecoveryHold))
                {
                    canceledByMovement = true;
                    break;
                }

                if ((enteredExpectedState || timer > minLock) && animator != null &&
                    !IsAttackState(animator.GetCurrentAnimatorStateInfo(0)) &&
                    !IsAttackState(animator.GetNextAnimatorStateInfo(0)))
                {
                    break;
                }
                yield return null;
            }
        }

        isAttacking = false;
        if (isLight) isLightAttacking = false;
        SetAnimatorRecoveryBool(false);
        if (!isDash)
        {
            hasBufferedAttack = false;
            hasBufferedHeavyAttack = false;
            _combatInputBuffer.Clear();
        }
        if (!isLight) _currentCombatSubState = PlayerActionState.Locomotion;
        attackCoroutine = null;
        playerEquipment?.NotifyAnimatorEnteredCurrentAttack();
        if (isDash || !canceledByMovement)
        {
            playerEquipment?.CombatStateMachine?.ResetToIdle();
        }
        if (animator != null)
        {
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("HeavyAttack");
            animator.SetBool("IsAttacking", false);
        }
    }

    private IEnumerator RoutineSkillAttack()
    {
        isAttacking = true;
        isLightAttacking = false;
        hasBufferedAttack = false;
        isSkillLeaping = true;
        if (animator != null) animator.SetBool("IsAttacking", true);

        float atkSpeed = playerEquipment != null ? Mathf.Max(0.5f, playerEquipment.AttackAnimationSpeed) : 1.6f;
        Vector3 forwardDir = transform.forward;
        float windupDuration = 0.25f / atkSpeed;
        float elapsed = 0f;
        while (elapsed < windupDuration)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = forwardDir * leapForwardImpulse + Vector3.up * leapUpwardImpulse;
            if (leapUpwardImpulse > 0.5f) BeginAirborneLaunch(JumpLockoutDuration);
        }

        float impactTime = 1.14f / atkSpeed;
        while (elapsed < impactTime)
        {
            elapsed += Time.fixedDeltaTime;
            if (rb != null && !rb.isKinematic)
                rb.linearVelocity = new Vector3(forwardDir.x * leapForwardImpulse, rb.linearVelocity.y, forwardDir.z * leapForwardImpulse);
            yield return new WaitForFixedUpdate();
        }

        isSkillLeaping = false;
        if (rb != null && !rb.isKinematic) rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);

        float totalLock = 1.35f / atkSpeed;
        while (elapsed < totalLock)
        {
            elapsed += Time.deltaTime;
            if (animator != null && !IsAttackState(animator.GetCurrentAnimatorStateInfo(0)) && !IsAttackState(animator.GetNextAnimatorStateInfo(0)))
                break;
            yield return null;
        }

        isAttacking = false;
        isLightAttacking = false;
        isSkillLeaping = false;
        _currentCombatSubState = PlayerActionState.Locomotion;
        attackCoroutine = null;
        if (animator != null) animator.SetBool("IsAttacking", false);
    }

    /// <summary>
    /// Deterministically aborts any active combat swing, skill leap, or dash attack.
    /// </summary>
    public void CancelActiveCombatAction()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        isAttacking = false;
        isLightAttacking = false;
        isSkillLeaping = false;
        _lungeTimer = 0f;
        SetAnimatorRecoveryBool(false);
        hasBufferedAttack = false;
        hasBufferedHeavyAttack = false;
        _combatInputBuffer.Clear();
        _currentCombatSubState = PlayerActionState.Locomotion;
        playerEquipment?.CancelActiveAttackSwing();
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("HeavyAttack");
            if (!animator.GetBool("Driving"))
            {
                animator.SetBool("IsAttacking", false);
            }
        }
    }

    private bool IsAttackState(AnimatorStateInfo info)
    {
        return info.IsName("attack") ||
               info.IsName("Attack_Combo1") ||
               info.IsName("Attack_Combo2") ||
               info.IsName("Attack_Combo3") ||
               info.IsName("Attack_Combo4") ||
               info.IsName("Attack_Heavy") ||
               info.IsName("Heavy_Attack1") ||
               info.IsName("Heavy_Attack2") ||
               info.IsName("Heavy_Attack3") ||
               info.IsName("Heavy_Attack4") ||
               info.IsName("Attack_Skill");
    }
}
