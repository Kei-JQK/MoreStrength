**AI-assisted: the code and this README were written with an AI assistant, then tested in the real game by the
author. Treat it as unreviewed code — it is ~230 lines, and reading it before installing is fair.**

# More Strength

A [BepInEx 5](https://github.com/BepInEx/BepInEx) mod for **The Long Drive** that makes the player stronger:
heavy items can be carried and vehicles are easier to push.

Built for the game's **beta** branch, `2024.11.26b` — the build [TLD RevaMP](https://tldrevamp.com) runs on.
It needs no RevaMP code and loads on a plain BepInEx 5 install too.

**Version 0.2.0.** The six field names it writes were checked against this exact build, nothing else.

## What it changes

Six numbers on the local player; all of them are public fields the game already reads every frame:

| Field | What it does | Vanilla | Default |
| --- | --- | --- | --- |
| `fpscontroller.maxWeight` | Heaviest item (kg) that can still be carried | 85 | 500 |
| `fpscontroller.maxPickupForce` | Speed cap (m/s) of the held item | 6 | 12 |
| `fpscontroller.dropDist` | How far the item may lag before it is dropped | 1.25 | 4 |
| `mainscript.pushForce` | Push force for `pushablescript.Push` (cars, carts), multiplied | 500 | ×3 |
| `fpscontroller.pushgripForce` | Push-grip force (grab a vehicle and walk it), multiplied | 300 | ×3 |
| `fpscontroller.throwForceM` | Speed of the **charged** throw (hold F, release), multiplied | 1000 | ×2 |

**No Harmony patches.** Nothing in the game is wrapped or replaced, so no game method can break because of
this mod. No game files are modified and no save data is touched.

## Why vanilla can't carry a full 60 L barrel

`fpscontroller.PickedUpForceAdd` computes

```
weightM        = Mathf.InverseLerp(maxWeight, minWeight, item.mass)
hold velocity  = Vector3.ClampMagnitude(..., maxPickupForce * weightM)
walk speed     = FdefMaxSpeed * weightM          // fpscontroller.Move
```

At `mass >= maxWeight` this gives `weightM = 0`: the held body is clamped to zero speed **and** the player's
walk speed becomes 0, so the barrel is pinned to the ground, and it is dropped once it lags past `dropDist`.
Vanilla `maxWeight` is 85, which a full 60 L barrel passes.

Raising `maxWeight` keeps the weight feel: a 300 kg engine still slows the player to about 40 % speed, it just
no longer sticks to the floor.

## Install

1. Install **BepInEx 5.4.23** into the game folder (TLD RevaMP's installer already includes it).
2. Put `MoreStrength.dll` into `BepInEx/plugins/` (a subfolder is fine), or extract `MoreStrength-0.1.0.zip`
   into the game folder.
3. Start the game. The config appears at `BepInEx/config/keijqk.morestrength.cfg`.

## Settings

Edit the file, or use RevaMP's **Mods → More Strength → Settings** card. The card shows typed input fields (not
steppers); values apply while the game runs, no restart.

```ini
[General]
Enabled = true

[Strength]
CarryMaxKg = 500
HoldSpeed = 12
DropDistance = 4
PushMultiplier = 3
PushGripMultiplier = 3
ThrowMultiplier = 2
```

`CarryMaxKg` below 1200 cannot lift a car (about 1.2 t): `weightM` stays 0. Values are clamped in code
(1–100000 for mass, 0.1–1000 for speeds, 1–1000 for multipliers, 1–100 for the throw), and the mod never makes
the player weaker than vanilla: a value below the game's own is raised to it.

## Throwing

`fpscontroller.Drop` has two branches:

```
throwForce > minThrowForce   ->  pickupable.Drop(Th.forward * throwForce * throwForceM)
otherwise                    ->  pickupable.Drop()        // just let go, vanilla distance
```

`throwForce` charges while F is held, from 0.2 up to 1, and drops back to 0 on release. So the **charged** throw
is `throwForce * throwForceM`, and `throwForceM` is what `ThrowMultiplier` scales — a tap-drop (`throwForce` still
at or below `minThrowForce`) takes the second branch and is exactly as vanilla.

`pickupable.Drop(Vector3)` applies it as a velocity change: `RB.velocity = v1 + throwForce * Time.fixedDeltaTime /
RB.mass`. That is why the effect is much larger on light items than on a 45 kg tank — and why a heavy object
needs a bigger multiplier if you want it to fly.

## Verified in game

Same save, a 90 kg water tank (`Bus02Tank`) — vanilla `weightM = 0` (cannot be lifted), after the mod `weightM = 1`:

```
[Info   :More Strength] More Strength 0.2.0 loaded: carry 500 kg, push x3
[Info   :More Strength] applied to player: maxWeight 85 -> 500, hold 6 -> 12, dropDist 1.25 -> 4, pushForce 500 -> 1500, pushgrip 300 -> 900, throwForceM 1000 -> 2000
```

The throw was measured with a diagnostic plugin that holds an item, sets `throwForce` to a full charge, drops it
and reads the body velocity back:

```
ThrowMultiplier 1:  throwForceM=1000  after drop rbVel=(-19.75, 0.00, 3.13)
ThrowMultiplier 3:  throwForceM=3000  after drop rbVel=(-59.26, 0.00, 9.39)
```

Exactly ×3 on the impulse, which is the number `fpscontroller.Drop` uses — and a plain tap-drop never reaches
that branch.

## How it works

- The runner writes those five fields every frame on `mainscript.s.player`, and restores the game's values when
  `Enabled = false`.
- **It survives scene loads.** The game destroys BepInEx's manager object — and plain `DontDestroyOnLoad`
  objects — when a scene loads, which silently stops a plugin's `Update`. The runner therefore uses
  `HideFlags.HideAndDontSave` and re-creates itself from a static `SceneManager.sceneLoaded` handler, which
  outlives the object. (A first version without this did nothing at all in game.)
- **The settings card uses typed fields** because RevaMP draws a stepper only for a *ranged* number: dropping
  `AcceptableValueRange` gives an `InputField`, so the limits moved into the code.

## Multiplayer (TLD RevaMP)

- Carrying is local player physics, so it works as usual in a session.
- Pushing is applied by the **owner** of the pushed object (`Net/Entities.Push.cs` reads `mainscript.pushForce`
  on that machine), so a car owned by another player is pushed with *their* setting. Same values on every
  machine avoids surprises.
- The mod does not register with RevaMP's multiplayer API, so it is not part of the join mod check and other
  players are not required to install it.

## Compatibility and versioning

- Works with TLD RevaMP or a plain BepInEx 5 install; it does not reference any RevaMP assembly.
- 0.x while the game itself is a beta build: if a game update renames one of these fields, the mod needs a
  rebuild. `0.1.1` for fixes, `0.2.0` for new features, `1.0.0` once the field usage is settled.

## Build from source

No .NET SDK needed — it uses the .NET Framework `csc.exe` that ships with Windows:

```
powershell -ExecutionPolicy Bypass -File build.ps1 -Deploy
```

`build.ps1` finds the game through Steam's registry and library list (or `-GameDir "C:\...\The Long Drive"`),
references `TheLongDrive_Data/Managed/{mscorlib,netstandard,UnityEngine*,Assembly-CSharp}.dll` plus
`BepInEx/core/BepInEx.dll`, and writes `dist/MoreStrength.dll`.

## How this was made

The design decisions and all in-game testing are the author's. The code was written with an AI coding assistant
working from a decompiled view of the game's own methods (`fpscontroller.PickedUpForceAdd`, `fpscontroller.Move`,
`pushablescript.Push`), and every claim here was checked at runtime with a diagnostic plugin that reads the
live field values back — the before/after numbers above are from that plugin, not from assumptions. The
`weightM` formula and the scene-load behaviour were both found this way, after a first version that looked
correct and did nothing.

## Licence

GPL-3.0 — see [LICENSE](LICENSE).

The Long Drive is by Gab and Genesz. This is an unofficial fan mod, not affiliated with them or with TLD RevaMP.
