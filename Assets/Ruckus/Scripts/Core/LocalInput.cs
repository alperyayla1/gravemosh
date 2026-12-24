using UnityEngine;

namespace Ruckus
{
    /// <summary>Reads keyboard/mouse into a BrawlInput for the local player (old Input Manager).</summary>
    public class LocalInput : MonoBehaviour
    {
        public static LocalInput I;
        public static BrawlInput Current;
        public static float LookX, LookY;
        public static bool GameplayActive;

        byte cLight, cSkill, cJump, cDash, cUlt, cInt, cItem;
        readonly RaycastHit[] hits = new RaycastHit[16];
        BotBrain autoBrain;
        Brawler autoFor;

        void Awake() { I = this; }

        public static bool UIBlocking => GameUI.I != null && GameUI.I.BlocksGameplay;

        void Update()
        {
            var local = MatchManager.Local;
            var mm = MatchManager.I;
            bool playing = local != null && mm != null && mm.Phase != MatchPhase.Lobby;
            GameplayActive = playing && !UIBlocking;

            // cursor
            bool wantLock = GameplayActive && Application.isFocused && !Game.AutoTesting;
            if (wantLock && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            else if (!wantLock && Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            LookX = LookY = 0;
            if (GameplayActive && Cursor.lockState == CursorLockMode.Locked)
            {
                float sens = 2.2f * Game.Settings.sensitivity;
                LookX = Input.GetAxisRaw("Mouse X") * sens;
                LookY = Input.GetAxisRaw("Mouse Y") * sens * (Game.Settings.invertY ? 1f : -1f);
            }

            if (!playing) { Current = default; return; }

            if (Game.AutoPlay)
            {
                AutoPlay(local);
                return;
            }

            var inp = new BrawlInput();
            var cam = CameraRig.I;
            float yaw = cam != null ? cam.Yaw : local.transform.eulerAngles.y;
            inp.yaw = yaw;

            if (GameplayActive)
            {
                float x = 0, y = 0;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1;
                Vector3 mv = Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, y);
                if (mv.sqrMagnitude > 1f) mv.Normalize();
                inp.move = new Vector2(mv.x, mv.z);

                // LMB = attack (holding it keeps attacking), RMB = skill, R = special (charges, then fires on its own)
                if (Input.GetMouseButtonDown(0)) cLight++;
                if (Input.GetMouseButtonDown(1)) cSkill++;
                if (Input.GetKeyDown(KeyCode.R)) cUlt++;
                // Space: jump (twice in the air). Ctrl held: sprint (drains stamina). Shift: roll / air dash;
                // Space during a roll is a dash-jump that keeps the speed.
                if (Input.GetKeyDown(KeyCode.Space)) cJump++;
                bool spaceHeld = Input.GetKey(KeyCode.Space);
                bool sprintHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) cDash++;
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)) cInt++;
                if (Input.GetKeyDown(KeyCode.Q)) cItem++;
                byte held = 0;
                if (Input.GetMouseButton(0)) held |= BrawlInput.HeldLight;
                if (Input.GetMouseButton(1)) held |= BrawlInput.HeldSkill;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) held |= BrawlInput.HeldDash;
                if (spaceHeld) held |= BrawlInput.HeldJump;
                if (sprintHeld) held |= BrawlInput.HeldSprint;
                if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.F)) held |= BrawlInput.HeldInteract;
                inp.held = held;

                // 1 / 2 / 3: change hero (while down or respawning, in the countdown, between waves)
                for (int i = 0; i < GameConst.HeroCount; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) && (int)local.Hero != i) NetPlayer.LocalPlayer?.SwapHero((HeroId)i);
            }
            inp.light = cLight; inp.skill = cSkill; inp.jump = cJump; inp.dash = cDash;
            inp.ult = cUlt; inp.interact = cInt; inp.item = cItem;
            inp.aim = ComputeAim(local, cam);
            Current = inp;
        }

        Vector3 ComputeAim(Brawler local, CameraRig rig)
        {
            var cam = rig != null ? rig.Cam : Camera.main;
            if (cam == null) return local.transform.position + local.transform.forward * 20f;
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            // start the ray at the player's depth so walls behind the player don't block aim
            float skip = Vector3.Dot(local.Chest - ray.origin, ray.direction);
            skip = Mathf.Max(0, skip - 0.5f);
            Vector3 origin = ray.origin + ray.direction * skip;
            int n = Physics.RaycastNonAlloc(origin, ray.direction, hits, 80f, Layers.AimMask, QueryTriggerInteraction.Ignore);
            float best = 80f;
            Vector3 point = origin + ray.direction * 80f;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.transform == local.transform) continue;
                if (h.distance < best) { best = h.distance; point = h.point; }
            }
            return point;
        }

        void AutoPlay(Brawler local)
        {
            if (autoFor != local)
            {
                autoFor = local;
                if (local.kit == null) local.kit = HeroKit.Create(local.Hero, local);
                autoBrain = new BotBrain(local);
            }
            var saved = local.input;
            autoBrain.Tick(Time.deltaTime);
            Current = local.input;
            if (!local.IsServer) local.input = saved;
            if (CameraRig.I != null)
            {
                Vector3 d = Current.aim - local.transform.position;
                d.y = 0;
                if (d.sqrMagnitude > 0.5f) CameraRig.I.SteerYaw(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            }
        }
    }
}
