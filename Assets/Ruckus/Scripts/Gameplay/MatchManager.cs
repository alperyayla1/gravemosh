using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Server-authoritative match flow. Spawned once by the host when a session starts.</summary>
    public partial class MatchManager : NetworkBehaviour
    {
        public static MatchManager I;
        public static float Now
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.IsListening) return nm.ServerTime.TimeAsFloat;
                return Time.time;
            }
        }

        public NetworkVariable<byte> modeNv = new NetworkVariable<byte>((byte)GameMode.TeamDeathmatch);
        public NetworkVariable<byte> phaseNv = new NetworkVariable<byte>((byte)MatchPhase.Lobby);
        public NetworkVariable<float> phaseEndNv = new NetworkVariable<float>();
        public NetworkVariable<int> scoreANv = new NetworkVariable<int>();
        public NetworkVariable<int> scoreBNv = new NetworkVariable<int>();
        public NetworkVariable<int> winnerNv = new NetworkVariable<int>(-1);
        public NetworkVariable<bool> botFillNv = new NetworkVariable<bool>(true);
        public NetworkVariable<byte> botDiffNv = new NetworkVariable<byte>((byte)BotDifficulty.Normal);
        public NetworkVariable<int> kothOwnerNv = new NetworkVariable<int>(-1);
        public NetworkVariable<float> kothProgressNv = new NetworkVariable<float>();
        public NetworkVariable<bool> kothContestedNv = new NetworkVariable<bool>();
        public NetworkVariable<uint> pickupMaskNv = new NetworkVariable<uint>(0xFFFFFFFF);
        public NetworkVariable<uint> throwMaskNv = new NetworkVariable<uint>(0xFFFFFFFF);
        public NetworkVariable<int> mvpSlotNv = new NetworkVariable<int>(-1);
        public NetworkList<ScoreRow> rows;

        public GameMode Mode => (GameMode)modeNv.Value;
        public MatchPhase Phase => (MatchPhase)phaseNv.Value;
        public float PhaseEnd => phaseEndNv.Value;
        public bool BotFill => botFillNv.Value;
        public BotDifficulty BotDiff => (BotDifficulty)botDiffNv.Value;

        GameObject brawlerPrefab;
        readonly float[] pickupRespawn = new float[32];
        readonly float[] throwRespawn = new float[32];
        readonly Dictionary<Brawler, int> streaks = new Dictionary<Brawler, int>();
        readonly Dictionary<Brawler, float> lastKillTime = new Dictionary<Brawler, float>();
        readonly Dictionary<Brawler, int> multi = new Dictionary<Brawler, int>();
        bool firstBlood;
        float kothScoreAcc;
        int lastKothOwner = -1;

        void Awake()
        {
            rows = new NetworkList<ScoreRow>();
        }

        public override void OnNetworkSpawn()
        {
            I = this;
            brawlerPrefab = Resources.Load<GameObject>("Net/Brawler");
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            }
            GameUI.I?.OnMatchManagerSpawned();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (I == this) I = null;
            ClearVisualsAll();
        }

        public override void OnDestroy()
        {
            if (I == this) I = null;
            base.OnDestroy();
        }

        // ============================================================ LOBBY CONTROL (host)
        public void SetMode(GameMode m) { if (IsServer && Phase == MatchPhase.Lobby) modeNv.Value = (byte)(System.Array.IndexOf(ModeInfo.Playable, m) >= 0 ? m : GameMode.TeamDeathmatch); }
        public void SetBotFill(bool b) { if (IsServer) botFillNv.Value = b; }
        public void SetBotDifficulty(BotDifficulty d) { if (IsServer) botDiffNv.Value = (byte)d; }

        public void StartMatch()
        {
            if (!IsServer || Phase != MatchPhase.Lobby) return;
            DespawnAllBrawlers();
            rows.Clear();
            scoreANv.Value = scoreBNv.Value = 0;
            winnerNv.Value = -1;
            mvpSlotNv.Value = -1;
            kothOwnerNv.Value = -1;
            kothProgressNv.Value = 0;
            kothContestedNv.Value = false;
            lastKothOwner = -1;
            pickupMaskNv.Value = 0xFFFFFFFF;
            throwMaskNv.Value = 0xFFFFFFFF;
            ResetInteractables();
            ResetProps();
            streaks.Clear(); multi.Clear(); lastKillTime.Clear();
            firstBlood = false;
            dmgAcc.Clear(); healAcc.Clear();
            ResetHorde();
            ClearProjectilesAndZones();

            var mode = Mode;
            var humans = NetPlayer.All.Where(p => p != null && p.IsSpawned).OrderBy(p => p.OwnerClientId).ToList();
            var entries = new List<(string name, byte hero, byte team, ulong client, bool bot)>();
            var humanLooks = new Dictionary<ulong, ushort>();
            foreach (var p in humans) humanLooks[p.OwnerClientId] = p.looksNv.Value;
            var used = new HashSet<string>();
            int slotTeam = 10;
            foreach (var p in humans)
            {
                byte team = mode == GameMode.NightWatch ? (byte)0 : ModeInfo.IsTeam(mode) ? (byte)Mathf.Clamp(p.teamNv.Value, 0, 1) : (byte)(slotTeam++);
                entries.Add((p.DisplayName, p.heroNv.Value, team, p.OwnerClientId, false));
            }
            var rnd = new System.Random();
            var names = BotNames.Names.OrderBy(_ => rnd.Next()).ToList();
            int ni = 0;
            string BotName() => "BOT " + names[(ni++) % names.Count];
            if (mode == GameMode.NightWatch)
            {
                // the whole band on one side
                var heroes = entries.Select(e => e.hero).ToList();
                while (BotFill && entries.Count < NightTeam)
                {
                    byte h = PickBotHero(heroes, rnd);
                    heroes.Add(h);
                    entries.Add((BotName(), h, 0, GameConst.BotController, true));
                }
            }
            else if (BotFill)
            {
                if (ModeInfo.IsTeam(mode))
                {
                    for (byte t = 0; t < 2; t++)
                    {
                        var heroesOnTeam = entries.Where(e => e.team == t).Select(e => e.hero).ToList();
                        while (entries.Count(e => e.team == t) < GameConst.TeamSize)
                        {
                            byte h = PickBotHero(heroesOnTeam, rnd);
                            heroesOnTeam.Add(h);
                            entries.Add((BotName(), h, t, GameConst.BotController, true));
                        }
                    }
                }
                else
                {
                    var all = entries.Select(e => e.hero).ToList();
                    while (entries.Count < 6)
                    {
                        byte h = PickBotHero(all, rnd);
                        all.Add(h);
                        entries.Add((BotName(), h, (byte)(slotTeam++), GameConst.BotController, true));
                    }
                }
            }
            else if (ModeInfo.IsTeam(mode) && entries.Count == 1)
            {
                // alone without bots: give one sparring bot
                entries.Add((BotName(), (byte)rnd.Next(0, GameConst.HeroCount), (byte)(1 - entries[0].team), GameConst.BotController, true));
            }
            else if (!ModeInfo.IsTeam(mode) && entries.Count == 1)
            {
                entries.Add((BotName(), (byte)rnd.Next(0, GameConst.HeroCount), (byte)(slotTeam++), GameConst.BotController, true));
            }

            int slot = 0;
            var teamCounts = new int[2];
            foreach (var e in entries)
            {
                Vector3 pos; Quaternion rot;
                if (ModeInfo.IsTeam(mode)) Arena.TeamSpawn(e.team, teamCounts[e.team]++, out pos, out rot);
                else Arena.FfaSpawn(slot, out pos, out rot);
                ushort looks = !e.bot && humanLooks.TryGetValue(e.client, out var lk) ? lk : Cosmetics.RandomBot(rnd);
                SpawnFighter(slot, e.name, e.hero, e.team, e.client, e.bot, looks, pos, rot).SetFrozen(true);
                slot++;
            }
            phaseNv.Value = (byte)MatchPhase.Countdown;
            phaseEndNv.Value = Now + GameConst.CountdownTime;
            MatchStartRpc();
        }

        /// <summary>Puts one player or bot in the arena and on the scoreboard.</summary>
        Brawler SpawnFighter(int slot, string name, byte hero, byte team, ulong client, bool bot, ushort looks, Vector3 pos, Quaternion rot)
        {
            var go = Instantiate(brawlerPrefab);
            var b = go.GetComponent<Brawler>();
            b.heroNv.Value = hero;
            b.teamNv.Value = team;
            b.controllerNv.Value = client;
            b.nameNv.Value = NetText.F32(name);
            b.slotNv.Value = slot;
            b.looksNv.Value = looks;
            go.transform.SetPositionAndRotation(pos, rot);
            go.GetComponent<NetworkObject>().Spawn(true);
            rows.Add(new ScoreRow
            {
                slot = slot, name = NetText.F32(name), hero = hero, team = team, bot = bot,
                client = client, brawlerId = b.NetworkObjectId
            });
            return b;
        }

        static string Trunc(string s, int n) => string.IsNullOrEmpty(s) ? "?" : (s.Length > n ? s.Substring(0, n) : s);

        static byte PickBotHero(List<byte> taken, System.Random rnd)
        {
            var options = Enumerable.Range(0, GameConst.HeroCount).Select(i => (byte)i).Where(h => !taken.Contains(h)).ToList();
            if (options.Count == 0) options = Enumerable.Range(0, GameConst.HeroCount).Select(i => (byte)i).ToList();
            return options[rnd.Next(options.Count)];
        }

        public void ReturnToLobby()
        {
            if (!IsServer) return;
            DespawnAllBrawlers();
            ClearProjectilesAndZones();
            phaseNv.Value = (byte)MatchPhase.Lobby;
            phaseEndNv.Value = 0;
        }

        void DespawnAllBrawlers()
        {
            foreach (var b in Brawler.All.ToList())
                if (b != null && b.IsSpawned) b.NetworkObject.Despawn(true);
        }

        // ============================================================ CONNECTIONS (server)
        void OnClientConnected(ulong clientId)
        {
            if (Phase != MatchPhase.Playing && Phase != MatchPhase.Countdown) return;
            StartCoroutine(TakeOverBotLater(clientId));
        }

        System.Collections.IEnumerator TakeOverBotLater(ulong clientId)
        {
            yield return new WaitForSeconds(0.5f);
            var np = NetPlayer.All.FirstOrDefault(p => p.OwnerClientId == clientId);
            if (np == null) yield break;
            // join the team with fewest humans, take over one of its bots
            Brawler pick = null;
            if (Mode == GameMode.NightWatch) pick = Brawler.All.FirstOrDefault(b => b.IsBot && !b.IsMob);
            else if (ModeInfo.IsTeam(Mode))
            {
                int humansA = Brawler.All.Count(b => !b.IsBot && b.Team == 0);
                int humansB = Brawler.All.Count(b => !b.IsBot && b.Team == 1);
                int pref = np.teamNv.Value;
                if (humansA != humansB) pref = humansA < humansB ? 0 : 1;
                pick = Brawler.All.FirstOrDefault(b => b.IsBot && !b.IsMob && b.Team == pref) ?? Brawler.All.FirstOrDefault(b => b.IsBot && !b.IsMob);
            }
            else pick = Brawler.All.FirstOrDefault(b => b.IsBot && !b.IsMob);
            if (pick == null)
            {
                // no bot to take over: walk in as one more, if there is room
                if (!ModeInfo.IsTeam(Mode) || (Phase != MatchPhase.Playing && Phase != MatchPhase.Countdown)) yield break;
                int c0 = 0, c1 = 0, top = -1;
                foreach (var r in rows) { if (r.team == 0) c0++; else c1++; top = Mathf.Max(top, r.slot); }
                byte tm = (byte)(Mode == GameMode.NightWatch || c0 <= c1 ? 0 : 1);
                if (Mode == GameMode.NightWatch ? c0 >= GameConst.MaxPlayers : (tm == 0 ? c0 : c1) >= GameConst.TeamSize) yield break;
                Arena.TeamSpawn(tm, top + 1, out var jp, out var jr);
                var nb = SpawnFighter(top + 1, np.DisplayName, np.heroNv.Value, tm, clientId, false, np.looksNv.Value, jp, jr);
                if (Phase == MatchPhase.Countdown) nb.SetFrozen(true);
                np.teamNv.Value = tm;
                AnnounceKey(0, np.DisplayName, 0);
                yield break;
            }
            pick.controllerNv.Value = clientId;
            pick.bot = null;
            pick.nameNv.Value = NetText.F32(np.DisplayName);
            np.teamNv.Value = (byte)Mathf.Min(pick.Team, 1);
            np.heroNv.Value = pick.heroNv.Value;
            UpdateRow(pick, r => { r.bot = false; r.client = clientId; r.name = pick.nameNv.Value; return r; });
            AnnounceKey(0, np.DisplayName, 0);
        }

        void OnClientDisconnected(ulong clientId)
        {
            foreach (var b in Brawler.All)
            {
                if (!b.IsBot && b.controllerNv.Value == clientId)
                {
                    b.controllerNv.Value = GameConst.BotController;
                    b.bot = new BotBrain(b);
                    b.input = default;
                    string n = "BOT " + b.DisplayName;
                    b.nameNv.Value = NetText.F32(n);
                    UpdateRow(b, r => { r.bot = true; r.client = GameConst.BotController; r.name = b.nameNv.Value; return r; });
                }
            }
        }

        // ============================================================ SERVER UPDATE
        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerUpdate(Time.deltaTime);
            ClientUpdateProjectiles(Time.deltaTime);
        }

        void ServerUpdate(float dt)
        {
            float now = Now;
            UpdateProjectiles(dt);
            UpdateZones(dt);
            switch (Phase)
            {
                case MatchPhase.Countdown:
                    if (now >= PhaseEnd)
                    {
                        phaseNv.Value = (byte)MatchPhase.Playing;
                        phaseEndNv.Value = now + (Mode == GameMode.NightWatch ? 36000f : GameConst.MatchLength); // the night has no clock
                        foreach (var b in Brawler.All) b.SetFrozen(false);
                        AnnounceKey(1, null, 2);
                        if (ModeInfo.HasHorde(Mode)) HordeBegins(now); else playT0 = now;
                    }
                    break;
                case MatchPhase.Playing:
                    UpdateRespawns(now);
                    UpdatePickups(now);
                    if (ModeInfo.HasHorde(Mode)) UpdateHorde(now, dt);
                    if (Mode == GameMode.KingOfTheHill) UpdateKoth(dt);
                    if (now >= PhaseEnd) EndMatch();
                    break;
                case MatchPhase.Ended:
                    if (now >= PhaseEnd) ReturnToLobby();
                    break;
            }
        }

        void UpdateRespawns(float now)
        {
            foreach (var b in Brawler.All)
            {
                if (!b.IsDead || b.IsMob) continue;
                if (Mode == GameMode.NightWatch) continue; // allies bring them back
                if (now < b.respawnAtNv.Value) continue;
                Vector3 pos; Quaternion rot;
                if (ModeInfo.IsTeam(Mode)) Arena.TeamSpawn(b.Team, Random.Range(0, 2), out pos, out rot);
                else Arena.FfaSpawnFarthest(b, out pos, out rot);
                b.Respawn(pos, rot);
            }
        }

        // ---------------------------------------------------------- pickups
        void UpdatePickups(float now)
        {
            uint mask = pickupMaskNv.Value;
            for (int i = 0; i < Arena.Pickups.Count; i++)
            {
                uint bit = 1u << i;
                var pk = Arena.Pickups[i];
                if ((mask & bit) == 0)
                {
                    if (now >= pickupRespawn[i]) mask |= bit;
                    continue;
                }
                foreach (var b in Brawler.All)
                {
                    if (b.IsDead || b.IsMob) continue;
                    Vector3 d = b.transform.position - pk.pos;
                    if (Mathf.Abs(d.y) > 2f) continue;
                    d.y = 0;
                    if (d.magnitude > 1.4f) continue;
                    if (pk.rage)
                    {
                        // rage crystal: the special is ready again right away
                        var cd = b.cdNv.Value;
                        if (now >= cd.ultReady) continue;
                        cd.ultReady = now;
                        b.cdNv.Value = cd;
                        pickupRespawn[i] = now + 25f;
                    }
                    else
                    {
                        if (b.Hp >= b.MaxHp - 1f) continue;
                        b.Heal(b, b.MaxHp * 0.4f, true);
                        pickupRespawn[i] = now + 16f;
                    }
                    mask &= ~bit;
                    Fx(FxId.Pickup, pk.pos + Vector3.up, Vector3.up, pk.rage ? 1 : 0, b.NetworkObjectId);
                    break;
                }
            }
            if (mask != pickupMaskNv.Value) pickupMaskNv.Value = mask;

            uint tmask = throwMaskNv.Value;
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                uint bit = 1u << i;
                if ((tmask & bit) == 0 && now >= throwRespawn[i]) tmask |= bit;
            }
            if (tmask != throwMaskNv.Value) throwMaskNv.Value = tmask;
            UpdateInteractables(now);
            UpdateKiosk(now);
        }

        public bool TryPickupThrowable(Brawler b, out byte kind)
        {
            kind = 0;
            if (Phase != MatchPhase.Playing) return false;
            uint tmask = throwMaskNv.Value;
            int best = -1;
            float bestD = 2.4f;
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                if ((tmask & (1u << i)) == 0) continue;
                Vector3 d = Arena.Throwables[i].pos - b.transform.position;
                if (Mathf.Abs(d.y) > 1.8f) continue;
                d.y = 0;
                if (d.magnitude < bestD) { bestD = d.magnitude; best = i; }
            }
            if (best < 0) return false;
            throwMaskNv.Value = tmask & ~(1u << best);
            throwRespawn[best] = Now + 14f;
            kind = Arena.Throwables[best].barrel ? (byte)2 : (byte)1;
            return true;
        }

        // ---------------------------------------------------------- KOTH
        void UpdateKoth(float dt)
        {
            int a = 0, bcount = 0;
            Vector3 c = Arena.KothCenter;
            foreach (var br in Brawler.All)
            {
                if (br.IsDead) continue;
                Vector3 d = br.transform.position - c;
                if (Mathf.Abs(d.y) > 3.5f) continue;
                d.y = 0;
                if (d.magnitude > GameConst.KothRadius) continue;
                if (br.Team == 0) a++; else if (br.Team == 1) bcount++;
            }
            bool contested = a > 0 && bcount > 0;
            kothContestedNv.Value = contested;
            float p = kothProgressNv.Value;
            int owner = kothOwnerNv.Value;
            if (!contested)
            {
                float rate = 0.22f;
                if (a > 0) p = Mathf.MoveTowards(p, 1f, rate * Mathf.Min(a, 3) * dt);
                else if (bcount > 0) p = Mathf.MoveTowards(p, -1f, rate * Mathf.Min(bcount, 3) * dt);
            }
            if (p >= 1f) owner = 0;
            else if (p <= -1f) owner = 1;
            else if ((owner == 0 && p <= 0) || (owner == 1 && p >= 0)) owner = -1;
            kothProgressNv.Value = p;
            if (owner != kothOwnerNv.Value)
            {
                kothOwnerNv.Value = owner;
                if (owner >= 0) AnnounceKey(2, owner.ToString(), (byte)(owner == 0 ? 3 : 4));
                else AnnounceKey(3, null, 0);
            }
            if (owner >= 0 && !contested)
            {
                kothScoreAcc += dt;
                while (kothScoreAcc >= 1f)
                {
                    kothScoreAcc -= 1f;
                    if (owner == 0) scoreANv.Value++; else scoreBNv.Value++;
                }
                CheckWin();
            }
        }

        // ============================================================ KILLS & SCORE
        public void OnKilled(Brawler victim, Brawler killer)
        {
            if (!IsServer) return;
            if (victim.IsMob) { OnMobKilled(victim, killer); return; }
            float now = Now;
            victim.respawnAtNv.Value = now + GameConst.RespawnDelay(Mode);
            UpdateRow(victim, r => { r.deaths++; return r; });
            streaks[victim] = 0;
            var assists = victim.recentAttackers.Where(kv => kv.Key != null && kv.Key != killer && now - kv.Value < 8f && kv.Key.Team != victim.Team)
                                                .Select(kv => kv.Key).ToList();
            foreach (var a in assists) UpdateRow(a, r => { r.assists++; return r; });
            byte streakCode = 0;
            if (Mode == GameMode.NightWatch) { downsThisWave++; AnnounceKey(8, victim.DisplayName, 1); }
            if (killer != null && killer != victim && !killer.IsMob)
            {
                NoteKill(victim, killer, !firstBlood);
                if (Mode == GameMode.SoulHarvest) AddScore(killer.Team, PlayerPoints);
                UpdateRow(killer, r => { r.kills++; return r; });
                if (Mode == GameMode.TeamDeathmatch)
                {
                    if (killer.Team == 0) scoreANv.Value++; else scoreBNv.Value++;
                }
                streaks.TryGetValue(killer, out int s);
                streaks[killer] = ++s;
                lastKillTime.TryGetValue(killer, out float lk);
                multi.TryGetValue(killer, out int m);
                m = now - lk < 4f ? m + 1 : 1;
                multi[killer] = m;
                lastKillTime[killer] = now;
                if (!firstBlood) { firstBlood = true; streakCode = 1; }
                if (m == 2) streakCode = 2;
                else if (m == 3) streakCode = 3;
                else if (m >= 4) streakCode = 4;
                else if (s == 5) streakCode = 5;
            }
            KillRpc(victim.NetworkObjectId, killer != null ? killer.NetworkObjectId : ulong.MaxValue, victim.nameNv.Value,
                    killer != null ? killer.nameNv.Value : new FixedString32Bytes(""), victim.heroNv.Value,
                    killer != null ? killer.heroNv.Value : (byte)255, victim.teamNv.Value, killer != null ? killer.teamNv.Value : (byte)255, streakCode);
            CheckWin();
        }

        void CheckWin()
        {
            if (Phase != MatchPhase.Playing || Mode == GameMode.NightWatch) return;
            int limit = GameConst.KillLimit(Mode);
            if (Mode == GameMode.FreeForAll)
            {
                foreach (var r in rows) if (r.kills >= limit) { EndMatch(); return; }
            }
            else if (scoreANv.Value >= limit || scoreBNv.Value >= limit) EndMatch();
        }

        void EndMatch(int forced = -2)
        {
            if (Phase != MatchPhase.Playing) return;
            int winner = -1;
            if (forced != -2) winner = forced;
            else if (Mode == GameMode.FreeForAll)
            {
                int best = -1, bestK = -1; bool tie = false;
                foreach (var r in rows)
                {
                    if (r.kills > bestK) { bestK = r.kills; best = r.team; tie = false; }
                    else if (r.kills == bestK) tie = true;
                }
                winner = tie ? -1 : best;
            }
            else
            {
                if (scoreANv.Value > scoreBNv.Value) winner = 0;
                else if (scoreBNv.Value > scoreANv.Value) winner = 1;
            }
            winnerNv.Value = winner;
            AwardMedals(winner);
            // MVP: kills*3 + assists + damage/150 (+healing/150)
            int mvp = -1; float bestScore = -1;
            foreach (var r in rows)
            {
                float sc = r.kills * 3 + r.assists + r.slays * 0.6f + r.revives * 2.5f + r.damage / 150f + r.healing / 150f - r.deaths * 0.5f;
                if (sc > bestScore) { bestScore = sc; mvp = r.slot; }
            }
            mvpSlotNv.Value = mvp;
            phaseNv.Value = (byte)MatchPhase.Ended;
            phaseEndNv.Value = Now + GameConst.EndScreenTime;
            foreach (var b in Brawler.All)
            {
                b.SetFrozen(true);
                if (!b.IsDead && (b.Team == winner)) b.SetAnim(ActId.Victory, 10f);
            }
        }

        public void ForceEnd() { if (IsServer && Phase == MatchPhase.Playing) EndMatch(Mode == GameMode.NightWatch ? GameConst.HordeTeam : -2); }

        delegate ScoreRow RowFn(ScoreRow r);

        void UpdateRow(Brawler b, RowFn fn)
        {
            if (b == null) return;
            int slot = b.slotNv.Value;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].slot == slot)
                {
                    rows[i] = fn(rows[i]);
                    return;
                }
            }
        }

        readonly Dictionary<int, float> dmgAcc = new Dictionary<int, float>();
        readonly Dictionary<int, float> healAcc = new Dictionary<int, float>();

        public void AddDamageStat(Brawler src, float amount)
        {
            CountCombo(src);
            int s = src.slotNv.Value;
            dmgAcc.TryGetValue(s, out float v);
            v += amount;
            if (v >= 10f)
            {
                int add = (int)v;
                v -= add;
                UpdateRow(src, r => { r.damage += add; return r; });
            }
            dmgAcc[s] = v;
        }

        public void AddHealStat(Brawler src, float amount)
        {
            int s = src.slotNv.Value;
            healAcc.TryGetValue(s, out float v);
            v += amount;
            if (v >= 10f)
            {
                int add = (int)v;
                v -= add;
                UpdateRow(src, r => { r.healing += add; return r; });
            }
            healAcc[s] = v;
        }

        public ScoreRow? RowFor(int slot)
        {
            foreach (var r in rows) if (r.slot == slot) return r;
            return null;
        }

        public void UltReady(Brawler b) { }

        public static Brawler FindBrawler(ulong netId)
        {
            foreach (var b in Brawler.All) if (b.NetworkObjectId == netId) return b;
            return null;
        }

        public static Brawler FindByController(ulong clientId)
        {
            foreach (var b in Brawler.All) if (!b.IsBot && b.controllerNv.Value == clientId) return b;
            return null;
        }

        public static Brawler Local
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsListening && !nm.IsClient) return null;
                foreach (var b in Brawler.All) if (b.IsLocalControlled) return b;
                return null;
            }
        }
    }
}
