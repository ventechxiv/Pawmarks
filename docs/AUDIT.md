# Pawmarks audit log

## Full audit of 0.2.0.0 (2026-12-31); A13 to A18 fixed in 0.2.1.0

Reproduced with the real Core code:
- A13 A choice is lost when the wiki changes how a fight is laid out (an arena added, or the first set renamed in a duty with
  several). The wiki's first set then goes up instead of the chosen one, even a saved one, with no message.
- A14 When that wiki change arrives during a duty, waymarks someone took down can go up again.
- A15 A page that fails on the first download is missing for up to 20 hours, and the window does not say so.
- A16 In a duty where the game allows no presets, "Take them down" does nothing, says nothing and stays pending, and saving
  answers "only inside a duty" although you are in one.

From reading:
- A17 A chosen set that the wiki removes or renames is replaced by the first set without a message.
- A18 "Check the wiki now" and `/pawmarks update` can be repeated without a pause, and claim to check while one is running.
How they were fixed: a pick now keeps the set's marks as well as its name (`Core/Pick.cs`), so its arena and set are found
again by place. Old choices are brought over once. Failed pages are counted and retried after 15 minutes. "Not allowed
here" is now separate from "still loading".

Settled:
- A19 Joining a group with waymarks up was tried in game on 2026-12-31: theirs stayed. The question was whether waymarks already up always reach the plugin within its 1.5 second wait on entering. If they came
  later, ours would replace them.

## 0.2.0.0 (2026-12-30), saving waymarks from the ground; tried in game 2026-12-31

Handled and tested:
- A8 A saved set far from the wiki's arena would have changed the keys choices are remembered by. The wiki's keys now stay.
- A9 A wiki set with the same name as a saved one can't be mistaken for it: saved choices are marked.
- A10 Deleting a saved set does not change the ground, even when its arena goes with it.
- A11 A damaged saved set in the settings file is skipped.

Open:
- A12 Saved sets work only in duties where the game allows its own waymark presets.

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
