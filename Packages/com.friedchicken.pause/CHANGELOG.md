# Changelog

## [0.1.0] - 2026-12-19

### Added

- `PauseManager`: pauses the game while at least one reason is active, and resumes it when the last one leaves.
- `PauseWhileActive`: pauses while its object is active, with no code.
- `PauseEvents`: `UnityEvent`s for when the game pauses and resumes.
- `IgnorePause`: keeps the animations, particles and sounds of an object and its children running during the pause.
- `PauseInput`: turns off the chosen action maps during the pause. Only with the Input System package installed.
- Options to pause the sound of the game and to pause when the game loses focus.
- The Inspector of the manager shows who is pausing the game in Play mode.
