using UnityEngine;

namespace Ruckus
{
    public enum HeroId : byte { Tokmak = 0, Voltaj = 1, Siren = 2 }
    public enum GameMode : byte { TeamDeathmatch = 0, FreeForAll = 1, KingOfTheHill = 2 }
    public enum MatchPhase : byte { Lobby = 0, Countdown = 1, Playing = 2, Ended = 3 }
    public enum BotDifficulty : byte { Easy = 0, Normal = 1, Hard = 2 }

    /// <summary>Animation / action ids replicated to clients.</summary>
    public enum ActId : byte
    {
        None = 0, Light1, Light2, Light3, HeavyCharge, HeavyRelease, JumpAttack, Shoot, ShootHeavy,
        Dash, Hit, Knockdown, Stun, Grabbed, PickUp, Throw, CastQ, CastE, CastR, Victory, Death, Spawn
    }

    public enum FxId : byte
    {
        HitSpark, HitBig, Block, GuardBreak, Slam, Shockwave, Dust, Blink, Smoke, Explosion, Lightning, ZapHit,
        Heal, PaintSplash, Death, Respawn, Pickup, Grab, Throw, CrateBreak, Uppercut, KO, Charge, UltCast,
        Swing, SwingHeavy, Jump, Land, Dash, StormStrike, Spin, MuzzleZap, MuzzlePaint, Footstep
    }

    public enum ProjType : byte { VoltBolt, VoltBoltBig, VoltBeam, VoltOrb, NovaBlob, NovaBomb, NovaGrenade, Crate, Barrel, Baseball, BigBall }
    public enum ZoneType : byte { VexSmoke, VoltStorm, NovaGoo, NovaFestival, GranitQuake, Fire }

    [System.Flags]
    public enum BFlags : ushort
    {
        None = 0, Dead = 1, Blocking = 2, Stunned = 4, Knocked = 8, Invisible = 16, Slowed = 32, SuperArmor = 64,
        Grounded = 128, Charging = 256, Grabbed = 512, Invuln = 1024, Hasted = 2048, Frozen = 4096, Healing = 8192,
        CcImmune = 16384, UltActive = 32768
    }

    public static class Layers
    {
        public const int Env = 6;
        public const int Brawler = 7;
        public const int Pickup = 8;
        public const int EnvMask = 1 << Env;
        public const int BrawlerMask = 1 << Brawler;
        public const int AimMask = EnvMask | BrawlerMask;
    }

    public static class GameConst
    {
        public const string Version = "3.0";
        public const string Title = "GRAVEMOSH";
        public const int MaxPlayers = 4;
        public const int TeamSize = 2;
        public const int HeroCount = 3;
        public const ushort DefaultPort = 7777;
        /// <summary>Steam App ID. 480 is Valve's public test app (Spacewar) until GRAVEMOSH has its own.</summary>
        public const uint SteamAppId = 480;
        public const float Gravity = -26f;
        public const float JumpVelocity = 9.2f;
        public const float MaxStamina = 100f;
        public const float EvadeCost = 30f;
        public const float SprintMul = 1.6f;
        /// <summary>Stamina per second while sprinting (Ctrl held).</summary>
        public const float SprintCost = 18f;
        /// <summary>Speed a jump out of a roll carries on through the air (Deadlock-style dash-jump).</summary>
        public const float DashJumpCarry = 7.5f;
        public const float MatchLength = 300f;
        public const float CountdownTime = 4f;
        public const float EndScreenTime = 10f;
        public const float KothRadius = 6.2f;
        public const float SpawnShield = 2.0f;
        public const ulong BotController = ulong.MaxValue;

        public static int KillLimit(GameMode m) => m == GameMode.TeamDeathmatch ? 12 : m == GameMode.FreeForAll ? 12 : 100;
        public static float RespawnDelay(GameMode m) => m == GameMode.FreeForAll ? 3.5f : m == GameMode.KingOfTheHill ? 5.5f : 5f;
    }

    public class AbilityInfo
    {
        public string key, icon;
        public LStr name, desc;
        public float cooldown;
        // numbers the lobby shows as glyph chips (0 = not shown)
        public float dmg, dmgMax, stun, stunMax, range, charge;
        public int hits;
        public bool knock;
        public AbilityInfo(string key, LStr name, float cd, string icon, LStr desc)
        { this.key = key; this.name = name; this.cooldown = cd; this.icon = icon; this.desc = desc; }
    }

    public class HeroDef
    {
        public HeroId id;
        public string name;
        public LStr title, role, desc;
        public Color color, color2;
        public float maxHp, speed, armor, radius, height;
        public bool ranged, doubleJump;
        // 1..5 gauges in the lobby
        public int statPower, statRange, statStun;
        public AbilityInfo passive, light, skill, shift, ult;
    }

    /// <summary>Class kits follow Brawl Busters / ZombiRock: the drummer plays like the Blitzer / Forvet (slow, heavy,
    /// stunning), the guitarist like the Rocker (fast, wide 4-hit string, stun beam, charged blast), the slugger like the
    /// Slugger (2-hit bat, guided balls, huge guided ball). Shift rolls (once in the air too), Ctrl held sprints; LMB after either is the
    /// hero's own signature attack.</summary>
    public static class HeroDB
    {
        static LStr L(string en, string tr) => new LStr(en, tr);

        static AbilityInfo Shift(LStr name, LStr what, float dmg) => new AbilityInfo("SHIFT", name, 0, "Evade",
            L("Shift: roll (dodges hits, breaks a stun); Space during it: a long dash-jump. Roll, then LMB: " + what.en + " Roll through a hit on time + LMB: COUNTER. Ctrl + LMB while running: a short dash strike that pops them into the air.",
              "Shift: yuvarlan (vuruş savuşturur, sersemlemeyi kırar); bu sırada Space: uzun atılma zıplayışı. Yuvarlan, ardından sol tık: " + what.tr + " Vuruşun içinden tam zamanında yuvarlan + sol tık: KONTRA. Ctrl ile koşarken sol tık: kısa atılıp rakibi havaya kaldıran vuruş."))
            { dmg = dmg, knock = true };

        public static readonly HeroDef[] All =
        {
            new HeroDef
            {
                id = HeroId.Tokmak, name = "TOKMAK", title = L("The Drummer", "Davulcu"), role = L("TANK", "TANK"),
                desc = L("Slowest swings, heaviest hits. Every hit stuns.", "En yavaş savuruş, en ağır vuruş. Her vuruşu sersemletir."),
                color = Hex("e0203a"), color2 = Hex("ddd3c0"), maxHp = 1150, speed = 6.3f, armor = 0.1f, radius = 0.6f, height = 2.25f, doubleJump = true,
                statPower = 5, statRange = 2, statStun = 5,
                passive = new AbilityInfo("P", L("Drum Heart", "Davul Yüreği"), 0, "P",
                    L("Most health (1150) and armor of the band. Built to stand in the middle of the fight.", "Gruptaki en çok can (1150) ve zırh. Kavganın ortasında durmak için yapılmış.")),
                light = new AbilityInfo("LMB", L("Stick Combo", "Baget Serisi"), 0, "L",
                    L("One click: the right stick locks them, the left one always follows. If they stay, click again: a slow overhead with a short stun that guarantees nothing. Hold to keep swinging.",
                      "Tek tık: sağ baget kilitler, sol baget kesin gelir. Rakip kaçmazsa yine tık: yavaş tepeden vuruş, kısa sersemletir ama devamını garantilemez. Basılı tut: vurmaya devam eder."))
                        { hits = 3, dmg = 75, dmgMax = 100, stun = 0.3f, stunMax = 0.75f, range = 3.8f },
                skill = new AbilityInfo("RMB", L("Ground Beat", "Yer Sarsıntısı"), 2.2f, "S",
                    L("Hops forward and slams both sticks into the floor: 3.8 m around is stunned 0.6 s and the quake runs 6.5 m ahead. 1.8x on floored enemies.",
                      "Öne sıçrayıp iki bageti yere çakar: 3.8 m çevresi 0.6 sn sersemler, sarsıntı önünde 6.5 m ilerler. Yerde yatana 1.8 kat."))
                        { dmg = 55, stun = 0.6f, range = 6.5f },
                shift = Shift(L("Shoulder Charge", "Omuz Daldırma"), L("a shoulder charge that throws everyone in his path.", "yolundakileri fırlatan omuz daldırması."), 70),
                ult = new AbilityInfo("R", L("Final Beat", "Son Davul"), 7, "R",
                    L("R: charges 1 s (a hit stops it), then lunges and slams: everyone within 3.8 m is thrown. Can't be stopped once it fires.",
                      "R: 1 sn dolar (vurulursan kesilir), sonra ileri atılıp çakar: 3.8 m içindeki herkes fırlar. Çıktıktan sonra durdurulamaz."))
                        { dmg = 170, range = 3.8f, charge = 1.0f, knock = true },
            },
            new HeroDef
            {
                id = HeroId.Voltaj, name = "VOLTAJ", title = L("The Guitarist", "Gitarist"), role = L("FIGHTER", "SAVAŞÇI"),
                desc = L("Fastest on foot. Wide swings, stunning lightning.", "En hızlı koşan. Geniş savuruş, sersemleten şimşek."),
                color = Hex("8fe3ff"), color2 = Hex("ddd3c0"), maxHp = 880, speed = 6.9f, armor = 0.05f, radius = 0.45f, height = 2.0f,
                statPower = 3, statRange = 4, statStun = 4,
                passive = new AbilityInfo("P", L("Widest Reach", "Geniş Kavis"), 0, "P",
                    L("Fastest runner. His swings hit everyone in a wide arc in front of him.", "En hızlı koşan. Savuruşları önündeki geniş yaydaki herkese değer.")),
                light = new AbilityInfo("LMB", L("Guitar Combo", "Gitar Serisi"), 0, "L",
                    L("4 wide hits in pairs. One click: right locks them, left always follows. If they stay, click again: right locks, the spinning 4th flings them. Hold to keep swinging.",
                      "İkişer ikişer 4 geniş vuruş. Tek tık: sağdan kilitler, soldan kesin gelir. Rakip kaçmazsa yine tık: sağdan kilitler, dönen 4. vuruş fırlatır. Basılı tut: devam eder."))
                        { hits = 4, dmg = 40, dmgMax = 75, stun = 0.4f, stunMax = 0.75f, range = 4f, knock = true },
                skill = new AbilityInfo("RMB", L("Lightning Lick", "Yıldırım Solosu"), 2.2f, "S",
                    L("A wide 6.5 m lightning burst ahead: everyone it touches is stunned for 0.9 s. Breaks a charging special.",
                      "Önüne 6.5 m geniş şimşek: değdiği herkes 0.9 sn sersemler. Şarj edilen özel saldırıyı keser."))
                        { dmg = 40, stun = 0.9f, range = 6.5f },
                shift = Shift(L("Knee Slide", "Diz Kayması"), L("slides in on his knees and swings the guitar up, launching them.", "dizlerinin üstünde kayıp gitarı yukarı savurur, rakibi havaya kaldırır."), 65),
                ult = new AbilityInfo("R", L("Sonic Boom", "Sonik Patlama"), 6.5f, "R",
                    L("R: charges 1.1 s, then blasts everyone within 5.2 m away. Getting hit while charging cancels it.",
                      "R: 1.1 sn dolar, sonra 5.2 m içindeki herkesi savurur. Dolarken vurulursan iptal olur."))
                        { dmg = 150, range = 5.2f, charge = 1.1f, knock = true },
            },
            new HeroDef
            {
                id = HeroId.Siren, name = "SIREN", title = L("The Slugger", "Beyzbolcu"), role = L("RANGED", "NİŞANCI"),
                desc = L("Guided balls from afar; a home-run swing up close.", "Uzaktan güdümlü toplar, yakında home-run savuruşu."),
                color = Hex("a77bff"), color2 = Hex("ddd3c0"), maxHp = 720, speed = 5.8f, armor = 0f, radius = 0.42f, height = 1.95f, ranged = true,
                statPower = 4, statRange = 5, statStun = 2,
                passive = new AbilityInfo("P", L("Guided", "Güdümlü"), 0, "P",
                    L("Her balls curve toward the enemy you aim at. Least health (720), slowest feet.", "Topları nişan aldığın düşmana kendiliğinden döner. En az can (720), en yavaş.")),
                light = new AbilityInfo("LMB", L("Bat Swing", "Sopa"), 0, "L",
                    L("One click, 2 swings: the right one locks them, the left backhand always follows and sends them flying. Hold to keep swinging.",
                      "Tek tık, 2 savuruş: sağdan gelen kilitler, soldan gelen kesin gelir ve rakibi uçurur. Basılı tut: devam eder."))
                        { hits = 2, dmg = 55, dmgMax = 90, stun = 0.8f, range = 3.8f, knock = true },
                skill = new AbilityInfo("RMB", L("Trinity Ball", "Üçlü Top"), 2f, "S",
                    L("Bats 3 guided baseballs (28 m). Each one stuns briefly.", "Sopayla 3 güdümlü top vurur (28 m). Her biri kısa sersemletir."))
                        { hits = 3, dmg = 30, stun = 0.25f, range = 28f },
                shift = Shift(L("Home Run", "Home Run"), L("a full spinning swing that sends them flying far away.", "dönerek tam savuruş, rakibi çok uzağa fırlatır."), 80),
                ult = new AbilityInfo("R", L("Grand Slam", "Büyük Vuruş"), 8, "R",
                    L("R: charges 0.85 s, then bats a huge guided ball. It explodes 4 m wide and throws everyone.",
                      "R: 0.85 sn dolar, sonra dev güdümlü top vurur. 4 m patlar, herkesi fırlatır."))
                        { dmg = 160, range = 35f, charge = 0.85f, knock = true },
            },
        };

        public static HeroDef Get(HeroId id) => All[(int)id];
        public static HeroDef Get(int id) => All[Mathf.Clamp(id, 0, All.Length - 1)];

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }
    }

    public static class TeamInfo
    {
        public static readonly Color A = new Color(0.86f, 0.12f, 0.2f);
        public static readonly Color B = new Color(0.66f, 0.8f, 0.96f);
        public static Color Of(int team) => team == 0 ? A : team == 1 ? B : FfaColor(team);
        public static string Name(int team) => team == 0 ? Loc.S("CRIMSON", "KIZIL") : team == 1 ? Loc.S("FROST", "AYAZ") : Loc.S("SOLO", "SERBEST");
        public static Color FfaColor(int t) => Color.HSVToRGB(((t * 0.137f) % 1f), 0.7f, 1f);
        public static Color Ally = new Color(0.62f, 0.8f, 1f);
        public static Color Enemy = new Color(1f, 0.18f, 0.24f);
    }

    public static class ModeInfo
    {
        public static string Name(GameMode m) => m == GameMode.TeamDeathmatch ? Loc.S("2V2 KILL RACE", "2'YE 2 LEŞ YARIŞI")
                                               : m == GameMode.FreeForAll ? Loc.S("FREE FOR ALL", "HERKES KENDİNE") : Loc.S("KING OF THE HILL", "KRAL TEPESİ");
        public static string Desc(GameMode m) => m == GameMode.TeamDeathmatch
            ? Loc.S("Two teams of two. First team to 12 kills wins.", "İki kişilik iki takım. İlk 12 leşe ulaşan takım kazanır.")
            : m == GameMode.FreeForAll ? Loc.S("Everyone for themselves. First to 12 kills wins.", "Herkes herkese karşı. İlk 12 leşi alan kazanır.")
            : Loc.S("Hold the zone. First team to 100 points wins.", "Bölgeyi tut. İlk 100 puana ulaşan takım kazanır.");
        public static bool IsTeam(GameMode m) => m != GameMode.FreeForAll;
    }

    public static class BotNames
    {
        public static readonly string[] Names =
        {
            "Raven", "Grimm", "Crow", "Hex", "Mort", "Bane", "Shade", "Rook", "Wraith", "Ember",
            "Onyx", "Dusk", "Thorn", "Ghoul", "Nyx", "Rust", "Fang", "Cinder", "Lilith", "Vlad"
        };
    }
}
