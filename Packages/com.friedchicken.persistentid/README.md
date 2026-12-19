# Fried Chicken - Persistent ID

Gives GameObjects a unique ID that stays the same between sessions, and finds them by it. Use it when something must remember a specific object, such as a chest that was already opened.

It does not save anything by itself: it gives your save system an ID to rely on.

Requires Unity 6000.5 or newer.

## Installation

1. Open **Edit > Project Settings > Package Manager** and add a scoped registry:
   - **Name:** `OpenUPM`
   - **URL:** `https://package.openupm.com`
   - **Scope(s):** `com.friedchicken`
2. Open the Package Manager window, choose **+ > Install package by name** and enter `com.friedchicken.persistentid`.

[Fried Chicken - Manager](https://github.com/Fabio-Fernando-Dev/fried-chicken-unity/tree/main/Packages/com.friedchicken.manager) is installed along with it.

## Give an object an ID

Add the **Fried Chicken > Persistent ID** component. The editor generates the ID; save the scene to keep it.

- Duplicating or copying an object gives the copy a new ID. The original keeps its own.
- Prefabs have no ID. Each instance in a scene gets its own.
- The ID is locked in the Inspector. **Generate New ID** replaces it, but saves and references that use the old one will no longer find the object.

## Find an object

```csharp
using FriedChicken.PersistentIds;
using UnityEngine;

public class ChestFinder : MonoBehaviour
{
    [SerializeField] string chestId; // paste it from the Copy button of the chest

    void Start()
    {
        if (PersistentIdManager.Instance.TryFind(chestId, out var chest))
            Debug.Log($"Found {chest.name}");
    }
}
```

Only active objects are found. A disabled object counts as not loaded.

To wait for an object that may load later, watch its ID:

```csharp
void OnEnable() => PersistentIdManager.Instance.Watch(chestId, OnChestChanged);

void OnDisable()
{
    if (PersistentIdManager.IsEnabled) PersistentIdManager.Instance.Unwatch(chestId, OnChestChanged);
}

void OnChestChanged(PersistentId chest) => Debug.Log(chest != null ? "Chest loaded" : "Chest not loaded");
```

`Watch` calls the method right away with the current state, then on each change.

If your scripts use an assembly definition, add references to `FriedChicken.PersistentIds` and `FriedChicken.Managers`.

## Create objects during the game

Create them with `Spawn`, from an object that has an ID:

```csharp
using FriedChicken.PersistentIds;
using UnityEngine;

[RequireComponent(typeof(PersistentId))]
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] PersistentId enemyPrefab;

    public PersistentId SpawnEnemy() =>
        GetComponent<PersistentId>().Spawn(enemyPrefab, transform.position, transform.rotation);
}
```

The new object gets the ID of the spawner plus a number, such as `<spawner ID>/3`, and can already be found in its own `Awake`. Spawning in the same order gives the same IDs. Children with a Persistent ID get the ID of the root plus a key stored in the prefab, so you can rename and reorder them.

To bring the objects back when loading a game:

1. Save the `Id` of each spawned object and the `SpawnCounter` of the spawner.
2. When loading, set `SpawnCounter` and call `Respawn` with each saved ID.

Restoring the counter matters: without it, a new object could get the ID, and the saved data, of an old one that was destroyed.

## Check the project

**Fried Chicken > Check Persistent IDs** looks for missing and repeated IDs in every scene of the Build Profile, open or not, and for problems in prefabs. The same check runs before each build and makes it fail if it finds a problem.

## API

`PersistentId`

| Member | Description |
|---|---|
| `Id` | The ID. Empty in prefabs. |
| `Spawn(prefab, position, rotation)` | Creates an object with the next ID, in the scene of the spawner. Returns `null`, with an error, if the spawner has no ID. |
| `Respawn(prefab, savedId, position, rotation)` | Creates again an object made by `Spawn`, with its saved ID. Returns `null`, with an error, if the ID is not from this spawner. |
| `SpawnCounter` | Number given to the last spawned object. Save and restore it. |

`PersistentIdManager.Instance`

| Member | Description |
|---|---|
| `TryFind(id, out found)` | `false`, without an error, if no active object has the ID. |
| `Watch(id, onChanged)` | Calls `onChanged` now and on each change, with `null` when the object is not loaded. |
| `Unwatch(id, onChanged)` | Stops the calls. |

## Good to know

- Copies of a prefab made with `Instantiate` have no ID and log a warning. Use `Spawn`.
- `Spawn` takes prefabs, not objects from a scene, and always creates a new object: there is no support for object pools yet.
- If two active objects have the same ID, the second is ignored, with an error. This also happens when the same scene is loaded twice at the same time.
- A duplicated scene file has the same IDs as the original. They are reported, not changed, because saves may use them. Generate new IDs in one of the scenes.
- After adding a child with a Persistent ID to a prefab, open and save the scenes that use the prefab, so that the new child gets its IDs. The check lists the ones that are missing.
- Scenes outside the Build Profile, such as Addressables, are not checked. Neither is a custom scene list given to `BuildPipeline.BuildPlayer`.
- `PersistentIdManager` can be turned off in **Fried Chicken > Managers**. Objects keep their IDs, but can't be found.

## Support

Free to use. If it helps you, consider [sponsoring the project](https://github.com/sponsors/Fabio-Fernando-Dev).

## License

[MIT](LICENSE.md). Free to use, including in commercial games.
