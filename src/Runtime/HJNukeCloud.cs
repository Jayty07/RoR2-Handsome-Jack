using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Borderlands 2's nuke mushroom cloud (FX_WEP_SoldierTurret.Particles.Part_Soldier_Turret_Nuke, the explosion the
    /// Constructor's nuke and Axton's Nuke skill share), rebuilt emitter by emitter from the game's own particle data:
    /// burst counts, delays, lifetimes, sizes, velocities and their over-life curves are BL2's (units / 100 = metres).
    /// Textures are the ones its materials use (Fireball_Tiling + SubUV_2X2_Smoke_SoftAlpha, Nuke_Skull_Diff,
    /// Explosion_Mask + FireScrollerHorizontal, Tiling_GenericSmoke3), from the small mips the packages keep inline.
    ///   Hot_Flash / Hot_Flash_Locked  a 30 m white-hot flash, camera-facing and flat on the ground, 0.1 s
    ///   Init_Explosion_1              five fireballs that shoot up about 12 m in a third of a second
    ///   Base                          five puffs ringing the foot of the column, drawn in toward it
    ///   Stem                          nine fireballs rising at up to 12 m/s and slowing: the column
    ///   Mushroom                      nine 12-20 m fireballs climbing on top and swelling: the cap
    ///   Skull                         a 25 x 30 m skull and crossbones glowing in the cloud as it rises
    ///   Hot (x2)                      a 60 m ground glow and a 50 m orange glow climbing with the cap
    ///   Ring                          a shock ring of smoke racing out along the ground
    /// All of it fires burning orange and cools to dark smoke (ColorOverLife 1 -> 0.1) before fading.
    /// </summary>
    public class HJNukeCloud : MonoBehaviour
    {
        public float scale = 1f;

        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private readonly Dictionary<string, ParticleSystem> systems = new Dictionary<string, ParticleSystem>();

        public static void Spawn(Vector3 ground, float scale = 1f)
        {
            var go = new GameObject("HJNukeCloud");
            go.transform.position = ground;
            go.AddComponent<HJNukeCloud>().scale = scale;
            Destroy(go, 9f);
        }

        // ---------------- BL2 curves (from the emitters' lookup tables) ----------------

        private static AnimationCurve Curve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < tv.Length; i += 2) c.AddKey(new Keyframe(tv[i], tv[i + 1]));
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        /// <summary>Stem/Base VelocityOverLifetime: 1.2 at launch, braking hard, settling at 0.2.</summary>
        private static readonly AnimationCurve StemSpeed = Curve(0f, 1.2f, 0.05f, 0.97f, 0.1f, 0.74f, 0.15f, 0.51f, 0.2f, 0.47f, 0.4f, 0.33f, 0.6f, 0.2f, 1f, 0.2f);
        /// <summary>Mushroom/Skull/Hot VelocityOverLifetime: a 5x kick that dies in a fifth of its life, then drifting.</summary>
        private static readonly AnimationCurve CapSpeed = Curve(0f, 5f, 0.05f, 3.875f, 0.1f, 2.75f, 0.15f, 1.625f, 0.2f, 0.5f, 0.5f, 0.31f, 1f, 0.05f);
        /// <summary>Mushroom SizeMultiplyLife: swells fast, then keeps growing.</summary>
        private static readonly AnimationCurve CapGrow = Curve(0f, 0f, 0.1f, 0.187f, 0.2f, 0.335f, 0.3f, 0.452f, 0.5f, 0.623f, 0.7f, 0.753f, 0.9f, 0.902f, 1f, 1f);
        /// <summary>Stem/Base: (0.5 + t) * (0.5 + 0.5 t), the two SizeMultiplyLife modules together.</summary>
        private static readonly AnimationCurve StemGrow = Curve(0f, 0.25f, 0.25f, 0.47f, 0.5f, 0.75f, 0.75f, 1.09f, 1f, 1.5f);
        private static readonly AnimationCurve FlashGrow = Curve(0f, 0f, 0.2f, 0.16f, 0.5f, 0.66f, 0.65f, 1f, 0.8f, 0.95f, 1f, 0.6f);
        private static readonly AnimationCurve Linear01 = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        /// <summary>ColorOverLife 1 -> 0.1 (fire cooling to smoke) and AlphaOverLife <paramref name="alpha"/> -> 0 (clamped at 1).</summary>
        private static Gradient Cooling(Color hot, float alpha, float startAlpha = 1f)
        {
            var smoke = new Color(0.1f, 0.09f, 0.085f);
            var g = new Gradient();
            g.SetKeys(new[]
                {
                    new GradientColorKey(hot, 0f), new GradientColorKey(Color.Lerp(hot, smoke, 0.45f), 0.3f),
                    new GradientColorKey(Color.Lerp(hot, smoke, 0.83f), 0.6f), new GradientColorKey(smoke, 1f)
                },
                alpha <= 1f
                    ? new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha, Mathf.Clamp01(1f - 1f / alpha)), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private static Gradient Fade(Color c, float alpha, float start = 0f)
        {
            var g = new Gradient();
            float hold = Mathf.Clamp(start + (1f - start) * (1f - 1f / Mathf.Max(1f, alpha)), 0.001f, 0.999f);
            float a = Mathf.Min(1f, alpha) * c.a;
            var rgb = new Color(c.r, c.g, c.b);
            g.SetKeys(new[] { new GradientColorKey(rgb, 0f), new GradientColorKey(rgb, 1f) },
                new[] { new GradientAlphaKey(a, 0f), new GradientAlphaKey(a, hold), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // ---------------- building ----------------

        private static Material Mat(string tex)
        {
            if (mats.TryGetValue(tex, out var m) && m) return m;
            Texture2D t = null;
            var path = PluginFiles.Find(tex + ".png");
            if (path != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = tex, wrapMode = TextureWrapMode.Clamp };
                if (!ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(path), false)) t = null;
            }
            var shader = Shader.Find("Sprites/Default");
            m = shader ? new Material(shader) { name = "matHJ_" + tex, mainTexture = t ? t : Texture2D.whiteTexture } : null;
            mats[tex] = m;
            return m;
        }

        private enum Facing { Camera, Flat }

        private ParticleSystem Make(string key, string tex, Gradient color, AnimationCurve grow, AnimationCurve speed, Facing facing, Vector3? grow3 = null, AnimationCurve growY = null)
        {
            var go = new GameObject("Nuke_" + key);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 8f; main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(color);
            if (grow != null)
            {
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                if (growY != null)
                {
                    main.startSize3D = true;
                    sol.separateAxes = true;
                    sol.x = new ParticleSystem.MinMaxCurve(1f, grow);
                    sol.y = new ParticleSystem.MinMaxCurve(1f, growY);
                    sol.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
                }
                else sol.size = new ParticleSystem.MinMaxCurve(1f, grow);
            }
            if (speed != null)
            {
                var vol = ps.velocityOverLifetime; vol.enabled = true;
                vol.speedModifier = new ParticleSystem.MinMaxCurve(1f, speed);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(tex);
            r.renderMode = facing == Facing.Flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 20f;
            r.minParticleSize = 0f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            systems[key] = ps;
            return ps;
        }

        private void Emit(ParticleSystem ps, Vector3 localPos, Vector3 velocity, float size, float life, float spin = 0f, Vector2? size2 = null)
        {
            if (!ps) return;
            var p = new ParticleSystem.EmitParams
            {
                position = transform.position + localPos * scale,
                velocity = velocity * scale,
                startLifetime = life,
                rotation = spin,
                applyShapeToPosition = false
            };
            if (size2.HasValue) p.startSize3D = new Vector3(size2.Value.x, size2.Value.y, 1f) * scale;
            else p.startSize = size * scale;
            ps.Emit(p, 1);
        }

        private static float R(float a, float b) => Random.Range(a, b);
        private static Vector3 Ue(float x, float y, float z) => new Vector3(x, z, y) * 0.01f;   // UE units (Z up) -> metres

        private IEnumerator Start()
        {
            var fire = new Color(1f, 0.78f, 0.52f);
            var orange = new Color(1f, 0.6f, 0.1f);
            var fireballs = new ParticleSystem[4];
            for (int k = 0; k < 4; k++) fireballs[k] = Make("Stem" + k, "nuke_fireball_" + k, Cooling(fire, 3f), StemGrow, StemSpeed, Facing.Camera);
            var caps = new ParticleSystem[4];
            for (int k = 0; k < 4; k++) caps[k] = Make("Cap" + k, "nuke_fireball_" + k, Cooling(fire, 3f), CapGrow, CapSpeed, Facing.Camera);
            var bases = new ParticleSystem[4];
            for (int k = 0; k < 4; k++) bases[k] = Make("Base" + k, "nuke_fireball_" + k, Cooling(fire, 3f), StemGrow, StemSpeed, Facing.Camera);
            var flash = Make("HotFlash", "nuke_flash", Fade(new Color(1f, 0.92f, 0.75f), 5f, 0.8f), FlashGrow, null, Facing.Camera);
            var flashFlat = Make("HotFlashLocked", "nuke_flash", Fade(new Color(1f, 0.85f, 0.6f), 5f, 0.8f), FlashGrow, null, Facing.Flat);
            var init = Make("InitExplosion", "nuke_fiery", Fade(new Color(1f, 0.55f, 0.15f), 1f), Curve(0f, 0f, 0.1f, 0.4f, 0.3f, 0.77f, 0.6f, 0.96f, 1f, 1f),
                Curve(0f, 18f, 0.5f, 1f, 1f, 0.2f), Facing.Camera);
            var skull = Make("Skull", "nuke_skull", Cooling(new Color(1f, 0.9f, 0.7f), 1f, 0.5f), Curve(0f, 0f, 0.5f, 1f, 1f, 1.5f), CapSpeed, Facing.Camera, null,
                Curve(0f, 0f, 0.5f, 1f, 1f, 1f));
            var ground = Make("HotGround", "nuke_flash", Fade(new Color(1f, 0.6f, 0.1f, 0.6f), 10f), Curve(0f, 0f, 0.5f, 1f, 1f, 1f), null, Facing.Flat);
            var glow = Make("HotRising", "nuke_flash", Fade(new Color(orange.r, orange.g, orange.b, 0.55f), 10f),
                Curve(0f, 0f, 0.15f, 0.46f, 0.25f, 0.8f, 0.4f, 1.02f, 0.6f, 1.06f, 1f, 1f), CapSpeed, Facing.Camera);
            var ring = Make("Ring", "nuke_ring", Fade(new Color(1f, 0.75f, 0.4f), 5f), Linear01, null, Facing.Flat);

            // t = 0: the flash, the first fireballs, the column, the cap and the skull.
            Emit(flash, Ue(0, 0, 16), Vector3.zero, 30f, 0.11f);
            Emit(flashFlat, Ue(0, 0, 16), Vector3.zero, 30f, 0.11f);
            for (int i = 0; i < 5; i++)
            {
                var a = Random.insideUnitCircle * 0.1f;
                Emit(init, new Vector3(a.x, 0.64f, a.y), Ue(R(-80, 80), R(-80, 80), R(0, 850)), R(6f, 8f), R(0.25f, 0.35f), R(0f, 360f));
            }
            for (int i = 0; i < 9; i++)
                Emit(fireballs[i % 4], Ue(R(-10, 10), R(-10, 10), R(-50, 100)), Ue(0, 0, R(0, 1200)), R(6f, 8f), R(3.5f, 4.5f), R(-7f, 7f));   // 0-12 m/s: spread up the column
            for (int i = 0; i < 5; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.5f + Ue(R(-10, 10), R(-10, 10), R(-50, 100));
                var inward = -new Vector3(at.x, 0f, at.z) * 0.35f;   // LocationPrimitiveCylinder, VelocityScale -0.35
                Emit(bases[i % 4], at, inward + Ue(0, 0, R(0, 100)), R(4f, 5f), 2f, R(-7f, 7f));
            }
            Emit(skull, Vector3.zero, Ue(0, 0, 300), 1f, 5f, R(0f, 14f), new Vector2(25f, 30f));
            // Mushroom: nine over its 0.2 s
            for (int i = 0; i < 9; i++)
            {
                Emit(caps[i % 4], Vector3.zero, Ue(R(-150, 150), R(-150, 150), R(300, 400)), R(12f, 20f), 5f, R(-7f, 7f));
                if (i % 2 == 1) yield return new WaitForSeconds(0.04f);
            }
            // t = 0.25: the shock ring and the heat glows.
            yield return new WaitForSeconds(Mathf.Max(0f, 0.25f - 0.16f));
            Emit(ring, Vector3.up * 1f, Vector3.zero, 32f, 0.5f, R(0f, 360f));
            Emit(ground, Ue(0, 0, 16), Vector3.zero, 60f, 1f);
            Emit(glow, Vector3.zero, Ue(0, 0, 600), 50f, 2f);
        }
    }
}
