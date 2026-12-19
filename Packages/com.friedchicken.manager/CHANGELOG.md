# Changelog

## [Unreleased]

### Changed

- Completed the API comments shown in the editor and in the documentation.

## [0.1.0] - 2026-12-19

### Added

- `Manager<T>`: base class for global managers, created before the first scene and kept until the game ends.
- `[Manager]` attribute: stable ID and dependencies between managers.
- Orderly shutdown: `OnQuitting` while every manager still works, then `OnShutdown` in reverse creation order.
- **Fried Chicken > Managers** window: turn managers on or off, customize their prefabs and find the live ones in Play mode.
- Checks for duplicate IDs, circular dependencies and other mistakes, after each compilation and before each build.
