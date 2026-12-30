# Pawmarks audit log

## 0.1.0.0 (2026-12-30), written before the in-game test, which passed the same day for one fight

Checked outside the game: 29 tests; every one of the wiki's 160 sets is read; the plugin's own download code read all 160
from the live site and again from its saved copy. Duty numbers were compared with the game's duty list.

Found and fixed:
- A1 Being moved inside a duty looked like entering it again, which would have put cleared waymarks back up.
- A2 Sets under one heading showed as "Standard (2)". They now show the name inside the set.
- A3 Normal and Savage Criterion have different duty numbers but the wiki lists only one. They now share.

Open:
- A4 Assumed: the preset call answers with the same codes as the clear call (the library documents only the latter). A wrong
  guess ends after four tries with a message.
- A5 Assumed: normal and Savage Criterion arenas have the same coordinates; the wiki lists them together.
- A6 On the way into a duty with several bosses the nearest one is used, which may not be the first. It corrects itself
  within 100 yalms of a boss.
- A7 Sets for a later phase in the same arena can't go up by themselves, because phases change in combat.
