# Pawmarks

Enter a raid and its waymarks go up by themselves, taken from Em-Six's public
[FFXIVWaymarkPresets wiki](https://github.com/Em-Six/FFXIVWaymarkPresets/wiki). All sets there are the work of their authors.

- **More than one set?** Pick another from the dropdown. Your choice is remembered per fight.
- **Don't want them?** "Take them down" clears them for this duty; "No waymarks" in the dropdown keeps that fight without.
- **Like the ones your group uses?** Type a name and press "Save these" to keep the waymarks on the ground, whoever put them
  there. They join the dropdown for that fight, even when the wiki has none for it.
- **Several bosses?** The next boss's waymarks go up as you get near it.
- **Your party sees them too,** so waymarks someone else has put up are never replaced unless you pick a set yourself.
- The game does not allow changing waymarks in combat. A pick made in combat goes up afterwards.

Not every fight has waymarks on the wiki; the window says so when there are none.

The wiki is read once a day from GitHub and kept on your PC. Nothing about you or your character is sent.

## Installing

1. In game, type `/xlsettings` and open **Experimental**.
2. Under **Custom Plugin Repositories**, add this address, press **+** and save:
   `https://raw.githubusercontent.com/ventechxiv/DalamudPlugins/main/repo.json`
3. Type `/xlplugins`, search for **Pawmarks** and install it.

## Commands

| Command | What it does |
|---|---|
| `/pawmarks` | Open the window |
| `/pawmarks place` | Put the waymarks up now |
| `/pawmarks clear` | Take them down |
| `/pawmarks save <name>` | Save the waymarks on the ground under that name |
| `/pawmarks on`, `off` | Switch the automatic part on or off |
| `/pawmarks update` | Check the wiki now |
| `/pawmarks changelog` | What's new |

## Build it yourself

```powershell
dotnet build src/Pawmarks.Plugin -c Release
```

In game: `/xlsettings` > **Experimental** > **Dev Plugin Locations**, add the full path of
`src\Pawmarks.Plugin\bin\Release\Pawmarks.dll`, press **+** and save. Then `/xlplugins` > **Dev Tools >
Installed Dev Plugins** and switch on **Pawmarks**.

Tests: `dotnet run --project tests/Pawmarks.Tests`. Set `PAWMARKS_WIKI` to a folder with a clone of the wiki to also check
that every set on it is read.
