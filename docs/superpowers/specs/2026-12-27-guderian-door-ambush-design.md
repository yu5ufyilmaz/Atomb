# Guderian door ambush death: short design

**Status:** armed ending and draft approved by the user on 2026-12-27; wired into the game (`GuderianDoorAmbush`).

**Changed in the draft:** he hides behind the open leaf, the shot falls at 5.7 s, and Senekas raises a hand to the muzzle. The scene starts once the player is 1.05 m past the door, because the room's trigger already fires in the doorway.

## Why
Leaving the room door open for `ambushTimeout` (15 s) puts Guderian in the room unseen (`GuderianAI.SetupAmbush`). Entering kills the player through `TriggerAmbushExecute` with `InFrontOfPlayer`, which has no timeline, so the old `JumpscareManager` fallback plays: no gun, no player body motion. The death should frighten, and show that the open door caused it.

## Beats (about 5.5 s)
| s | Beat |
|---|---|
| 0.0 | Over the threshold, normal view, one breath beside the player |
| 0.4 | The view turns to the breath: Guderian in the dark by the door |
| 0.7 | Senekas raises his hands too late; punch, white flash, ringing |
| 1.1 | Falls on his back, head hits the floor; own arms and legs in view |
| 1.8 | Blurred: Guderian closes the open door without looking at him |
| 3.2 | He walks up and aims the pistol |
| 4.6 | Muzzle flash, black, death screen |

## Approaches
- **Code-driven, on the gameplay camera, like `LeesNeckSnapJumpscare` (chosen):** adapts to where the player crosses the threshold and to the door; frames can be sampled without Play.
- New Timeline like `TL_GuderianBehindJS`: fixed player-local keys cannot reach the real door.
- Reuse `TL_GuderianBehindJS` as it is: no door beat, and the same death twice.

## Rules
- Only the ambush uses it. Being seen during the search keeps the old fallback (out of scope).
- Punch and aim come from the existing Guderian mocap; the door close, the guard and the fall are new.
- No crawl and no "Gute Nacht".
- If the player shuts the door behind him, the behind-the-player death plays instead.
- With the component missing or disabled, the old fallback still plays.
- The tutorial rewind must restore camera, bodies, door and effects.
