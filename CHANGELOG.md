# Changelog

## 0.2.1
- Fix: models and sounds now load when r2modman flattens the package folders on install (it put every file straight into the plugin folder, so 0.2.0 fell back to the placeholders).

## 0.2.0
- No Unity needed: Jack's and the robots' models, textures and animations load at startup straight from the .glb files in the plugin's `models` folder.
- New animation player (no AnimatorController): locomotion picked from movement, attacks and spawns on an action layer, Jack's skill gestures on the upper body, and his aim layers.
- Robots play Borderlands 2's own animations at Borderlands 2's stride speeds, and their sounds fire on the exact frames Borderlands 2's animation data cues them (servos, stomps, transform, footsteps).
- Borderlands 2 robot sounds wired the way the game wires them: rifle fire (each GUN Loader rolls a Bandit, Dahl, Jakobs, Torgue or Vladof rifle), BUL shotgun, ION shock, WAR and Super Badass cannons, Badass eye blaster, EXP self-destruct, moonshot air brake and impact, digistruct, hit sparks, critical-damage alarm, aggro, melee and death voices, Surveyor jets and repairs, Constructor laser and building.
- Jack's barks use his Borderlands 2 voice lines when installed, and nothing is posted to chat any more (the Bark Subtitles setting is gone).
- New Audio settings: robot sound volume and Jack voice volume.
- Digi-Jack uses Jack's model, tinted digital cyan.

## 0.1.2
- Borderlands 2 Handsome Jack supported: pistol muzzle on his R_Weapon_Bone socket, chest on Spine3 (BL3 model names still work as fallbacks).
- Borderlands 2 robot models supported: per-robot bone mapping (R_Weapon_Bone, Eye, Torso, Dome, Body) and hitboxes sized to the real models.
- Robots play Borderlands 2's own animations when the model has them: moonshot landing (spawn_sky), digistruct, attacks, deaths.
- Loaders that lose a leg switch to Borderlands 2's injured idle and crawl.
- Moonshot stand-up lengthened to 1.75 s so the BL2 unfold animation reads.

## 0.1.1
- Jack's skills play the new gesture animations ("Gesture, Override" layer), with Commando fallbacks on the placeholder model.
- Model swap keeps the aim layers working on the real model.
- Release builds produce an r2modman-ready zip.

## 0.1.0
- First build: Handsome Jack survivor, 8 skills, 10 Hyperion robot types, Clearance progression, Borderlands 2 style arrivals and limb damage.
