# Changelog

## 0.3.1
- **New run, sprint and shooting animations for Jack:**
  - His run, backpedal, strafes and sprint keep Borderlands 2's leg cycles and left-arm swing, but his right arm now hangs at rest with the pistol, as in his idle, with a little of the arm swing kept.
  - Longer strides: the leg swings are scaled up (1.5x for the runs, 1.4x for the sprint) and his hips drop to keep the planted foot on the ground. Each cycle covers 1.3-1.5x the ground, so at Risk of Rain 2 speeds his legs turn over that much slower with bigger steps, like the other survivors.
  - Slower legs in the air: the take-off (now 0.55 s) and double jump (0.65 s) play slower, the run cycle slows to a third of its speed as he leaves the ground, and the air poses blend in over 0.3 s instead of 0.18 s.
  - Executive Order and the laser share one new pose: his right arm locked straight out, gripping the pistol.
  - While he shoots, the arm turns onto whatever he's shooting at (the point down the aim ray), with the gun kept upright.
  - Strafing while shooting turns his body left (right shoulder to the target) by up to 60°. The arm and his head stay on the target, and the legs run relative to the way his body faces.
  - Each Executive Order shot kicks the gun up at the shoulder and wrist. The arm stays up 0.45 s after a burst (0.3 s after the laser), so it holds steady between bursts.
  - His right hand now grips the pistol (his BL2 wrist-laser fist, trigger finger half open) in all of these.
  - These replace the wrist-laser and taunt-point gestures used before.
- **Digi-Jack's decoy no longer plays the survivor death sound** (inherited from the Commando body it's built on). That sound is for Jack himself; the decoy de-rezzes with a low digistruct fizz.
- **Jack's animations rebuilt from Borderlands 2's own Anim_Jack set:**
  - Idle and death are his BL2 animations; the runs and sprint use his BL2 leg cycles.
  - Call Loader is his grenade lob (Attack_Grenade).
  - Constructor Drop is his flare call (Attack_Flare).
  - Surveyor Swarm is a beckon (Taunt_Var2).
  - Digi-Jack is his digistruct split (Attack_DualSplit).
  - Fast Travel is his ECHO-device move (Burrow_Enter).
  - Self-Destruct is Smash_Button.
  - In character select he plays the whole Taunt_Var1.
  - Jump, rise, fall, double jump and hard landing (which BL2's Jack never does) are composed from his own BL2 poses: the run push-off, the knockback air and recovery crouch, the split crouch and the flare's arms-up.
  - Root motion is removed so he stays on his capsule. Gesture playback times are lengthened to fit the longer BL2 moves; skill timing is unchanged.
- **Loaders ragdoll again:** they were using the Stone Golem's death state, which removes the model (vanilla Golems leave no corpse). They now have their own death state that keeps the model as a corpse from the moment they die. The ragdoll logs a warning if it ever can't start.
- **Slower grenade throw:** the Loader grenade throw plays over 1.65 s, up from 1.1 s. The grenade still leaves the hand at the same point in the animation.
- **Siege mode takes 25% longer to enter** for every Loader: WAR, Badass and Super Badass go from 1.5 s to 1.9 s, and Saturn from 3 s to 3.75 s. Firing starts once they've settled. R&D Quick Brace still takes 40% off.
- **Optimization pass:**
  - Fixed a memory leak. The sound throttle added a new entry for nearly every gunshot or footstep and never removed any, so it grew all run. It now rounds positions to 25 cm and prunes old entries.
  - One-shot sounds reuse a pool of audio sources instead of creating and destroying a GameObject per shot.
  - Army lookups (HUD, R&D screen, Call Loader, Fast Travel, Self-Destruct) walk a registry of robots instead of every body in the scene, once per frame at most. The director scaling, Constructor build-beam lookup and debug god mode use the registry too.
  - The HUD panel rewrites its text only when a value changes.
  - The ION bubble checks for projectiles without allocating, and looks up its R&D upgrades twice a second instead of on every use.
  - Second pass:
    - Game prefabs used during play (siege tracers, landing dust, explosion pops, napalm, shield break) are loaded once and kept.
    - Muzzle and turret-mount lookups no longer allocate per shot.
    - All data chips share one material.
    - The once-a-second cap check no longer builds lists.
    - Surveyors re-check line of sight to whoever they're repairing five times a second, not every physics tick.
- **Data chips are shared:** any player can pick up a data chip (they fly to the nearest survivor), and every Jack in the lobby gets 1 RP for it.
- **R&D terminals only in runs with a Jack:** a terminal spawns only while a player is alive as Handsome Jack, and only Jack can use one.
- **Army HUD in Risk of Rain 2's style:** army count, Clearance, Call Loader and RP now sit in a panel inside the game's own HUD, above the skill bar. It uses the game's lettering and a dark translucent panel with a thin yellow top edge. Clearance shows as pips, and the picked loader's cooldown has a recharge bar. It scales and hides with the HUD.
- **All robots -25% health and damage:** this covers every Loader, Saturn, Surveyors, Constructors and turrets, including their per-level gains. Shields that come from health (the BUL riot shield, the ION bubble) shrink with it.
- **Badass Constructor is now the Constructor branch's R&D capstone** (it replaces Mass Production). It no longer arrives on its own from Clearance 4.
- **Constructor escorts need R&D:** the Badass Loader lands beside a Constructor only once Badass Authorization is researched, and the Super Badass Loader only with Super Badass Authorization (it takes the place of the Badass). A Badass Constructor builds Badass Loaders only with Badass Authorization. Calling another Constructor no longer destroys the last escort.
- **Constructor has no time limit:** it stays until it's destroyed. Calling Constructor Drop again destroys the old one, but everything it built stays. Its limits now count only what it has standing: up to 6 Loaders (Badass: 12), and it builds more as they're destroyed.
- **Constructors build Surveyors:** a Constructor keeps up to 2 Surveyors flying (Badass Constructor: 4), building one per cycle until it has them. Before, it was a 30% chance.
- **Loader voice lines pitched down 25%:** the sound files are lower, and they still play at the faster 1.25x delivery. Saturn uses the same lines at normal speed, so his voice is 25% deeper too.
- **Research and Development (R&D):** press **U** (configurable) to open Hyperion's upgrade terminal. It's a Borderlands-style screen: ink-outlined, cel-shaded panels in Hyperion yellow, with an inked still of each loader behind its tree. Those stills are rendered in game from the installed models. Single player pauses while it's open.
  - **Research Points (RP):** 4 when the teleporter finishes charging, 2 for a boss, 1 for an elite your robots kill, and 1 per 20 robot kills. All of these can be changed in the config. RP and upgrades last the run.
  - **Nine branches** (Hyperion Logistics, GUN, EXP, WAR, BUL, ION, Heavy Loaders, Surveyor, Constructor). Each has two Tier 1 nodes (3 RP), two Tier 2 nodes (6 RP) and a Capstone (15 RP, needs Loop 1). A branch opens with its loader's Clearance. 45 upgrades in all, e.g. WAR Loader: Extended Barrage, Quick Brace, HE Slugs, Long-Range Optics, Rolling Thunder.
- **Call Loader reworked:** it sends the loader you picked, and each loader has its own cooldown (Surprise Me 6 s, GUN 8, EXP 10, WAR 18, BUL 16, ION 20, Badass 45, Super Badass 75, Saturn once a stage). The skill itself has a 1 s lockout. **Hold** Call Loader for a nine-wedge loader wheel: point and let go to call, let go in the middle to cancel. You can also pick a loader in the R&D roster strip. Surprise Me is the old random Clearance roll, 4% Saturn chance included. The Badass, Super Badass and Saturn join the roster through the Heavy Loaders branch.
- **R&D terminals:** a Hyperion kiosk digistructs near you at the start of every stage (the Bazaar too), and another appears by the teleporter once it's charged. Walk up and interact to open R&D. With **Research At Terminals Only** on (the default), that's the only place you can research. The R&D key still opens the screen to browse and pick loaders.
- **RP data chips:** Research Points from kills (bosses, elites, every 20th robot kill) drop as yellow Hyperion data chips. They fly to the nearest Jack within 10 m and last 90 s. Teleporter RP is still given directly. Turn off **RP Data Chips** to have kill RP go straight into your balance.
- The HUD shows your picked loader, its cooldown and your RP. The debug menu can grant RP and research everything.
- **Army cap:** starts at 5 on stage 1, gains 1 each stage up to 9 on stage 5, then 1 more each loop (10 on Loop 1, 11 on Loop 2, ...). The old 12 ceiling is gone. The new **Robot Cap Limit** config sets one if you want it (0 = none).
- **Constructor builds count toward the cap:** a Constructor builds Loaders and Surveyors until Jack's army is full, then waits for room. (The Constructor Live Builds config is gone; the cap does that job now.)
- **Cap check every second:** if the army is ever over its cap, its least powerful robot breaks down, the oldest of those first (Surveyors, then GUN/EXP, BUL/ION, WAR, Badass, Super Badass), until it fits.
- **Surveyors think like BL2's (AIDef_ProbeRepair):** they switch between a support stance and a combat stance, with BL2's transform sounds.
  - **Support:** when a robot nearby is hurt or missing a limb, they fly over and hang about it at BL2's repair spots (7-10 m out, up high, moving every second) with a green repair beam on it. The beam heals 4% a second and digistructs lost limbs back on.
  - **Combat:** with nothing to fix, they pick one of BL2's attacks: circling sweeps that rain plasma onto the target, a repulsor field that buzzes right round it shocking and shoving enemies away, or a dive bomb that pulls out 35-40 m and dives in to drop its shock bomb.
  - Otherwise they keep formation by Jack. Repair beam start/stop, transform and swoop-blast sounds are BL2's, and everyone in multiplayer sees and hears them.
- **Guns in hands:** Jack now holds a Hyperion pistol (BL2's own, from his boss fight), and his shots, muzzle flash and tracer leave its barrel. GUN Loaders hold a Hyperion SMG and fire from its barrel.
- **BUL Loader's gun** shrunk to its BL2 size. Its forearm socket scales it down to 0.22x, which was missed before, leaving it about 4.5x too big. Its shotgun now fires from the barrel.
- **Loader voices 1.25x faster:** loader voice lines (Mon_Loader_Vox_*) play at 1.25x speed, except Saturn's.
- **Turrets are their own robots now**, built from Borderlands 2's turret data (Skel_HyperionTurret_Gun):
  - **Saturn** carries four (GD_BigLoaderTurret): two on top of his shoulders beside his head, and one bolted sideways to the outside of each thigh. They ride along as he walks. They have their own health and can be shot off. As in BL2, 65% of the damage they take carries through to Saturn, and they shut down when he dies.
  - **The Badass Constructor** carries two the same way (BL2's SpawnTurret_L/R), hanging upside down under the plates that stick out of its sides, and rebuilds a lost one after 25 s.
  - **The Constructor** builds its own turret (GD_ConstructorTurret) on the ground beside it a few seconds after landing. The turret stands on its stand with a shield, and the Constructor builds a new one 20 s after it's destroyed. It breaks down with the Constructor.
  - Every turret swings round on its post and tilts its gun onto the target, then fires from the end of its barrel. Saturn's and the Badass Constructor's fire bursts of up to 6 shots (35% each, 2-3 s apart). The Constructor's fires bursts of 4-8 shots at 150%.
  - BL2's own sounds: the turret shot (Mon_Ultimate_Bunker_Turret_Shot), the Constructor turret's shot and tail (Mon_Loader_Eye_Attack_Fire, Wep_SMG_Tediore_Shot_Release), the scanning motor while it turns (Wep_Soldier_Turret_Scan_Motor) and the deploy sound (Mon_Constructor_Turret_Deploy).
- **Saturn's rocket pods** now stand upright on top of his shoulders, and his rockets climb out of their tops one after another.
- **Saturn's real size:** the earlier resize only changed his hitbox. His model is now scaled to 45 ft (13.7 m) too.
- **Siege barrels fire in turn:** WAR, Badass and Super Badass siege volleys walk down the barrels one at a time, left and right, instead of firing every barrel at once. Saturn's two cannons alternate the same way. Total damage is unchanged.
- **Nuke mushroom cloud from Borderlands 2:** the Constructor's nuke now goes off with BL2's own explosion (Part_Soldier_Turret_Nuke), rebuilt emitter by emitter from the game's particle data and textures: a white-hot flash, a burst of fireballs, a rising column, a swelling 12-20 m mushroom cap with the skull and crossbones glowing in it, a ground glow and a smoke shock ring, all cooling from burning orange to dark smoke over about 5 s. It replaces the stack of Risk of Rain explosions it used before.
- **Siege mode turret stance:** a planted WAR, Badass, Super Badass Loader or Saturn keeps its legs where it dug in, and its upper body swivels on its hips to track the target (up to 170 degrees either way, at a heavy 100 degrees a second). Its guns turn with it.
- **Firing points on the models:** shots and projectiles now come out of the guns that fire them, at the barrel sockets Borderlands 2 uses:
  - WAR and Badass Loader siege slugs from the ends of their two shoulder cannons; the Super Badass's from all six barrels in turn.
  - Saturn's shells from the muzzles of his shoulder cannons; his rockets and Surveyors from the launchers on his back.
  - Badass Loader back-pod rockets from its pods. Eye blasts from the eye. ION shock balls from the tip of a tesla-coil arm.
- **Siege fire sounds as in BL2:** the WAR and Badass Loader siege and Saturn's cannons fire with Mon_Ultimate_Bunker_Turret_Shot, the Super Badass with the WAR cannon sound, and Saturn's cannons charge up with Mon_Loader_Charge_Cannons first.
- **No more rebar:** the siege and Saturn cannon shots use a plain slug streak instead of MUL-T's rebar tracer, which left spikes stuck in the ground.
- **ION Loaders** wear their real BL2 kit: tesla coils in place of forearms and hands (BL2 shrinks those bones under the coils), the electrical backpack with its twin antennas, and their blue hip plates.
- **ION shield** redrawn: a translucent blue hexagon bubble that glows brightest at its edges, instead of an opaque black dome.
- **Saturn** stands about 45 ft tall (13.7 m), from his lore height of 40-50 ft. His hitbox and stomp shrank to match. His thigh turrets now lie on their sides, bolted to the outside of his thighs.
- **Textures:** the Saturn turrets now use their real Borderlands 2 texture with corrected UVs (they were unreadable before), and all robot attachments are baked at twice the resolution, so the metal detail on guns and armour plates is sharp.
- **Multiplayer:** other players now see loaders walk, run and sprint. Only the host's copy of a robot has a real motor speed, so on everyone else's screen the robots slid around in their idle pose. Each client now measures how the robot actually moves and animates from that.
- **ION Loaders** rebuilt from Borderlands 2's AI and shield definitions:
  - **System link**: it plants itself, spins up with its arms raised (Signal_SystemLink, with its tesla coils arcing) and raises a hexagon bubble about 5.5 m across for about 16 s, then winds down. Shots from enemies outside glance off the bubble, and enemy projectiles stop on it. Friendly fire, splash that goes off inside, and anyone walking pass through. Enemies who step inside get lightning from the loader's pack. The bubble collapses early if it soaks more than 60% of the loader's health, or if the loader is stunned or frozen.
  - Other loaders (not EXP or ION Loaders) walk in under a friendly bubble while it's up, and the bubble protects Jack and other players inside it too.
  - Its other attacks: shock balls fired from its arm on the move (5-20 m), an eye blast, and a punch up close. It no longer throws grenades, since both its arms are tesla coils.
- **EXP Loaders** follow BL2's suicide sequence:
  - **Priming**: once a target is within 20 m, it stops and throws its arms down (Signal_Suicide at BL2's 0.75 speed). Its chest core lights up and the beeping starts. From then on its eye glows red and flickers, its core pulses and throws sparks, and it sprints at its target.
  - **About to blow**: within about 4 m it shudders while lightning crawls over it and shock rings roll off it, with BL2's pre-charge sound.
  - **Explosion**: a white flash and a column of fire thrown straight up (BL2's Explosion_StraightUp), a ring of fire, a shake, and 600% incendiary damage in 5.12 m. It goes off the same way when it's shot down, as in BL2.
  - **Death**: the blast takes the upper body. The legs stagger and fold on their own with BL2's Death_Legs animations, while the hips burn and spit sparks.
  - The leap now uses BL2's leap animations (launch, in-air and landing). EXP Loaders no longer throw grenades.
- **Loader ragdolls**, built from Borderlands 2's physics asset for the loader skeleton. They have the same 11 bodies: hips, torso (carrying the arms and head), and each leg's thigh mount, thigh, knee, shin and foot. The joints use BL2's swing and twist limits, and each body gets BL2's relative mass. The collision shapes are fitted to each robot's own mesh, so every variant, including Saturn, gets shapes that match it. Ragdolls run on every player's screen and freeze once the corpse has lain still for 12 s. They follow the game's corpse settings: the corpse limit (`corpses_max`) and how old corpses are cleared (`corpses_disposal`: right away, or once out of sight). When a loader goes limp follows BL2's death settings:
  - GUN, BUL, ION and Badass Loaders play part of their death animation, then collapse, carrying on with the motion they had.
  - WAR and Super Badass Loaders and Saturn have no death animation in BL2, so they drop straight into the ragdoll.
  - The EXP Loader's legs stagger through their animation, then fold.
- **Performance**, so big armies don't lag:
  - The armour, guns and pods on the bigger loaders were dozens of separate rigid pieces, each its own renderer: 15 on a Super Badass Loader, and every one costs a draw call plus a material update each frame. At load they're now baked into the robot's skin, each piece locked to the bone it hung from, so they move exactly as before. That leaves one renderer per material, three or four on a heavy loader. The BUL riot shield stays separate so it can still break off.
  - Robots skin with only as many bones per vertex as their meshes use, usually one, since they're rigid machines. Where a model is split into one renderer per material (Jack's mask), each renderer now holds only its own vertices instead of the whole model.
  - Robots far from the camera are posed less often: every 2nd frame past 30 m, every 3rd past 55 m and every 4th past 90 m, adjusted for size so Saturn keeps full detail further out. Off-screen robots are posed about 10 times a second. Their animation clocks keep running, so nothing gets out of step.
  - Robot sounds past 95 m (where they've faded to silence anyway) aren't played. No more than 5 copies of one sound and 40 sounds in total play at once, so a crowd's footsteps and gunfire don't pile up.
  - The robots' target searches are spread across ticks instead of all landing on the same frame.
  - Damage sparks aren't spawned for robots more than 70 m away.
  - Ragdolls use lighter physics settings and freeze after 6 s once they've stopped moving. A robot that dies off screen skips the physics and just falls with its death animation.
- **Limbs get blown off**, as in Borderlands 2. Losing a limb used to be invisible: it only changed the robot's stats and attacks.
  - **Arm (below 30% health):** the gun arm blows off at the shoulder joint in a burst of sparks. The shoulder armour stays.
  - **Leg (below 60% health):** the right leg blows off at the hip and the loader drops onto its torso. It drags itself along on its left leg with BL2's crawl animations and fights lying down. If it dies while down, it goes straight to ragdoll.
  - A lost limb flies off as a burning chunk with physics and is gone after 10 s, as BL2 does it. The chunks are local to each player's screen.
  - When Surveyors rebuild a limb it reappears, and a downed loader gets back up with BL2's get-up animation.
- **Saturn matches Borderlands 2 more closely**, and he's 1.5x bigger (about 16 m tall). His stomp's reach grew with him.
  - His arm cannons sit on his shoulders at full size, facing forward. Before, they floated well out to the side.
  - He has no arms, as in BL2. The cannons take their place.
  - He carries his four gatling turrets: BL2's own turret model, one on each shoulder and one on each thigh. They fire on their own at whatever he's fighting, taking turns, with BL2's fire rate and damage and its turret shot sound.
  - His name shows correctly in the HUD.
- **Loader paint fixed.** The loaders' paint jobs came out with a ghost of the texture layout smeared over them, and Saturn wore a GUN Loader's paint. The mask textures that say where each colour goes are packed as two panels (detail on the left, colour masks on the right), and the whole texture was being read as masks. Every loader and its armour is now repainted from the right masks. Saturn and the Super Badass Loader use their own BL2 yellow paint.
- The Super Badass Loader has no arms, as in BL2; its six cannons take their place.
- **Jump jets**, as in Borderlands 2. Loaders hop to reach ledges and platforms they can't walk to, and bound across long distances. A hop uses BL2's own leap animations (crouch, airborne, heavy landing) and jump-jet sounds, with thrust burning from the soles of its feet.
  - A loader hops when its target is up on a ledge it can't see from below, when its target is more than 40 m away, or when it has fallen far behind Jack. EXP Loaders always go after a target that's above them.
  - It only hops onto solid, standable ground, and only when nothing blocks the arc. Each loader waits about 6 s between hops.
  - Robots no longer take fall damage.
  - Saturn, Constructors and loaders that have lost a leg don't hop.
- **Hidden Hyperion debug tools.** To unlock them, go to the character select screen, select Handsome Jack, and enter the Konami code on the keyboard: Up, Up, Down, Down, Left, Right, Left, Right, B, A. A chat message and the achievement sound confirm it, and the unlock is saved in the config. After that, press F7 (configurable) during a run as Jack to open the panel. The tools are host or single-player only:
  - Spawn any robot at the crosshair, including Saturn and Surveyors, plus a Constructor drop. Debug spawns ignore the cap and don't damage anything when they land.
  - Fill the army to the cap, or recycle the oldest loader.
  - Override the Clearance level.
  - Make robots invincible.
  - Blow off or repair limbs, damage every robot to 40% or heal them all.
  - Raise every ION shield, send heavy loaders into siege mode, and prime or detonate every EXP.
  - Kill all robots, reset Jack's cooldowns, pause enemy spawns, or kill all enemies.
- **Call Loader recycles your oldest loader at the cap.** It used to do nothing and refund the charge. Now your oldest loader blows its circuits in a burst of sparks and drops, and the new one lands in its place. Constructor builds and Saturn don't take a slot and are never recycled. Jack doesn't react to a recycled loader as if it had been destroyed.
- **Enemies spawn around loaders**, not just around players. When the game picks who its next enemies spawn near, each living loader is a candidate with the same chance as a player. This only changes where enemies appear, not how many come. The teleporter boss still appears at the teleporter. Loaders of every kind count, including Saturn and the Badass loaders; Surveyors and Constructors don't. A new config option, Army > Loaders Count As Players, sets each loader's chance relative to a player: 1 is the same chance (the default), 0.5 is half, and 0 turns it off.
- Robots never target the Newt, and they don't pick fights at all in the Bazaar Between Time. Before, loaders could open fire on him and get everyone thrown out.
- Robots no longer teleport to Jack when he gets far away. They walk back to him when there's nothing to fight.
- Damaged robots spark and sputter. Below half health they throw sparks, faster the lower they get, with BL2's loader spark sounds. Below a quarter they also pop with small bursts.
- Robots inherit half of each copied item stack, rounded up, so every item still has at least one stack. An item that works on a chance or a guaranteed trigger still works the same way; only the stack bonus is halved.
- **Jack's voice lines** from Borderlands 2: 117 takes across 17 of his lines. The voice files come from your own copy of the game via the extractor and aren't in the repository. He says them when he calls loaders, marks targets, drops a Constructor, sets off Self-Destruct, loses a robot, gets hurt, takes a big hit, loses his shield, is low on health, starts the teleporter, deploys his decoy, dies, and respawns ("New-U").
- The Loop counter now goes up once per full loop of five stages, not on every stage after Clearance 5. Loop 1 shows from stage 6, which is also when Saturn can first appear. Loop 2 shows from stage 11.
- New BL2 sounds: ION bolt start and stop, shield touch, EXP suicide transform, EXP breakdown, loader explosion.

## 0.3.0
- WAR, Badass and Super Badass Loaders now attack with their Borderlands 2 move sets, read from the game's own AI and weapon definitions. They no longer fire homing missiles:
  - **Siege mode** fires railgun slugs from the shoulder guns: 15 rounds over 6 s of fast, straight, direct-hit incendiary slugs. WAR and Badass fire two per round; the Super Badass fires six (three barrels on each shoulder). The slugs have BL2's turret-shell and impact sounds.
  - **Eye blast** fires an electric ball from the eye at enemies 5-30 m away, bursting with a small shock blast and BL2's eye-attack sounds.
  - **Stomp** hits anything within 5 m.
  - **Back pods** (Badass only, borrowed from the JET Loader as in BL2): three volleys of two rockets thrown straight at the target, 11-40 m, with BL2's barrage sound.
- These three no longer throw grenades. The regular loaders still do.
- Only EXP Loaders sprint, at Borderlands 2's 3x suicide sprint. They now use BL2's EXP AI: sprint at the target, leap at it in a 45-degree arc from up to 10 m, and explode within about 4 m, including where they land.
- The bigger the loader, the slower it moves: GUN and EXP 2.5 m/s, BUL 2.4, WAR 2.3, Badass 2.25, Super Badass 2.15, ION and Saturn 2.0 (BL2's speeds).
- Custom portraits: a square PNG named portrait_<Name>.png in the plugin folder (portrait_HandsomeJack.png, portrait_GunLoader.png, portrait_Saturn.png ...) replaces that body's portrait. Without one, the default portrait is used.
- Fixed the shoulder guns pulling away from the body in siege mode (most visible on the Super Badass). The aim offset rotated the gun-carrying shoulder bones up to 35 degrees without moving the shoulder armour. It now fades out during siege, and the robot turns its whole body to face its target, as in Borderlands 2.
- Siege slugs and Saturn's shells no longer leave a rebar spike stuck where they land.
- BUL Loaders carry their Borderlands 2 riot shield on the left forearm (the model is rebuilt with BL2's BUL attachments at its 1.1 scale). Hits from the front land on the shield instead of the loader. The shield has its own health (80% of the loader's), about a quarter of bullets glance off it harmlessly, and once it's shot away it breaks off the model and the loader takes hits normally. Damage over time and attacks from the sides or behind get past it.
- **Saturn**, a secret robot. From the second loop on (once the first loop is cleared), any Call Loader has a small chance (4%) to moonshot in Saturn instead, one at a time, without using a slot. He's built from BL2's own definition: the loader body at 5x scale (about 10.5 m tall) with his giant shoulder guns, armour and back pods. He moves at BL2's 2 m/s, so his walk cycle plays slowly to match his huge strides. His BL2 attacks:
  - **Stomp**: a huge slam within 10 m.
  - **Arm guns**: 4-16 rounds of heavy shells from both shoulder guns, bursting where they land.
  - **Rocket barrage**: 4-16 volleys of four rockets at targets 20-40 m away.
  - **Surveyor launchers**: either digistructs Surveyors that fight beside him (up to 6, which break down when he dies) or launches homing Surveyor bombs.

  His three planted attacks use BL2's giant siege wind-up at half speed, so they start slowly, and he can't move until they finish.

## 0.2.9
- Moonshots look and sound like Borderlands 2's, rebuilt from its fast-travel textures (Moonshot_Fire, Moonshot_Huge, Moonshot_Trail_Dif) and its moonshot sounds:
  - A white-hot fireball with a burning trail drops steeply out of the sky, speeding up as it falls. It takes 1.8 s, up from 0.6 s, so you can see it come in.
  - BL2's full sound sequence plays over it: the launch, the distant whistle, the whoosh as it passes and the air break just before it lands.
  - The landing has a white flash, a fire burst thrown outward, a ground shockwave and a light flash, with BL2's ground-impact sound.
  - The robot then glows red-hot and cools off over 10 s, as in Borderlands 2.

## 0.2.8
- Jack's run, backpedal, strafes and sprint are now Borderlands 2's own animations from his boss fight (Run_F, Run_B, Run_R, Run_L, sprint_F), replacing the hand-made ones.
- Constructor Drop's cooldown is now 120 s, longer than the Constructor's 90 s stay, so a new one can't be called while the last is still building.
- When a Constructor's time is up it no longer vanishes mid-animation. It starts nothing new, finishes its current nuke sequence, rocket volley, ground blast, laser or build, then leaves.
- Loaders now throw the occasional grenade at their target, using Borderlands 2's loader throw animation and grenade sound.
- Loader and Constructor voice lines are timed per robot. When a squad engages together, only about half of them speak, each after its own short random delay, and in long fights each one speaks again on its own 8-20 s schedule.
- Fixed Jack's mask not showing. Models with more than one material now get one renderer per material, because the game only draws one material per renderer on characters.
- Their playback speed follows Jack's real ground speed, measured from each cycle's planted feet, so his feet stay on the ground. It's capped at 2x so the legs don't blur. Diagonal movement blends the cycles at one shared rate so the feet stay in step.

## 0.2.7
- Loaders stand on the ground. The model is now placed on the bottom of the collision capsule every frame instead of once on the prefab, which the game was discarding.
- Removed the low groaning sound: the robots' vanilla base bodies (Stone Golem, Engineer turret, healing drone) were still playing their own idle, bark and landing sounds under the Borderlands 2 audio.
- Siege mode works as in Borderlands 2: the whole wind-up plays, then the loader stays planted for 6 s firing its shoulder cannons (homing rockets every 0.5 s), keeps firing after its target dies, switches to any enemy nearby, and plays the whole wind-down before it can move. Nothing interrupts it once it starts.
- Loaders hunt across the whole map. With nothing near Jack, each one goes after the nearest enemy anywhere on the stage, and the leash back to Jack is lifted while it hunts.
- Constructors fight with Borderlands 2's move set, read from the game's own AI definitions:
  - Eye laser (incendiary). The Badass Constructor fires three laser points that start apart and focus into one beam.
  - Mortar rockets: 1 to 5 volleys of three homing rockets, or sometimes a salvo of six homing mini rockets.
  - Homing nukes with a 15 m blast: one from the Constructor, three in a row from the Badass Constructor. They use Borderlands 2's full launch sequence: a 17 s wind-up with the siren and alarm, a 5 s launch loop per nuke, then the wind-down (about 24 s in all, 34 s for the Badass). Nothing interrupts it.
  - Ground blast: a fire nova around it when enemies get within 10 m.
  - Badass Constructor only: two side-mounted auto-cannons that fire on their own.
- The Badass Constructor builds from Borderlands 2's mix: GUN, EXP, BUL and Badass Loaders, limited to the kinds you've unlocked.
- New Borderlands 2 sounds for all of the above (laser, mortar, missiles, nukes, ground blast).
- The nuke is Borderlands 2's own Constructor missile model at five times its size. It climbs straight up about 70 m, turns over and dives onto its target, homing all the way down.
- The nuke explosion: a white flash, a meteor-sized impact, a ring of blasts racing outward, a rising column topped with a mushroom cap, a dust shockwave and heavy camera shake, with Borderlands 2's nuke explosion sound.
- Summoning a new Constructor no longer resets the build limits. It takes over the old Constructor's surviving builds, which count toward its build limit and live cap, and break down when it leaves.
- Robots keep out of each other's space so they can't stack up, while players still walk straight through them. A loader planted in siege mode, or a Constructor, is an obstacle the others slide around.

## 0.2.6
- WAR, Badass and Super Badass Loaders wear their Borderlands 2 gear, read from the game's own body definitions: WAR shoulder cannons, armour and thigh plates; Badass rocket pods, cannons and armour; Super Badass three cannons on each shoulder. Pieces BL2 keeps behind switches (alternate layouts, damage states) stay hidden, as in the game.
- Loader sizes match Borderlands 2: GUN, EXP and ION 1.0, BUL 1.1, WAR 1.25, Badass 1.3, Super Badass 1.5. Speeds and hurtboxes follow.
- Badass and Super Badass Loaders also plant into siege mode for a rocket volley.
- New Badass Constructor (from Clearance 4): Borderlands 2's Badass Constructor at twice the size with its red armour. It builds three Loaders at a time, up to 12, each under its own build beam.
- The Constructor builds up to 6 GUN Loaders, or EXP Loaders once they're unlocked.
- Constructors also build the occasional Surveyor as an extra, on top of their Loader builds (up to 2 at once, 4 for the Badass Constructor).
- Players no longer collide with Jack's robots, so you can't get wedged between Loaders. Robots can still be shot and targeted as before.

## 0.2.5
- Fix: robot walk cycles froze on one frame. The Borderlands 2 clips don't say they loop, so they played once and held; Idle, Walk, Run, Sprint, Move, the injured cycles and every "...Loop" clip now loop.
- Loaders move at Borderlands 2 speeds, measured from their own walk, run and sprint cycles: run about 2 m/s (scaled with each loader's size), sprint 2.4x that. The cycles play at matching rates, so feet stay planted.
- The Constructor lasts 90 seconds (was 20) and builds up to 12 robots, one every 6 seconds.

## 0.2.4
- Fix: loaders stood still. They're built on the Stone Golem, which moves by root motion (its animator drives the body and the AI's move input is ignored); with the new models there's no animator to drive it. Root motion is now off for every robot, so they walk, chase and follow Jack.
- Fix: robots floated slightly. Models now stand with their feet on the bottom of the body's collision capsule instead of the vanilla model base.

## 0.2.3
- Fix: the Borderlands 2 sounds were silent because Risk of Rain 2 ships with Unity's audio engine switched off (it uses Wwise). A small BepInEx patcher (patchers/HandsomeJackAudioPatcher.dll) now switches Unity audio on at launch. It changes one flag in the game's globalgamemanagers file, keeps the original as globalgamemanagers.hjbackup, and re-applies itself after game updates or Steam file checks. If the sounds are still silent on the first launch with it, restart once.

## 0.2.2
- Fix: loaders no longer collapse into a "prone" pose when they shoot. Borderlands 2's Torso_Idle is a torso-only layer and was being played on the whole body. GUN, BUL and Badass Loaders now fire from their normal standing and walking animations, and aim up, down and sideways with Borderlands 2's own aim-offset poses.
- WAR Loaders plant into Borderlands 2's siege stance to fire their volley (Siege_Start, Siege_Idle, Siege_End, with the siege power-up and stomp sounds).
- ION Loaders use the shock-barrel firing pose and its stop animation; the self-destruct run uses the loader's sprint.
- Constructor: stays grounded in construct mode (its combat-mode animations hover, which is why it floated). It lands with the touchdown from Spawn_Drop, fires its construct-mode laser as a visible red beam, and builds robots the Borderlands 2 way: construct start, a construction beam from its eye while the robot digistructs in over 3 seconds, then construct end, with the building sounds.
- Robots built by a Constructor materialize from nothing while it works. Constructor deaths pick one of Borderlands 2's three.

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
