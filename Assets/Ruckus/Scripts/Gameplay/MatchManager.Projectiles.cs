using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    public class ServerProj
    {
        public int id;
        public ProjType type;
        public Brawler owner;
        public int team;
        public Vector3 pos, vel;
        public float gravity, radius, range, travelled;
        public DamageInfo dmg;
        public Action<Vector3, Brawler> onImpact;
        public Action<Brawler> onHit;
        public bool pierce, healAllies, explodeAtEnd, noDirect;
        public float healAmount;
        public Brawler homing;   // guided shots turn toward this target
        public float turnRate;   // degrees per second
        public readonly HashSet<Brawler> hit = new HashSet<Brawler>();
    }

    public class ServerZone
    {
        public int id;
        public ZoneType type;
        public Brawler owner;
        public int team;
        public Vector3 pos;
        public float radius, end, tickEvery, nextTick;
        public Action<ServerZone> onTick;
        public Action<ServerZone, float> onUpdate;
        public Action<ServerZone> onEnd;
    }

    public static class Projectiles
    {
        public static ServerProj Fire(Brawler owner, ProjType type, Vector3 pos, Vector3 vel, float gravity, float radius, float range,
                                      DamageInfo dmg, Action<Vector3, Brawler> onImpact = null)
        {
            return MatchManager.I != null ? MatchManager.I.SpawnProjectile(owner, type, pos, vel, gravity, radius, range, dmg, onImpact) : null;
        }

        /// <summary>Make a shot guided: it turns toward target at turnRate degrees per second.</summary>
        public static void Home(ServerProj p, Brawler target, float turnRate)
        {
            if (p == null || target == null || MatchManager.I == null) return;
            p.homing = target;
            p.turnRate = turnRate;
            MatchManager.I.SendHoming(p);
        }
    }

    public static class Zones
    {
        public static ServerZone Spawn(Brawler owner, ZoneType type, Vector3 pos, float radius, float duration, float tickEvery,
                                       Action<ServerZone> onTick, Action<ServerZone, float> onUpdate = null, Action<ServerZone> onEnd = null)
        {
            return MatchManager.I != null ? MatchManager.I.SpawnZone(owner, type, pos, radius, duration, tickEvery, onTick, onUpdate, onEnd) : null;
        }
    }

    public partial class MatchManager
    {
        readonly List<ServerProj> projs = new List<ServerProj>();
        readonly List<ServerZone> zones = new List<ServerZone>();
        readonly Dictionary<int, ProjectileVisual> projVisuals = new Dictionary<int, ProjectileVisual>();
        int nextProjId = 1, nextZoneId = 1;

        // ------------------------------------------------------------ projectiles (server)
        public ServerProj SpawnProjectile(Brawler owner, ProjType type, Vector3 pos, Vector3 vel, float gravity, float radius, float range,
                                          DamageInfo dmg, Action<Vector3, Brawler> onImpact)
        {
            var p = new ServerProj
            {
                id = nextProjId++, type = type, owner = owner, team = owner != null ? owner.Team : 255, pos = pos, vel = vel, gravity = gravity,
                radius = radius, range = range, dmg = dmg, onImpact = onImpact
            };
            projs.Add(p);
            ProjSpawnRpc(p.id, (byte)type, pos, vel, gravity, (byte)p.team, Now);
            return p;
        }

        void UpdateProjectiles(float dt)
        {
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                SteerHoming(ref p.vel, p.pos, p.homing, p.turnRate, dt);
                Vector3 step = p.vel * dt;
                p.vel += Vector3.down * p.gravity * dt;
                float len = step.magnitude;
                bool done = false;
                Vector3 impactPos = p.pos + step;
                Brawler impactTarget = null;
                bool hitSomething = false;
                if (ShotHitsBarrel(p, step)) { done = true; hitSomething = true; }

                // brawlers
                if (!done) foreach (var b in Brawler.All)
                {
                    if (b == p.owner || !b.Targetable || p.hit.Contains(b)) continue;
                    bool ally = p.owner != null && Combat.IsAlly(p.owner, b);
                    if (ally && !p.healAllies) continue;
                    Vector3 a0 = b.transform.position + Vector3.up * 0.3f;
                    Vector3 a1 = b.transform.position + Vector3.up * (b.Def.height - 0.2f);
                    float dist = Combat.SegSegDist(p.pos, p.pos + step, a0, a1);
                    if (dist > p.radius + b.Radius) continue;
                    p.hit.Add(b);
                    if (ally)
                    {
                        b.Heal(p.owner, p.healAmount, true);
                        FxRpcLocal(FxId.Heal, b.Chest, Vector3.up, 0, p.owner);
                        continue;
                    }
                    var d = p.dmg;
                    if (d.dirOverride == Vector3.zero) d.dirOverride = Combat.Flat(p.vel).normalized;
                    Vector3 hp = Vector3.Lerp(p.pos, b.Chest, 0.5f);
                    if (!p.noDirect)
                    {
                        if (p.owner != null) b.ReceiveHit(p.owner, d, hp);
                        else b.ReceiveHit(null, d, hp);
                        p.onHit?.Invoke(b);
                    }
                    if (!p.pierce)
                    {
                        done = true;
                        hitSomething = true;
                        impactPos = hp;
                        impactTarget = b;
                        break;
                    }
                }
                // environment
                if (!done && len > 0 && Physics.SphereCast(p.pos, Mathf.Min(p.radius, 0.25f), step / len, out var hit, len, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                {
                    done = true;
                    hitSomething = true;
                    impactPos = hit.point + hit.normal * 0.05f;
                    if (hit.collider.name == Arena.KioskBody && p.owner != null) HitKiosk(p.owner, p.dmg.amount);
                }
                if (!done)
                {
                    p.pos += step;
                    p.travelled += len;
                    if (p.travelled >= p.range || p.pos.y < -5f)
                    {
                        done = true;
                        impactPos = p.pos;
                        hitSomething = p.explodeAtEnd;
                    }
                }
                if (done)
                {
                    if (hitSomething || p.explodeAtEnd) p.onImpact?.Invoke(impactPos, impactTarget);
                    projs.RemoveAt(i);
                    ProjEndRpc(p.id, impactPos, hitSomething);
                }
            }
        }

        /// <summary>Shared by server and client visuals so guided shots fly the same path on both.</summary>
        public static void SteerHoming(ref Vector3 vel, Vector3 pos, Brawler target, float turnRate, float dt)
        {
            if (target == null || !target.Targetable || turnRate <= 0f) return;
            Vector3 want = target.Chest - pos;
            if (want.sqrMagnitude < 0.04f) return;
            float speed = vel.magnitude;
            vel = Vector3.RotateTowards(vel, want.normalized * speed, turnRate * Mathf.Deg2Rad * dt, 0f);
        }

        public void SendHoming(ServerProj p)
        {
            if (p.homing != null) ProjHomeRpc(p.id, p.homing.NetworkObjectId, p.turnRate);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ProjHomeRpc(int id, ulong target, float turnRate)
        {
            if (projVisuals.TryGetValue(id, out var v) && v) v.SetHoming(FindBrawler(target), turnRate);
        }

        void FxRpcLocal(FxId id, Vector3 pos, Vector3 dir, float param, Brawler src)
        {
            Fx(id, pos, dir, param, src != null ? src.NetworkObjectId : ulong.MaxValue);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ProjSpawnRpc(int id, byte type, Vector3 pos, Vector3 vel, float gravity, byte team, float t0)
        {
            var v = ProjectileVisual.Create(id, (ProjType)type, pos, vel, gravity, team);
            if (v == null) return;
            float ahead = Mathf.Clamp(Now - t0, 0, 0.3f);
            v.Advance(ahead);
            projVisuals[id] = v;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ProjEndRpc(int id, Vector3 pos, bool impact)
        {
            if (projVisuals.TryGetValue(id, out var v))
            {
                projVisuals.Remove(id);
                if (v) v.End(pos, impact);
            }
        }

        void ClientUpdateProjectiles(float dt)
        {
            // visuals simulate themselves; prune destroyed
            if (projVisuals.Count > 64)
            {
                var dead = new List<int>();
                foreach (var kv in projVisuals) if (!kv.Value) dead.Add(kv.Key);
                foreach (var k in dead) projVisuals.Remove(k);
            }
        }

        // ------------------------------------------------------------ zones (server)
        public ServerZone SpawnZone(Brawler owner, ZoneType type, Vector3 pos, float radius, float duration, float tickEvery,
                                    Action<ServerZone> onTick, Action<ServerZone, float> onUpdate, Action<ServerZone> onEnd)
        {
            var z = new ServerZone
            {
                id = nextZoneId++, type = type, owner = owner, team = owner != null ? owner.Team : 255, pos = pos, radius = radius,
                end = Now + duration, tickEvery = tickEvery, nextTick = Now + Mathf.Min(0.05f, tickEvery), onTick = onTick, onUpdate = onUpdate, onEnd = onEnd
            };
            zones.Add(z);
            ZoneRpc((byte)type, pos, radius, duration, (byte)z.team, owner != null ? owner.NetworkObjectId : ulong.MaxValue);
            return z;
        }

        void UpdateZones(float dt)
        {
            float now = Now;
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                var z = zones[i];
                z.onUpdate?.Invoke(z, dt);
                if (z.tickEvery > 0 && now >= z.nextTick)
                {
                    z.nextTick += z.tickEvery;
                    z.onTick?.Invoke(z);
                }
                if (now >= z.end)
                {
                    zones.RemoveAt(i);
                    z.onEnd?.Invoke(z);
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ZoneRpc(byte type, Vector3 pos, float radius, float duration, byte team, ulong ownerId)
        {
            ZoneVisual.Create((ZoneType)type, pos, radius, duration, team, FindBrawler(ownerId));
        }

        void ClearProjectilesAndZones()
        {
            projs.Clear();
            zones.Clear();
        }
    }
}
