# Ash & Salt: grey-box prototype 1

## Run it
1. In Unity Hub, choose Add > Add project from disk and pick this folder (Unity 6000.7.1f1).
2. Open Assets/AshAndSalt/Scenes/Greybox and press Play.

## Put it on an Android phone
1. Turn on USB debugging on the phone and connect it with a cable.
2. File > Build Profiles > Android > Switch Platform.
3. Press Build And Run.

## Controls
| Action | Phone | Computer |
| --- | --- | --- |
| Move | Drag on the left side | WASD |
| Look | Drag on the right side | Q / E or mouse drag |
| Knuckles | HIT | J |
| Dodge | DODGE | Space |
| Salt shotgun | SALT | K |
| Lighter flame | Hold FIRE | Hold L |
| Chain | CHAIN, then swipe away from the enemy | I, then I again |

## How to win
Break the grip, chain the demon when it is exposed, then destroy it before it returns.
Yellow means an attack is coming.

## Tuning
Weapon, chain and grip numbers are at the top of Assets/AshAndSalt/Scripts/CombatCore.cs.
Enemy speed, warnings and damage are at the top of Assets/AshAndSalt/Scripts/EnemyController.cs.

## Characters
Models are in Assets/AshAndSalt/Resources/Characters. To swap in a better one, replace Mara.fbx and its textures
and keep the same animation names (Idle, Run, Dodge, Punch1-3, Shoot, Flame, ChainThrow, ChainHold, ChainPull, Hit, Death).

## Not in this version
Sigils, the grab attack, the puzzle, the boss, sound and vibration.
