using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Ruckus
{
    /// <summary>A timed action (attack, ability, dash...) simulated on the server.</summary>
    public class Act
    {
        public ActId anim;
        public byte variant;
        public float duration = 0.5f;
        public float moveMul = 0.25f;
        public bool faceAim = true;
        public float turnRate = 900f;
        public float comboWindow = 0.6f;
        public bool superArmor, unstoppable, invuln;
        public bool isLight, isHeavyCharge, isAbility, isDash;
        /// <summary>Light attacks: the next hit of the string follows on its own (one click = the whole string).</summary>
        public bool autoNext;
        /// <summary>Set once its hit is out: LMB goes straight into the string from here (a combo link).</summary>
        public bool lightCancel;
        public bool cancelable = true; // can be cancelled by rolls/abilities
        public bool plow;              // runs people over instead of stopping at them
        public float hitAt = -1f;      // light attacks: after this, A/S/D cuts the recovery
        public float speed = 1f;
        public Vector3 dir;
        public readonly List<KeyValuePair<float, Action>> events = new List<KeyValuePair<float, Action>>();
        public Action<float, float> onUpdate; // (t, dt)
        public Action onEnd;
        public Action onStop;

        public Act(ActId anim, float duration, byte variant = 0) { this.anim = anim; this.duration = duration; this.variant = variant; }
        public Act At(float t, Action fn) { events.Add(new KeyValuePair<float, Action>(t, fn)); return this; }
    }

    [RequireComponent(typeof(CharacterController))]
    public partial class Brawler : NetworkBehaviour
    {
        public static readonly List<Brawler> All = new List<Brawler>();

        // ------------------------------------------------------------ replicated state
        public NetworkVariable<byte> heroNv = new NetworkVariable<byte>();
        public NetworkVariable<byte> teamNv = new NetworkVariable<byte>();
        public NetworkVariable<ulong> controllerNv = new NetworkVariable<ulong>(GameConst.BotController);
        public NetworkVariable<FixedString32Bytes> nameNv = new NetworkVariable<FixedString32Bytes>();
        public NetworkVariable<int> slotNv = new NetworkVariable<int>(-1);
        public NetworkVariable<float> hpNv = new NetworkVariable<float>(100);
        public NetworkVariable<float> staminaNv = new NetworkVariable<float>(GameConst.MaxStamina);
        public NetworkVariable<ushort> flagsNv = new NetworkVariable<ushort>();
        public NetworkVariable<ActState> actNv = new NetworkVariable<ActState>();
        public NetworkVariable<Cooldowns> cdNv = new NetworkVariable<Cooldowns>();
        public NetworkVariable<byte> carryNv = new NetworkVariable<byte>();
        public NetworkVariable<float> respawnAtNv = new NetworkVariable<float>();
        public NetworkVariable<byte> stacksNv = new NetworkVariable<byte>();
        public NetworkVariable<ulong> killerNv = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ushort> looksNv = new NetworkVariable<ushort>();
        /// <summary>The dead scale with the wave, the difficulty and the size of the band.</summary>
        public NetworkVariable<float> hpMulNv = new NetworkVariable<float>(1f);
        /// <summary>Down in Night Watch: how far an ally has got pulling this one back up (0..1).</summary>
        public NetworkVariable<float> reviveNv = new NetworkVariable<float>();

        // ------------------------------------------------------------ accessors
        public HeroDef Def => HeroDB.Get(heroNv.Value);
        public HeroId Hero => (HeroId)heroNv.Value;
        public int Team => teamNv.Value;
        public bool IsBot => controllerNv.Value == GameConst.BotController;
        public bool IsDead => Has(BFlags.Dead);
        public float MaxHp => Def.maxHp * hpMulNv.Value;
        public bool IsMob => HeroDB.IsMob(heroNv.Value);
        public bool IsBoss => IsMob && Def.boss;
        public float Hp => hpNv.Value;
        public float Radius => Def.radius;
        public string DisplayName => nameNv.Value.ToString();
        public bool Has(BFlags f) => (flagsNv.Value & (ushort)f) != 0;
        public bool Targetable => IsSpawned && !IsDead;
        public Vector3 Chest => transform.position + Vector3.up * Def.height * 0.62f;
        public Vector3 Head => transform.position + Vector3.up * Def.height;
        public bool IsLocalControlled => !IsBot && NetworkManager != null && controllerNv.Value == NetworkManager.LocalClientId;
        public static float Now => MatchManager.Now;

        // ------------------------------------------------------------ server simulation
        [NonSerialized] public BrawlInput input;
        BrawlInput prev;
        [NonSerialized] public HeroKit kit;
        [NonSerialized] public BotBrain bot;
        [NonSerialized] public MobBrain mob;
        [NonSerialized] public CharacterController cc;
        [NonSerialized] public HeroVisual visual;
        NetworkTransform ntf;

        Vector3 planarVel, knock;
        [NonSerialized] public Vector3 actionVel;
        float vy;
        [NonSerialized] public bool grounded = true;
        bool wasGrounded = true;

        [NonSerialized] public Act cur;
        [NonSerialized] public float actT;
        int evIdx;
        byte actSeq;
        public readonly HashSet<Brawler> hitThisAct = new HashSet<Brawler>();

        int combo;
        float comboResetAt, lightBufferUntil, lightReadyAt;
        float invulnUntilSpawn;
        // souls rhythm: an opener locks the target until the follow-up; a roll's first frames dodge, and a dodge opens a riposte
        float lockUntil, rollIframesUntil, riposteUntil;
        bool dodgedThisRoll;
        float stunUntil, knockUntil, getupUntil, invulnUntil, slowUntil, hasteUntil, invisUntil, grabbedUntil, hitStopUntil;
        float slowMul = 1f, hasteMul = 1f, attackSlowUntil;
        // crowd-control diminishing returns: hard CC within a short window gets shorter, then the target becomes immune
        int ccChain;
        float ccWindowEnd, ccImmuneUntil, staggerAcc;
        [NonSerialized] public Brawler grabber;
        [NonSerialized] public Vector3 grabOffset;
        float staminaRegenAt, lastDamagedAt = -99f, airTime;
        int jumpsLeft = 2;
        /// <summary>Carried speed from a dash-jump or an air dash (Deadlock-style); fades slowly in the air, fast on the ground.</summary>
        Vector3 momentum;
        bool airDashUsed;
        bool airAttackUsed, sprinting, wasSprinting;
        // combos: a thrown target can be hit again while still in the air (a few times), and one combo
        // can only re-lock its target so many times before they slip free
        bool airDown;
        int juggleHits, comboLocks;
        float airDownSince, quickOpenerUntil;
        // a thrown body is a weapon: it slams into walls (and bounces back for more) and bowls over whoever it hits
        Brawler thrower;
        bool wallHit;
        readonly HashSet<Brawler> bowled = new HashSet<Brawler>();
        public const float WallDamage = 45f, BowlDamage = 35f;
        public const int MaxComboLocks = 3, MaxJuggleHits = 3;
        public readonly Dictionary<Brawler, float> recentAttackers = new Dictionary<Brawler, float>();
        float flagsDirtyCheck;

        public bool Hard => Now < stunUntil || Now < knockUntil || Now < getupUntil || grabber != null || Has(BFlags.Frozen);
        public bool Invulnerable => Now < invulnUntil || (cur != null && cur.invuln);
        public bool SuperArmor => (cur != null && (cur.superArmor || cur.unstoppable)) || (kit != null && kit.Unstaggerable);
        public bool Invisible => Now < invisUntil;
        public bool CcImmune => Now < ccImmuneUntil;
        public bool Sprinting => sprinting;
        /// <summary>Caught by a combo opener: can't roll until the follow-up lands.</summary>
        public bool Locked => Now < lockUntil;
        public bool RiposteReady => Now < riposteUntil;
        public Vector3 Forward => transform.forward;
        public Vector3 PlanarVelocity => planarVel + knock + actionVel;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            ntf = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            ApplyBody();
            if (IsServer)
            {
                kit = HeroKit.Create(Hero, this);
                hpNv.Value = MaxHp;
                staminaNv.Value = GameConst.MaxStamina;
                cdNv.Value = new Cooldowns { skillTotal = Def.skill.cooldown, ultTotal = Def.ult.cooldown };
                if (IsMob) mob = new MobBrain(this);
                else if (IsBot) bot = new BotBrain(this);
            }
            else
            {
                cc.enabled = true;
            }
            if (!Application.isBatchMode || true)
            {
                visual = HeroVisual.Create(this);
            }
            heroNv.OnValueChanged += (a, b) => { ApplyBody(); if (visual) visual.Rebuild(); };
            looksNv.OnValueChanged += (a, b) => { if (visual) visual.Rebuild(true); };
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (visual) Destroy(visual.gameObject);
        }

        void ApplyBody()
        {
            var d = Def;
            cc.radius = d.radius;
            cc.height = d.height * 0.92f;
            cc.center = new Vector3(0, cc.height * 0.5f + 0.02f, 0);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.05f;
            cc.minMoveDistance = 0f;
        }

        // ============================================================ SERVER TICK
        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (IsDead) { FallDead(dt); return; }
            if (mob != null) mob.Tick(dt);
            else if (bot != null && IsBot) bot.Tick(dt);
            ServerTick(dt);
        }

        void ServerTick(float dt)
        {
            float now = Now;
            var inp = input;
            bool pLight = inp.light != prev.light, pSkill = inp.skill != prev.skill, pJump = inp.jump != prev.jump, pDash = inp.dash != prev.dash;
            bool pUlt = inp.ult != prev.ult, pInt = inp.interact != prev.interact, pItem = inp.item != prev.item;
            prev = inp;
            if (now < boxedUntil)
            {
                // a crate over your head: you can walk, jump and roll, but not attack
                pLight = pSkill = pUlt = pItem = false;
                inp.held &= unchecked((byte)~(BrawlInput.HeldLight | BrawlInput.HeldSkill));
                input = inp;
                lightBufferUntil = 0;
            }

            bool frozen = Has(BFlags.Frozen);
            bool hitStop = now < hitStopUntil;

            // stamina (spent by rolls)
            if (now >= staminaRegenAt && staminaNv.Value < GameConst.MaxStamina)
                staminaNv.Value = Mathf.Min(GameConst.MaxStamina, staminaNv.Value + 32f * dt);
            staggerAcc = Mathf.Max(0, staggerAcc - dt * 0.9f);
            TickStatus(dt, now);

            kit?.Tick(dt);

            // grabbed: glued to grabber
            if (grabber != null)
            {
                if (grabber.IsDead || now > grabbedUntil) ReleaseGrab();
                else
                {
                    Vector3 target = grabber.transform.position + grabber.transform.rotation * grabOffset;
                    cc.enabled = false;
                    transform.position = target;
                    cc.enabled = true;
                    SyncFlags();
                    return;
                }
            }

            // action progress
            if (cur != null && !hitStop) AdvanceAction(dt);

            // SHIFT + A/S/D (or no direction): roll. It also gets you out of a light stun.
            if (pDash && !frozen && !hitStop && CanRoll(now)) StartRoll();

            if (!frozen && !Hard && !hitStop)
            {
                bool free = cur == null;
                bool canCancel = cur == null || cur.cancelable;
                var cds = cdNv.Value;
                bool ultReady = now >= cds.ultReady;
                // special: R starts the charge; it fires on its own when full (a hit or a roll stops it)
                if (pUlt && ultReady && canCancel && carryNv.Value == 0 && (cur == null || !cur.isHeavyCharge))
                {
                    StartAct(ChargeAct());
                }
                else if (pSkill && now >= cds.skillReady && canCancel && carryNv.Value == 0)
                {
                    var a = kit.Skill();
                    if (a != null)
                    {
                        a.isAbility = true;
                        StartAct(a);
                        float cdt = Def.skill.cooldown * kit.SkillCdMul;
                        cds.skillReady = now + cdt; cds.skillTotal = cdt; cdNv.Value = cds;
                    }
                }
                else if (pItem && free && carryNv.Value == 0 && UseItem()) { }
                else if (pInt && free && MatchManager.DownedNear(this) == null)
                {
                    if (carryNv.Value != 0) ThrowCarried(true);
                    else if (MatchManager.I != null && MatchManager.I.TryPickupThrowable(this, out byte kind))
                    {
                        var a = new Act(ActId.PickUp, 0.32f) { moveMul = 0.2f, faceAim = false };
                        StartAct(a);
                        carryNv.Value = kind;
                        Fx(FxId.Pickup, Chest, Forward);
                    }
                    else MatchManager.I?.TryUseInteractable(this);
                }
                else if (pLight && carryNv.Value != 0 && free)
                {
                    ThrowCarried(false);
                }

                // LMB held keeps the chain going; after an A/S/D interrupt it takes a fresh click
                // LMB held keeps attacking, whatever happened before (a skill, a stun, a roll...)
                if (pLight || inp.Held(BrawlInput.HeldLight))
                    lightBufferUntil = Mathf.Max(lightBufferUntil, now + (pLight ? 0.4f : 0.05f));

                // perfect dodge -> LMB: riposte straight out of the roll
                if (now < riposteUntil && (pLight || inp.Held(BrawlInput.HeldLight)) && carryNv.Value == 0 &&
                    (cur == null || (cur.isDash && actT > 0.14f)))
                {
                    riposteUntil = 0;
                    lightBufferUntil = 0;
                    combo = 0; comboResetAt = 0;
                    StartAct(kit.CounterAttack(true));
                }

                // A/S/D during a swing cuts its recovery once the hit is out, and ends the chain
                // (not inside a pair: the opener always brings its follow-up)
                // Cut it right after a hit lands and click again: the string starts over with a quick opener that
                // re-locks them (skipping the thrower keeps them close) - a tight timing, like the original.
                if (cur != null && cur.isLight && !cur.autoNext && cur.hitAt > 0 && actT > cur.hitAt && MovingAway() &&
                    (!inp.Held(BrawlInput.HeldLight) || pLight))
                {
                    bool landed = hitThisAct.Count > 0;
                    StopAct();
                    combo = 0; comboResetAt = 0; lightReadyAt = 0;
                    lightBufferUntil = pLight ? now + 0.4f : 0;
                    if (landed) quickOpenerUntil = now + 0.4f;
                }

                // the rest of a string comes out on its own
                bool autoChain = cur != null && cur.isLight && cur.autoNext && actT >= cur.duration * cur.comboWindow;
                if ((now < lightBufferUntil || autoChain) && carryNv.Value == 0)
                {
                    bool canChain = now >= lightReadyAt && (cur == null || cur.lightCancel || (cur.isLight && actT >= cur.duration * cur.comboWindow));
                    if (canChain)
                    {
                        lightBufferUntil = 0;
                        if (!grounded && airTime > 0.08f && (cur == null || cur.lightCancel))
                        {
                            // one air attack per jump
                            if (!airAttackUsed)
                            {
                                airAttackUsed = true;
                                StartAct(kit.AirAttack());
                            }
                        }
                        else if (sprinting && cur == null)
                        {
                            // sprint + LMB: the hero's own charge attack, outside the string
                            sprinting = false;
                            combo = 0; comboResetAt = 0;
                            StartAct(kit.DashAttack());
                        }
                        else
                        {
                            combo = (cur != null && cur.isLight) || now < comboResetAt ? (combo + 1) % kit.ComboLength : 0;
                            var la = kit.Light(combo);
                            la.isLight = true;
                            la.speed *= kit.AttackSpeed;
                            if (combo == 0 && now < quickOpenerUntil) la.speed *= 1.4f;
                            quickOpenerUntil = 0;
                            StartAct(la);
                            comboResetAt = now + la.duration / la.speed + 0.45f;
                            attackSlowUntil = now + la.duration / la.speed + 0.15f;
                            // after the last hit of the chain, a short breath before the next one
                            if (combo == kit.ComboLength - 1) { lightReadyAt = now + la.duration * la.comboWindow / la.speed + kit.ComboPause; comboResetAt = 0; }
                        }
                    }
                }

                // jump (everyone can jump again in the air); cancels basic attacks.
                // Jumping out of a roll is a dash-jump: the roll's speed carries on through the air.
                bool dashJump = pJump && cur != null && cur.isDash && actT >= 0.05f && grounded;
                if (pJump && jumpsLeft > 0 && now >= stuckUntil && (cur == null || dashJump || (cur.cancelable && !cur.isAbility)))
                {
                    if (dashJump)
                    {
                        Vector3 dd = cur.dir;
                        momentum = dd * GameConst.DashJumpCarry;
                        Fx(FxId.Dash, transform.position + Vector3.up * 0.6f, dd);
                    }
                    if (cur != null) StopAct();
                    jumpsLeft--;
                    vy = GameConst.JumpVelocity * (dashJump ? 0.9f : 1f);
                    grounded = false;
                    Fx(FxId.Jump, transform.position, Vector3.up);
                }
            }

            if (!hitStop) Movement(dt, frozen);

            if (transform.position.y < -12f)
            {
                var mm = MatchManager.I;
                // nobody could reach a body down there, so in Night Watch you are put back instead
                if (mm != null && mm.Mode == GameMode.NightWatch && !IsMob)
                {
                    Arena.TeamSpawn(0, slotNv.Value, out var sp, out var sr);
                    vy = 0;
                    TeleportTo(sp, sr);
                }
                else if (mm != null) Kill(null);
            }
            SyncFlags();
        }

        /// <summary>Movement keys pointing away from the facing (A/S/D relative to the swing).</summary>
        bool MovingAway()
        {
            Vector3 m = new Vector3(input.move.x, 0, input.move.y);
            return m.sqrMagnitude > 0.25f && Vector3.Dot(m.normalized, Forward) < 0.35f;
        }

        /// <summary>Move input in camera space (z = forward).</summary>
        Vector3 LocalMove()
        {
            return Quaternion.Euler(0, -input.yaw, 0) * new Vector3(input.move.x, 0, input.move.y);
        }

        bool CanRoll(float now)
        {
            // one dash in the air per jump
            if ((!grounded && airDashUsed) || carryNv.Value != 0 || grabber != null) return false;
            // flying from a throw: no; getting up: yes (a wake-up roll)
            if (now < knockUntil) return false;
            // a combo opener holds you for the follow-up
            if (now < lockUntil) return false;
            if (staminaNv.Value < GameConst.EvadeCost) return false;
            if (cur != null && !cur.cancelable && !cur.isLight) return false;
            return true;
        }

        void StartRoll()
        {
            float now = Now;
            Vector3 m = new Vector3(input.move.x, 0, input.move.y);
            Vector3 dir = m.sqrMagnitude > 0.25f ? m.normalized : -(Quaternion.Euler(0, input.yaw, 0) * Vector3.forward);
            dir.y = 0; dir.Normalize();
            bool fromStun = now < stunUntil || now < getupUntil;
            stunUntil = 0;
            getupUntil = 0;
            dodgedThisRoll = false;
            if (cur != null) StopAct(false);
            combo = 0; comboResetAt = 0; lightBufferUntil = 0;
            staminaNv.Value = Mathf.Max(0, staminaNv.Value - GameConst.EvadeCost);
            staminaRegenAt = now + 0.5f;
            knock = Vector3.zero;
            planarVel = Vector3.zero;
            momentum = Vector3.zero;
            bool inAir = !grounded;
            if (inAir) { airDashUsed = true; vy = Mathf.Max(vy, 2.5f); }
            // can't be pushed or thrown while rolling; the first part dodges hits outright
            var a = new Act(ActId.Dash, 0.42f) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false, superArmor = true, isDash = true };
            a.onUpdate = (t, d) => { if (t < 0.34f) actionVel = dir * (t < 0.26f ? 11f : 6f); };
            // holding LMB as the roll ends: counter attack toward the aim (an air dash keeps its speed instead)
            a.onEnd = () =>
            {
                if (!grounded) { momentum = dir * GameConst.DashJumpCarry * 0.7f; return; }
                bool wants = input.Held(BrawlInput.HeldLight) || Now < lightBufferUntil;
                if (!wants || kit == null || IsDead || cur != null) return;
                combo = 0; comboResetAt = 0; lightBufferUntil = 0;
                StartAct(kit.CounterAttack(Now < riposteUntil));
            };
            invulnUntil = Mathf.Max(invulnUntil, now + 0.26f);
            rollIframesUntil = now + 0.26f;
            StartAct(a);
            Fx(FxId.Dash, transform.position + Vector3.up * 0.5f, dir);
            Fx(FxId.Dust, transform.position, Vector3.up);
            if (fromStun) Fx(FxId.Blink, Chest, dir);
        }

        /// <summary>R: charge the special. It fires on its own when full; a hit interrupts it, a roll cancels it,
        /// and a charge finished in the air fires on landing.</summary>
        Act ChargeAct()
        {
            float T = Mathf.Max(0.3f, Def.ult.charge);
            var a = new Act(ActId.HeavyCharge, 30f) { moveMul = 0.3f, isHeavyCharge = true, cancelable = true, isAbility = true };
            bool fired = false;
            Fx(FxId.Charge, Chest, Vector3.up, (float)Hero);
            a.onUpdate = (t, d) =>
            {
                if (fired) return;
                if (t >= T && grounded)
                {
                    fired = true;
                    var u = kit.Ult();
                    if (u == null) { StopAct(); return; }
                    u.isAbility = true;
                    StartAct(u);
                    var cd = cdNv.Value; cd.ultReady = Now + Def.ult.cooldown; cd.ultTotal = Def.ult.cooldown; cdNv.Value = cd;
                    Fx(FxId.UltCast, Chest, Forward, (float)Hero);
                }
            };
            return a;
        }

        /// <summary>Progress of the special charge (0..1), for the HUD.</summary>
        public float ChargeProgress
        {
            get
            {
                if (!Has(BFlags.Charging)) return 0f;
                var st = actNv.Value;
                return Mathf.Clamp01((Now - st.start) / Mathf.Max(0.3f, Def.ult.charge));
            }
        }

        // ============================================================ MOVEMENT
        void Movement(float dt, bool frozen)
        {
            float now = Now;
            var d = Def;
            Vector3 want = new Vector3(input.move.x, 0, input.move.y);
            if (want.sqrMagnitude > 1f) want.Normalize();
            sprinting = false;
            if (frozen || Hard) want = Vector3.zero;
            else
            {
                // Ctrl held: sprint while there is stamina (ground only, not while carrying or attacking)
                float minSt = wasSprinting ? 0.01f : 8f;
                sprinting = input.Held(BrawlInput.HeldSprint) && cur == null && grounded && carryNv.Value == 0 &&
                            want.sqrMagnitude > 0.25f && staminaNv.Value >= minSt;
                if (sprinting)
                {
                    want *= GameConst.SprintMul;
                    staminaNv.Value = Mathf.Max(0f, staminaNv.Value - GameConst.SprintCost * dt);
                    staminaRegenAt = Mathf.Max(staminaRegenAt, now + 0.6f);
                }
                if (cur != null) want *= cur.moveMul;
                else if (now < attackSlowUntil) want *= 0.9f;
                if (carryNv.Value != 0) want *= 0.82f;
                if (now < slowUntil) want *= slowMul;
                if (now < hasteUntil) want *= hasteMul;
                want *= kit != null ? kit.MoveMul : 1f;
            }
            // in the air you keep your speed (a sprint jump goes far); steering still works
            float accel = grounded ? 70f : (planarVel.sqrMagnitude > (want * d.speed).sqrMagnitude ? 5f : 24f);
            planarVel = Vector3.MoveTowards(planarVel, want * d.speed, accel * dt);
            momentum = Vector3.MoveTowards(momentum, Vector3.zero, (grounded ? 16f : 1.5f) * dt);
            if (frozen || Hard) momentum = Vector3.zero;
            knock = Vector3.MoveTowards(knock, Vector3.zero, (grounded ? 26f : 5f) * dt);

            if (grounded && vy < 0) vy = -3f;
            vy += GameConst.Gravity * dt;
            if (vy < -40f) vy = -40f;

            // a lunge that ran into something is over; slime holds you where you are (a roll still dodges, on the spot)
            if (lungeStopped) actionVel = Vector3.zero;
            if (now < stuckUntil) planarVel = momentum = knock = actionVel = Vector3.zero;
            Vector3 delta = (planarVel + momentum + knock + actionVel) * dt + Vector3.up * vy * dt;
            bool lunging = cur != null && !cur.isDash && !cur.plow && actionVel.sqrMagnitude > 0.25f;
            actionVel = Vector3.zero;
            if (cc.enabled)
            {
                var col = cc.Move(delta);
                if (lunging && (col & CollisionFlags.Sides) != 0) { lungeStopped = true; planarVel = Vector3.zero; }
                grounded = cc.isGrounded || (col & CollisionFlags.Below) != 0;
                if ((col & CollisionFlags.Above) != 0 && vy > 0) vy = 0;
            }
            if (airDown) FlyingBody();
            if (grounded)
            {
                if (!wasGrounded && airTime > 0.35f) Fx(FxId.Land, transform.position, Vector3.up);
                airTime = 0;
                if (vy <= 0) { jumpsLeft = 2; airAttackUsed = false; airDashUsed = false; }
                if (airDown && vy <= 0) LandFromThrow();
            }
            else airTime += dt;
            wasGrounded = grounded;
            if (sprinting && !wasSprinting) Fx(FxId.Dash, transform.position + Vector3.up * 0.6f, planarVel.sqrMagnitude > 0.1f ? planarVel.normalized : Forward, -1f);
            wasSprinting = sprinting;

            // facing
            Vector3 face = Vector3.zero;
            Vector3 aimDir = AimFlatDir();
            float turn = 720f;
            if (cur != null)
            {
                if (cur.faceAim) face = aimDir;
                else if (cur.dir.sqrMagnitude > 0.01f) face = cur.dir;
                turn = cur.turnRate;
            }
            else if (carryNv.Value != 0 && input.Held(BrawlInput.HeldLight)) face = aimDir;
            else if (planarVel.sqrMagnitude > 0.5f) face = planarVel;
            if (Hard) face = Vector3.zero;
            face.y = 0;
            if (face.sqrMagnitude > 0.001f)
            {
                var targetRot = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turn * dt);
            }
        }

        public Vector3 AimFlatDir()
        {
            Vector3 d = input.aim - transform.position;
            d.y = 0;
            if (d.sqrMagnitude < 0.25f) d = Quaternion.Euler(0, input.yaw, 0) * Vector3.forward;
            return d.normalized;
        }

        /// <summary>3D direction from a point to the aim point.</summary>
        public Vector3 AimDirFrom(Vector3 from)
        {
            Vector3 d = input.aim - from;
            if (d.sqrMagnitude < 1f) d = AimFlatDir();
            d.Normalize();
            // limit vertical angle
            Vector3 flat = new Vector3(d.x, 0, d.z);
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg, -35f, 45f);
            return Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, flat.normalized)) * flat.normalized;
        }

        public void SetVerticalVelocity(float v) { vy = v; if (v > 0) grounded = false; }
        public float VerticalVelocity => vy;
        public void AddKnock(Vector3 v) { knock += v; }
        public void ResetKnock() { knock = Vector3.zero; planarVel = Vector3.zero; }

        // ============================================================ ACTIONS
        public void StartAct(Act a)
        {
            if (cur != null) StopAct(false);
            cur = a;
            actT = 0;
            evIdx = 0;
            hitThisAct.Clear();
            propsThisAct.Clear();
            lungeStopped = false;
            a.events.Sort((x, y) => x.Key.CompareTo(y.Key));
            if (a.faceAim)
            {
                Vector3 f = AimFlatDir();
                if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
            }
            else if (a.dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(Combat.Flat(a.dir).normalized);
            actSeq++;
            actNv.Value = new ActState { id = (byte)a.anim, variant = a.variant, seq = actSeq, start = Now, duration = a.duration / Mathf.Max(0.05f, a.speed) };
        }

        void AdvanceAction(float dt)
        {
            var a = cur;
            actT += dt * a.speed;
            while (evIdx < a.events.Count && a.events[evIdx].Key <= actT)
            {
                var ev = a.events[evIdx++];
                ev.Value?.Invoke();
                if (cur != a) return; // event changed action
            }
            a.onUpdate?.Invoke(actT, dt * a.speed);
            if (cur != a) return;
            if (actT >= a.duration)
            {
                cur = null;
                a.onEnd?.Invoke();
                a.onStop?.Invoke();
                if (cur == null) SetIdleAct();
            }
        }

        public void StopAct(bool setIdle = true)
        {
            var a = cur;
            cur = null;
            a?.onStop?.Invoke();
            if (setIdle && cur == null) SetIdleAct();
        }

        void SetIdleAct()
        {
            actSeq++;
            actNv.Value = new ActState { id = 0, seq = actSeq, start = Now, duration = 0 };
        }

        public void SetAnim(ActId id, float duration, byte variant = 0)
        {
            actSeq++;
            actNv.Value = new ActState { id = (byte)id, variant = variant, seq = actSeq, start = Now, duration = duration };
        }

        void ThrowCarried(bool drop)
        {
            byte kind = carryNv.Value;
            carryNv.Value = 0;
            if (drop)
            {
                Fx(FxId.CrateBreak, transform.position + Forward + Vector3.up, Vector3.up, kind);
                return;
            }
            var a = new Act(ActId.Throw, 0.5f) { moveMul = 0.3f };
            a.At(0.2f, () =>
            {
                Vector3 from = transform.position + Vector3.up * (Def.height + 0.3f) + Forward * 0.4f;
                Vector3 dir = AimDirFrom(from);
                dir = (dir + Vector3.up * 0.12f).normalized;
                var dmg = DamageInfo.Make(kind == 2 ? 60 : 110, HitKind.Throw, 10, 0.5f, true, 5f, FxId.CrateBreak);
                Projectiles.Fire(this, kind == 2 ? ProjType.Barrel : ProjType.Crate, from, dir * 24f, 14f, 0.55f, 40f, dmg,
                    kind == 2 ? (Action<Vector3, Brawler>)((p, hit) => Explode(p, 3.8f, 150f)) : null);
                Fx(FxId.Throw, from, dir);
            });
            StartAct(a);
        }

        public void Explode(Vector3 p, float radius, float dmg, float knock = 12f, float launch = 7f)
        {
            Fx(FxId.Explosion, p, Vector3.up, radius);
            HitProps((q, r) => Combat.Flat(q - p).magnitude - r <= radius && Mathf.Abs(q.y - p.y) < 3f, dmg, true);
            foreach (var t in new List<Brawler>(Combat.Radius(this, p, radius)))
            {
                var d = DamageInfo.Make(dmg, HitKind.Explosion, knock, 0.6f, true, launch, FxId.HitBig);
                d.dirOverride = Combat.FlatDir(p, t.transform.position, t.transform.forward);
                t.ReceiveHit(this, d, t.Chest);
            }
        }

        // ============================================================ COMBAT HELPERS (server)
        /// <summary>Melee cone hit. Returns number of targets hit.</summary>
        public int Melee(float range, float halfAngle, DamageInfo dmg, Vector3? originOverride = null)
        {
            Vector3 origin = originOverride ?? transform.position;
            Vector3 fwd = Forward;
            var list = new List<Brawler>(Combat.Cone(this, origin, fwd, range, halfAngle));
            HitProps((p, r) => { Vector3 d = Combat.Flat(p - origin); return d.magnitude - r <= range && (d.magnitude < r + 0.35f || Vector3.Angle(fwd, d) <= halfAngle + 10f) && Mathf.Abs(p.y - origin.y) < 2f; }, dmg.amount);
            int n = 0;
            var myAct = cur;
            foreach (var t in list)
            {
                if (hitThisAct.Contains(t) || Walled(t)) continue;
                hitThisAct.Add(t);
                // both swinging into each other at the same moment: the weapons clash, nobody gets hurt
                if (myAct != null && myAct.isLight && TryClash(t)) return -1;
                var d = dmg;
                if (d.dirOverride == Vector3.zero) d.dirOverride = Combat.FlatDir(transform.position, t.transform.position, Forward);
                if (t.ReceiveHit(this, d, Vector3.Lerp(Chest, t.Chest, 0.6f))) n++;
            }
            return n;
        }

        bool TryClash(Brawler t)
        {
            var o = t.cur;
            if (IsMob || t.IsMob) return false; // a crowd would clash with every swing
            if (o == null || !o.isLight || o.hitAt <= 0 || t.Invulnerable) return false;
            // their hit is about to come out (within 0.12 s) and they face us
            if (t.actT < o.hitAt - 0.12f || t.actT >= o.hitAt) return false;
            Vector3 toMe = Combat.FlatDir(t.transform.position, transform.position, -t.Forward);
            if (Vector3.Dot(t.Forward, toMe) < 0.5f) return false;
            float now = Now;
            Vector3 mid = Vector3.Lerp(Chest, t.Chest, 0.5f);
            foreach (var x in new[] { this, t })
            {
                Vector3 away = Combat.FlatDir(mid, x.transform.position, -x.Forward);
                if (x.cur != null) x.StopAct(false);
                x.SetAnim(ActId.Hit, 0.3f, 0);
                x.stunUntil = Mathf.Max(x.stunUntil, now + 0.22f);
                x.knock = away * 8f;
                x.planarVel = Vector3.zero;
                x.hitStopUntil = now + 0.1f;
                x.combo = 0; x.comboResetAt = 0; x.lightBufferUntil = 0;
                x.lightReadyAt = now + 0.3f;
            }
            Fx(FxId.Block, mid, Forward, 0);
            Fx(FxId.GuardBreak, mid, Forward, 0);
            MatchManager.I?.HitText(t, 0, mid + Vector3.up * 0.4f, 8, this);
            return true;
        }

        public int AreaHit(Vector3 center, float radius, DamageInfo dmg, bool once = true)
        {
            var list = new List<Brawler>(Combat.Radius(this, center, radius));
            HitProps((p, r) => Combat.Flat(p - center).magnitude - r <= radius && Mathf.Abs(p.y - center.y) < 2.5f, dmg.amount);
            int n = 0;
            foreach (var t in list)
            {
                if (once && hitThisAct.Contains(t)) continue;
                if (once) hitThisAct.Add(t);
                var d = dmg;
                if (d.dirOverride == Vector3.zero) d.dirOverride = Combat.FlatDir(center, t.transform.position, Forward);
                if (t.ReceiveHit(this, d, t.Chest)) n++;
            }
            return n;
        }

        public void HealArea(Vector3 center, float radius, float amount, bool includeSelf = true)
        {
            foreach (var t in new List<Brawler>(Combat.Radius(this, center, radius, true)))
                t.Heal(this, amount, true);
            if (includeSelf) Heal(this, amount, true);
        }

        public void Fx(FxId id, Vector3 pos, Vector3 dir, float param = 0)
        {
            if (MatchManager.I != null) MatchManager.I.Fx(id, pos, dir, param, NetworkObjectId);
        }

        // ============================================================ DAMAGE (server)
        /// <summary>Apply a hit from src. Returns true if it landed (not dodged).</summary>
        public bool ReceiveHit(Brawler src, DamageInfo d, Vector3 point)
        {
            if (!IsServer || IsDead || !IsSpawned) return false;
            float now = Now;
            if (d.heal) { Heal(src, d.amount, true); return true; }
            // only ground-pound attacks reach someone lying on the floor, and they add no CC
            if (airDown && now - airDownSince > 3f) LandFromThrow();
            // thrown and still in the air: open for more (a juggle), until they hit the floor
            bool juggle = airDown;
            bool downedHit = d.hitsDowned && now < knockUntil && !airDown && now >= invulnUntilSpawn;
            if (Invulnerable && !downedHit)
            {
                // rolled through a real attack: perfect dodge, a riposte is ready and some stamina comes back
                if (now < rollIframesUntil && src != null && Combat.IsEnemy(src, this) && !dodgedThisRoll && d.kind != HitKind.Zone && d.kind != HitKind.Passive)
                {
                    dodgedThisRoll = true;
                    riposteUntil = now + 0.75f;
                    staminaNv.Value = Mathf.Min(GameConst.MaxStamina, staminaNv.Value + 15f);
                    MatchManager.I?.HitText(this, 0, Chest, 6, src);
                }
                else if (!dodgedThisRoll) MatchManager.I?.HitText(this, 0, point, 3, src);
                return false;
            }
            bool wasCharging = cur != null && cur.isHeavyCharge;

            Vector3 dir = d.dirOverride.sqrMagnitude > 0.01f ? d.dirOverride.normalized : Combat.FlatDir(src ? src.transform.position : point, transform.position, -Forward);
            float amount = d.amount;
            bool crit = false;
            if (src != null && src.kit != null) amount = src.kit.ModifyOutgoing(this, d, amount, ref crit);
            if (kit != null) amount = kit.ModifyIncoming(src, d, amount);
            amount = StatusDamage(src, d, amount, ref crit);
            amount *= 1f - Def.armor;
            if (downedHit) amount *= d.downedMul;

            hpNv.Value = Mathf.Max(0, hpNv.Value - amount);
            lastDamagedAt = now;
            regenGauge = 0f;
            BreakInvisible();
            if (src != null && src != this)
            {
                recentAttackers[src] = now;
                src.GainItem(amount, false);
                MatchManager.I?.AddDamageStat(src, amount);
            }
            if (d.counter) crit = true;
            MatchManager.I?.HitText(this, amount, point, crit ? 2 : 0, src, d.fx, d.kind);
            if (d.counter) MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.3f, 7, src);

            if (src != null && d.hitStop > 0)
            {
                src.hitStopUntil = now + d.hitStop;
                if (!IsBoss) hitStopUntil = now + d.hitStop; // a whole band hitting him would freeze him for good
            }

            if (hpNv.Value <= 0f)
            {
                // the last hit carries the body
                thrower = src; bowled.Clear();
                deadVel = dir * Mathf.Clamp(d.knock * (IsBoss ? 0.2f : 0.9f), 1.5f, 13f);
                deadVy = IsBoss ? 0f : Mathf.Max(d.launch * 0.9f, grounded ? 2.5f : vy);
                Kill(src);
                return true;
            }

            if (!downedHit)
            {
                if (carryNv.Value != 0 && !SuperArmor)
                {
                    Fx(FxId.CrateBreak, Head, Vector3.up, carryNv.Value);
                    carryNv.Value = 0;
                }
                if (d.slowTime > 0) ApplySlow(d.slowMul, d.slowTime);
                if (!SuperArmor && !IsBoss)
                {
                    // like the original: every chain hit stuns a little, the last one throws
                    if (juggle) Juggle(dir * d.knock, d.launch);
                    else if (d.knockdown) { thrower = src; wallHit = false; bowled.Clear(); Knockdown(dir * d.knock, d.launch); }
                    else if (d.stun > 0)
                    {
                        // an opener locks them for its follow-up, but one combo gets only a few of those:
                        // past that the hit just staggers and they can roll out
                        bool lockIt = d.lockStun;
                        if (lockIt && !IsMob)
                        {
                            if (now > stunUntil + 0.25f && now > lockUntil) comboLocks = 0;
                            if (++comboLocks > MaxComboLocks)
                            {
                                lockIt = false;
                                MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.3f, 10, src);
                            }
                        }
                        Stagger(d.stun, dir * d.knock, d.launch, lockIt);
                        if (lockIt && now < stunUntil) lockUntil = stunUntil;
                    }
                    else if (d.knock > 0) knock = dir * d.knock * 0.6f;
                }
                // knocked out of a special charge
                if (wasCharging && (cur == null || !cur.isHeavyCharge)) MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.3f, 9, src);
            }
            src?.kit?.OnHitLanded(this, d, amount);
            return true;
        }

        public void Heal(Brawler src, float amount, bool fx)
        {
            if (!IsServer || IsDead || amount <= 0) return;
            float before = hpNv.Value;
            hpNv.Value = Mathf.Min(MaxHp, hpNv.Value + amount);
            float healed = hpNv.Value - before;
            if (fx && healed > 0.5f)
            {
                MatchManager.I?.HitText(this, healed, Head, 4, src);
                if (src != null && src != this) MatchManager.I?.AddHealStat(src, healed);
            }
        }

        /// <summary>Hard CC goes through diminishing returns: 100% -> 55% -> 30%, then 2 s of immunity.</summary>
        float HardCc(float t)
        {
            float now = Now;
            if (now < ccImmuneUntil) return 0f;
            if (now > ccWindowEnd) ccChain = 0;
            float k = ccChain == 0 ? 1f : ccChain == 1 ? 0.55f : 0.3f;
            ccChain++;
            t *= k;
            ccWindowEnd = now + t + 4f;
            if (ccChain >= 3) { ccImmuneUntil = now + t + 2f; ccChain = 0; }
            return t;
        }

        /// <summary>lockOpener: the first hit of an LMB pair always holds them for the follow-up (no diminishing returns);
        /// the escape window comes after the pair.</summary>
        public void Stagger(float time, Vector3 kb, float launch, bool lockOpener = false)
        {
            float now = Now;
            if (lockOpener) { }
            else if (time > 0.45f) time = HardCc(time);
            else if (now < ccImmuneUntil) time = 0f;
            else
            {
                // light hit-stun builds up; long strings of it make the target briefly CC-immune
                staggerAcc += time;
                if (staggerAcc > 1.5f) { staggerAcc = 0; ccImmuneUntil = now + time + 1.2f; }
            }
            knock = kb;
            if (time <= 0.01f) { knock = kb * 0.5f; return; }
            if (cur != null) StopAct(false);
            stunUntil = Mathf.Max(stunUntil, now + time);
            planarVel = Vector3.zero;
            if (launch > 0) SetVerticalVelocity(launch);
            SetAnim(ActId.Hit, time, (byte)UnityEngine.Random.Range(0, 2));
        }

        public void Stun(float time)
        {
            time = HardCc(time);
            if (time <= 0.01f) { MatchManager.I?.HitText(this, 0, Head, 5, null); return; }
            if (cur != null) StopAct(false);
            stunUntil = Mathf.Max(stunUntil, Now + time);
            planarVel = Vector3.zero;
            SetAnim(ActId.Stun, time);
        }

        /// <summary>The boss's stance gives way: whatever he was doing stops and he stands there dazed.</summary>
        public void BreakStance(float time)
        {
            if (cur != null) StopAct(false);
            float now = Now;
            stunUntil = now + time;
            planarVel = Vector3.zero;
            var cd = cdNv.Value;
            cd.ultReady = Mathf.Max(cd.ultReady, now + time + 6f);
            cdNv.Value = cd;
            SetAnim(ActId.Stun, time);
            Fx(FxId.GuardBreak, Chest, Forward);
            MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.3f, 11, null);
        }

        public void Knockdown(Vector3 kb, float launch)
        {
            if (HardCc(1.0f) <= 0.5f)
            {
                // diminished: just a shove
                knock = kb * 0.6f;
                if (launch > 0) SetVerticalVelocity(Mathf.Min(launch, 4f));
                return;
            }
            if (cur != null) StopAct(false);
            float now = Now;
            knockUntil = now + 0.95f;
            getupUntil = knockUntil + 0.5f;
            lockUntil = 0;
            // no shield yet: while flying they can still be hit (juggled); it comes when they land
            airDown = true; airDownSince = now; juggleHits = 0;
            jumpsLeft = 0;
            stunUntil = 0;
            knock = kb;
            planarVel = Vector3.zero;
            SetVerticalVelocity(Mathf.Max(launch, 3f));
            SetAnim(ActId.Knockdown, 1.45f);
        }

        /// <summary>Hit again while flying from a throw: popped back up (less each time); after a few they drop out.</summary>
        void Juggle(Vector3 kb, float launch)
        {
            float now = Now;
            juggleHits++;
            float up = Mathf.Max(3f, 6.5f - 1.5f * (juggleHits - 1));
            if (launch > up) up = Mathf.Min(launch, up + 1.5f);
            SetVerticalVelocity(Mathf.Max(vy, up));
            knock = kb * 0.35f;
            planarVel = Vector3.zero;
            knockUntil = Mathf.Max(knockUntil, now + 0.95f);
            getupUntil = knockUntil + 0.5f;
            SetAnim(ActId.Knockdown, 1.45f);
            if (juggleHits >= MaxJuggleHits)
            {
                // juggle limit: nothing more lands until they are up again
                invulnUntil = Mathf.Max(invulnUntil, getupUntil + 0.25f);
                MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.3f, 10, null);
            }
        }

        /// <summary>Server, every step of a throw: hitting a wall hurts and bounces them back towards the thrower,
        /// hitting others knocks those over too.</summary>
        void FlyingBody()
        {
            Vector3 k = new Vector3(knock.x, 0, knock.z);
            float sp = k.magnitude;
            if (sp < 4.5f || IsDead) return;
            Vector3 dir = k / sp;
            if (!wallHit && Physics.SphereCast(Chest - dir * 0.2f, 0.25f, dir, out var h, Radius + 0.45f, Layers.EnvMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.5f)
            {
                wallHit = true;
                Vector3 back = Vector3.Reflect(dir, h.normal); back.y = 0;
                Fx(FxId.WallSplat, h.point, h.normal, sp);
                MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.4f, 12, thrower);
                // counts as one more hit of the juggle: they pop up again, right in front of the attacker
                if (thrower != null) ReceiveHit(thrower, DamageInfo.Make(WallDamage, HitKind.Explosion, 0, 0, false, 5.5f, FxId.HitSpark).Stop(0f).Dir(back), Chest);
                knock = back * sp * 0.4f;
                return;
            }
            Bowl(dir, sp);
        }

        void Bowl(Vector3 dir, float speed)
        {
            if (thrower == null || !thrower.IsSpawned) return;
            List<Brawler> hit = null;
            foreach (var e in All)
            {
                if (e == this || e == thrower || !e.Targetable || e.airDown || e.Hard || bowled.Contains(e) || !Combat.IsEnemy(thrower, e)) continue;
                Vector3 d = e.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 1.7f) continue;
                d.y = 0;
                if (d.magnitude > Radius + e.Radius + 0.35f || Vector3.Dot(d.normalized, dir) < -0.2f) continue;
                (hit ??= new List<Brawler>()).Add(e);
            }
            if (hit == null) return;
            foreach (var e in hit)
            {
                bowled.Add(e);
                // each body in the chain carries less, so one throw topples a handful, not the whole yard
                float k = speed * 0.62f;
                e.ReceiveHit(thrower, DamageInfo.Make(BowlDamage, HitKind.Explosion, k, 0.35f, e.IsMob, 4.5f, FxId.HitBig).Stop(0f).Dir(dir), e.Chest);
            }
        }

        void LandFromThrow()
        {
            if (!airDown) return;
            airDown = false;
            comboLocks = 0;
            float now = Now;
            knockUntil = Mathf.Max(knockUntil, now + 0.45f);
            getupUntil = knockUntil + 0.5f;
            invulnUntil = Mathf.Max(invulnUntil, getupUntil + 0.25f);
        }

        public void ApplySlow(float mul, float time)
        {
            slowMul = Mathf.Min(Now < slowUntil ? slowMul : 1f, mul);
            slowUntil = Mathf.Max(slowUntil, Now + time);
        }

        public void ApplyHaste(float mul, float time)
        {
            hasteMul = mul;
            hasteUntil = Mathf.Max(hasteUntil, Now + time);
        }

        public void SetInvisible(float time) { invisUntil = Mathf.Max(invisUntil, Now + time); }
        public void BreakInvisible() { invisUntil = 0; }
        public void GiveInvuln(float time) { invulnUntil = Mathf.Max(invulnUntil, Now + time); }

        public void Grab(Brawler by, float time, Vector3 offset)
        {
            if (cur != null) StopAct(false);
            grabber = by;
            grabbedUntil = Now + time;
            grabOffset = offset;
            SetAnim(ActId.Grabbed, time);
        }

        public void ReleaseGrab()
        {
            grabber = null;
            grabbedUntil = 0;
        }

        // ============================================================ DEATH / RESPAWN
        public void Kill(Brawler killer)
        {
            if (IsDead) return;
            if (cur != null) StopAct(false);
            ReleaseGrab();
            hpNv.Value = 0;
            carryNv.Value = 0;
            flagsNv.Value = (ushort)BFlags.Dead;
            killerNv.Value = killer != null ? killer.NetworkObjectId : ulong.MaxValue;
            SetAnim(ActId.Death, 2f);
            Fx(IsMob ? FxId.MobDeath : FxId.Death, Chest, Vector3.up, IsBoss ? 1f : 0f);
            cc.enabled = false;
            MatchManager.I?.OnKilled(this, killer);
        }

        Vector3 deadVel;
        float deadVy;

        /// <summary>A body keeps flying from the last hit and comes to rest on the floor (never hanging in the air).</summary>
        void FallDead(float dt)
        {
            if (deadVel.sqrMagnitude < 0.01f && deadVy == 0f) return;
            Vector3 p = transform.position;
            Vector3 step = deadVel * dt;
            if (step.sqrMagnitude > 1e-6f)
            {
                if (Physics.SphereCast(p + Vector3.up * 0.7f, 0.3f, step.normalized, out _, step.magnitude + 0.1f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) deadVel = Vector3.zero;
                else p += step;
            }
            deadVel = Vector3.MoveTowards(deadVel, Vector3.zero, 14f * dt);
            deadVy = Mathf.Max(deadVy + GameConst.Gravity * dt, -30f);
            float dy = deadVy * dt;
            if (deadVy <= 0f && Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 0.6f - dy, Layers.EnvMask, QueryTriggerInteraction.Ignore))
            {
                p.y = hit.point.y;
                deadVy = deadVel.sqrMagnitude > 0.01f ? -0.01f : 0f;
            }
            else p.y += dy;
            if (p.y < -12f) { p.y = -12f; deadVel = Vector3.zero; deadVy = 0f; }
            transform.position = p;
            float sp = deadVel.magnitude;
            if (sp > 4f) Bowl(deadVel / sp, sp);
        }

        /// <summary>Server: become another hero in the middle of a match (health carries over as a share).</summary>
        public void SwapHero(byte hero, ushort looks)
        {
            if (!IsServer || hero >= GameConst.HeroCount) return;
            float share = MaxHp > 0 ? hpNv.Value / MaxHp : 1f;
            if (cur != null) StopAct(true);
            heroNv.Value = hero;
            looksNv.Value = looks;
            kit = HeroKit.Create(Hero, this);
            hpNv.Value = IsDead ? 0f : Mathf.Max(1f, share * MaxHp);
            cdNv.Value = new Cooldowns { skillTotal = Def.skill.cooldown, ultTotal = Def.ult.cooldown };
            combo = 0; comboResetAt = lightBufferUntil = lightReadyAt = 0;
            if (!IsDead) Fx(FxId.Respawn, transform.position, Vector3.up);
        }

        public void Respawn(Vector3 pos, Quaternion rot, float hpShare = 1f)
        {
            reviveNv.Value = 0f;
            deadVel = Vector3.zero; deadVy = 0f;
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            if (ntf != null) ntf.Teleport(pos, rot, transform.localScale);
            cc.enabled = true;
            hpNv.Value = MaxHp * hpShare;
            staminaNv.Value = GameConst.MaxStamina;
            flagsNv.Value = 0;
            knock = planarVel = Vector3.zero;
            vy = 0;
            cur = null;
            stunUntil = knockUntil = getupUntil = slowUntil = hasteUntil = invisUntil = 0;
            ccChain = 0; ccWindowEnd = ccImmuneUntil = staggerAcc = 0;
            airDown = false; juggleHits = comboLocks = 0; quickOpenerUntil = 0;
            lightReadyAt = comboResetAt = lightBufferUntil = 0;
            sprinting = wasSprinting = airAttackUsed = dodgedThisRoll = false;
            lockUntil = rollIframesUntil = riposteUntil = 0;
            jumpsLeft = 2;
            momentum = Vector3.zero;
            airDashUsed = false;
            invulnUntil = Now + GameConst.SpawnShield;
            invulnUntilSpawn = invulnUntil;
            recentAttackers.Clear();
            ClearStatus();
            kit?.OnRespawn();
            SetAnim(ActId.Spawn, 0.6f);
            Fx(FxId.Respawn, pos, Vector3.up);
        }

        public void TeleportTo(Vector3 pos, Quaternion rot)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            if (ntf != null) ntf.Teleport(pos, rot, transform.localScale);
            cc.enabled = !IsDead;
        }

        public void SetFrozen(bool f)
        {
            ushort v = flagsNv.Value;
            if (f) v |= (ushort)BFlags.Frozen; else v &= unchecked((ushort)~(ushort)BFlags.Frozen);
            flagsNv.Value = v;
        }

        void SyncFlags()
        {
            float now = Now;
            ushort f = (ushort)(flagsNv.Value & (ushort)(BFlags.Dead | BFlags.Frozen));
            if (now < stunUntil) f |= (ushort)BFlags.Stunned;
            if (now < knockUntil || now < getupUntil) f |= (ushort)BFlags.Knocked;
            if (now < invisUntil) f |= (ushort)BFlags.Invisible;
            if (now < slowUntil) f |= (ushort)BFlags.Slowed;
            if (now < hasteUntil) f |= (ushort)BFlags.Hasted;
            if (SuperArmor) f |= (ushort)BFlags.SuperArmor;
            if (grounded) f |= (ushort)BFlags.Grounded;
            if (cur != null && cur.isHeavyCharge) f |= (ushort)BFlags.Charging;
            if (grabber != null) f |= (ushort)BFlags.Grabbed;
            if (Invulnerable) f |= (ushort)BFlags.Invuln;
            if (kit != null && kit.HealingAura) f |= (ushort)BFlags.Healing;
            if (now < ccImmuneUntil) f |= (ushort)BFlags.CcImmune;
            if (kit != null && kit.UltActive) f |= (ushort)BFlags.UltActive;
            if (f != flagsNv.Value) flagsNv.Value = f;
        }

        // ============================================================ helpers for kits
        public void SetAimInput(BrawlInput i) { input = i; }
        public float ActProgress => cur != null ? actT / cur.duration : 0f;
        public bool Grounded => grounded;
    }
}
