using System.Collections;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesTime;
using FeaturesSaveSystem;

/// <summary>
/// Orchestrates the player defeat and respawn lifecycle when PlayerStats.OnPlayerDied is raised.
/// Decouples visual fading, time progression, combat cleanup, and bed repositioning from core player stats.
/// </summary>
public class PlayerRespawnController : MonoBehaviour
{
    public static PlayerRespawnController Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<PlayerRespawnController>(FindObjectsInactive.Include);
            }
            return instance;
        }
        private set => instance = value;
    }
    private static PlayerRespawnController instance;

    public bool IsRespawning => isRespawning;

    private PlayerStats playerStats;
    private PlayerControl playerControl;
    private Rigidbody playerRb;
    private bool isRespawning = false;
    private bool isDefeated = false;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;

        playerStats = GetComponent<PlayerStats>();
        playerControl = GetComponent<PlayerControl>();
        playerRb = GetComponent<Rigidbody>();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Start()
    {
        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
            if (playerStats != null)
            {
                playerStats.OnPlayerDied -= HandlePlayerDied;
                playerStats.OnPlayerDied += HandlePlayerDied;
            }
        }

        if (playerControl == null)
        {
            playerControl = GetComponent<PlayerControl>();
            if (playerControl == null) playerControl = FindFirstObjectByType<PlayerControl>();
        }

        if (playerRb == null)
        {
            playerRb = GetComponent<Rigidbody>();
            if (playerRb == null && playerStats != null) playerRb = playerStats.GetComponent<Rigidbody>();
        }

        // Pre-initialize DeathScreenUI hierarchy so modal is ready in memory
        if (DeathScreenUI.Instance != null)
        {
            DeathScreenUI.Instance.EnsureUIHierarchy();
        }
    }

    private void OnEnable()
    {
        if (playerStats != null)
        {
            playerStats.OnPlayerDied += HandlePlayerDied;
        }

        if (SaveSystemManager.Instance != null)
        {
            SaveSystemManager.Instance.OnLoadCompleted += HandleSaveLoaded;
        }
    }

    private void OnDisable()
    {
        if (playerStats != null)
        {
            playerStats.OnPlayerDied -= HandlePlayerDied;
        }

        if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null)
        {
            SaveSystemManager.Instance.OnLoadCompleted -= HandleSaveLoaded;
        }

        if (isRespawning || isDefeated)
        {
            UIModalHelper.RemovePauseLock("DeathScreenUI");
            EnsurePlayerReferences();
            if (playerControl != null)
            {
                playerControl.RemoveInputLock("Respawn");
            }
            isRespawning = false;
            isDefeated = false;
        }
    }

    private void EnsurePlayerReferences()
    {
        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        }
        if (playerControl == null)
        {
            playerControl = GetComponent<PlayerControl>();
            if (playerControl == null) playerControl = FindFirstObjectByType<PlayerControl>();
        }
        if (playerRb == null)
        {
            playerRb = GetComponent<Rigidbody>();
            if (playerRb == null && playerStats != null) playerRb = playerStats.GetComponent<Rigidbody>();
        }
    }

    private void CleanupCombatAndHitstopState()
    {
        EnsurePlayerReferences();

        var activeGrapples = FindObjectsByType<ColossusGrappleAbility>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < activeGrapples.Length; i++)
        {
            if (activeGrapples[i] != null && activeGrapples[i].IsGrappling)
            {
                activeGrapples[i].ForceReleaseGrapple();
            }
        }

        var hazard = GetComponent<FeaturesCombat.Core.Physics.AirborneHazardEntity>();
        if (hazard != null)
        {
            hazard.DeactivateHazard();
        }

        if (playerControl != null)
        {
            playerControl.ClearCombatLocksAndActiveActions();
        }
        else
        {
            GetComponent<PlayerEquipment>()?.CancelActiveAttackSwing();
        }

        // Unregister hitstop after combat cancellation so EndActiveSwingTrailAndHitbox does not overwrite restored Animator.speed
        if (FeaturesCombat.Adapters.HitstopCoordinator.HasInstance && FeaturesCombat.Adapters.HitstopCoordinator.Instance != null)
        {
            FeaturesCombat.Adapters.HitstopCoordinator.Instance.Unregister(gameObject, restoreState: true, applyPendingKnockback: false);
            if (playerControl != null && playerControl.gameObject != gameObject)
            {
                FeaturesCombat.Adapters.HitstopCoordinator.Instance.Unregister(playerControl.gameObject, restoreState: true, applyPendingKnockback: false);
            }
        }

        if (playerRb != null && !playerRb.isKinematic)
        {
            playerRb.linearVelocity = Vector3.zero;
            playerRb.angularVelocity = Vector3.zero;
        }
    }

    private static void CloseAllActiveModals()
    {
        if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.CloseAll();
        }
        else if (ServiceLocator.TryResolve<IModalStackService>(out var modalService) && modalService != null)
        {
            modalService.CloseAll();
        }
    }

    private void HandleSaveLoaded(GameSaveData data)
    {
        isDefeated = false;
        isRespawning = false;
        if (DeathScreenUI.HasInstance && DeathScreenUI.Instance != null)
        {
            DeathScreenUI.Instance.CloseInstant();
        }

        CleanupCombatAndHitstopState();
        playerControl?.RemoveInputLock("Respawn");

        var anim = GetComponentInChildren<Animator>();
        if (PlayerControl.HasAnimatorParameter(anim, "IsDead", AnimatorControllerParameterType.Bool))
        {
            anim.updateMode = AnimatorUpdateMode.Normal;
            anim.SetBool("IsDead", false);
        }
    }

    private void HandlePlayerDied()
    {
        if (isRespawning || isDefeated) return;
        isDefeated = true;

        EnsurePlayerReferences();

        // 1. Close all active modals before DeathScreenUI opens so none remain stacked or hold locks
        CloseAllActiveModals();

        // 2. Lock player movement and action input for death/respawn flow before hitstop restore
        if (playerControl != null)
        {
            playerControl.AddInputLock("Respawn");
        }

        // 3. Clean active boss grapples, hazards, residual combat/stun locks, and hitstop state
        CleanupCombatAndHitstopState();

        if (playerRb != null && !playerRb.isKinematic)
        {
            playerRb.linearVelocity = Vector3.zero;
            playerRb.angularVelocity = Vector3.zero;
        }

        // Show defeat feedback text immediately at the collapse position
        var floatingText = ServiceLocator.Resolve<IFloatingTextService>();
        if (floatingText != null)
        {
            floatingText.SpawnText(
                transform.position + Vector3.up * 1.8f,
                "YOU DIED",
                new Color(1f, 0.25f, 0.25f));
        }

        if (DeathScreenUI.Instance != null)
        {
            DeathScreenUI.Instance.Open();
        }
    }

    /// <summary>
    /// Executes the bedroom bed recovery sequence (Checkpoint):
    /// Fade to black -> Abort Night Brawl -> Reset time to morning -> Restore vitals -> Teleport to bed -> Fade in -> Unlock controls.
    /// </summary>
    public void ExecuteBedRespawn(System.Action onComplete = null)
    {
        if (isRespawning) return;
        StartCoroutine(RoutinePlayerDefeatSequence(onComplete));
    }

    private IEnumerator RoutinePlayerDefeatSequence(System.Action onComplete = null)
    {
        isRespawning = true;
        isDefeated = false;

        EnsurePlayerReferences();

        // Restore game simulation speed via central pause lock stack
        UIModalHelper.RemovePauseLock("DeathScreenUI");

        // Close Death Screen if still open, then ensure no active modals or residual locks survive
        if (DeathScreenUI.HasInstance && DeathScreenUI.Instance != null && DeathScreenUI.Instance.IsOpen)
        {
            DeathScreenUI.Instance.Close();
        }
        CloseAllActiveModals();

        // Lock player control input during respawn transition before restoring hitstop state
        if (playerControl != null)
        {
            playerControl.AddInputLock("Respawn");
        }

        CleanupCombatAndHitstopState();

        // 2. Fade screen to black (Fade In)
        var fadeService = ServiceLocator.Resolve<IFadeService>();
        if (fadeService != null)
        {
            bool fadeDone = false;
            fadeService.FadeIn(0.6f, () => fadeDone = true);
            while (!fadeDone)
            {
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(0.6f);
        }

        // 3. Abort Night Brawl and clear all remaining active enemies
        if (NightBrawlManager.Instance != null)
        {
            NightBrawlManager.Instance.AbortBrawl();
        }

        // 4. Reset time to morning on the same day (before night triggers)
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.SetTimeState(TimeManager.Instance.currentDay, TimeManager.DayPhase.Day, false, notifyPhaseChanged: true);
        }

        if (DayNightTimeManager.Instance != null)
        {
            DayNightTimeManager.Instance.SetTime(DayNightTimeManager.Instance.DayStartHour);
        }

        if (PlayerStanceManager.Instance != null)
        {
            PlayerStanceManager.Instance.TransitionToPhase(FarmBeware.Core.Runtime.DayPhase.Day);
        }

        // 5. Restore player vitals to morning state (100% HP, stamina, hunger, thirst)
        if (playerStats != null)
        {
            playerStats.RestoreStats(
                playerStats.maxHealth,
                playerStats.maxStamina,
                playerStats.maxHunger,
                playerStats.maxThirst);
        }

        var anim = GetComponentInChildren<Animator>();
        if (PlayerControl.HasAnimatorParameter(anim, "IsDead", AnimatorControllerParameterType.Bool))
        {
            anim.updateMode = AnimatorUpdateMode.Normal;
            anim.SetBool("IsDead", false);
        }

        // Clear all active food buffs so the player wakes up in the morning with no lingering buffs
        var buffMgr = GetComponent<PlayerBuffManager>();
        if (buffMgr == null) buffMgr = FindFirstObjectByType<PlayerBuffManager>();
        if (buffMgr != null)
        {
            buffMgr.ClearAllBuffs();
        }

        // 6. Safely teleport the player character to the bedroom bed
        Vector3 respawnPos = new Vector3(27.1f, 0.5f, 21.04f); // Fallback bedroom coordinates sanitized to y = 0.5f
        Quaternion respawnRot = Quaternion.identity;

        var bed = FindFirstObjectByType<FeaturesInteraction.BedInteractable>(FindObjectsInactive.Include);
        if (bed != null)
        {
            respawnPos = bed.transform.position + bed.transform.forward * 0.9f + Vector3.up * 0.5f;
            respawnRot = Quaternion.LookRotation(bed.transform.forward, Vector3.up);
        }

        if (playerControl != null)
        {
            playerControl.Teleport(respawnPos, respawnRot);
        }
        else if (playerRb != null)
        {
            if (!playerRb.isKinematic)
            {
                playerRb.linearVelocity = Vector3.zero;
                playerRb.angularVelocity = Vector3.zero;
            }
            playerRb.position = respawnPos;
            playerRb.rotation = respawnRot;
        }
        else
        {
            transform.position = respawnPos;
            transform.rotation = respawnRot;
        }
        Physics.SyncTransforms();

        // Brief pause in darkness so camera and physics stabilize
        yield return new WaitForSeconds(0.4f);

        // 7. Fade screen back in from black (Fade Out)
        if (fadeService != null)
        {
            bool fadeDone = false;
            fadeService.FadeOut(0.6f, () => fadeDone = true);
            while (!fadeDone)
            {
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(0.6f);
        }

        // 8. Final safety cleanup & unlock player controls
        if (FeaturesCombat.Adapters.HitstopCoordinator.HasInstance && FeaturesCombat.Adapters.HitstopCoordinator.Instance != null)
        {
            FeaturesCombat.Adapters.HitstopCoordinator.Instance.Unregister(gameObject, restoreState: true, applyPendingKnockback: false);
        }

        if (playerControl != null)
        {
            playerControl.RemoveInputLock("Respawn");
            playerControl.CancelStun();
            playerControl.RemoveInputLock("ColossusGrapple");
        }

        var floatingText = ServiceLocator.Resolve<IFloatingTextService>();
        if (floatingText != null)
        {
            int currentDayNum = TimeManager.Instance != null ? TimeManager.Instance.currentDay : 1;
            floatingText.SpawnText(
                transform.position + Vector3.up * 1.8f,
                $"You collapsed and recovered in bed (Day {currentDayNum} Morning)...",
                new Color(1f, 0.85f, 0.35f));
        }

        isRespawning = false;
        onComplete?.Invoke();
    }
}
