using UnityEngine;
using UnityEngine.AI;

namespace Ruckus
{
    /// <summary>Server-side brain of the dead: walk to the nearest living player, keep apart from the rest of the crowd, and take
    /// turns attacking (only a few may swing at the same player at once, the others circle).</summary>
    public class MobBrain
    {
        readonly Brawler b;
        readonly NavMeshPath path = new NavMeshPath();
        Brawler target;
        int corner;
        float think, pathTimer, nextAttack, nextSkill, nextUlt, attackingUntil, restUntil, stuckT, jumpCd;
        readonly float side, pace;
        byte cLight, cSkill, cJump, cUlt;
        bool direct;
        Vector3 lastPos;

        static float Now => MatchManager.Now;

        public MobBrain(Brawler b)
        {
            this.b = b;
            lastPos = b.transform.position;
            side = Random.value < 0.5f ? -1f : 1f;
            pace = Random.Range(0.86f, 1.06f);
            think = Random.Range(0f, 0.3f);
            float now = Now;
            nextAttack = now + 1.2f;
            nextSkill = now + Random.Range(1.5f, 4f);
            nextUlt = now + 11f;
        }

        float Reach => b.Hero == HeroId.Headliner ? 3.6f : b.Hero == HeroId.Feedback ? 1.7f : 1.6f;

        public void Tick(float dt)
        {
            var inp = b.input;
            inp.held = 0;
            var mm = MatchManager.I;
            Vector3 pos = b.transform.position;
            float now = Now;
            think -= dt;
            if (think <= 0f) { think = 0.5f + Random.value * 0.3f; ChooseTarget(); }
            if (target != null && !target.Targetable) { target = null; think = 0f; }

            if (mm == null || mm.Phase != MatchPhase.Playing || target == null || b.Has(BFlags.Frozen))
            {
                inp.move = Vector2.zero;
                b.input = inp;
                return;
            }

            Vector3 flat = target.transform.position - pos;
            float dy = flat.y;
            flat.y = 0;
            float dist = Mathf.Max(0f, flat.magnitude - target.Radius);
            Vector3 toT = flat.sqrMagnitude > 0.01f ? flat.normalized : b.Forward;

            pathTimer -= dt;
            if (pathTimer <= 0f)
            {
                pathTimer = 0.35f + Random.value * 0.3f;
                Vector3 eye = Vector3.up * 0.7f;
                direct = Mathf.Abs(dy) < 0.8f && dist < 14f && !Physics.Linecast(pos + eye, target.transform.position + eye, Layers.EnvMask, QueryTriggerInteraction.Ignore);
                if (!direct) Repath(pos);
            }
            Vector3 move = direct ? toT : Steer(pos, toT);
            bool level = Mathf.Abs(dy) < 1.6f;
            bool busy = b.cur != null || b.Hard;

            // attacks
            if (!busy && level)
            {
                float close = Reach;
                if (b.IsBoss) BossAttack(now, dist);
                else if (dist < close)
                {
                    if (now > nextAttack && MayAttack(now))
                    {
                        if (b.Hero == HeroId.Feedback && now > nextSkill) { cSkill++; nextSkill = now + 5f; }
                        else cLight++;
                        attackingUntil = now + 0.9f;
                        nextAttack = now + Random.Range(1.0f, 1.8f);
                        // one strike, then he just stands there: that is your opening
                        if (b.Hero != HeroId.Feedback) restUntil = nextAttack = now + 1.05f + Random.Range(0.9f, 1.6f) * (mm.rageNv.Value ? 0.35f : 1f);
                    }
                }
                else if (b.Hero == HeroId.Diver && dist > 2.8f && dist < 6.2f && direct && now > nextSkill && MayAttack(now))
                {
                    cSkill++;
                    attackingUntil = now + 1.1f;
                    nextSkill = now + Random.Range(4.5f, 8f);
                    nextAttack = now + 2.2f;
                    restUntil = now + (mm.rageNv.Value ? 1.4f : 2.0f);
                }
            }

            // waiting for a turn: shuffle around the target instead of standing in it
            if (level && dist < Reach * 0.85f)
                move = b.IsBoss ? Vector3.zero : Vector3.Cross(Vector3.up, toT) * (side * 0.45f) - toT * (dist < 0.5f ? 0.5f : 0.1f);

            if (now < restUntil) move = Vector3.zero;
            move += Apart(pos) * 1.1f;
            if (move.sqrMagnitude > 1f) move.Normalize();
            move *= pace;

            // stuck on something, or the target stands above: hop
            if (move.sqrMagnitude > 0.2f && (pos - lastPos).magnitude < 0.3f * dt && !busy) stuckT += dt; else stuckT = 0f;
            lastPos = pos;
            if (now > jumpCd && (stuckT > 0.7f || (dy > 0.9f && dist < 1.8f && direct == false)))
            {
                cJump++;
                jumpCd = now + 1.8f;
                stuckT = 0f;
                pathTimer = 0f;
            }

            inp.move = new Vector2(move.x, move.z);
            inp.aim = target.Chest;
            inp.yaw = Mathf.Atan2(toT.x, toT.z) * Mathf.Rad2Deg;
            inp.light = cLight; inp.skill = cSkill; inp.jump = cJump; inp.ult = cUlt;
            b.input = inp;
        }

        void BossAttack(float now, float dist)
        {
            if (now < nextAttack) return;
            if (now > nextUlt && dist < 8f) { cUlt++; nextUlt = now + b.Def.ult.cooldown; nextAttack = now + b.Def.ult.charge + 2.2f; }
            else if (now > nextSkill && dist < 5.5f) { cSkill++; nextSkill = now + b.Def.skill.cooldown + Random.Range(0f, 2.5f); nextAttack = now + 2.4f; }
            else if (dist < Reach) { cLight++; nextAttack = now + Random.Range(2.9f, 3.8f); }
        }

        /// <summary>A few at a time: how many may be swinging at the same player.</summary>
        bool MayAttack(float now)
        {
            var mm = MatchManager.I;
            int max = mm.BotDiff == BotDifficulty.Easy ? 2 : mm.BotDiff == BotDifficulty.Hard ? 5 : 4;
            int n = 0;
            foreach (var o in Brawler.All)
                if (o.mob != null && o != b && !o.IsDead && o.mob.target == target && o.mob.attackingUntil > now && ++n >= max) return false;
            return true;
        }

        void ChooseTarget()
        {
            Vector3 pos = b.transform.position;
            Brawler best = null;
            float bestScore = 1e9f;
            foreach (var e in Brawler.All)
            {
                if (e.IsMob || !e.Targetable) continue;
                float score = Vector3.Distance(e.transform.position, pos);
                if (e.Has(BFlags.Invisible) && score > 3f) continue;
                if (e == target) score -= 2.5f;
                // spread over the band instead of piling on one
                foreach (var o in Brawler.All) if (o != b && o.mob != null && !o.IsDead && o.mob.target == e) score += 0.7f;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            target = best;
        }

        Vector3 Apart(Vector3 pos)
        {
            Vector3 push = Vector3.zero;
            foreach (var o in Brawler.All)
            {
                if (o == b || !o.IsMob || o.IsDead) continue;
                Vector3 d = pos - o.transform.position;
                if (Mathf.Abs(d.y) > 1.5f) continue;
                d.y = 0;
                float r = (b.Radius + o.Radius) * 1.45f, m = d.magnitude;
                if (m >= r) continue;
                push += m > 0.05f ? d / m * (1f - m / r) : new Vector3(side, 0, 0.3f);
            }
            return push;
        }

        void Repath(Vector3 pos)
        {
            corner = 0;
            path.ClearCorners();
            if (!NavMesh.SamplePosition(target.transform.position, out var g, 4f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(pos, out var p, 3f, NavMesh.AllAreas)) return;
            NavMesh.CalculatePath(p.position, g.position, NavMesh.AllAreas, path);
            corner = 1;
        }

        Vector3 Steer(Vector3 pos, Vector3 fallback)
        {
            var c = path.corners;
            if (c == null || c.Length < 2) return fallback;
            while (corner < c.Length - 1)
            {
                Vector3 d0 = c[corner] - pos; d0.y = 0;
                if (d0.magnitude < 0.7f) corner++; else break;
            }
            Vector3 d = c[Mathf.Min(corner, c.Length - 1)] - pos; d.y = 0;
            return d.magnitude > 0.3f ? d.normalized : fallback;
        }
    }
}
