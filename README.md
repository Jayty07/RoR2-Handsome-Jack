# Handsome Jack: Risk of Rain 2 survivor mod (v0.1.2)

A summoner survivor built from the design doc. Jack fights through an army of Hyperion robots that grows in size and power every stage.

**Status:** all gameplay systems from the design doc are written. The code has **not been compiled or run yet**: it was written in an environment with no .NET SDK. Expect a short round of compile fixes on the first build (see "If the build fails" below).

## Make the r2modman package (quickest route)

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (one time).
2. Double-click **`build.bat`** (Windows) or run `./build.sh`.
3. In r2modman: **Settings > Import local mod**, then pick `dist/HandsomeJack-0.1.2.zip`.

The zip is a standard Thunderstore package: manifest with dependencies, icon, player README and the dll. If you've built the model bundle, drop `handsomejack_assets` into `Assets/` and it's included automatically.

**No SDK?** Push this folder to a GitHub repository. The included workflow (`.github/workflows/build.yml`) builds it in the cloud, and the zip appears under the run's Artifacts on the Actions tab.

When you bump the version, change it in both `HandsomeJackMod.csproj` (`<Version>`) and `manifest.json`.

## Build (manual)

Requirements: .NET SDK 6 or later (8 recommended) and internet access for the NuGet restore.

```
cd HandsomeJackMod
dotnet build -c Release
```

The output is `bin/Release/netstandard2.1/HandsomeJackMod.dll`.

To copy it straight into an r2modman profile on every build:

```
dotnet build -c Release -p:RoR2PluginDir="C:/Users/<you>/AppData/Roaming/r2modmanPlus-local/RiskOfRain2/profiles/Default/BepInEx/plugins"
```

## Install (testing)

If r2modman doesn't pull the dependencies in automatically, install **BepInExPack** plus these R2API modules: **R2API_Core, R2API_ContentManagement, R2API_Prefab, R2API_Language, R2API_RecalculateStats, R2API_DamageType**. Then put `HandsomeJackMod.dll` (and later `handsomejack_assets`) in `BepInEx/plugins/HandsomeJack/`.

## What's in this build

| Design doc feature | State |
| --- | --- |
| Base stats, survivor select entry, tokens | Done |
| Passive: Clearance tiers, cap by stage, loop bonus, Initial Deployment, Chain of Command, item inheritance with blacklist | Done |
| Executive Order + Marked for Termination | Done |
| Laser Sidearm (0.75 s contact mark) | Done |
| Call Loader (Moonbase shot, Clearance pool, refund at cap) | Done |
| Surveyor Swarm (repair, limb rebuild, shock bombs) | Done |
| Digi-Jack (cloak + taunting decoy) | Done |
| Fast Travel (swap + robot shield) | Done |
| Constructor Drop (5 builds, 3 alive, Badass/Super Badass from Clearance 4/5) | Done |
| Self-Destruct Protocol (dash + 500% explosion, Call Loader refunds) | Done |
| All 10 robot units with their attacks and AI | Done, on placeholder models |
| Robot target priority (leash 80 m, mark 60 m, defend 2 s, nearest within 40 m, follow) | Done |
| Borderlands 2 arrivals (moonshot stand-up, Constructor digistruct, quick digistruct) | Done (gameplay timing; placeholder VFX) |
| Limb loss (leg at 60%, arm at 30%) | Done (gameplay; limbs don't visibly fall off until robot models exist) |
| Robots don't carry between stages; power down 5 s after Jack dies | Done |
| Army HUD counter + Clearance badge | Done (simple on-screen text) |
| Voice barks | Done as chat subtitles + Wwise event names; no audio yet |
| Config file (cap, Constructor live builds, damage coefficient, blacklist, effects, HUD, subtitles) | Done |
| Real Jack model | Code ready: loads `mdlHandsomeJack` from the asset bundle once it's animated (see below) |
| Jack's animations | 25 keyframed clips plus a Unity builder script, in `HandsomeJack_Animations.zip`. Skills are wired to the gesture states |
| Robot models | Waiting on models. Robots use tinted, rescaled vanilla bodies |
| Unlocks/achievements, mastery skins, item displays, custom VFX/icons | Not in this build |

### Placeholder look

- **Jack:** Commando, tinted Hyperion yellow.
- **GUN, EXP, WAR, BUL and ION Loaders, plus the Badass and Super Badass Loaders:** Stone Golem, rescaled and tinted per type.
- **Surveyor:** Healing Drone.
- **Constructor:** Engineer turret, scaled up.
- **Digi-Jack:** Commando, tinted cyan.

## Differences from the design doc's technical section

These are simpler routes to the same gameplay:

- **Clearance** is computed from the run's stage-clear count (already synced to every client) instead of a custom NetworkBehaviour. The result is the same, with no custom networking.
- **Robot tracking** uses the mod's own server-side registry instead of R2API.Deployable.
- **Client-to-server data** (aim points, the Fast Travel target) rides on entity-state serialization, so R2API.Networking isn't needed.
- **R2API.Sound** is left out until a soundbank exists.

## Getting the real Jack model in (from the Jack.fbx you sent)

What the file contains (checked):

- **Mesh:** one skinned mesh, `SK_HandsomeJack`, with 26,596 vertices and **40,623 triangles**.
- **Materials (5):** `MI_HandsomeJackUpper`, `MI_HandsomeJackLower`, `MI_HandsomeJackFace`, `MI_HandsomeJack_EyesLeft`, `MI_HandsomeJack_EyesRight`.
- **Skeleton:** 154 bones, including `Root`, `Hips`, `Spine1`, `Spine2`, `Neck`, `Head`, `L_/R_Upperarm`, `L_/R_Forearm`, `L_/R_Hand`, all fingers, `L_/R_Thigh`, `L_/R_Shin`, `L_/R_Foot`, plus face, hair and cape bones.
- **No animations** in the file.
- **Height:** 1.9 m. The vertex data is Z-up while the file header says Y-up, so check orientation on import. If he lies on his back, rotate -90° on X in Blender and apply the transforms.

Steps:

1. In Blender: import, fix orientation, apply transforms. Consider decimating to about 15,000 triangles: 40k is heavy for RoR2, where survivors are typically 10–20k.
2. Animate: the 25-clip animation set (separate `HandsomeJack_Animations.zip`) builds the clips and the Animator controller on the model with one Unity menu item. The skills play these states on the `Gesture, Override` layer: `ExecutiveOrder`, `LaserStart`, `LaserEnd`, `CallLoader`, `SurveyorSwarm`, `DigiJack`, `FastTravel`, `ConstructorDrop` and `SelfDestruct`. If a state is missing (for example on the Commando placeholder), they fall back to Commando animations.
3. In a Unity 2021.3.33f1 project with ThunderKit, make a prefab named **`mdlHandsomeJack`**: the skinned mesh, with an **Animator and its controller on the prefab root**. Use the converted textures in `JackTextures/` (Standard shader is fine; the mod converts materials to Hopoo's shader at load):
   - `texHandsomeJack*Diffuse` → Albedo
   - `texHandsomeJack*Normal` → Normal Map (green channel already flipped from Unreal to Unity convention)
   - `texHandsomeJackLowerEmission` → Emission
   - `texHandsomeJackEyesMouth*` → both eye materials
   - The `_C` files are Borderlands color-tint masks. They aren't needed.
4. Build an asset bundle named **`handsomejack_assets`** and put it next to the dll. The mod finds the bones `R_Hand`, `L_Hand`, `Head` and `Spine2` by name for muzzles and aim, and adds a hurtbox automatically.

Until the prefab has an Animator controller, the mod keeps the Commando placeholder on purpose, so Jack never T-poses in game.

Robot models work the same way: `mdlHJGunLoader`, `mdlHJExpLoader`, `mdlHJWarLoader`, `mdlHJBulLoader`, `mdlHJIonLoader`, `mdlHJBadassLoader`, `mdlHJSuperBadassLoader`, `mdlHJSurveyor`, `mdlHJConstructor`. The `HandsomeJack_BL2_Robots.zip` package builds these from your Borderlands 2 export, using BL2's bone names (`R_Weapon_Bone`, `Eye`, `Torso` on loaders; `Eye`, `Dome`, `Body` on the Constructor) and BL2's own animations.

## If the build fails

The code uses some game members recalled from memory that couldn't be checked against the current game libraries. If the compiler flags one, these are the likely spots:

| Member | File | If it doesn't exist |
| --- | --- | --- |
| `BaseAI.targetRefreshTimer` | HJRobotBrain.cs, HJTauntPulse.cs | Delete the line. Targeting still works, just less sticky |
| `CharacterMaster.aiComponents` | HJTauntPulse.cs, HJHeavyRockets.cs | Use `master.GetComponents<BaseAI>()` |
| `Inventory.CopyItemsFrom(Inventory, Func<ItemIndex,bool>)` | ArmyRegistry.cs | Loop `ItemCatalog` and use `GiveItem`/`RemoveItem` to match counts |
| `SetDontDestroyOnLoad` component | Prefabs.cs | Delete the line |
| `TeleporterInteraction.onTeleporterBeginChargingGlobal` | GameHooks.cs | Delete the line (it only drives the boss bark) |
| `GenericSkill._skillFamily`, `NetworkStateMachine.stateMachines` | Prefabs.cs | These need the publicizer. Check that `BepInEx.AssemblyPublicizer.MSBuild` restored |
| R2API `PluginGUID` constants | HandsomeJackPlugin.cs | Replace with strings such as `"com.bepis.r2api.prefab"` |
| Vanilla asset paths (`Prefabs/CharacterBodies/GolemBody`, effects, `MissileProjectile`) | various | The log names any that fail to load |

## Config

`BepInEx/config/com.handsomejack.survivor.cfg`: robot cap, Constructor live builds, robot damage coefficient (default 0.6), Initial Deployment, robot item blacklist, reduced effects, HUD and bark subtitles.

## Note on distribution

The Jack model and textures come from Borderlands 3 and belong to Gearbox/2K. The code here is separate from the art, so the mod can ship with original models if a public upload ever needs it.
