using System.Collections;
using FeaturesInteraction;
using UnityEngine;
using UnityEngine.InputSystem;
using FarmBeware.Core.Runtime;
using FarmBeware.Player.Core;

public partial class PlayerControl
{
    /// <summary>
    /// Immediately cancels a planting or watering action when the player presses movement input.
    /// </summary>
    public void CancelFarmAction()
    {
        if (farmActionRoutine != null)
        {
            StopCoroutine(farmActionRoutine);
            farmActionRoutine = null;
        }
        isPlanting = false;
        if (animator != null)
        {
            animator.ResetTrigger("Watering");
            animator.ResetTrigger("PlantSeed");
            animator.SetBool("Idle", false);
        }
    }

    /// <summary>
    /// Triggers the planting animation contextually (e.g., when interacting with a FarmlandTile).
    /// </summary>
    public void TriggerPlantAnimation()
    {
        if (isPlanting || isAttacking) return;
        if (farmActionRoutine != null) StopCoroutine(farmActionRoutine);
        farmActionRoutine = StartCoroutine(RoutinePlantSeed());
    }

    /// <summary>
    /// Triggers the crop harvesting animation.
    /// </summary>
    public void TriggerHarvestAnimation()
    {
        if (isPlanting || isAttacking) return;
        if (farmActionRoutine != null) StopCoroutine(farmActionRoutine);
        farmActionRoutine = StartCoroutine(RoutinePlantSeed());
    }

    private IEnumerator RoutinePlantSeed()
    {
        isPlanting = true;
        inputVector = Vector3.zero;

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
        }

        if (animator != null)
        {
            animator.SetTrigger("PlantSeed");
            animator.SetFloat("Vel", 0f);
            animator.SetBool("Idle", true);
            animator.SetBool("Sprinting", false);
        }

        // Wait one frame for the Animator transition into PlantSeed to begin
        yield return null;

        float timer = 0f;
        while (timer < plantDuration)
        {
            timer += Time.deltaTime;

            // Early cancel if the player starts moving
            if (timer > 0.15f && inputActions != null)
            {
                Vector2 moveInput = inputActions.Player.Move.ReadValue<Vector2>();
                if (moveInput.sqrMagnitude > 0.04f)
                {
                    break;
                }
            }

            // Break once animation completes and transitions back to Idle/Moving after at least 0.25s (2x speed)
            if (timer > 0.25f && animator != null)
            {
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (!stateInfo.IsName("PlantSeed") && !animator.GetNextAnimatorStateInfo(0).IsName("PlantSeed"))
                {
                    break;
                }
            }

            yield return null;
        }

        if (animator != null)
        {
            animator.ResetTrigger("PlantSeed");
        }
        isPlanting = false;
        farmActionRoutine = null;
    }

    /// <summary>
    /// Triggers the watering animation contextually (e.g., when watering a FarmlandTile).
    /// </summary>
    public void TriggerWaterAnimation()
    {
        if (isPlanting || isAttacking) return;
        FeaturesFarming.PlantWaterer waterer = ResolvePlantWaterer();
        if (waterer != null && waterer.CurrentWater < 10f)
        {
            return;
        }
        if (farmActionRoutine != null) StopCoroutine(farmActionRoutine);
        farmActionRoutine = StartCoroutine(RoutineWaterCrop());
    }

    private IEnumerator RoutineWaterCrop()
    {
        isPlanting = true;
        inputVector = Vector3.zero;

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
        }

        if (animator != null)
        {
            animator.SetTrigger("Watering");
            animator.SetFloat("Vel", 0f);
            animator.SetBool("Idle", true);
            animator.SetBool("Sprinting", false);
        }

        yield return null;

        float timer = 0f;
        while (timer < waterDuration)
        {
            timer += Time.deltaTime;

            // Early cancel if the player starts moving
            if (timer > 0.12f && inputActions != null)
            {
                Vector2 moveInput = inputActions.Player.Move.ReadValue<Vector2>();
                if (moveInput.sqrMagnitude > 0.04f)
                {
                    break;
                }
            }

            if (timer > 0.2f && animator != null)
            {
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (!stateInfo.IsName("Watering") && !animator.GetNextAnimatorStateInfo(0).IsName("Watering"))
                {
                    break;
                }
            }

            yield return null;
        }

        if (animator != null)
        {
            animator.ResetTrigger("Watering");
        }
        isPlanting = false;
        farmActionRoutine = null;
    }

    // Tab / I toggles the player inventory panel; closes all UI if storage is open.
    private void HandleInventoryInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        // Guard: do not open inventory while in Trophy Mode
        TrophySystemManager trophyMgr = ResolveTrophyManager();
        if (trophyMgr != null && trophyMgr.IsInTrophyMode)
            return;

        if (keyboard.tabKey.wasPressedThisFrame || keyboard.iKey.wasPressedThisFrame)
        {
            if (Time.frameCount == FarmBeware.Core.Runtime.UIModalHelper.LastFrameUIPanelClosed)
                return;

            InventoryManagerUI invUi = ResolveInventoryUI();
            if (invUi != null)
            {
                if (invUi.IsAnyInventoryUIRelatedOpen())
                    invUi.CloseAllUI();
                else
                    invUi.TogglePlayerInventory();
            }
        }
    }

    // Hotbar selection: keys 1-4 and mouse scroll wheel (wrapping).
    private void HandleHotbarInput()
    {
        if (playerInventory == null) return;

        if (ResolveIsNight())
        {
            // At night, held item is locked to active equipped combat weapon (Root Cleaver / Slingshot).
            // Consumables can still be used via double-click directly in hotbar or inventory.
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) playerInventory.SelectHotbarSlot(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) playerInventory.SelectHotbarSlot(1);
            else if (keyboard.digit3Key.wasPressedThisFrame) playerInventory.SelectHotbarSlot(2);
            else if (keyboard.digit4Key.wasPressedThisFrame) playerInventory.SelectHotbarSlot(3);
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0f)
            {
                int idx = playerInventory.selectedHotbarIndex - 1;
                if (idx < 0) idx = 3;
                playerInventory.SelectHotbarSlot(idx);
            }
            else if (scroll < 0f)
            {
                int idx = playerInventory.selectedHotbarIndex + 1;
                if (idx > 3) idx = 0;
                playerInventory.SelectHotbarSlot(idx);
            }
        }
    }

    private void ExecuteJump()
    {
        if (FarmBeware.Core.Runtime.UIModalHelper.WasUIInputConsumedThisFrame) return;
        if (isInputLocked || isPlanting || isDodging) return;

        if (isAttacking)
        {
            if (isInAttackRecovery)
            {
                CancelActiveCombatAction();
            }
            else
            {
                return;
            }
        }

        // Can only jump when grounded, not already jumping, and outside post-launch lockout
        if (isGrounded && !isJumping && jumpLockoutTimer <= 0f && rb != null)
        {
            isGrounded = false;
            isJumping = true;
            groundBufferTimer = 0f;
            groundedGraceTimer = 0f;
            jumpLockoutTimer = JumpLockoutDuration;
            if (animator != null)
            {
                animator.SetBool("Grounded", false);
                animator.Play("AirBorn", 0, 0f);
            }

            // Set upward velocity directly (equivalent to Impulse / mass) so velocity is immediate and never stacks across rapid presses
            float jumpSpeed = jumpForce / Mathf.Max(0.01f, rb.mass);
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, jumpSpeed, rb.linearVelocity.z);
        }
    }

    /// <summary>
    /// Translates raw 2D input (X = horizontal, Z = vertical) into isometric camera-relative world direction.
    /// Preserves analog stick magnitude instead of blanket normalization.
    /// </summary>
    public static Vector3 GetCameraRelativeDirection(Vector3 rawInput)
    {
        Camera cam = CameraCacheUtility.Main;
        if (cam != null)
        {
            Transform camTransform = cam.transform;
            return PlayerLocomotionMath.ProjectCameraRelativeInput(rawInput, true, camTransform.forward, camTransform.right);
        }

        return PlayerLocomotionMath.ProjectCameraRelativeInput(rawInput, false, Vector3.forward, Vector3.right);
    }

    private void CancelDodgeForCombatTransition()
    {
        if (dodgeCoroutine != null)
        {
            StopCoroutine(dodgeCoroutine);
            dodgeCoroutine = null;
        }
        isDodging = false;
        dodgeElapsed = 0f;
        if (animator != null)
        {
            animator.SetBool("Sliding", false);
        }
    }

    private void HandleDefensiveInput()
    {
        if (isInputLocked || isPlanting) return;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            // 1. Dodge Roll: Left Alt, C key
            if (kb.leftAltKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame)
            {
                _combatInputBuffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, Time.time);
            }

            // 2. Precision Deflect / Parry: V key or Left Ctrl key
            if (kb.vKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame)
            {
                _combatInputBuffer.Buffer(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, Time.time);
            }
        }

        // Priority resolution: Parry > Dodge
        if (_combatInputBuffer.HasBuffered(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, Time.time))
        {
            if (isDodging)
            {
                if (DodgeProgress >= FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.DODGE_END_CANCEL_PROGRESS)
                {
                    _combatInputBuffer.TryConsume(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, Time.time);
                    CancelDodgeForCombatTransition();
                    PerformParry();
                }
                return;
            }

            if (PerformParry())
            {
                _combatInputBuffer.TryConsume(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry, Time.time);
                return;
            }
        }

        if (!isDodging && _combatInputBuffer.HasBuffered(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, Time.time))
        {
            if (PerformDodgeRoll())
            {
                _combatInputBuffer.TryConsume(FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge, Time.time);
                return;
            }
        }
    }

    public bool PerformDodgeRoll()
    {
        if (isDodging || isPlanting || isInputLocked) return false;

        // Allow dodge-canceling evaluated against the 2D Cancel Priority Matrix
        if (isAttacking)
        {
            if (animator != null)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                var currentAction = playerEquipment != null
                    ? playerEquipment.CurrentCombatActionID
                    : FeaturesCombat.Core.PureLogic.CombatActionID.Light1;
                if (FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(
                        currentAction,
                        state.normalizedTime,
                        FeaturesCombat.Core.PureLogic.PlayerCancelAction.Dodge,
                        isInAttackRecovery))
                {
                    CancelActiveCombatAction();
                }
                else
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        var armorState = ResolveArmorUpgradeState();
        float bonusDodgeReduction = armorState != null ? armorState.GetAggregatedArmorStats().BonusDodgeStaminaReduction : 0f;
        float dodgeCost = PlayerLocomotionMath.ComputeEffectiveDodgeStaminaCost(dodgeStaminaCost, bonusDodgeReduction);

        if (playerStats != null && !playerStats.UseStamina(dodgeCost))
        {
            return false;
        }

        // Read live movement input
        Vector2 move = inputActions != null ? inputActions.Player.Move.ReadValue<Vector2>() : Vector2.zero;
        Vector3 rawMove = move.sqrMagnitude > 0.01f ? new Vector3(move.x, 0f, move.y).normalized : inputVector;

        // Resolve true camera-relative direction in world space
        Vector3 rollDir;
        if (rawMove.sqrMagnitude > 0.01f)
        {
            rollDir = GetCameraRelativeDirection(rawMove);
        }
        else
        {
            rollDir = transform.forward;
        }

        rollDir.y = 0f;
        if (rollDir.sqrMagnitude < 0.001f)
        {
            rollDir = transform.forward;
        }
        else
        {
            rollDir.Normalize();
        }

        if (dodgeCoroutine != null)
        {
            StopCoroutine(dodgeCoroutine);
            dodgeCoroutine = null;
        }
        dodgeCoroutine = StartCoroutine(RoutineDodgeRoll(rollDir));
        return true;
    }

    private IEnumerator RoutineDodgeRoll(Vector3 rollDir)
    {
        isDodging = true;
        dodgeElapsed = 0f;
        dodgeRollDirection = rollDir;

        // Instantly align character rotation with roll direction
        Quaternion targetRot = Quaternion.LookRotation(rollDir, Vector3.up);
        transform.rotation = targetRot;
        if (rb != null)
        {
            rb.rotation = targetRot;
            rb.linearVelocity = new Vector3(rollDir.x * dodgeSpeed, rb.linearVelocity.y, rollDir.z * dodgeSpeed);
        }

        // Trigger i-Frames on DefenseEvaluator (Single Source of Truth from DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION)
        var mods = playerStats != null ? playerStats.GetCombatStatModifiers() : FeaturesCombat.Core.PureLogic.CombatStatModifiers.Default;
        if (playerStats != null)
        {
            playerStats.DefenseEvaluator.DodgeIFrameDuration = FeaturesCombat.Core.PureLogic.DefenseEvaluator.DEFAULT_DODGE_IFRAME_DURATION;
            playerStats.DefenseEvaluator.TriggerDodge(mods.ExtraDodgeDuration);
            playerStats.NotifyDodgeExecuted();
        }

        if (animator != null)
        {
            animator.SetBool("Sliding", true);
        }

        float elapsed = 0f;
        int obstacleMask = NonAllocPhysics.GetDefaultObstacleLayerMask();
        Vector3 castOffset = Vector3.up * 0.65f;
        float castRadius = 0.32f;
        float castDistance = 0.55f;

        while (elapsed < dodgeDuration)
        {
            float stepDt = Time.deltaTime;
            elapsed += stepDt;
            dodgeElapsed = elapsed;

            // Continuous obstacle check (BUG 031): stop slide velocity & exit Sliding early on wall/obstacle hit.
            Vector3 castOrigin = transform.position + castOffset;
            float probeDist = Mathf.Max(castDistance, dodgeSpeed * stepDt + 0.15f);
            if (Physics.SphereCast(castOrigin, castRadius, rollDir, out RaycastHit hit, probeDist, obstacleMask, QueryTriggerInteraction.Ignore)
                && hit.collider != null
                && !hit.collider.transform.IsChildOf(transform)
                && hit.collider.gameObject != gameObject
                && Mathf.Abs(hit.normal.y) < 0.6f)
            {
                if (rb != null)
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                }
                break;
            }

            yield return null;
        }

        if (animator != null)
        {
            animator.SetBool("Sliding", false);
        }

        dodgeElapsed = 0f;
        isDodging = false;
        dodgeCoroutine = null;
    }

    public bool PerformParry()
    {
        if (isDodging || isPlanting || isInputLocked) return false;

        // Allow parry-canceling evaluated against the 2D Cancel Priority Matrix
        if (isAttacking)
        {
            if (animator != null)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                var currentAction = playerEquipment != null
                    ? playerEquipment.CurrentCombatActionID
                    : FeaturesCombat.Core.PureLogic.CombatActionID.Light1;
                if (FeaturesCombat.Core.PureLogic.CombatFrameDataSheet.CanCancel(
                        currentAction,
                        state.normalizedTime,
                        FeaturesCombat.Core.PureLogic.PlayerCancelAction.Parry,
                        isInAttackRecovery))
                {
                    CancelActiveCombatAction();
                }
                else
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        // Reject parry if already parrying or currently in whiff lockout
        if (playerStats != null && !playerStats.DefenseEvaluator.CanInitiateParry)
        {
            return false;
        }

        float effectiveStaminaCost = parryStaminaCost;
        if (playerStats != null && playerStats.currentStamina < 20f)
        {
            // Low stamina penalty: costs 1.5x to prevent low-stamina parry cheese
            effectiveStaminaCost *= 1.5f;
        }

        if (playerStats != null && !playerStats.UseStamina(effectiveStaminaCost))
        {
            return false;
        }

        var mods = playerStats != null ? playerStats.GetCombatStatModifiers() : FeaturesCombat.Core.PureLogic.CombatStatModifiers.Default;
        if (playerStats != null)
        {
            playerStats.DefenseEvaluator.ParryWindow = parryWindow;
            playerStats.DefenseEvaluator.TriggerParry(mods.ExtraParryWindow);
        }

        if (animator != null)
        {
            animator.ResetTrigger("Parry");
            animator.SetTrigger("Parry");
        }

        SpawnFloatingText(transform.position + Vector3.up * 1.5f, "GUARD", new Color(0.8f, 0.8f, 1f));

        return true;
    }

    private int lastInteractFrame = -1;

    /// <summary>
    /// Force-stops player movement.
    /// Called before starting an interaction to prevent sliding.
    /// </summary>
    public void StopMovement()
    {
        inputVector = Vector3.zero;
        isRunning = false;
        if (rb != null && !rb.isKinematic)
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        if (animator != null && !animator.GetBool("Driving"))
        {
            animator.SetFloat("Vel", 0f);
            animator.SetBool("Idle", true);
            animator.SetBool("Sprinting", false);
        }
    }

    public void TriggerInteract()
    {
        if (Time.frameCount == lastInteractFrame || isPlanting || isAttacking) return;
        lastInteractFrame = Time.frameCount;

        if (isInputLocked)
        {
            Debug.LogWarning("[PlayerControl] Interact key pressed while isInputLocked = true!");
            return;
        }

        // Ensure the interactor component is present
        if (interactor == null)
            interactor = GetComponent<PlayerInteractor>();

        if (interactor != null)
        {
            // Stop player movement before starting interaction
            StopMovement();
            // Dispatch interaction logic to PlayerInteractor
            interactor.OnInteractInput();
        }
        else
        {
            Debug.LogError("[PlayerControl] PlayerInteractor component missing on Player!");
        }
    }

    private void OnInteractPressed(InputAction.CallbackContext context)
    {
        TriggerInteract();
    }


    private void CheckGrounded()
    {
        if (jumpLockoutTimer > 0f)
        {
            jumpLockoutTimer = Mathf.Max(0f, jumpLockoutTimer - Time.deltaTime);
        }

        // Skip ground check during launch lockout and upward jump phase
        if (isJumping)
        {
            if (jumpLockoutTimer > 0f || (rb != null && rb.linearVelocity.y > 0.05f))
            {
                isGrounded = false;
                groundBufferTimer = 0f;
                return;
            }

            isJumping = false;
        }

        // Downward SphereCastNonAlloc for accurate ground detection on slopes/stairs
        // Start slightly above feet (y = 0.25f), radius 0.2f, cast distance 0.12f (bottom reaches y - 0.07f)
        float sphereRadius = 0.2f;
        Vector3 origin = transform.position + Vector3.up * (sphereRadius + 0.05f);
        float castDistance = 0.12f;

        int groundMask = FarmBeware.Core.Runtime.NonAllocPhysics.GetGameplayRaycastMask();
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            sphereRadius,
            Vector3.down,
            _groundCastHits,
            castDistance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        bool hitGround = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit h = _groundCastHits[i];
            if (h.collider == null) continue;
            if (playerCollider != null && h.collider == playerCollider) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;

            // Unity SphereCast reports distance == 0 and synthetic normal (0,1,0) when starting overlapped
            // (e.g., against a side wall on penetration); verify via a center downward raycast.
            if (h.distance <= 0f && h.point == Vector3.zero)
            {
                if (!Physics.Raycast(origin, Vector3.down, out RaycastHit downHit, sphereRadius + castDistance, groundMask, QueryTriggerInteraction.Ignore) ||
                    downHit.collider == null ||
                    (playerCollider != null && downHit.collider == playerCollider) ||
                    downHit.collider.transform.IsChildOf(transform) ||
                    downHit.normal.y < 0.55f)
                {
                    continue;
                }
                hitGround = true;
                break;
            }

            if (h.normal.y < 0.55f) continue;

            hitGround = true;
            break;
        }

        if (hitGround && (rb == null || rb.linearVelocity.y <= 0.5f))
        {
            isGrounded = true;
            groundBufferTimer = GroundBufferDuration;
        }
        else
        {
            if (groundBufferTimer > 0f)
            {
                groundBufferTimer -= Time.deltaTime;
                isGrounded = true;
            }
            else
            {
                isGrounded = false;
            }
        }
    }

    #region Boss Attack Impact Helpers (Stun & Control Lock)

    private Coroutine stunCoroutine;

    /// <summary>
    /// Cancels any active stun coroutine and removes the "Stun" input lock.
    /// </summary>
    public void CancelStun()
    {
        if (stunCoroutine != null)
        {
            StopCoroutine(stunCoroutine);
            stunCoroutine = null;
        }
        RemoveInputLock("Stun");
    }

    /// <summary>
    /// Clears residual combat/boss input locks and aborts active combat, farming, and dodge actions.
    /// </summary>
    public void ClearCombatLocksAndActiveActions()
    {
        CancelStun();
        RemoveInputLock("ColossusGrapple");
        CancelActiveCombatAction();
        CancelFarmAction();
        CancelDodgeForCombatTransition();
        StopMovement();
    }

    /// <summary>
    /// Applies a temporary stun to the player (e.g., from a boss grapple slam).
    /// Includes a safety timeout coroutine so input is never permanently locked.
    /// </summary>
    public void ApplyStun(float duration)
    {
        if (duration <= 0f || (playerStats != null && playerStats.IsDead))
        {
            CancelStun();
            return;
        }

        if (stunCoroutine != null)
        {
            StopCoroutine(stunCoroutine);
        }
        stunCoroutine = StartCoroutine(RoutineStun(duration));
    }

    private System.Collections.IEnumerator RoutineStun(float duration)
    {
        AddInputLock("Stun");

        SpawnFloatingText(transform.position + Vector3.up * 1.8f, "STUNNED!", new Color(1f, 0.85f, 0.2f));

        yield return new WaitForSeconds(duration);

        RemoveInputLock("Stun");
        stunCoroutine = null;
    }

    /// <summary>
    /// Applies a physics knockback impulse to the player.
    /// </summary>
    public void ApplyKnockback(Vector3 direction, float force)
    {
        if (rb != null)
        {
            direction.y = 0.2f;
            rb.AddForce(direction.normalized * force, ForceMode.Impulse);
        }

        if (animator != null && force >= 3f && PlayerControl.HasAnimatorParameter(animator, "HitKnockback", AnimatorControllerParameterType.Trigger))
        {
            animator.ResetTrigger("HitKnockback");
            animator.SetTrigger("HitKnockback");
        }
    }

    /// <summary>
    /// Explicitly locks or unlocks player control input (e.g., while grabbed by a boss).
    /// </summary>
    public void SetControlLock(bool locked)
    {
        bool anyLock = _inputLockModel.SetControlLock(locked);
        ApplyLockState(anyLock);
        if (!anyLock && stunCoroutine != null)
        {
            StopCoroutine(stunCoroutine);
            stunCoroutine = null;
        }
    }

    public void AddInputLock(string source)
    {
        ApplyLockState(_inputLockModel.AddLock(source));
    }

    public void RemoveInputLock(string source)
    {
        ApplyLockState(_inputLockModel.RemoveLock(source));
    }

    public void ClearAllInputLocks()
    {
        _inputLockModel.ClearAll();
        ApplyLockState(false);
        if (stunCoroutine != null)
        {
            StopCoroutine(stunCoroutine);
            stunCoroutine = null;
        }
    }

    public bool HasInputLock(string source) => _inputLockModel.HasLock(source);

    public bool HasLockOtherThan(string excludedSource) => _inputLockModel.HasLockOtherThan(excludedSource);

    /// <summary>
    /// Cancels any in-progress dodge roll, lunge, buffered combat input, or attack animation
    /// and resets movement velocity without altering external named input locks.
    /// Used during forced transitions such as 18:00 Auto-Sleep.
    /// </summary>
    public void CancelDodgeAndCombatForTransition()
    {
        _lungeTimer = 0f;
        _combatInputBuffer.Clear();
        StopMovement();
        CancelActiveCombatAction();

        if (dodgeCoroutine != null)
        {
            StopCoroutine(dodgeCoroutine);
            dodgeCoroutine = null;
        }

        dodgeElapsed = 0f;
        isDodging = false;

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }

        CheckGrounded();
        if (animator != null && !animator.GetBool("Driving"))
        {
            animator.SetBool("Grounded", isGrounded);
            animator.SetFloat("Vel", 0f);
            animator.SetBool("Idle", true);
            animator.SetBool("Sprinting", false);
            animator.SetBool("Sliding", false);
            animator.SetBool("IsAttacking", false);
        }
    }

    private void ApplyLockState(bool locked)
    {
        _isInputLocked = locked;
        if (locked)
        {
            _lungeTimer = 0f;
            _combatInputBuffer.Clear();
            StopMovement();
            CancelActiveCombatAction();
            if (dodgeCoroutine != null)
            {
                StopCoroutine(dodgeCoroutine);
                dodgeCoroutine = null;
            }
            dodgeElapsed = 0f;
            isDodging = false;
            CheckGrounded();
            if (animator != null && !animator.GetBool("Driving"))
            {
                animator.SetBool("Grounded", isGrounded);
                animator.SetFloat("Vel", 0f);
                animator.SetBool("Idle", true);
                animator.SetBool("Sprinting", false);
                animator.SetBool("Sliding", false);
                animator.SetBool("IsAttacking", false);
            }
        }
    }

    /// <summary>
    /// Explicit helper to enable or disable player control input.
    /// </summary>
    public void SetInputActive(bool active) => SetControlLock(!active);

    #endregion

    /// <summary>
    /// Teleports the player to a target position and rotation, resetting physics velocity and syncing transforms.
    /// Used by the Save/Load system and scene transitions.
    /// </summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        StopMovement();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.position = position;
            rb.rotation = rotation;
        }
        transform.position = position;
        transform.rotation = rotation;
        Physics.SyncTransforms();
    }

    int IPlayerVitalsSnapshot.Health => playerStats != null ? playerStats.currentHealth : 100;
    float IPlayerVitalsSnapshot.Stamina => playerStats != null ? playerStats.currentStamina : 100f;
    float IPlayerVitalsSnapshot.Hunger => playerStats != null ? playerStats.currentHunger : 100f;
    float IPlayerVitalsSnapshot.Thirst => playerStats != null ? playerStats.currentThirst : 100f;

    void IPlayerVitalsSnapshot.RestoreStats(int health, float stamina, float hunger, float thirst)
    {
        if (playerStats != null)
        {
            playerStats.RestoreStats(health, stamina, hunger, thirst);
        }
    }

    void IPlayerActionFeedback.UpdateEquipmentVisual(int slotIndex)
    {
        if (playerEquipment == null) playerEquipment = GetComponent<PlayerEquipment>();
        if (playerEquipment != null)
        {
            playerEquipment.UpdateEquipmentVisual(slotIndex);
        }
    }
}
