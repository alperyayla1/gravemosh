using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Ruckus
{
    /// <summary>The dead: Night Watch (co-op waves with stars, downed allies, encores and a boss) and Soul Harvest (2v2 with
    /// the dead in the arena). Also changing hero during a match and the honours at the end.</summary>
    public partial class MatchManager
    {
        public enum WaveState : byte { None = 0, Break = 1, Fight = 2 }

        public const float ReviveRange = 2.3f, ReviveTime = 2.4f, BreakTime = 9f;
        public const int PlayerPoints = 5, NightTeam = 3, MaxEncores = 2;
        /// <summary>Share of the wave's par time after which the dead start to rage.</summary>
        public const float RageAt = 1.5f;

        public NetworkVariable<byte> waveNv = new NetworkVariable<byte>();
        public NetworkVariable<byte> wavesNv = new NetworkVariable<byte>();
        public NetworkVariable<byte> waveStateNv = new NetworkVariable<byte>();
        public NetworkVariable<short> hordeLeftNv = new NetworkVariable<short>();
        /// <summary>Break: when it ends. Fight: when it started.</summary>
        public NetworkVariable<float> waveTimeNv = new NetworkVariable<float>();
        public NetworkVariable<float> waveParNv = new NetworkVariable<float>();
        /// <summary>The wave took too long: the dead hit twice as hard and move faster until it is over.</summary>
        public NetworkVariable<bool> rageNv = new NetworkVariable<bool>();
        public NetworkVariable<byte> waveStarsNv = new NetworkVariable<byte>();
        public NetworkVariable<short> starsNv = new NetworkVariable<short>();
        public NetworkVariable<byte> encoresNv = new NetworkVariable<byte>();
        public NetworkVariable<ulong> bossNv = new NetworkVariable<ulong>(ulong.MaxValue);

        public WaveState Wave => (WaveState)waveStateNv.Value;
        public float HordeDamage { get; private set; } = 1f;

        /// <summary>Started with -wave N: Night Watch begins at that wave (for tests).</summary>
        public static int StartWaveAt = 1;

        readonly List<HeroId> queue = new List<HeroId>();
        readonly List<(Brawler b, float at)> corpses = new List<(Brawler, float)>();
        readonly List<(Vector3 pos, float at, Brawler body, Brawler by)> bursts = new List<(Vector3, float, Brawler, Brawler)>();
        readonly List<(Vector3 pos, int n)> summons = new List<(Vector3, int)>();
        readonly Dictionary<int, (int cur, int best, float at)> combos = new Dictionary<int, (int, int, float)>();
        readonly Dictionary<int, ulong> grudges = new Dictionary<int, ulong>();
        readonly Dictionary<int, uint> earned = new Dictionary<int, uint>();
        int lastKillSlot = -1, downsThisWave, harvestBosses;
        float hordeHp = 1f, nextSpawn, encoreAt, playT0;

        // ============================================================ setup
        void ResetHorde()
        {
            waveNv.Value = 0;
            wavesNv.Value = (byte)ModeInfo.Waves(BotDiff);
            waveStateNv.Value = 0;
            hordeLeftNv.Value = 0;
            waveStarsNv.Value = 0;
            starsNv.Value = 0;
            encoresNv.Value = 1;
            rageNv.Value = false;
            bossNv.Value = ulong.MaxValue;
            queue.Clear(); corpses.Clear(); bursts.Clear(); summons.Clear(); combos.Clear(); grudges.Clear(); earned.Clear();
            lastKillSlot = -1;
            downsThisWave = harvestBosses = 0;
            encoreAt = 0f;
            HordeDamage = BotDiff == BotDifficulty.Easy ? 0.7f : BotDiff == BotDifficulty.Hard ? 1.35f : 1f;
        }

        static IEnumerable<Brawler> Band => Brawler.All.Where(b => b != null && !b.IsMob);
        int HordeAlive => Brawler.All.Count(b => b.IsMob && !b.IsDead);
        float DiffHp => BotDiff == BotDifficulty.Easy ? 0.85f : BotDiff == BotDifficulty.Hard ? 1.25f : 1f;

        void HordeBegins(float now)
        {
            playT0 = now;
            if (Mode == GameMode.NightWatch)
            {
                waveNv.Value = (byte)Mathf.Clamp(StartWaveAt - 1, 0, wavesNv.Value - 1);
                BeginBreak(now, 3f);
            }
            nextSpawn = now + 2f;
        }

        void UpdateHorde(float now, float dt)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                if (now < bursts[i].at) continue;
                var x = bursts[i];
                bursts.RemoveAt(i);
                Burst(x.pos, x.body, x.by);
            }
            for (int i = corpses.Count - 1; i >= 0; i--)
            {
                if (now < corpses[i].at) continue;
                var c = corpses[i].b;
                corpses.RemoveAt(i);
                if (c != null && c.IsSpawned) c.NetworkObject.Despawn(true);
            }
            if (Phase != MatchPhase.Playing) return;
            foreach (var s in summons)
                for (int k = 0; k < s.n && HordeAlive < 18; k++)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(3f, 5.5f);
                    SpawnMob(Random.value < 0.7f ? HeroId.Roadie : HeroId.Diver, s.pos + new Vector3(r.x, 0, r.y));
                }
            summons.Clear();
            if (Mode == GameMode.NightWatch) UpdateNight(now, dt);
            else if (Mode == GameMode.SoulHarvest) UpdateHarvest(now);
        }

        // ============================================================ NIGHT WATCH
        void BeginBreak(float now, float time)
        {
            waveStateNv.Value = (byte)WaveState.Break;
            waveTimeNv.Value = now + time;
            hordeLeftNv.Value = 0;
        }

        void StartWave(float now)
        {
            int w = waveNv.Value + 1, total = wavesNv.Value, band = Mathf.Max(1, Band.Count());
            waveNv.Value = (byte)w;
            waveStateNv.Value = (byte)WaveState.Fight;
            waveTimeNv.Value = now;
            downsThisWave = 0;
            hordeHp = DiffHp * (1f + 0.06f * (w - 1));
            float crowd = 0.45f + 0.25f * band;
            int n = Mathf.RoundToInt((7f + 2.6f * w) * crowd);
            queue.Clear();
            for (int i = 0; i < n; i++)
            {
                float r = Random.value;
                HeroId id = HeroId.Roadie;
                if (w >= 2 && r < Mathf.Min(0.4f, 0.12f + 0.05f * w)) id = HeroId.Diver;
                else if (w >= 3 && r > 1f - Mathf.Min(0.2f, 0.05f + 0.025f * w)) id = HeroId.Feedback;
                queue.Add(id);
            }
            bool boss = w == total || (total >= 10 && w == total / 2);
            if (boss) queue.Insert(Mathf.Min(3, queue.Count), HeroId.Headliner);
            // what a good band needs for this crowd
            float work = queue.Sum(q => q == HeroId.Headliner ? 34f : q == HeroId.Feedback ? 2.4f : q == HeroId.Diver ? 1.7f : 2.1f);
            waveParNv.Value = 9f + work * 1.6f / (0.6f + 0.6f * band);
            nextSpawn = now;
            hordeLeftNv.Value = (short)queue.Count;
            AnnounceKey(4, w + "/" + total, 2);
        }

        void UpdateNight(float now, float dt)
        {
            var band = Band.ToList();
            if (Wave == WaveState.Break)
            {
                if (now >= waveTimeNv.Value) StartWave(now);
                return;
            }
            if (Wave != WaveState.Fight) return;

            int alive = HordeAlive, cap = Mathf.Min(16, 7 + 2 * band.Count + waveNv.Value / 2);
            if (queue.Count > 0 && now >= nextSpawn && alive < cap)
            {
                var id = queue[0];
                queue.RemoveAt(0);
                SpawnMob(id);
                alive++;
                nextSpawn = now + Mathf.Max(0.3f, 0.8f - 0.05f * waveNv.Value);
            }
            short left = (short)(alive + queue.Count);
            if (hordeLeftNv.Value != left) hordeLeftNv.Value = left;
            if (left == 0) { ClearWave(now, band); return; }

            UpdateRevives(dt, band);
            if (!rageNv.Value && now - waveTimeNv.Value > waveParNv.Value * RageAt)
            {
                rageNv.Value = true;
                Debug.Log($"[Ruckus] RAGE wave={waveNv.Value} left={left}");
                AnnounceKey(14, null, 1);
            }

            // everybody down: an encore gets the band back on its feet, without one the night is over
            if (band.Count > 0 && band.All(b => b.IsDead))
            {
                if (encoreAt <= 0f)
                {
                    encoreAt = now + 1.8f;
                    if (encoresNv.Value > 0) AnnounceKey(7, null, 1);
                }
                else if (now >= encoreAt)
                {
                    encoreAt = 0f;
                    if (encoresNv.Value == 0) { EndMatch(GameConst.HordeTeam); return; }
                    encoresNv.Value--;
                    Debug.Log($"[Ruckus] ENCORE used, left={encoresNv.Value}");
                    foreach (var b in band) StandUp(b, 0.6f);
                    foreach (var b in band)
                    {
                        b.Fx(FxId.Shockwave, b.transform.position, Vector3.up, 6f);
                        foreach (var t in new List<Brawler>(Combat.Radius(b, b.transform.position, 6f)))
                        {
                            var d = DamageInfo.Make(60, HitKind.Explosion, 11, 0.6f, true, 6f, FxId.HitSpark);
                            d.dirOverride = Combat.FlatDir(b.transform.position, t.transform.position, b.Forward);
                            t.ReceiveHit(b, d, t.Chest);
                        }
                    }
                }
            }
            else encoreAt = 0f;
        }

        void ClearWave(float now, List<Brawler> band)
        {
            // stars: by the clock, and one less if anybody went down
            float share = (now - waveTimeNv.Value) / Mathf.Max(1f, waveParNv.Value);
            int stars = share <= 0.6f ? 4 : share <= 0.85f ? 3 : share <= 1.2f ? 2 : 1;
            if (downsThisWave > 0) stars = Mathf.Max(1, stars - 1);
            rageNv.Value = false;
            waveStarsNv.Value = (byte)stars;
            starsNv.Value += (short)stars;
            Debug.Log($"[Ruckus] WAVE {waveNv.Value}/{wavesNv.Value} clear t={now - waveTimeNv.Value:0.0} par={waveParNv.Value:0.0} downs={downsThisWave} stars={stars}");
            if (stars == 4 && encoresNv.Value < MaxEncores) encoresNv.Value++;
            foreach (var b in band)
            {
                if (b.IsDead) StandUp(b, 0.6f);
                else b.Heal(b, b.MaxHp * 0.35f, true);
            }
            encoreAt = 0f;
            if (waveNv.Value >= wavesNv.Value) { EndMatch(0); return; }
            AnnounceKey(5, stars.ToString(), 5);
            BeginBreak(now, BreakTime);
        }

        void StandUp(Brawler b, float hpShare)
        {
            Vector3 p = b.transform.position;
            if (NavMesh.SamplePosition(p, out var h, 5f, NavMesh.AllAreas)) p = h.position + Vector3.up * 0.1f;
            else Arena.TeamSpawn(0, b.slotNv.Value, out p, out _);
            b.Respawn(p, b.transform.rotation, hpShare);
        }

        void UpdateRevives(float dt, List<Brawler> band)
        {
            foreach (var d in band)
            {
                if (!d.IsDead) continue;
                float p = d.reviveNv.Value;
                Brawler by = null;
                int n = 0;
                foreach (var a in band)
                {
                    if (a.IsDead || a.Hard || a.cur != null || !a.input.Held(BrawlInput.HeldInteract)) continue;
                    if (!InReviveRange(a, d)) continue;
                    n++;
                    by = a;
                }
                p = n > 0 ? p + dt / ReviveTime * (1f + 0.5f * (n - 1)) : Mathf.Max(0f, p - dt * 0.3f);
                if (p >= 1f)
                {
                    StandUp(d, 0.5f);
                    d.Fx(FxId.Revive, d.Chest, Vector3.up);
                    UpdateRow(by, r => { r.revives++; return r; });
                    Debug.Log($"[Ruckus] REVIVE {d.DisplayName} by {by.DisplayName}");
                    AnnounceKey(9, d.DisplayName, 0);
                }
                else if (p != d.reviveNv.Value) d.reviveNv.Value = p;
            }
        }

        public static bool InReviveRange(Brawler a, Brawler downed)
        {
            Vector3 d = downed.transform.position - a.transform.position;
            if (Mathf.Abs(d.y) > 2.5f) return false;
            d.y = 0;
            return d.magnitude < ReviveRange;
        }

        /// <summary>The downed ally this one could pull up right now (Night Watch), or null.</summary>
        public static Brawler DownedNear(Brawler a)
        {
            if (I == null || I.Mode != GameMode.NightWatch || I.Phase != MatchPhase.Playing || a == null || a.IsMob) return null;
            foreach (var d in Brawler.All) if (d != a && !d.IsMob && d.IsDead && d.Team == a.Team && InReviveRange(a, d)) return d;
            return null;
        }

        // ============================================================ SOUL HARVEST
        void UpdateHarvest(float now)
        {
            float t = now - playT0;
            int want = 7 + Mathf.FloorToInt(t / 60f);
            hordeHp = DiffHp * (1f + t / 600f);
            // the Headliner drops in twice; whoever lands the last hit takes the 10 points
            if (harvestBosses < 2 && t > (harvestBosses == 0 ? 90f : 210f))
            {
                harvestBosses++;
                SpawnMob(HeroId.Headliner, Arena.KothCenter, 0.55f);
            }
            if (now < nextSpawn || HordeAlive >= want) return;
            nextSpawn = now + 1.3f;
            float r = Random.value;
            SpawnMob(r < 0.58f ? HeroId.Roadie : r < 0.86f ? HeroId.Diver : HeroId.Feedback);
        }

        // ============================================================ the dead themselves
        public void SummonAround(Vector3 pos, int n) { if (IsServer) summons.Add((pos, n)); }

        Brawler SpawnMob(HeroId id, Vector3? near = null, float hpMul = 1f)
        {
            Vector3 pos = near ?? HordeSpot();
            if (NavMesh.SamplePosition(pos, out var h, 6f, NavMesh.AllAreas)) pos = h.position;
            Vector3 look = Arena.KothCenter - pos;
            look.y = 0;
            var rot = look.sqrMagnitude > 0.1f ? Quaternion.LookRotation(look) : Quaternion.identity;
            var def = HeroDB.Get(id);
            var go = Instantiate(brawlerPrefab, pos + Vector3.up * 0.05f, rot);
            var b = go.GetComponent<Brawler>();
            b.heroNv.Value = (byte)id;
            b.teamNv.Value = GameConst.HordeTeam;
            b.controllerNv.Value = GameConst.BotController;
            b.nameNv.Value = NetText.F32(def.name);
            b.slotNv.Value = -1;
            b.looksNv.Value = (ushort)(def.boss ? 0 : Random.Range(0, 4));
            // a boss is worth the whole band
            b.hpMulNv.Value = hpMul * (def.boss ? DiffHp * (0.5f + 0.35f * Mathf.Max(1, Band.Count())) : hordeHp);
            go.GetComponent<NetworkObject>().Spawn(true);
            b.StartAct(new Act(ActId.Spawn, def.boss ? 1.6f : 1.05f) { moveMul = 0f, invuln = true, cancelable = false, faceAim = false, dir = rot * Vector3.forward });
            b.Fx(FxId.MobRise, pos, Vector3.up, def.boss ? 2f : 1f);
            if (def.boss)
            {
                bossNv.Value = b.NetworkObjectId;
                AnnounceKey(6, null, 1);
            }
            return b;
        }

        /// <summary>Out of sight if possible: one of the spots far from every player.</summary>
        static Vector3 HordeSpot()
        {
            var spots = Arena.SpawnF.Concat(Arena.SpawnA).Concat(Arena.SpawnB).Select(s => s.position).ToList();
            if (spots.Count == 0) return Arena.KothCenter;
            var band = Band.Where(b => !b.IsDead).Select(b => b.transform.position).ToList();
            float Near(Vector3 s) => band.Count == 0 ? 99f : band.Min(p => Vector3.Distance(p, s));
            var far = spots.OrderByDescending(Near).Take(Mathf.Max(3, spots.Count / 2)).ToList();
            Vector2 r = Random.insideUnitCircle * 1.6f;
            return far[Random.Range(0, far.Count)] + new Vector3(r.x, 0, r.y);
        }

        void OnMobKilled(Brawler victim, Brawler killer)
        {
            float now = Now;
            corpses.Add((victim, now + (victim.IsBoss ? 4f : 2.3f)));
            if (victim.Hero == HeroId.Feedback) bursts.Add((victim.transform.position, now + 0.28f, victim, killer));
            if (victim.IsBoss)
            {
                bossNv.Value = ulong.MaxValue;
                AnnounceKey(11, killer != null && !killer.IsMob ? killer.DisplayName : null, 5);
            }
            if (killer == null || killer.IsMob) return;
            UpdateRow(killer, r => { r.slays++; return r; });
            if (victim.IsBoss) Earn(killer.slotNv.Value, Medal.BossSlayer);
            int pts = 0;
            if (Mode == GameMode.SoulHarvest)
            {
                pts = victim.Def.points;
                AddScore(killer.Team, pts);
            }
            MobKillRpc(killer.NetworkObjectId, victim.transform.position + Vector3.up * (victim.Def.height + 0.3f), (byte)pts);
            if (Mode == GameMode.SoulHarvest) CheckWin();
        }

        void AddScore(int team, int pts)
        {
            if (team == 0) scoreANv.Value += pts;
            else if (team == 1) scoreBNv.Value += pts;
        }

        /// <summary>Feedback goes off: hurts the band and the dead alike, so a good shove clears a crowd.</summary>
        void Burst(Vector3 pos, Brawler body, Brawler by)
        {
            Fx(FxId.MobDeath, pos + Vector3.up, Vector3.up, 2f, ulong.MaxValue);
            foreach (var t in Brawler.All.ToList())
            {
                if (t == null || t == body || !t.Targetable) continue;
                Vector3 d = t.transform.position - pos;
                if (Mathf.Abs(d.y) > 3f) continue;
                d.y = 0;
                if (d.magnitude - t.Radius > KitMob.BurstRadius) continue;
                var hit = DamageInfo.Make(t.IsMob ? 130f : 62f, HitKind.Explosion, 7f, 0f, true, 4.5f, FxId.HitSpark);
                hit.dirOverride = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
                hit.hitStop = 0f;
                // the dead it takes along count for whoever set it off
                t.ReceiveHit(t.IsMob ? (by != null && by.IsSpawned ? by : null) : (body != null && body.IsSpawned ? body : null), hit, t.Chest);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        void MobKillRpc(ulong killer, Vector3 at, byte points)
        {
            GameUI.I?.OnMobKill(FindBrawler(killer), at, points);
        }

        // ============================================================ CHANGING HERO
        /// <summary>Is this a moment when a player may change hero: the countdown, while down, or between waves.</summary>
        public bool SwapOpen(Brawler b)
        {
            if (b == null || b.IsMob) return false;
            if (Phase == MatchPhase.Countdown) return true;
            return Phase == MatchPhase.Playing && (b.IsDead || (Mode == GameMode.NightWatch && Wave == WaveState.Break));
        }

        public void TrySwapHero(Brawler b, byte hero, ushort looks)
        {
            if (!IsServer || !SwapOpen(b) || b.heroNv.Value == hero || hero >= GameConst.HeroCount) return;
            b.SwapHero(hero, looks);
            Debug.Log($"[Ruckus] SWAP {b.DisplayName} -> {b.Def.name} hp={b.Hp:0}/{b.MaxHp:0}");
            UpdateRow(b, r => { r.hero = hero; return r; });
        }

        // ============================================================ HONOURS
        void Earn(int slot, Medal m)
        {
            if (slot < 0) return;
            earned.TryGetValue(slot, out uint v);
            earned[slot] = v | (uint)m;
        }

        /// <summary>Hits in a row without a pause, like the counter on the HUD.</summary>
        void CountCombo(Brawler src)
        {
            int s = src.slotNv.Value;
            if (s < 0) return;
            float now = Now;
            combos.TryGetValue(s, out var c);
            c.cur = now - c.at < 1.6f ? c.cur + 1 : 1;
            c.best = Mathf.Max(c.best, c.cur);
            c.at = now;
            combos[s] = c;
        }

        /// <summary>Player against player: first and last blow, and getting even with whoever took you down last.</summary>
        void NoteKill(Brawler victim, Brawler killer, bool first)
        {
            int ks = killer.slotNv.Value, vs = victim.slotNv.Value;
            if (first) Earn(ks, Medal.FirstBlood);
            lastKillSlot = ks;
            if (grudges.TryGetValue(ks, out ulong who) && who == victim.NetworkObjectId) { Earn(ks, Medal.Revenge); grudges.Remove(ks); }
            grudges[vs] = killer.NetworkObjectId;
        }

        void AwardMedals(int winner)
        {
            var all = new List<ScoreRow>();
            foreach (var r in rows) all.Add(r);
            if (all.Count == 0) return;
            void Top(System.Func<ScoreRow, int> by, int min, Medal m)
            {
                int best = all.Max(by);
                if (best < min) return;
                foreach (var r in all) if (by(r) == best) Earn(r.slot, m);
            }
            if (lastKillSlot >= 0) Earn(lastKillSlot, Medal.LastBlow);
            Top(r => r.damage, 500, Medal.Wrecker);
            Top(r => r.slays, 10, Medal.Butcher);
            Top(r => r.revives, 1, Medal.Medic);
            Top(r => combos.TryGetValue(r.slot, out var c) ? c.best : 0, 10, Medal.Combo);
            bool longEnough = Now - playT0 > 60f;
            foreach (var r in all)
            {
                if (r.deaths == 0 && longEnough) Earn(r.slot, Medal.Immortal);
                if (Mode != GameMode.NightWatch && r.team == winner && (winner == 0 ? scoreBNv.Value : scoreANv.Value) == 0) Earn(r.slot, Medal.Flawless);
                if (Mode == GameMode.NightWatch && winner == 0 && starsNv.Value >= wavesNv.Value * 4) Earn(r.slot, Medal.PerfectNight);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (!earned.TryGetValue(r.slot, out uint m) || m == 0) continue;
                r.medals = m;
                rows[i] = r;
            }
        }
    }
}
