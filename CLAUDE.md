# Pawmarks — notes for Claude

- `Core` has no Dalamud references. All decisions are in `Core/Placer.cs` behind `IGame`, tested with a pretend game.
  `Plugin/Game/GameReader.cs` only reads and asks the game.
- Waymarks are seen by the whole party: never replace marks that are not ours unless the player asked by hand, and never
  try in combat.
- The wiki has no licence, so its sets are downloaded by each player and never committed or shipped.
- `MapID` on the wiki is the game's ContentFinderCondition number. Normal and Savage Criterion share sets (`Core/Library.cs`).
- Log audits in `docs/AUDIT.md`, in-game checks in `docs/TESTING.md`, player-facing changes in `CHANGELOG.md`.
