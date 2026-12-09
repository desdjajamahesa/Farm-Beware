# SOLID, Serialization & Refactoring Rules

Pragmatic SOLID, Unity serialization safety, and helper hygiene for **Farm-Beware**.

---

## 1. Pragmatic SOLID (Unity-Safe & Zero-GC)

1. **SRP (Humble Object)**: Keep domain logic (math, state machines, pricing, rules) in pure C# POCOs; `MonoBehaviour` acts strictly as Unity lifecycle & presentation glue.
2. **OCP**: Replace growing `switch`/`if-else` chains with polymorphism, Strategy objects, ScriptableObjects, or event hooks. Keep deterministic Zero-GC frame tables allocation-free.
3. **LSP**: Fulfill base/interface contracts cleanly—never write empty overrides, `NotImplementedException`, or `if (x is ConcreteType)` branching on abstractions.
4. **ISP**: Split fat interfaces (>10 members) into role-focused sub-interfaces (`Core/Contracts/`); keep the original interface as a backward-compatible composite inheriting them. `ServiceLocator.Register<T>` / `Unregister<T>` auto-indexes and cleans up all inherited sub-interfaces Zero-GC (`Get<TSub>()` / `TryGet<TSub>(out _)`).
5. **DIP**: Prefer constructor injection in pure C# POCOs and `ServiceLocator` / method injection / ScriptableObject channels over concrete `.Instance` singletons.
6. **Anti-Over-Engineering & Hot-Path Guard**: Do not add interfaces for single-implementation types unless mocking/swapping is needed. Zero heap allocations, boxing, LINQ, `GetComponent`, or `Camera.main` inside `Update`/`FixedUpdate`/`LateUpdate`.

---

## 2. Cohesive Helpers & Extensions

- Extract helper/extension methods only when: (a) stateless, (b) reused across clear contexts, (c) single domain responsibility, and (d) zero-GC in hot paths.
- Never dump unrelated functions into `Helpers.cs` or `Utils.cs` God-classes.
- **Hot-Path Caching Patterns**:
  - Use `CameraCacheUtility.Main` (`Core/CameraCacheUtility.cs`, resets on `SubsystemRegistration`) instead of calling `Camera.main` in `Update`/`LateUpdate`.
  - For dynamic raycast/overlap targets (`HoverLabelController`, `PlayerInteractor`), cache by last-hit collider/target with `TryGetComponent` and validate non-destroyed Unity references rather than scanning every frame.

---

## 3. Serialization, GUID & ASMDEF Safety

1. **Atomic Moves**: Move/rename `.cs` together with `.cs.meta` (`git mv` paired or `AssetDatabase.MoveAsset`). Class name MUST match filename.
2. **Serialized Field Renames**: Always add `[FormerlySerializedAs("oldName")]` when renaming `[SerializeField]` or public serialized fields on `MonoBehaviour`/`ScriptableObject`.
3. **Zero Blind Deletion**: Before deleting or altering signatures, scan YAML (`.unity`, `.prefab`, `.asset`, `.anim`, `.controller`) for `m_PersistentCalls`, Animation Events, `executionOrder`, `Resources.Load`, and `[RuntimeInitializeOnLoadMethod]`. For binary scenes (`MainScene.unity`, `StorylinePrototypeSandbox.unity`, `m_SerializationMode: 2`), verify Missing Scripts and scene refs via Unity API (`AssetDatabase.GetDependencies`, `GameObjectUtility.GetMonoBehavioursWithMissingScriptCount`).
4. **ASMDEF Coverage**: Every `.cs` file in `Assets/` (including `Assets/Editor/`) must live inside an explicit acyclic `.asmdef` (0 scripts in default `Assembly-CSharp*`).

---

## 4. Protected JSON Save DTO Contract (`UnityEngine.JsonUtility`)

`SaveSystemManager` uses `UnityEngine.JsonUtility` (no `TypeNameHandling`). Never rename or remove serialized fields on:
- `SaveManifest`, `SaveMetadata`, `GameSaveData`
- `SavedEquippedSlot`, `SavedContainerInventory`, `SavedEnemyData`, `SavedInventorySlot`, `SavedFarmlandTile`, `SavedActiveBuff`, `SavedStoveBurnerSlot`
- `QuestSavePayload`, `NarrativeObjectiveSaveData`, `AchievementSavePayload`, `AchievementSaveEntry`, `AchievementCountersSaveData`
