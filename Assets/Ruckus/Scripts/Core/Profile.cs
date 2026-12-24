using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ruckus
{
    [Serializable]
    public class HeroRecord
    {
        public int matches, wins, kills, deaths, assists, damage, healing, mvps, masteryXp;
        public int skin, head, back;
    }

    [Serializable]
    public class MatchRecord
    {
        public int hero, result; // result: 1 win, 0 draw, -1 loss
        public int kills, deaths, assists, damage, healing, rpDelta, xp;
        public bool mvp;
        public long time;
    }

    [Serializable]
    public class PlayerProfile
    {
        public int level = 1, xp, rp, peakRp;
        public int matches, wins, losses, draws, kills, deaths, assists, mvps, winStreak, bestWinStreak;
        public long damage, healing;
        public int title;
        // the dead: kills, nights survived, most stars in one night
        public int slays, nights, nightWins, bestStars;
        public HeroRecord[] heroes = new HeroRecord[0];
        public List<MatchRecord> recent = new List<MatchRecord>();
    }

    /// <summary>Result of recording a match, shown on the end screen.</summary>
    public struct MatchReward
    {
        public bool valid;
        public int xp, rpDelta, oldRp, newRp, oldLevel, newLevel, masteryLevelUp;
        public bool rankUp, rankDown;
        public bool night; // Night Watch: experience only, no league points
    }

    /// <summary>Local player profile: level, league (RP), lifetime stats, per-hero mastery, last matches, titles, equipped looks.</summary>
    public static class Profile
    {
        public static PlayerProfile P = new PlayerProfile();
        // auto-test runs keep their own file, so they never touch the player's profile
        static string PathFile => System.IO.Path.Combine(Application.persistentDataPath, Game.TestRun ? "profile_autotest.json" : "profile.json");

        // ---------------------------------------------------------------- league
        public const int TierSize = 300, DivSize = 100, TopTier = 6;
        static readonly LStr[] tierNames =
        {
            new LStr("Grave", "Mezar"), new LStr("Bone", "Kemik"), new LStr("Iron", "Demir"), new LStr("Silver", "Gümüş"),
            new LStr("Gold", "Altın"), new LStr("Obsidian", "Obsidyen"), new LStr("Crimson Crown", "Kızıl Taç"),
        };
        public static readonly Color[] TierColors =
        {
            new Color(0.55f, 0.6f, 0.55f), new Color(0.88f, 0.83f, 0.7f), new Color(0.6f, 0.63f, 0.7f), new Color(0.82f, 0.88f, 0.96f),
            new Color(1f, 0.78f, 0.3f), new Color(0.62f, 0.4f, 0.95f), new Color(0.95f, 0.15f, 0.25f),
        };

        public static int Tier(int rp) => Mathf.Clamp(rp / TierSize, 0, TopTier);
        public static int Division(int rp) => Tier(rp) >= TopTier ? 0 : 3 - Mathf.Clamp((rp % TierSize) / DivSize, 0, 2); // 3,2,1
        public static int DivProgress(int rp) => Tier(rp) >= TopTier ? rp - TopTier * TierSize : rp % DivSize;
        public static string TierName(int tier) => Loc.Up(tierNames[Mathf.Clamp(tier, 0, TopTier)]);
        public static string RankName(int rp)
        {
            int t = Tier(rp);
            if (t >= TopTier) return TierName(t);
            return TierName(t) + " " + new[] { "", "I", "II", "III" }[Division(rp)];
        }
        public static int BestTier => Tier(Mathf.Max(P.rp, P.peakRp));

        // ---------------------------------------------------------------- levels
        public static int XpToNext(int level) => 250 + level * 100;
        public static readonly int[] MasteryThresholds = { 0, 300, 800, 1600, 3000, 5000, 8000 };
        public static int MasteryLevel(int xp)
        {
            int l = 1;
            for (int i = 1; i < MasteryThresholds.Length; i++) if (xp >= MasteryThresholds[i]) l = i + 1;
            return l;
        }

        // ---------------------------------------------------------------- titles
        public struct Title { public LStr name; public Func<PlayerProfile, bool> unlocked; public LStr how; }
        public static readonly Title[] Titles =
        {
            new Title { name = new LStr("Fresh Meat", "Taze Et"), unlocked = p => true, how = new LStr("Default", "Başlangıç") },
            new Title { name = new LStr("Headbanger", "Kafa Sallayan"), unlocked = p => p.wins >= 5, how = new LStr("Win 5 matches", "5 maç kazan") },
            new Title { name = new LStr("Pit Boss", "Pit Patronu"), unlocked = p => p.kills >= 50, how = new LStr("50 knockouts", "50 nakavt") },
            new Title { name = new LStr("Encore Hunter", "Bis Avcısı"), unlocked = p => p.mvps >= 5, how = new LStr("Be MVP 5 times", "5 kez MVP ol") },
            new Title { name = new LStr("Unbroken", "Kırılmaz"), unlocked = p => p.bestWinStreak >= 5, how = new LStr("5 win streak", "5 galibiyet serisi") },
            new Title { name = new LStr("Crypt Keeper", "Mahzen Bekçisi"), unlocked = p => p.level >= 10, how = new LStr("Reach level 10", "10. seviyeye ulaş") },
            new Title { name = new LStr("Stage Tyrant", "Sahne Zorbası"), unlocked = p => Tier(Mathf.Max(p.rp, p.peakRp)) >= 4, how = new LStr("Reach Gold", "Altın'a ulaş") },
            new Title { name = new LStr("Crimson Sovereign", "Kızıl Hükümdar"), unlocked = p => Tier(Mathf.Max(p.rp, p.peakRp)) >= TopTier, how = new LStr("Reach Crimson Crown", "Kızıl Taç'a ulaş") },
            new Title { name = new LStr("Gravedigger", "Mezar Kazıcı"), unlocked = p => p.slays >= 250, how = new LStr("Put down 250 zombies", "250 zombi indir") },
            new Title { name = new LStr("Night Watchman", "Gece Bekçisi"), unlocked = p => p.nightWins >= 3, how = new LStr("Survive 3 nights", "3 geceyi atlat") },
        };
        public static string TitleName => Titles[Mathf.Clamp(P.title, 0, Titles.Length - 1)].name;

        // ---------------------------------------------------------------- derived stats
        public static float WinRate => P.matches > 0 ? (float)P.wins / P.matches : 0f;
        public static float Kda => (P.kills + P.assists) / (float)Mathf.Max(1, P.deaths);
        public static HeroRecord Hero(int h)
        {
            Ensure();
            return P.heroes[Mathf.Clamp(h, 0, P.heroes.Length - 1)];
        }
        public static ushort LooksFor(int h)
        {
            var r = Hero(h);
            return Cosmetics.Pack(r.skin, r.head, r.back);
        }

        static void Ensure()
        {
            if (P.heroes == null || P.heroes.Length < GameConst.HeroCount)
            {
                var old = P.heroes ?? new HeroRecord[0];
                P.heroes = new HeroRecord[GameConst.HeroCount];
                for (int i = 0; i < P.heroes.Length; i++) P.heroes[i] = i < old.Length && old[i] != null ? old[i] : new HeroRecord();
            }
            if (P.recent == null) P.recent = new List<MatchRecord>();
            P.level = Mathf.Max(1, P.level);
        }

        // ---------------------------------------------------------------- persistence
        public static void Load()
        {
            try
            {
                if (File.Exists(PathFile)) P = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(PathFile)) ?? new PlayerProfile();
            }
            catch (Exception e) { Debug.LogWarning("[Ruckus] profile load: " + e.Message); P = new PlayerProfile(); }
            Ensure();
        }

        public static void Save()
        {
            try { File.WriteAllText(PathFile, JsonUtility.ToJson(P, true)); }
            catch (Exception e) { Debug.LogWarning("[Ruckus] profile save: " + e.Message); }
        }

        // ---------------------------------------------------------------- recording
        /// <summary>Night Watch: played with your friends against the dead, so it moves the level and the mastery, not the league.</summary>
        public static MatchReward RecordNight(ScoreRow me, bool won, bool mvp, int stars)
        {
            Ensure();
            var rw = new MatchReward { valid = true, night = true, oldRp = P.rp, newRp = P.rp, oldLevel = P.level };
            int xp = 40 + me.slays * 3 + me.revives * 15 + stars * 10 + (won ? 120 : 0) + (mvp ? 40 : 0) + MedalInfo.Count(me.medals) * 15;
            P.nights++;
            if (won) P.nightWins++;
            P.bestStars = Mathf.Max(P.bestStars, stars);
            P.slays += me.slays;
            P.damage += me.damage; P.healing += me.healing;
            if (mvp) P.mvps++;
            GainXp(ref rw, Hero(me.hero), xp);
            Save();
            Debug.Log($"[Ruckus] profile: night won={won} stars={stars} xp+{xp} lvl {P.level}");
            return rw;
        }

        static void GainXp(ref MatchReward rw, HeroRecord hr, int xp)
        {
            int oldMastery = MasteryLevel(hr.masteryXp);
            hr.masteryXp += xp;
            rw.masteryLevelUp = MasteryLevel(hr.masteryXp) > oldMastery ? MasteryLevel(hr.masteryXp) : 0;
            P.xp += xp;
            while (P.xp >= XpToNext(P.level)) { P.xp -= XpToNext(P.level); P.level++; }
            rw.xp = xp;
            rw.newLevel = P.level;
        }

        public static MatchReward Record(ScoreRow me, int result, bool mvp, bool vsBots, BotDifficulty diff, int teamKills, int enemyKills)
        {
            Ensure();
            var rw = new MatchReward { valid = true, oldRp = P.rp, oldLevel = P.level };
            // XP: show up, fight, win
            int xp = 100 + me.kills * 20 + me.assists * 10 + (result > 0 ? 100 : result == 0 ? 40 : 0) + (mvp ? 50 : 0);
            xp += Mathf.Min(60, (me.damage + me.healing) / 50);
            xp += me.slays * 3 + MedalInfo.Count(me.medals) * 15;
            // league points: win/loss with a performance nudge; bots give less (more on hard)
            float scale = vsBots ? (diff == BotDifficulty.Easy ? 0.5f : diff == BotDifficulty.Hard ? 1.3f : 1f) : 1f;
            int rp = result > 0 ? 25 : result < 0 ? -18 : 3;
            if (mvp) rp += result > 0 ? 5 : 4;               // MVP on a loss softens it
            if (result > 0 && enemyKills == 0) rp += 3;       // flawless
            rp = Mathf.RoundToInt(rp * scale);
            if (P.rp < 300 && rp < 0) rp = Mathf.RoundToInt(rp * 0.5f); // gentle in the first tier
            int before = Tier(P.rp);
            P.rp = Mathf.Max(0, P.rp + rp);
            P.peakRp = Mathf.Max(P.peakRp, P.rp);
            rw.rpDelta = P.rp - rw.oldRp;
            rw.newRp = P.rp;
            rw.rankUp = Tier(P.rp) > before || (Tier(P.rp) == before && Division(P.rp) < Division(rw.oldRp));
            rw.rankDown = Tier(P.rp) < before || (Tier(P.rp) == before && Division(P.rp) > Division(rw.oldRp));

            P.matches++;
            if (result > 0) { P.wins++; P.winStreak++; P.bestWinStreak = Mathf.Max(P.bestWinStreak, P.winStreak); }
            else { P.winStreak = 0; if (result < 0) P.losses++; else P.draws++; }
            P.kills += me.kills; P.deaths += me.deaths; P.assists += me.assists;
            P.damage += me.damage; P.healing += me.healing;
            P.slays += me.slays;
            if (mvp) P.mvps++;

            var hr = Hero(me.hero);
            hr.matches++; if (result > 0) hr.wins++;
            hr.kills += me.kills; hr.deaths += me.deaths; hr.assists += me.assists;
            hr.damage += me.damage; hr.healing += me.healing;
            if (mvp) hr.mvps++;
            GainXp(ref rw, hr, xp);

            P.recent.Insert(0, new MatchRecord
            {
                hero = me.hero, result = result, kills = me.kills, deaths = me.deaths, assists = me.assists,
                damage = me.damage, healing = me.healing, rpDelta = rw.rpDelta, xp = xp, mvp = mvp, time = DateTime.UtcNow.Ticks
            });
            while (P.recent.Count > 10) P.recent.RemoveAt(P.recent.Count - 1);
            Save();
            Debug.Log($"[Ruckus] profile: result={result} xp+{xp} rp{rw.rpDelta:+0;-0;0} -> {RankName(P.rp)} lvl {P.level}");
            return rw;
        }
    }
}
