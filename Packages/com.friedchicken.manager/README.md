# Fried Chicken - Manager

Global managers for Unity, without writing another singleton. Derive from `Manager<T>` and the manager is created before the first scene, in dependency order, and kept until the game ends. There is nothing to place in a scene.

It is also the base for the managers in other Fried Chicken packages.

Requires Unity 6000.5 or newer.

## Installation

1. Open **Edit > Project Settings > Package Manager** and add a scoped registry:
   - **Name:** `OpenUPM`
   - **URL:** `https://package.openupm.com`
   - **Scope(s):** `com.friedchicken`
2. Open the Package Manager window, choose **+ > Install package by name** and enter `com.friedchicken.manager`.

## Create a manager

```csharp
using FriedChicken.Managers;
using UnityEngine;

public class GameManager : Manager<GameManager>
{
    [SerializeField] int startingLives = 3;

    public int Lives { get; private set; }

    protected override void OnInitialize() => Lives = startingLives;

    public void LoseLife() => Lives--;
}
```

Use it from any script during Play mode, including in `Awake`:

```csharp
GameManager.Instance.LoseLife();
```

If your scripts use an assembly definition, add a reference to `FriedChicken.Managers`.

## Configure it

Open **Fried Chicken > Managers**. For each manager you can:

- **Turn it on or off.** A manager that others need can only be turned off after them.
- **Customize it.** This creates a prefab in `Assets/FriedChicken/Managers/`, where you edit its values in the Inspector. You can also drag in your own prefab, with the manager on its root.
- **Select the live manager** in Play mode.

Without a prefab of yours, the manager uses the one from its package or, if there is none, the values in code.

## Dependencies between managers

Declare the managers that must exist first:

```csharp
[Manager("mygame/score", DependsOn = new[] { typeof(GameManager) })]
public class ScoreManager : Manager<ScoreManager>
{
    protected override void OnInitialize() => Debug.Log(GameManager.Instance.Lives);
}
```

- If a dependency is off or fails to initialize, the managers that need it are not created either, and the Console shows why.
- Managers from packages are created before the ones in your game, unless a dependency requires another order.
- The attribute is optional. Without it, the ID is the full class name, so renaming the class resets its choices in the window. Do not change an ID after release.

## API

| Member | Description |
|---|---|
| `Instance` | The manager. If it is not available, returns `null` and logs one error per Play. Returns `null` without an error outside Play mode and after the game closes. |
| `IsEnabled` | `true` if the manager exists. Never logs. |
| `OnInitialize()` | Use instead of `Awake`. Dependencies are ready. |
| `OnQuitting()` | The game is closing and every manager still works. Last chance to save. |
| `OnShutdown()` | Use instead of `OnDestroy`. Dependencies are still available. |

When a manager may be turned off, check it first:

```csharp
if (GameManager.IsEnabled) GameManager.Instance.LoseLife();
```

## Good to know

- Do not declare `Awake` or `OnDestroy` in a manager: they hide the ones in the base class. The Console shows an error if you do.
- Do not place managers in scenes. Copies found there are destroyed, along with their GameObject, with a warning.
- The package keeps its list in `Assets/FriedChicken/Resources/FriedChicken.ManagerList.asset`. Commit it: it stores which managers are on and their prefabs.
- Managers inside precompiled DLLs are not detected.

## License

[MIT](LICENSE.md). Free to use, including in commercial games.
