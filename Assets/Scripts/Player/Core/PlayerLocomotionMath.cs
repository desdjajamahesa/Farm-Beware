using System;
using UnityEngine;

namespace FarmBeware.Player.Core
{
    /// <summary>
    /// Stateless Zero-GC pure C# math helpers for 3D isometric locomotion, camera projection,
    /// sprint/dodge kinematics, and wall sliding.
    /// </summary>
    public static class PlayerLocomotionMath
    {
        public static readonly Quaternion IsometricFallbackRotation = Quaternion.Euler(0f, 45f, 0f);

        public static Vector3 NormalizeMoveInput(Vector2 moveInput, float deadzone = 0.05f)
        {
            float mag = moveInput.magnitude;
            if (mag <= deadzone)
            {
                return Vector3.zero;
            }

            Vector2 dir = moveInput / mag;
            float clampedMag = Math.Clamp(mag, 0f, 1f);
            return new Vector3(dir.x, 0f, dir.y) * clampedMag;
        }

        /// <summary>
        /// Projects raw input onto the XZ plane relative to a camera basis, falling back to a
        /// 45-degree isometric rotation when no camera is active. Preserves analog stick magnitude [0, 1].
        /// </summary>
        public static Vector3 ProjectCameraRelativeInput(
            Vector3 rawInput,
            bool hasCamera,
            Vector3 cameraForward,
            Vector3 cameraRight)
        {
            float inputMag = Math.Clamp(rawInput.magnitude, 0f, 1f);
            if (inputMag < 0.001f)
            {
                return Vector3.zero;
            }

            Vector3 rawDir = rawInput / inputMag;
            if (hasCamera)
            {
                Vector3 fwd = cameraForward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f) fwd.Normalize();

                Vector3 right = cameraRight;
                right.y = 0f;
                if (right.sqrMagnitude > 0.0001f) right.Normalize();

                Vector3 worldDir = fwd * rawDir.z + right * rawDir.x;
                if (worldDir.sqrMagnitude > 0.001f)
                {
                    return worldDir.normalized * inputMag;
                }

                return Vector3.zero;
            }

            return (IsometricFallbackRotation * rawDir).normalized * inputMag;
        }

        public static bool CanSprint(
            bool isMoving,
            bool wantsToRun,
            bool isAttacking,
            bool hasStamina,
            bool isGroundedRecently)
        {
            return isMoving && wantsToRun && !isAttacking && hasStamina && isGroundedRecently;
        }

        public static bool ShouldDrainSprintStamina(bool isRunning, float sprintDuration, float horizontalVelSqrMag)
        {
            if (!isRunning) return false;
            return sprintDuration <= 0.15f || horizontalVelSqrMag > 0.04f;
        }

        public static float ComputeAnimatorNormalizedSpeed(
            bool isMoving,
            bool isRunning,
            float currentHorizontalSpeed,
            float walkSpeed,
            float runSpeed)
        {
            if (!isMoving || currentHorizontalSpeed <= 0.1f)
            {
                return 0f;
            }

            if (isRunning)
            {
                float safeRun = runSpeed > 0.01f ? runSpeed : 0.01f;
                return Math.Clamp(currentHorizontalSpeed / safeRun, 0.5f, 1.0f);
            }

            float safeWalk = walkSpeed > 0.01f ? walkSpeed : 0.01f;
            return Math.Clamp((currentHorizontalSpeed / safeWalk) * 0.5f, 0.1f, 0.5f);
        }

        public static float ComputeEffectiveMoveSpeed(
            float walkSpeed,
            float runSpeed,
            bool isRunning,
            bool isAttacking,
            float attackMoveSpeedMultiplier,
            float totalSpeedMultiplier)
        {
            float baseSpeed = isAttacking
                ? walkSpeed * attackMoveSpeedMultiplier
                : (isRunning ? runSpeed : walkSpeed);
            return MathF.Max(0f, baseSpeed * totalSpeedMultiplier);
        }

        public static float ComputeTurnSpeedDampening(Vector3 currentForward, Vector3 desiredDirection)
        {
            if (currentForward.sqrMagnitude < 0.0001f || desiredDirection.sqrMagnitude < 0.0001f)
            {
                return 1f;
            }

            float angleDiff = Vector3.Angle(currentForward, desiredDirection);
            if (angleDiff <= 90f)
            {
                return 1f;
            }

            float t = Math.Clamp((180f - angleDiff) / 90f, 0f, 1f);
            return 0.65f + (1f - 0.65f) * t;
        }

        public static float ComputeDodgeProgress(bool isDodging, float elapsed, float duration)
        {
            if (!isDodging || duration <= 0.01f)
            {
                return 0f;
            }

            return Math.Clamp(elapsed / duration, 0f, 1f);
        }

        public static float ComputeDodgeVelocityScale(float elapsed, float duration)
        {
            float progress = duration > 0.01f ? Math.Clamp(elapsed / duration, 0f, 1f) : 1f;
            if (progress < 0.70f)
            {
                return 1f;
            }

            float t = (progress - 0.70f) / 0.30f;
            return 1f + (0.25f - 1f) * t;
        }

        public static float ComputeEffectiveDodgeStaminaCost(float baseCost, float bonusDodgeStaminaReduction)
        {
            float clampedReduction = Math.Clamp(bonusDodgeStaminaReduction, 0f, 0.9f);
            return MathF.Max(0f, baseCost * (1f - clampedReduction));
        }

        public static bool CanStartDodge(bool isDodging, bool isPlanting, bool isInputLocked, bool hasSufficientStamina)
        {
            return !isDodging && !isPlanting && !isInputLocked && hasSufficientStamina;
        }

        public static float ComputeLungeVelocityScale(float remainingTimer, float totalDuration)
        {
            float ratio = totalDuration > 0.005f ? Math.Clamp(remainingTimer / totalDuration, 0f, 1f) : 0f;
            return 0.25f + (1.0f - 0.25f) * ratio;
        }

        public static Vector3 ProjectWallSlideDirection(Vector3 desiredMove, Vector3 wallNormal, bool zeroOnPerpendicular = true)
        {
            if (wallNormal.sqrMagnitude <= 0.0001f)
            {
                return desiredMove;
            }

            Vector3 flatNormal = new Vector3(wallNormal.x, 0f, wallNormal.z);
            if (flatNormal.sqrMagnitude <= 0.0001f)
            {
                return desiredMove;
            }

            flatNormal.Normalize();
            if (Vector3.Dot(desiredMove, flatNormal) >= -0.01f)
            {
                return desiredMove;
            }

            Vector3 slide = Vector3.ProjectOnPlane(desiredMove, flatNormal);
            slide.y = 0f;
            if (slide.sqrMagnitude > 0.001f)
            {
                return slide.normalized;
            }

            return zeroOnPerpendicular ? Vector3.zero : desiredMove;
        }
    }
}
