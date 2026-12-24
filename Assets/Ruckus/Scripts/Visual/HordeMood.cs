using UnityEngine;

namespace Ruckus
{
    /// <summary>The air of the modes with the dead: the fog turns sickly green and mist crawls over the floor around the camera.
    /// Purely local, fades in with the match and back out in the lobby.</summary>
    public class HordeMood : MonoBehaviour
    {
        static readonly Color HordeFog = new Color(0.045f, 0.085f, 0.05f);
        Color fog0;
        float density0, k;
        ParticleSystem mist;

        void Start()
        {
            fog0 = RenderSettings.fogColor;
            density0 = RenderSettings.fogDensity;
        }

        void Update()
        {
            var mm = MatchManager.I;
            bool on = mm != null && ModeInfo.HasHorde(mm.Mode) && mm.Phase != MatchPhase.Lobby;
            float target = !on ? 0f : mm.bossNv.Value != ulong.MaxValue ? 1f : 0.7f;
            if (k == target && !on) return;
            k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * 0.6f);
            RenderSettings.fogColor = Color.Lerp(fog0, HordeFog, k);
            RenderSettings.fogDensity = Mathf.Lerp(density0, density0 * 1.55f, k);

            bool misty = on && Game.Settings.quality > 0;
            if (misty && mist == null) mist = Build();
            if (mist == null) return;
            var em = mist.emission;
            em.enabled = misty;
            var cam = CameraRig.I != null ? CameraRig.I.transform : null;
            if (cam == null) return;
            var local = MatchManager.Local;
            Vector3 c = cam.position + Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * 9f;
            c.y = (local != null ? local.transform.position.y : Arena.KothCenter.y) + 0.35f;
            mist.transform.position = c;
        }

        static ParticleSystem Build()
        {
            var go = new GameObject("HordeMist");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.42f, 0.62f, 0.36f, 0.16f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var em = ps.emission;
            em.rateOverTime = 11f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(30f, 0.4f, 30f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0.06f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxManager.Mat("fx_smoke", false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1.2f;
            ps.Play();
            return ps;
        }
    }
}
