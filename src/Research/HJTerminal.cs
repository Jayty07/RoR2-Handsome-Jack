using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Modules;
using HandsomeJack.UI;
using R2API;
using RoR2;
using RoR2.Navigation;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Research
{
    /// <summary>
    /// A Hyperion R&amp;D terminal: a kiosk with a screen and a holographic Research Point over it. One digistructs near
    /// Jack at the start of every stage (the Bazaar included) and another by the teleporter once it's charged. Jack
    /// walks up and interacts to open R&amp;D; with "Research At Terminals Only" on, that's the only place to research.
    /// The kiosk's look is built on each machine from simple shapes and the R&amp;D art; only the object is networked.
    /// </summary>
    public class HJTerminal : MonoBehaviour, IInteractable, IDisplayNameProvider
    {
        public static GameObject Prefab;
        public static readonly List<HJTerminal> All = new List<HJTerminal>();
        public const float UseRange = 14f;

        private Transform holo;
        private Light glow;
        private float seed;

        public static void Init()
        {
            var tmp = new GameObject("HJRDTerminal");
            tmp.AddComponent<NetworkIdentity>();
            tmp.AddComponent<HJTerminal>();
            var hit = new GameObject("Interact");
            hit.transform.SetParent(tmp.transform, false);
            hit.transform.localPosition = new Vector3(0f, 1f, 0f);
            hit.layer = InteractableLayer();
            var box = hit.AddComponent<BoxCollider>();
            box.size = new Vector3(1.4f, 2f, 1.1f);
            hit.AddComponent<EntityLocator>().entity = tmp;
            Prefab = PrefabAPI.InstantiateClone(tmp, "HJRDTerminal", true);
            Object.DestroyImmediate(tmp);
            ContentAddition.AddNetworkedObject(Prefab);
        }

        /// <summary>A layer the game's interaction search looks on (its interactable mask), Default if that's one of them.</summary>
        private static int InteractableLayer()
        {
            int mask = LayerIndex.CommonMasks.interactable.value;
            if ((mask & 1) != 0) return 0;
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            return 0;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>Is a terminal within reach of this point?</summary>
        public static bool Near(Vector3 p, float range = UseRange)
        {
            foreach (var t in All)
                if (t && (t.transform.position - p).sqrMagnitude <= range * range) return true;
            return false;
        }

        // ---------------------------------------------------------------- interaction
        public string GetContextString(Interactor activator) => "Access Hyperion R&D";
        public string GetDisplayName() => "Hyperion R&D Terminal";

        public Interactability GetInteractability(Interactor activator)
        {
            var body = activator ? activator.GetComponent<CharacterBody>() : null;
            return body && body.GetComponent<JackArmyController>() ? Interactability.Available : Interactability.Disabled;
        }

        public void OnInteractionBegin(Interactor activator)
        {
            if (!NetworkServer.active) return;
            var body = activator ? activator.GetComponent<CharacterBody>() : null;
            if (!body || !body.master || !body.GetComponent<JackArmyController>()) return;
            HJResearch.ServerPingTerminal(body.master);
        }

        public bool ShouldIgnoreSpherecastForInteractibility(Interactor activator) => false;
        public bool ShouldShowOnScanner() => true;
        public bool ShouldProximityHighlight() => true;

        // ---------------------------------------------------------------- spawning (server)
        private static Stage lastStart;

        /// <summary>Server, when a Jack arrives on a stage: one terminal near him (once per stage).</summary>
        public static void OnJackArrived(CharacterBody jack)
        {
            if (!NetworkServer.active || !jack || lastStart == Stage.instance) return;
            lastStart = Stage.instance;
            var at = jack.footPosition;
            Army.HJRunner.Delay(1.5f, () => Spawn(at, 6f, 12f));
        }

        /// <summary>Server, when the teleporter finishes charging: one beside it, to spend what was just earned.</summary>
        public static void OnTeleporterCharged(TeleporterInteraction tp)
        {
            if (!NetworkServer.active || !tp || !JackPresent()) return;
            Spawn(tp.transform.position, 7f, 14f);
        }

        private static bool JackPresent()
        {
            foreach (var _ in HJResearch.Jacks()) return true;
            return false;
        }

        public static void Spawn(Vector3 around, float min, float max)
        {
            if (!NetworkServer.active || !Prefab) return;
            if (!FindSpot(around, min, max, out var pos)) return;
            var face = around - pos; face.y = 0f;
            var go = Object.Instantiate(Prefab, pos, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
            NetworkServer.Spawn(go);
            Runtime.HJSounds.Play("FX_Digistruct_Shot", pos, 1f);
        }

        private static bool FindSpot(Vector3 around, float min, float max, out Vector3 pos)
        {
            var graph = SceneInfo.instance ? SceneInfo.instance.groundNodes : null;
            if (graph)
            {
                var nodes = graph.FindNodesInRange(around, min, max, HullMask.Human);
                for (int tries = 0; tries < 8 && nodes != null && nodes.Count > 0; tries++)
                {
                    var n = nodes[Random.Range(0, nodes.Count)];
                    if (graph.GetNodePosition(n, out pos) && !Near(pos, 4f)) return true;
                }
            }
            for (int tries = 0; tries < 12; tries++)
            {
                var dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var from = around + dir * Random.Range(min, max) + Vector3.up * 6f;
                if (Physics.Raycast(from, Vector3.down, out var hit, 20f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.7f)
                {
                    pos = hit.point;
                    return true;
                }
            }
            pos = around;
            return false;
        }

        // ---------------------------------------------------------------- the kiosk (every machine)
        private void Start()
        {
            seed = Random.value * 10f;
            var steel = Mat(new Color(0.16f, 0.18f, 0.21f), Color.black, 0f);
            var dark = Mat(new Color(0.08f, 0.09f, 0.1f), Color.black, 0f);
            var yellow = Mat(RDArt.Yellow, RDArt.Yellow, 1.6f);

            Box("Plinth", transform, new Vector3(0f, 0.12f, 0f), new Vector3(1.3f, 0.24f, 1f), Quaternion.identity, dark);
            Box("PlinthTrim", transform, new Vector3(0f, 0.25f, 0.46f), new Vector3(1.32f, 0.04f, 0.06f), Quaternion.identity, yellow);
            Box("Pillar", transform, new Vector3(0f, 0.76f, -0.12f), new Vector3(0.34f, 1.05f, 0.34f), Quaternion.identity, steel);

            var head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0f, 1.48f, 0f);
            head.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            Box("Housing", head, Vector3.zero, new Vector3(1.2f, 0.8f, 0.14f), Quaternion.identity, steel);
            Box("TrimTop", head, new Vector3(0f, 0.41f, 0.02f), new Vector3(1.24f, 0.05f, 0.18f), Quaternion.identity, yellow);
            Box("TrimBottom", head, new Vector3(0f, -0.41f, 0.02f), new Vector3(1.24f, 0.05f, 0.18f), Quaternion.identity, yellow);
            Box("TrimLeft", head, new Vector3(-0.61f, 0f, 0.02f), new Vector3(0.05f, 0.86f, 0.18f), Quaternion.identity, yellow);
            Box("TrimRight", head, new Vector3(0.61f, 0f, 0.02f), new Vector3(0.05f, 0.86f, 0.18f), Quaternion.identity, yellow);

            var screen = Quad("Screen", head, new Vector3(0f, 0f, 0.075f), new Vector2(1.1f, 0.69f), RDArt.Tex("terminal_screen"), Color.white);
            var hl = gameObject.AddComponent<Highlight>();
            hl.targetRenderer = screen;
            hl.highlightColor = Highlight.HighlightColor.interactive;
            hl.strength = 1f;

            holo = Quad("Hologram", transform, new Vector3(0f, 2.3f, 0f), new Vector2(0.55f, 0.55f), RDArt.Icon("rp"), new Color(1f, 0.85f, 0.3f, 0.9f)).transform;

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.9f, 0.6f);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.8f, 0.3f);
            glow.range = 6f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;
        }

        private void LateUpdate()
        {
            if (!holo) return;
            float t = Time.time + seed;
            holo.localPosition = new Vector3(0f, 2.3f + Mathf.Sin(t * 2f) * 0.08f, 0f);
            var cam = Camera.main;
            if (cam)
            {
                var to = holo.position - cam.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) holo.rotation = Quaternion.LookRotation(to);
            }
            if (glow) glow.intensity = 1.4f + Mathf.Sin(t * 3f) * 0.3f;
        }

        private static Material Mat(Color c, Color emission, float power)
        {
            var mat = new Material(JackAssets.HGStandard);
            mat.SetColor("_Color", c);
            if (power > 0f && mat.HasProperty("_EmColor"))
            {
                mat.SetColor("_EmColor", emission);
                if (mat.HasProperty("_EmPower")) mat.SetFloat("_EmPower", power);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.5f);
            if (mat.HasProperty("_SpecularStrength")) mat.SetFloat("_SpecularStrength", 0.4f);
            return mat;
        }

        private static void Box(string name, Transform parent, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Renderer Quad(string name, Transform parent, Vector3 pos, Vector2 size, Texture tex, Color tint)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // a quad faces -Z; the kiosk faces +Z
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, color = tint };
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
    }
}
