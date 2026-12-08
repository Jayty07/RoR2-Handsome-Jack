# Handsome Jack

**Hyperion's CEO doesn't do the dirty work. He sends a robot. Then twelve more.**

A summoner survivor. Jack fights through an army of Hyperion robots that grows bigger and stronger every stage you clear.

## Skills

| Slot | Skill | What it does |
| --- | --- | --- |
| Passive | Hyperion Clearance | Each stage raises your Clearance: a higher robot cap (3 up to 12), new robot types and stronger robots. Each stage starts with free GUN Loaders. Robots inherit your items |
| Primary | Executive Order | 3-round burst. Hits mark the target, and your robots focus it |
| Primary (alt) | Hyperion Laser Sidearm | Continuous beam that marks after 0.75 s on target |
| Secondary | Call Loader | Moonbase shot: a loader lands on your crosshair (2 charges) |
| Secondary (alt) | Surveyor Swarm | 3 Surveyors that repair robots and rebuild lost limbs |
| Utility | Digi-Jack | Go invisible and leave a decoy that pulls aggro |
| Utility (alt) | Fast Travel | Swap places with one of your robots |
| Special | Constructor Drop | A Constructor that builds loaders for 20 s. Brings a Badass Loader from Clearance 4 |
| Special (alt) | Self-Destruct Protocol | Every robot charges the marked target and explodes |

## The Hyperion roster

GUN, EXP, WAR, BUL and ION Loaders, Surveyors, Badass and Super Badass Loaders, and the Constructor. Robots arrive the Borderlands 2 way: fired down from Helios or digistructed. They lose limbs as they take damage.

## Config

`BepInEx/config/com.handsomejack.survivor.cfg` controls the robot cap, robot damage, the Initial Deployment drop, the item blacklist, effects, the army HUD and the robot sound and Jack voice volumes. Lower the robot cap for big multiplayer lobbies.

## Sound

Risk of Rain 2 normally has Unity's own audio switched off. The included patcher (`patchers/HandsomeJackAudioPatcher.dll`) turns it on at launch so the Borderlands 2 sounds can play; it backs up the original setting file as `globalgamemanagers.hjbackup`. To undo it, remove the mod and verify the game files in Steam.

## Notes

Early build (0.2.x). Real models, animations and sounds load from the `models` and `sounds` folders when present; without them you get stand-in models and sounds. Fan-made: Handsome Jack and Hyperion belong to Gearbox Software and 2K.
