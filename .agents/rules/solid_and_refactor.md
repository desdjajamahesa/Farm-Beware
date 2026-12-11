# SOLID, Serialization & Refactoring Rules

Pragmatic SOLID, Unity serialization safety, and helper hygiene for **Farm-Beware**.

---

## 1. Pragmatic SOLID (Unity-Safe & Zero-GC)

1. **SRP (Humble Object)**: Keep domain math, state machines, and atomic validation in pure C# POCOs (`Features/*/Core/`); `MonoBehaviour` acts strictly as thin Unity glue (`*.Layout.cs` for heavy UI layout only).
2. **OCP**: Replace growing `switch`/`if-else` chains with polymorphism, Strategy objects, or `static readonly` descriptor/predicate tables keeping hot paths Zero-GC.
3. **LSP**: Fulfill contracts cleanly—no empty overrides, `NotImplementedException`, or scattered `if (x is ConcreteType)` checks (centralize subtype projection in normalized descriptors).
4. **ISP**: Split fat interfaces (>10 members) into role sub-interfaces (`Core/Contracts/`) with backward-compatible composites. `ServiceLocator.Register<T>`/`Unregister<T>` auto-indexes & cleans sub-interfaces Zero-GC (`TryGet<TSub>(out _)`).
5. **DIP**: In POCOs use constructor injection; in `MonoBehaviour` use direct `ServiceLocator.TryResolve<TSub>()` for swappable contracts and `CachedServiceRef<T>` (`Core/CachedServiceRef.cs`) for `MonoBehaviour` refs (`!= null` live checks, `Clear()` + event unsub in `OnDisable`/`OnDestroy`)—never introduce new `.Instance` calls.
6. **Anti-Over-Engineering & Hot-Path Guard**: Skip single-impl interfaces unless mocking/swapping. `0` runtime `using System.Linq;`, `0` `UNT0007`/`UNT0008` (`?.`/`??` on `UnityEngine.Object`), `0` `GetComponent`/`Camera.main`/heap allocs in `Update`/`FixedUpdate`/`LateUpdate`.

---

## 2. Cohesive Helpers & Hot-Path Caching

- Extract helper/extension methods only when: (a) stateless, (b) reused across clear contexts, (c) single domain responsibility, and (d) Zero-GC in hot paths. Never create `Helpers.cs`/`Utils.cs` God-classes.
- Use `CameraCacheUtility.Main` (`Core/CameraCacheUtility.cs`, resets on `SubsystemRegistration`) instead of calling `Camera.main` per frame.
- Cache dynamic raycast/overlap targets by last-hit collider/target with `TryGetComponent` and validate live Unity references rather than scanning every frame.
- Extend saves via `ISaveStateContributor` (`CaptureOrder`/`HydrationOrder`) in `SaveStateOrchestrator` (never single-slot `ServiceLocator` or bloating `StateCapture.cs`); reuse `CutsceneCameraAndHudGuard`/`CutscenePlaybackGuardModel` (nested `try...finally` teardown) for cutscenes.

---

## 3. Serialization, GUID & ASMDEF Safety

1. **Atomic Moves**: Move/rename `.cs` together with `.cs.meta` (`git mv` paired or `AssetDatabase.MoveAsset`). Class name MUST match filename.
2. **Serialized Field Renames**: Always add `[FormerlySerializedAs("oldName")]` when renaming `[SerializeField]` or public serialized fields on `MonoBehaviour`/`ScriptableObject`.
3. **Zero Blind Deletion**: Before deleting or altering signatures, scan YAML (`.unity`, `.prefab`, `.asset`, `.anim`, `.controller`) for `m_PersistentCalls`, Animation Events, `executionOrder`, `Resources.Load`, and `[RuntimeInitializeOnLoadMethod]`. For binary scenes (`m_SerializationMode: 2`), verify Missing Scripts and scene refs via Unity API (`AssetDatabase.GetDependencies`, `GameObjectUtility.GetMonoBehavioursWithMissingScriptCount`).
4. **ASMDEF Coverage**: Every `.cs` file in `Assets/` (including `Assets/Editor/`) must live inside an explicit acyclic `.asmdef` (0 scripts in default `Assembly-CSharp*`).

---

## 4. Protected JSON Save DTO Contract (`UnityEngine.JsonUtility`)

`SaveSystemManager` uses `UnityEngine.JsonUtility` (no `TypeNameHandling`). Never rename or remove serialized fields on:
- `SaveManifest`, `SaveMetadata`, `GameSaveData`
- `SavedEquippedSlot`, `SavedContainerInventory`, `SavedEnemyData`, `SavedInventorySlot`, `SavedFarmlandTile`, `SavedActiveBuff`, `SavedStoveBurnerSlot`
- `QuestSavePayload`, `NarrativeObjectiveSaveData`, `AchievementSavePayload`, `AchievementSaveEntry`, `AchievementCountersSaveData`
