using UnityEngine;

namespace Ruckus
{
    /// <summary>Third-person over-the-shoulder camera, menu orbit, death spectate and screen shake.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I;
        public Camera Cam { get; private set; }
        public float Yaw => yaw;
        public float Pitch => pitch;

        float yaw, pitch = 12f;
        /// <summary>The view looks this much further down than the aim.</summary>
        const float ViewTilt = 11f;
        static readonly Vector3 Shoulder = new Vector3(0.6f, 0.55f, 0);
        float pitchDrop;

        /// <summary>How far back the camera can sit at this view pitch before it hits the arena.</summary>
        float CamRoom(float viewPitch, float d)
        {
            Quaternion r = Quaternion.Euler(viewPitch, yaw, 0);
            if (Physics.SphereCast(pivot + ShoulderOffset(r), 0.22f, r * Vector3.back, out var h, d, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                return Mathf.Max(0.2f, h.distance - 0.08f);
            return d;
        }

        /// <summary>The over-the-shoulder shift, cut short when a wall is right beside the hero (it used to push the view into the wall).</summary>
        Vector3 ShoulderOffset(Quaternion r)
        {
            Vector3 off = r * Shoulder;
            float m = off.magnitude;
            if (Physics.SphereCast(pivot, 0.22f, off / m, out var h, m, Layers.EnvMask, QueryTriggerInteraction.Ignore)) off *= Mathf.Clamp01((h.distance - 0.04f) / m);
            return off;
        }
        float dist = 7f, curDist = 7f;
        Vector3 pivot;
        bool havePivot;
        float trauma;
        float fovKick;
        float steerYaw = float.NaN;

        // showcase framing (lobby)
        public static bool ShowcaseActive;
        /// <summary>True while a wall squeezes the camera up against the local hero.</summary>
        public static bool Tight;

        bool wasShowcase;
        public static Vector3 ShowcasePos, ShowcaseLook;

        void Awake()
        {
            I = this;
            Cam = GetComponent<Camera>();
        }

        public void Shake(float amount) { trauma = Mathf.Clamp01(trauma + amount); }
        public void Kick(float fov) { fovKick = Mathf.Max(fovKick, fov); }
        public void SteerYaw(float y) { steerYaw = y; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var mm = MatchManager.I;
            var local = MatchManager.Local;
            float baseFov = Game.Settings.fov;
            Vector3 desiredPos;
            Quaternion desiredRot;

            if (local != null && mm != null && mm.Phase != MatchPhase.Lobby)
            {
                // ---------------------------------------------------- follow
                yaw += LocalInput.LookX;
                pitch = Mathf.Clamp(pitch + LocalInput.LookY, -22f, 65f);
                if (!float.IsNaN(steerYaw))
                {
                    yaw = Mathf.LerpAngle(yaw, steerYaw, dt * 3f);
                    pitch = Mathf.Lerp(pitch, 10f, dt * 2f);
                    steerYaw = float.NaN;
                }
                Brawler focus = local;
                if (local.IsDead)
                {
                    var killer = MatchManager.FindBrawler(local.killerNv.Value);
                    if (killer != null && !killer.IsDead && killer != local) focus = killer;
                }
                if (mm.Phase == MatchPhase.Ended)
                {
                    yaw += dt * 12f;
                }
                float h = focus.Def.height;
                Vector3 target = focus.transform.position + Vector3.up * (h * 0.86f);
                if (!havePivot) { pivot = target; havePivot = true; }
                pivot = Vector3.Lerp(pivot, target, 1f - Mathf.Exp(-dt * 18f));
                // like the brawlers of old: higher up and looking down on the fight, so the arena around you stays in view
                // (aim still goes through the crosshair, so this only changes the view)
                dist = 5.6f + h * 0.95f;
                if (focus != local) dist += 2f;
                // under arches and balconies the high view would bump into them and jam up against your back:
                // drop the view lower (smoothly) until it has room, and only pull in if even that is blocked
                float viewPitch = Mathf.Clamp(pitch + ViewTilt, -8f, 72f);
                int need = 4;
                for (int k = 0; k < 4; k++)
                {
                    if (CamRoom(viewPitch - k * 9f, dist) > dist * 0.8f) { need = k; break; }
                }
                pitchDrop = Mathf.Lerp(pitchDrop, Mathf.Min(need, 3) * 9f, 1f - Mathf.Exp(-dt * 6f));
                Quaternion rot = Quaternion.Euler(viewPitch - pitchDrop, yaw, 0);
                Vector3 shoulder = ShoulderOffset(rot);
                Vector3 back = rot * Vector3.back;
                float want = CamRoom(viewPitch - pitchDrop, dist);
                curDist = want < curDist ? want : Mathf.Lerp(curDist, want, 1f - Mathf.Exp(-dt * 6f));
                desiredPos = pivot + shoulder + back * curDist;
                Tight = focus == local && curDist < 2.6f;
                // keep above ground
                if (Physics.Raycast(desiredPos + Vector3.up * 2f, Vector3.down, out var g, 2.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                    desiredPos.y = Mathf.Max(desiredPos.y, g.point.y + 0.35f);
                desiredRot = rot;
                transform.SetPositionAndRotation(desiredPos, desiredRot);
            }
            else
            {
                havePivot = false;
                if (ShowcaseActive)
                {
                    desiredPos = ShowcasePos;
                    desiredRot = Quaternion.LookRotation(ShowcaseLook - ShowcasePos);
                    float k = wasShowcase ? 1f - Mathf.Exp(-dt * 5f) : 1f; // entering: cut to the stage
                    wasShowcase = true;
                    transform.position = Vector3.Lerp(transform.position, desiredPos, k);
                    transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, k);
                    baseFov = 40f;
                }
                else
                {
                    bool snap = wasShowcase;
                    wasShowcase = false;
                    // ------------------------------------------------ menu orbit over the arena
                    // sway over the open (+z) side: a full orbit slipped behind the far facade and the menu went black
                    float t = Mathf.Sin(Time.time * 0.07f) * 1.1f;
                    Vector3 c = Arena.KothCenter;
                    float r = 30f;
                    desiredPos = c + new Vector3(Mathf.Sin(t) * r, 13f + Mathf.Sin(t * 1.7f) * 2f, Mathf.Cos(t) * r);
                    desiredRot = Quaternion.LookRotation((c + Vector3.up * 2.5f) - desiredPos);
                    float k = snap ? 1f : 1f - Mathf.Exp(-dt * 2f); // leaving the showcase: cut, don't fly through walls
                    transform.position = Vector3.Lerp(transform.position, desiredPos, k);
                    transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, k);
                    baseFov = 55f;
                }
                yaw = transform.eulerAngles.y;
                pitch = 12f;
            }

            // shake
            if (trauma > 0)
            {
                float s = trauma * trauma;
                float tt = Time.time * 28f;
                transform.position += transform.right * (Mathf.PerlinNoise(tt, 1.3f) - 0.5f) * 0.5f * s + transform.up * (Mathf.PerlinNoise(2.1f, tt) - 0.5f) * 0.5f * s;
                transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(tt, 7.7f) - 0.5f) * 4f * s, (Mathf.PerlinNoise(5.5f, tt) - 0.5f) * 4f * s, (Mathf.PerlinNoise(tt, 3.3f) - 0.5f) * 6f * s);
                trauma = Mathf.Max(0, trauma - dt * 1.6f);
            }
            fovKick = Mathf.MoveTowards(fovKick, 0, dt * 30f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, baseFov + fovKick, 1f - Mathf.Exp(-dt * 10f));
        }
    }
}
