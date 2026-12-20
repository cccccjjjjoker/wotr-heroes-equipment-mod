using System;
using UnityEngine;
using Object = UnityEngine.Object;

// One controller per visual, with no Update or global character scan.
// Keep the inactive particle children until the model dies: the hand slot
// caches child renderers and still visits them on subsequent ShowItem calls.
namespace HeroesEquipmentMod
{
    internal sealed class StaffLight : MonoBehaviour
    {
        private MeshRenderer mesh;
        private Material original, lit;
        private StaffEffects.Profile style;
        private Func<string, Texture2D> mask;
        private Func<string, string, ParticleSystem> emitter;
        private Action<string> warn;
        private Action forget;
        private ParticleSystem motes, accent;
        private int mode;
        internal bool Held;
        internal bool Visible => mesh && mesh.enabled;

        internal void Init(MeshRenderer renderer, StaffEffects.Profile profile, Func<string, Texture2D> getMask,
            Func<string, string, ParticleSystem> getEmitter, Action<string> warning, Action onDestroy)
        {
            mesh = renderer;
            style = profile;
            mask = getMask;
            emitter = getEmitter;
            warn = warning;
            forget = onDestroy;
        }

        private void Glow()
        {
            if (!original || (mesh.sharedMaterial != original && mesh.sharedMaterial != lit))
            {
                original = mesh.sharedMaterial;
                if (lit) Object.Destroy(lit);
                lit = null;
            }
            if (!lit)
            {
                if (!original || !original.HasProperty("_EmissionMap") || !original.HasProperty("_EmissionMapUsage"))
                    throw new InvalidOperationException("Current shader does not support an emission mask");
                var map = mask(style.Name);
                lit = new Material(original) { name = style.Name + "_HEM_Glow", hideFlags = HideFlags.HideAndDontSave };
                lit.SetTexture("_EmissionMap", map);
                lit.SetTextureScale("_EmissionMap", Vector2.one);
                lit.SetTextureOffset("_EmissionMap", Vector2.zero);
                lit.SetFloat("_EmissionMapUsage", 1f);
                lit.SetFloat("_Emission", 1f);
                lit.SetFloat("_EmissionColorFactor", 1f);
                lit.SetFloat("_EmissionColorScale", 1.25f);
                lit.SetColor("_EmissionColor", style.Tint.linear);
                lit.EnableKeyword("_EMISSIONMAP");
                lit.EnableKeyword("_EMISSION");
            }
            mesh.sharedMaterial = lit;
        }

        internal void SetMode(int next)
        {
            if (mode == next) return;
            mode = next;
            try
            {
                if (next == 0)
                {
                    if (mesh && lit && mesh.sharedMaterial == lit) mesh.sharedMaterial = original;
                }
                else Glow();
            }
            catch (Exception e) { warn(style.Name + " glow: " + e.Message); }
            Toggle(ref motes, next >= 2, false);
            Toggle(ref accent, next >= 3, true);
        }

        private void Toggle(ref ParticleSystem system, bool on, bool rich)
        {
            try
            {
                if (!system && on) system = Create(rich);
                if (!system) return;
                if (on)
                {
                    system.gameObject.SetActive(true);
                    if (!system.isPlaying && system.gameObject.activeInHierarchy) system.Play(false);
                }
                else
                {
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    system.gameObject.SetActive(false);
                }
            }
            catch (Exception e) { warn(style.Name + " particles: " + e.Message); }
        }

        private ParticleSystem Create(bool rich)
        {
            var source = StaffEffects.Source(rich ? style.Style : StaffEffects.Accent.Spirit);
            var template = emitter(source.id, rich ? source.child : "Sparks_Body_Loop");
            var holder = new GameObject("HEM.Staff." + (rich ? "Accent" : "Motes"));
            holder.SetActive(false);
            try
            {
                holder.transform.SetParent(mesh.transform, false);
                holder.transform.localPosition = new Vector3(style.X, style.Y, style.Z);
                holder.layer = mesh.gameObject.layer;
                ParticleSystem ps;
                if (rich)
                {
                    // Only the leaf emitter is copied. Strip the private inactive
                    // clone's weapon snap and pooled FX scripts before activation.
                    ps = Object.Instantiate(template, holder.transform, false);
                    foreach (var script in ps.GetComponents<MonoBehaviour>())
                        if (script) Object.DestroyImmediate(script);
                    ps.gameObject.SetActive(false);
                    ps.transform.localPosition = Vector3.zero;
                    ps.transform.localRotation = Quaternion.identity;
                    ps.transform.localScale = Vector3.one;
                    ps.gameObject.layer = holder.layer;
                }
                else
                {
                    ps = holder.AddComponent<ParticleSystem>();
                    ps.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                        template.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                }
                var main = ps.main;
                main.playOnAwake = true;
                main.loop = true;
                main.startDelay = 0;
                main.prewarm = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.maxParticles = rich ? 16 : 10;
                main.startColor = new ParticleSystem.MinMaxGradient(style.Tint, Color.Lerp(style.Tint, Color.white, .42f));
                main.startSpeed = new ParticleSystem.MinMaxCurve(.018f, rich ? .085f : .047f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, rich ? .94f : 1.12f);
                main.startSize3D = false;
                main.startSize = rich ? AccentSize(style.Style) : new ParticleSystem.MinMaxCurve(.009f,.021f);
                main.gravityModifier = 0f;
                var emission = ps.emission;
                emission.enabled = true;
                emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
                emission.rateOverDistance = 0;
                emission.rateOverTime = rich ? 8 : 5;
                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = rich ? .031f : .057f;
                shape.position = Vector3.zero;
                shape.scale = Vector3.one;
                var collision = ps.collision;
                collision.enabled = false;
                var trails = ps.trails;
                trails.enabled = false;
                var lights = ps.lights;
                lights.enabled = false;
                var subs = ps.subEmitters;
                subs.enabled = false;
                var velocity = ps.velocityOverLifetime;
                velocity.enabled = false;
                var color = ps.colorOverLifetime;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(.88f,.22f), new GradientAlphaKey(0,1) });
                color.color = gradient;
                color.enabled = true;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.enabled = true;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (rich) holder.SetActive(true);
                return ps;
            }
            catch
            {
                Object.Destroy(holder);
                throw;
            }
        }

        private static ParticleSystem.MinMaxCurve AccentSize(StaffEffects.Accent type)
        {
            switch (type)
            {
                case StaffEffects.Accent.Frost:
                case StaffEffects.Accent.Acid:
                case StaffEffects.Accent.Sun:
                    return new ParticleSystem.MinMaxCurve(.023f, .055f);
                default:
                    return new ParticleSystem.MinMaxCurve(.083f, .163f);
            }
        }

        private void OnDestroy()
        {
            forget?.Invoke();
            if (lit) Object.Destroy(lit);
        }
    }
}
