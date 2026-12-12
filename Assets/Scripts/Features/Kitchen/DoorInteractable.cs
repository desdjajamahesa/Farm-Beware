using UnityEngine;
using FeaturesInteraction;
using FarmBeware.Core.Runtime;

/// <summary>
/// Door: bridges the player between areas within the same scene (current Option A).
/// On interaction, teleports the player to the destination spawnPoint.
/// For true cross-scene transitions, replace implementation with SceneManager + bootstrap.
/// </summary>
public enum ThresholdAxis
{
    X,
    Y,
    Z
}

public class DoorInteractable : MonoBehaviour, IInteractable, IDynamicLabelProvider, IObstructionExempt
{
    [Header("Spawn Points (Two-Way)")]
    [Tooltip("Spawn point when player is inside (teleporting outside).")]
    [SerializeField] private Transform spawnPointInside;
    
    [Tooltip("Spawn point when player is outside (teleporting inside).")]
    [SerializeField] private Transform spawnPointOutside;

    [Header("Fade Effect")]
    [Tooltip("Fade in/out duration in seconds.")]
    [SerializeField] private float fadeDuration = 0.5f;
    
    [Tooltip("Whether to use screen fade effect during teleport.")]
    [SerializeField] private bool useFadeEffect = true;

    [Header("Dynamic Destination Labels")]
    [Tooltip("Label displayed when player is outside approaching to enter (e.g. 'Bedroom', 'House')")]
    [SerializeField] private string enterLabel = "Bedroom";

    [Tooltip("Label displayed when player is inside approaching to exit (e.g. 'Living Room', 'Outside')")]
    [SerializeField] private string exitLabel = "Living Room";

    private WorldLabel worldLabel;
    private IPlayerContext cachedPlayer;
    private InteractionZone insideRoomZone;
    private Collider insideRoomZoneCollider;
    private bool insideZoneResolved;
    private bool _isTeleporting;
    private IPlayerContext _lockedPlayer;
    private Coroutine _teleportCoroutine;

    private void Awake()
    {
        worldLabel = GetComponent<WorldLabel>();
        if (worldLabel == null)
            worldLabel = GetComponentInChildren<WorldLabel>();
        if (worldLabel == null)
            worldLabel = gameObject.AddComponent<WorldLabel>();
    }

    private void Start()
    {
        if (cachedPlayer == null)
            cachedPlayer = ServiceLocator.Resolve<IPlayerContext>();
        UpdateDynamicLabel();
    }

    private void OnDisable()
    {
        CancelActiveTeleportAndReleaseLock();
    }

    private void OnDestroy()
    {
        CancelActiveTeleportAndReleaseLock();
    }

    private void Update()
    {
        if (cachedPlayer == null)
            cachedPlayer = ServiceLocator.Resolve<IPlayerContext>();

        UpdateDynamicLabel();
    }

    void IDynamicLabelProvider.UpdateDynamicLabel(GameObject interactor) => UpdateDynamicLabel();

    public void UpdateDynamicLabel()
    {
        if (worldLabel == null)
        {
            if (!TryGetComponent(out worldLabel))
            {
                worldLabel = GetComponentInChildren<WorldLabel>();
            }
        }

        if (cachedPlayer == null)
            cachedPlayer = ServiceLocator.Resolve<IPlayerContext>();

        if (worldLabel == null || spawnPointInside == null || spawnPointOutside == null || cachedPlayer == null) return;

        bool isInside = IsPlayerInside(cachedPlayer.Transform.position);
        worldLabel.displayName = isInside ? exitLabel : enterLabel;
    }

    public bool IsPlayerInside(Vector3 playerPos)
    {
        if (spawnPointInside == null || spawnPointOutside == null) return false;

        float distToInside = Vector3.Distance(playerPos, spawnPointInside.position);
        float distToOutside = Vector3.Distance(playerPos, spawnPointOutside.position);

        bool spawnInHouse = NonAllocPhysics.IsInsideHouseBounds(spawnPointInside.position);
        bool spawnOutHouse = NonAllocPhysics.IsInsideHouseBounds(spawnPointOutside.position);
        if (spawnInHouse != spawnOutHouse)
        {
            return (NonAllocPhysics.IsInsideHouseBounds(playerPos) == spawnInHouse) && (distToInside < distToOutside);
        }

        var zone = ResolveInsideRoomZone();
        if (zone != null && insideRoomZoneCollider != null)
        {
            Bounds b = insideRoomZoneCollider.bounds;
            const float wallMargin = 0.12f;
            bool inZoneXZ = playerPos.x >= b.min.x + wallMargin && playerPos.x <= b.max.x - wallMargin &&
                            playerPos.z >= b.min.z + wallMargin && playerPos.z <= b.max.z - wallMargin;
            if (!inZoneXZ)
            {
                return false;
            }
        }

        return distToInside < distToOutside;
    }

    private InteractionZone ResolveInsideRoomZone()
    {
        if (insideZoneResolved) return insideRoomZone;
        insideZoneResolved = true;

        if (spawnPointInside == null || spawnPointOutside == null) return null;

        var zones = FindObjectsByType<InteractionZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        float smallestArea = float.MaxValue;
        for (int i = 0; i < zones.Length; i++)
        {
            var z = zones[i];
            if (z == null) continue;
            var col = z.GetComponent<Collider>();
            if (col == null) continue;

            Bounds b = col.bounds;
            if (ContainsXZ(b, spawnPointInside.position) && !ContainsXZ(b, spawnPointOutside.position))
            {
                float area = b.size.x * b.size.z;
                if (area < smallestArea)
                {
                    smallestArea = area;
                    insideRoomZone = z;
                    insideRoomZoneCollider = col;
                }
            }
        }

        return insideRoomZone;
    }

    private static bool ContainsXZ(Bounds b, Vector3 pos)
    {
        return pos.x >= b.min.x && pos.x <= b.max.x && pos.z >= b.min.z && pos.z <= b.max.z;
    }

    public void Interact(GameObject interactor)
    {
        if (_isTeleporting)
            return;

        if (spawnPointInside == null || spawnPointOutside == null)
        {
            Debug.LogWarning("[DoorInteractable] spawnPointInside or spawnPointOutside is not assigned!");
            return;
        }

        IPlayerContext player = interactor != null ? interactor.GetComponent<IPlayerContext>() : ServiceLocator.Resolve<IPlayerContext>();

        if (!IsLivePlayerContext(player))
            return;

        bool isInside = IsPlayerInside(player.Transform.position);

        Transform targetSpawn = isInside ? spawnPointOutside : spawnPointInside;

        var fade = ServiceLocator.Resolve<IFadeService>();
        if (useFadeEffect && fade != null)
        {
            BeginTeleportLock(player);
            _teleportCoroutine = StartCoroutine(TeleportWithFade(player, targetSpawn.position, isInside, fade));
        }
        else
        {
            BeginTeleportLock(player);
            try
            {
                TeleportPlayer(player, targetSpawn.position);
            }
            finally
            {
                ReleaseTeleportLock();
            }
        }

        Debug.Log($"[DoorInteractable] Player teleported to " + (isInside ? "outside" : "inside") + " via " + gameObject.name);
    }

    private static bool IsLivePlayerContext(IPlayerContext player)
    {
        if (player == null)
            return false;

        if (player is UnityEngine.Object uObj && uObj == null)
            return false;

        return true;
    }

    private void BeginTeleportLock(IPlayerContext player)
    {
        _isTeleporting = true;
        _lockedPlayer = player;
        if (IsLivePlayerContext(player))
        {
            player.AddInputLock("DoorTeleport");
        }
    }

    private void ReleaseTeleportLock()
    {
        _isTeleporting = false;
        _teleportCoroutine = null;

        IPlayerContext locked = _lockedPlayer;
        _lockedPlayer = null;
        if (IsLivePlayerContext(locked))
        {
            locked.RemoveInputLock("DoorTeleport");
        }
    }

    private void CancelActiveTeleportAndReleaseLock()
    {
        if (_teleportCoroutine != null)
        {
            StopCoroutine(_teleportCoroutine);
            _teleportCoroutine = null;
        }

        ReleaseTeleportLock();
    }

    private System.Collections.IEnumerator TeleportWithFade(IPlayerContext player, Vector3 targetPosition, bool isInside, IFadeService fade)
    {
        try
        {
            // Fade to black (realtime so pausing/timeScale=0 cannot freeze the transition)
            fade.FadeIn(fadeDuration);
            yield return new WaitForSecondsRealtime(fadeDuration);

            // Teleport player
            if (IsLivePlayerContext(player))
            {
                TeleportPlayer(player, targetPosition);
            }

            // Small delay to ensure position is set
            yield return null;

            // Fade back to clear
            fade.FadeOut(fadeDuration);
            yield return new WaitForSecondsRealtime(fadeDuration);
        }
        finally
        {
            // Always unlock movement and clear transition state
            ReleaseTeleportLock();
        }
    }

    private void TeleportPlayer(IPlayerContext player, Vector3 targetPosition)
    {
        Vector3 safePos = targetPosition;
        if (safePos.y < 0.04f)
        {
            safePos.y = 0.04f;
        }

        player.Teleport(safePos, player.Transform.rotation);
    }
}