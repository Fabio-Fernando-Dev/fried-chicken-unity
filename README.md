# Fried Chicken - Game Dev Tools

Small, focused Unity packages that work on their own and fit together. Free and open source.

## Packages

| Package | ID | What it does |
|---|---|---|
| [Manager](Packages/com.friedchicken.manager/README.md) | `com.friedchicken.manager` | Creates, configures and gives access to global managers, in dependency order, before the first scene. |
| [Pause](Packages/com.friedchicken.pause/README.md) | `com.friedchicken.pause` | Stackable pause: menus, dialogues and cutscenes can pause at the same time, and the game only resumes when all of them are done. |
| [Persistent ID](Packages/com.friedchicken.persistentid/README.md) | `com.friedchicken.persistentid` | Gives GameObjects a unique ID that stays the same between sessions, and finds them by it. |

Requires Unity 6000.5 or newer.

Documentation and API reference: https://fabio-fernando-dev.github.io/fried-chicken-unity/

## Installation

1. Open **Edit > Project Settings > Package Manager** and add a scoped registry:
   - **Name:** `OpenUPM`
   - **URL:** `https://package.openupm.com`
   - **Scope(s):** `com.friedchicken`
2. Open the Package Manager window, choose **+ > Install package by name** and enter the package ID.

Dependencies between the packages are installed automatically.

## Support

These packages are free. If they help you, you can [sponsor their development](https://github.com/sponsors/Fabio-Fernando-Dev). Donations are optional and don't unlock anything.

## License

[MIT](LICENSE). Free to use, including in commercial games.
