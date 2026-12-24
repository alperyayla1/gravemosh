using UnityEngine;
using UnityEngine.AI;

namespace Ruckus
{
    /// <summary>Server-side bot that produces the same BrawlInput a human would.</summary>
    public class BotBrain
    {
        readonly Brawler b;
        readonly NavMeshPath path = new NavMeshPath();
        Brawler target;
        Vector3 goal;
        int corner;
        float think, pathTimer, nextAttack, nextAbility, strafeSwitch, jumpCd, stuckT, rollCd, chargeUntil, retreatUntil, holdLightUntil;
        float strafeDir = 1f;
        Vector3 lastPos;
        byte cLight, cSkill, cJump, cDash, cUlt, cInt, cItem;
        bool wantBooth;
        float itemCd;
        float interactCd;
        readonly System.Random rnd;
        float aimErr, rollProb, attackDelay, abilityDelay, reaction;
        Vector3 errOffset;
        float errUntil;

        public BotBrain(Brawler b)
        {
            this.b = b;
            rnd = new System.Random((int)(b.NetworkObjectId * 7919 + 17));
            lastPos = b.transform.position;
            goal = b.transform.position;
        }

        float R01 => (float)rnd.NextDouble();
        static float Now => MatchManager.Now;

        void ApplyDifficulty()
        {
            var d = MatchManager.I != null ? MatchManager.I.BotDiff : BotDifficulty.Normal;
            switch (d)
            {
                case BotDifficulty.Easy: aimErr = 1.6f; rollProb = 0.06f; attackDelay = 0.55f; abilityDelay = 3.5f; reaction = 0.55f; break;
                case BotDifficulty.Hard: aimErr = 0.35f; rollProb = 0.5f; attackDelay = 0.1f; abilityDelay = 0.8f; reaction = 0.15f; break;
                default: aimErr = 0.8f; rollProb = 0.22f; attackDelay = 0.28f; abilityDelay = 1.8f; reaction = 0.3f; break;
            }
        }

        public void Tick(float dt)
        {
            var mm = MatchManager.I;
            var inp = b.input;
            if (mm == null || mm.Phase != MatchPhase.Playing || b.IsDead)
            {
                inp.move = Vector2.zero;
                inp.held = 0;
                inp.aim = b.transform.position + b.Forward * 10f + Vector3.up;
                b.input = inp;
                return;
            }
            ApplyDifficulty();
            float now = Now;
            Vector3 pos = b.transform.position;

            think -= dt;
            if (think <= 0)
            {
                think = reaction + R01 * 0.2f;
                ChooseTarget();
                ChooseGoal();
            }
            if (target != null && (target.IsDead || !target.IsSpawned)) target = null;

            pathTimer -= dt;
            if (pathTimer <= 0)
            {
                pathTimer = 0.4f + R01 * 0.2f;
                RecalcPath();
            }
            Vector3 move = Steer(pos);
            byte held = 0;
            Vector3 aim = pos + b.Forward * 10f + Vector3.up * 1.2f;

            float dist = 999f;
            bool los = false;
            if (target != null)
            {
                Vector3 tp = target.transform.position;
                Vector3 flat = tp - pos; flat.y = 0;
                dist = flat.magnitude;
                los = !Physics.Linecast(b.Chest, target.Chest, Layers.EnvMask, QueryTriggerInteraction.Ignore);
                if (now > errUntil)
                {
                    errUntil = now + 0.6f;
                    errOffset = Random.insideUnitSphere * aimErr * Mathf.Clamp(dist / 10f, 0.3f, 1.5f);
                }
                float lead = b.Def.ranged ? dist / 40f : 0f;
                aim = target.Chest + target.PlanarVelocity * lead + errOffset;
                bool ranged = b.Def.ranged;
                float pref = b.kit.BotRange;
                Vector3 toT = flat.sqrMagnitude > 0.01f ? flat.normalized : b.Forward;
                Vector3 side = Vector3.Cross(Vector3.up, toT) * strafeDir;
                if (now > strafeSwitch) { strafeSwitch = now + 0.8f + R01 * 1.6f; strafeDir = R01 < 0.5f ? -1f : 1f; }

                bool charging = now < chargeUntil;
                bool wantRoll = false, sprint = false;
                if (!ranged || dist < 3.4f)
                {
                    // losing the trade: step out of the brawl for a moment, rolling if there's stamina
                    if (now > retreatUntil + 3f && dist < 4f && b.Hp < b.MaxHp * 0.35f && target.Hp > b.Hp * 1.3f && R01 < dt * 2f)
                    {
                        retreatUntil = now + 0.8f + R01 * 0.7f;
                        wantRoll = R01 < rollProb * 2f;
                    }
                    if (now < retreatUntil) { move = (-toT + side * 0.5f).normalized; goto doneMelee; }
                    if (dist < 6f && los) move = toT;
                    // far away: sprint in, and a click on arrival becomes a dash attack
                    if (!ranged && dist > 7f && dist < 18f && los) sprint = true;
                    if (!ranged && b.Sprinting && dist < 3.6f && now > nextAttack) { cLight++; nextAttack = now + 0.5f + attackDelay; }
                    else if (dist <= (ranged ? 2.8f : pref + 0.5f) && los)
                    {
                        move = (toT * 0.15f + side * 0.35f);
                        if (dist < pref * 0.6f && !ranged) move = -toT * 0.4f + side * 0.3f;
                        if (now > nextAttack && !charging)
                        {
                            float r = R01;
                            // press and keep holding, like a player: the whole string comes out without breaks
                            if (r < 0.88f) { cLight++; holdLightUntil = now + 0.9f + R01 * 1.6f; nextAttack = holdLightUntil + attackDelay * R01; }
                            else nextAttack = now + 0.4f + attackDelay;
                        }
                    }
                    // the slugger would rather not be up close
                    if (ranged && dist < 3f && R01 < rollProb * dt * 3f) { move = (-toT + side * 0.4f).normalized; wantRoll = true; }
                    doneMelee:;
                }
                else
                {
                    if (dist > pref + 4f || !los) { /* path */ }
                    else if (dist < pref - 4f) move = (-toT + side * 0.6f).normalized;
                    else move = side * 0.9f + toT * (dist > pref ? 0.3f : -0.1f);
                }
                // stunned in a beating, a slow finisher winding up, or a charged special coming: roll out
                var tAct = target.actNv.Value;
                bool windUp = tAct.Id == ActId.Light3 && MatchManager.Now - tAct.start < 0.35f && dist < 3.6f;
                bool threatened = (b.Has(BFlags.Stunned) && dist < 4f) || windUp || (target.Has(BFlags.Charging) && dist < 5.5f);
                if (threatened && !charging && !b.Locked && R01 < rollProb * dt * (windUp ? 14f : 8f)) { move = (-toT + side * 0.7f).normalized; wantRoll = true; }
                if (wantRoll && !b.Locked && now > rollCd && b.staminaNv.Value >= GameConst.EvadeCost) { cDash++; rollCd = now + 0.9f; }
                // dodged something: punish it
                if (b.RiposteReady && dist < 4f) { cLight++; held |= BrawlInput.HeldLight; }
                if (sprint && !charging) held |= BrawlInput.HeldSprint;
                if (now < holdLightUntil && !charging && dist < (ranged ? 3.4f : pref + 1.2f)) held |= BrawlInput.HeldLight;
                // abilities
                if (now > nextAbility && los && !charging)
                {
                    var cd = b.cdNv.Value;
                    if (now >= cd.ultReady && b.kit.BotUlt(target, dist))
                    {
                        cUlt++;
                        chargeUntil = now + b.Def.ult.charge + 0.3f;
                        nextAbility = chargeUntil + abilityDelay;
                    }
                    else if (now >= cd.skillReady && b.kit.BotSkill(target, dist)) { cSkill++; nextAbility = now + abilityDelay * 0.7f; }
                }
                // hold both buttons through the charge
                if (now < chargeUntil) held &= unchecked((byte)~BrawlInput.HeldLight);
                // occasional jump attack for melee
                if (!ranged && dist < 3.2f && now > jumpCd && R01 < 0.006f && !charging) { cJump++; jumpCd = now + 4f; nextAttack = now + 0.25f; }
            }

            // the booster booth is open and nobody is on top of us: break it
            var booth = mm.kioskNv.Value;
            if (wantBooth && booth.open && booth.spot < Arena.Kiosks.Count && b.carryNv.Value == 0 && (target == null || dist > 4f))
            {
                Vector3 kp = Arena.Kiosks[booth.spot], kd = kp - pos;
                kd.y = 0;
                if (kd.magnitude < 2.9f)
                {
                    aim = kp + Vector3.up * 1.2f;
                    move = Vector3.zero;
                    held = BrawlInput.HeldLight;
                    if (now > nextAttack) { cLight++; nextAttack = now + 0.8f; }
                }
            }

            // whatever is in the pocket: use it when somebody is close (the phone, when nobody is)
            int pocket = b.itemNv.Value & 15;
            if (pocket != 0 && now > itemCd && target != null && b.cur == null)
            {
                bool good = pocket == (int)ItemId.Phone ? dist > 7f && b.Hp > b.MaxHp * 0.5f : pocket == (int)ItemId.Box ? dist < 3.8f
                          : pocket == (int)ItemId.Ghost ? dist > 5f && dist < 14f : dist > 2f && dist < 11f && los;
                if (good && R01 < 0.04f) { cItem++; itemCd = now + 4f; }
            }

            // Night Watch: pull a downed ally up once nobody is on top of us
            var fallen = MatchManager.DownedNear(b);
            if (fallen != null && (dist > 3.2f || fallen.reviveNv.Value > 0.25f))
            {
                held = BrawlInput.HeldInteract;
                move = Vector3.zero;
                holdLightUntil = 0f;
                nextAttack = now + 0.3f;
            }

            // arena items: blast the amp when enemies crowd it, kick a brazier toward a close target
            if (fallen == null && b.carryNv.Value == 0 && target != null && now > interactCd)
            {
                uint imask = MatchManager.I.interactMaskNv.Value;
                for (int i = 0; i < Arena.Interactables.Count; i++)
                {
                    if ((imask & (1u << i)) == 0) continue;
                    var it = Arena.Interactables[i];
                    if (Vector3.Distance(it.pos, pos) > MatchManager.InteractRange - 0.3f) continue;
                    float td = Vector3.Distance(it.pos, target.transform.position);
                    bool good = it.kind == 0 ? td < 5.5f : (td < 6f && dist < 5f);
                    if (good && R01 < 0.25f) { cInt++; interactCd = now + 2f; break; }
                }
            }

            // carried object: throw at target
            if (b.carryNv.Value != 0)
            {
                if (target != null && dist < 16f && los && R01 < 0.08f) cLight++;
                held &= unchecked((byte)~BrawlInput.HeldLight);
            }
            else if (target == null || dist > 12f)
            {
                // grab throwables nearby
                var mm2 = MatchManager.I;
                uint tmask = mm2.throwMaskNv.Value;
                for (int i = 0; i < Arena.Throwables.Count; i++)
                {
                    if ((tmask & (1u << i)) == 0) continue;
                    if (Vector3.Distance(Arena.Throwables[i].pos, pos) < 2.2f && R01 < 0.1f) { cInt++; break; }
                }
            }

            // stuck detection
            if (move.sqrMagnitude > 0.2f && (pos - lastPos).magnitude < 0.6f * dt) stuckT += dt; else stuckT = 0;
            lastPos = pos;
            if (stuckT > 0.6f && now > jumpCd) { cJump++; jumpCd = now + 1.2f; stuckT = 0; pathTimer = 0; strafeDir = -strafeDir; }

            if (move.sqrMagnitude > 1f) move.Normalize();
            inp.move = new Vector2(move.x, move.z);
            inp.aim = aim;
            Vector3 af = aim - pos; af.y = 0;
            inp.yaw = af.sqrMagnitude > 0.01f ? Mathf.Atan2(af.x, af.z) * Mathf.Rad2Deg : b.transform.eulerAngles.y;
            inp.held = held;
            inp.light = cLight; inp.skill = cSkill; inp.jump = cJump; inp.dash = cDash; inp.ult = cUlt; inp.interact = cInt; inp.item = cItem;
            b.input = inp;
        }

        void ChooseTarget()
        {
            Vector3 pos = b.transform.position;
            Brawler best = null;
            float bestScore = 1e9f;
            var mm = MatchManager.I;
            foreach (var e in Brawler.All)
            {
                if (!Combat.IsEnemy(b, e) || e.IsDead) continue;
                float d = Vector3.Distance(e.transform.position, pos);
                if (e.Has(BFlags.Invisible) && d > 3f) continue;
                float score = d + (e.Hp / e.MaxHp) * 8f;
                if (e == target) score -= 4f;
                if (mm != null && mm.Mode == GameMode.KingOfTheHill)
                {
                    float dz = Vector3.Distance(e.transform.position, Arena.KothCenter);
                    if (dz < GameConst.KothRadius + 2f) score -= 6f;
                }
                if (score < bestScore) { bestScore = score; best = e; }
            }
            target = best;
        }

        void ChooseGoal()
        {
            Vector3 pos = b.transform.position;
            var mm = MatchManager.I;
            wantBooth = false;
            // low health -> health pickup
            if (b.Hp < b.MaxHp * 0.35f)
            {
                uint mask = mm.pickupMaskNv.Value;
                float bd = 30f; int bi = -1;
                for (int i = 0; i < Arena.Pickups.Count; i++)
                {
                    if (Arena.Pickups[i].rage || (mask & (1u << i)) == 0) continue;
                    float d = Vector3.Distance(Arena.Pickups[i].pos, pos);
                    if (d < bd) { bd = d; bi = i; }
                }
                if (bi >= 0 && (target == null || Vector3.Distance(target.transform.position, pos) > 3f || R01 < 0.5f))
                {
                    goal = Arena.Pickups[bi].pos;
                    return;
                }
            }
            if (mm.Mode == GameMode.KingOfTheHill)
            {
                bool targetNear = target != null && Vector3.Distance(target.transform.position, pos) < 9f;
                if (!targetNear || mm.kothOwnerNv.Value != b.Team)
                {
                    Vector2 r = Random.insideUnitCircle * (GameConst.KothRadius - 1.5f);
                    goal = Arena.KothCenter + new Vector3(r.x, 0, r.y);
                    if (!targetNear) return;
                }
            }
            if (mm.Mode == GameMode.NightWatch && b.Hp > b.MaxHp * 0.2f)
            {
                Brawler down = null;
                float bd = 40f;
                foreach (var a in Brawler.All)
                {
                    if (a == b || a.IsMob || !a.IsDead || a.Team != b.Team) continue;
                    float d = Vector3.Distance(a.transform.position, pos);
                    if (d < bd) { bd = d; down = a; }
                }
                if (down != null && (target == null || Vector3.Distance(target.transform.position, pos) > 3.5f)) { goal = down.transform.position; return; }
            }
            var booth = mm.kioskNv.Value;
            if (booth.open && booth.spot < Arena.Kiosks.Count)
            {
                Vector3 kp = Arena.Kiosks[booth.spot];
                float bd = Vector3.Distance(kp, pos);
                if (bd < 15f && (target == null || Vector3.Distance(target.transform.position, pos) > Mathf.Max(5f, bd * 0.8f)))
                {
                    wantBooth = true;
                    Vector3 off = pos - kp; off.y = 0;
                    goal = kp + (off.sqrMagnitude > 0.1f ? off.normalized : Vector3.forward) * 2f;
                    return;
                }
            }
            if (target != null)
            {
                Vector3 tp = target.transform.position;
                if (b.Def.ranged)
                {
                    Vector3 away = pos - tp; away.y = 0;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    goal = tp + away.normalized * b.kit.BotRange;
                }
                else goal = tp;
                return;
            }
            // roam toward the middle / rage pickups
            if ((goal - pos).magnitude < 2.5f || R01 < 0.1f)
            {
                Vector2 r = Random.insideUnitCircle * 14f;
                goal = Arena.KothCenter + new Vector3(r.x, 0, r.y);
            }
        }

        void RecalcPath()
        {
            Vector3 pos = b.transform.position;
            corner = 0;
            path.ClearCorners();
            if (!NavMesh.SamplePosition(goal, out var gh, 4f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(pos, out var ph, 3f, NavMesh.AllAreas)) return;
            NavMesh.CalculatePath(ph.position, gh.position, NavMesh.AllAreas, path);
            corner = path.corners.Length > 1 ? 1 : 0;
        }

        Vector3 Steer(Vector3 pos)
        {
            var c = path.corners;
            if (c != null && c.Length > 1)
            {
                while (corner < c.Length - 1)
                {
                    Vector3 d0 = c[corner] - pos; d0.y = 0;
                    if (d0.magnitude < 0.8f) corner++; else break;
                }
                Vector3 d = c[Mathf.Min(corner, c.Length - 1)] - pos; d.y = 0;
                if (d.magnitude > 0.5f) return d.normalized;
                return Vector3.zero;
            }
            Vector3 g = goal - pos; g.y = 0;
            return g.magnitude > 1f ? g.normalized : Vector3.zero;
        }
    }
}
