# Ash & Salt: grey-box prototype 1

## Set up
This repository holds the game code. The first time, add Unity's own project files:

1. Clone this repository.
2. In Unity Hub, create a new 3D project somewhere else (Unity 2021.3.33 or newer), then close Unity.
3. Copy the `Packages` and `ProjectSettings` folders from that project into this repository.
4. In Unity Hub, choose Add > Add project from disk and pick this repository.
5. Edit > Project Settings > Player > Other Settings > Active Input Handling: choose "Input Manager (Old)". Unity restarts.
6. In a new scene, create an empty GameObject and add the "Greybox" component to it.
7. Save the scene and press Play.
8. Commit `Packages`, `ProjectSettings`, your scene and the `.meta` files Unity creates.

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

## Not in this version
Sigils, the grab attack, the puzzle, the boss, sound and vibration.
