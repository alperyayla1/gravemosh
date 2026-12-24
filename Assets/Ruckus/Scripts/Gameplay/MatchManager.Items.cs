using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>E-key arena items (amp stacks, braziers), ultimate banners and localized announcements.</summary>
    public partial class MatchManager
    {
        public const float InteractRange = 2.8f;
        public const float AmpCooldown = 25f, BrazierCooldown = 30f;

        public NetworkVariable<uint> interactMaskNv = new NetworkVariable<uint>(0xFFFFFFFF);
        readonly float[] interactReady = new float[32];

        void ResetInteractables()
        {
            interactMaskNv.Value = 0xFFFFFFFF;
            System.Array.Clear(interactReady, 0, interactReady.Length);
        }

        void UpdateInteractables(float now)
        {
            uint m = interactMaskNv.Value;
            for (int i = 0; i < Arena.Interactables.Count; i++)
            {
                uint bit = 1u << i;
                if ((m & bit) == 0 && now >= interactReady[i]) m |= bit;
            }
            if (m != interactMaskNv.Value) interactMaskNv.Value = m;
        }

        public bool TryUseInteractable(Brawler b)
        {
            if (!IsServer || Phase != MatchPhase.Playing) return false;
            uint mask = interactMaskNv.Value;
            int best = -1;
            float bd = InteractRange;
            for (int i = 0; i < Arena.Interactables.Count; i++)
            {
                if ((mask & (1u << i)) == 0) continue;
                Vector3 d = Arena.Interactables[i].pos - b.transform.position;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0;
                if (d.magnitude < bd) { bd = d.magnitude; best = i; }
            }
            if (best < 0) return false;
            var spot = Arena.Interactables[best];
            float now = Now;
            interactMaskNv.Value = mask & ~(1u << best);
            interactReady[best] = now + (spot.kind == 0 ? AmpCooldown : BrazierCooldown);
            var use = new Act(ActId.Throw, 0.4f) { moveMul = 0.2f, faceAim = spot.kind == 1 };
            b.StartAct(use);
            if (spot.kind == 0)
            {
                // feedback blast: knocks enemies away from the amp
                Vector3 c = spot.pos + Vector3.up * 1.0f;
                b.Fx(FxId.Shockwave, spot.pos, Vector3.up, 6.5f);
                b.Fx(FxId.Explosion, c, Vector3.up, 2.2f);
                foreach (var t in new List<Brawler>(Combat.Radius(b, spot.pos, 6.5f)))
                {
                    var d = DamageInfo.Make(60, HitKind.Explosion, 16, 0.3f, false, 4f, FxId.HitBig);
                    d.dirOverride = Combat.FlatDir(spot.pos, t.transform.position, b.Forward);
                    t.ReceiveHit(b, d, t.Chest);
                }
            }
            else
            {
                // kicked brazier: burning coals spill in front of the kicker
                Vector3 dir = b.AimFlatDir();
                Vector3 c = spot.pos + dir * 3.0f;
                if (Physics.Raycast(c + Vector3.up * 3f, Vector3.down, out var hit, 8f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) c = hit.point;
                b.Fx(FxId.Explosion, c + Vector3.up * 0.4f, Vector3.up, 2.6f);
                foreach (var t in new List<Brawler>(Combat.Radius(b, c, 2.8f)))
                {
                    var d = DamageInfo.Make(40, HitKind.Explosion, 6, 0.25f, false, 2f, FxId.HitBig);
                    d.dirOverride = Combat.FlatDir(c, t.transform.position, dir);
                    t.ReceiveHit(b, d, t.Chest);
                }
                Zones.Spawn(b, ZoneType.Fire, c, 2.8f, 5f, 0.5f, z =>
                {
                    foreach (var t in new List<Brawler>(Combat.Radius(b, z.pos, z.radius)))
                        t.ReceiveHit(b, DamageInfo.Make(16, HitKind.Zone, 0, 0, false, 0, FxId.HitSpark).WithSlow(0.8f, 0.6f), t.Chest);
                });
            }
            return true;
        }

        // ---------------------------------------------------------------- ultimate banner
        public void UltCastBanner(Brawler b)
        {
            if (!IsServer || b == null) return;
            UltBannerRpc(b.NetworkObjectId, b.heroNv.Value, b.teamNv.Value);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void UltBannerRpc(ulong id, byte hero, byte team)
        {
            GameUI.I?.UltBanner(FindBrawler(id), (HeroId)hero, team);
        }

        // ---------------------------------------------------------------- localized announcements
        /// <summary>key: 0 player joined (arg = name), 1 fight start, 2 zone taken (arg = team), 3 zone neutral,
        /// 4 wave (arg = n/total), 5 wave clear (arg = stars), 6 boss, 7 encore, 8 down (name), 9 back up (name), 11 boss down (name),
        /// 12 booth open (boost), 13 booth broken (team:boost), 14 the dead rage</summary>
        public void AnnounceKey(byte key, string arg, byte style)
        {
            if (!IsServer) return;
            AnnounceKeyRpc(key, NetText.F32(arg ?? ""), style);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AnnounceKeyRpc(byte key, FixedString32Bytes arg, byte style)
        {
            string a = arg.ToString();
            string text;
            switch (key)
            {
                case 0: text = Loc.S(a + " joined the match", a + " maça katıldı"); break;
                case 1: text = Loc.S("LET THE MOSH BEGIN!", "KAPIŞMA BAŞLASIN!"); break;
                case 2: int.TryParse(a, out int tm); text = Loc.S(TeamInfo.Name(tm) + " TOOK THE ZONE!", TeamInfo.Name(tm) + " BÖLGEYİ ALDI!"); break;
                case 4: text = Loc.S("WAVE ", "DALGA ") + a; break;
                case 5: text = Loc.S("WAVE CLEAR!  ", "DALGA TEMİZ!  ") + a + Loc.S("/4 STARS", "/4 YILDIZ"); break;
                case 6: text = Loc.S("THE HEADLINER IS ON STAGE!", "SOLİST SAHNEDE!"); break;
                case 7: text = Loc.S("ONE MORE SONG!", "BİR ŞARKI DAHA!"); break;
                case 8: text = Loc.S(a + " IS DOWN!", a + " DÜŞTÜ!"); break;
                case 9: text = Loc.S(a + " is back up", a + " ayağa kalktı"); break;
                case 12: int.TryParse(a, out int bo); text = Loc.S("BOOTH OPEN: ", "KULÜBE AÇILDI: ") + BoostInfo.Name(bo); break;
                case 13:
                {
                    var pa = a.Split(':');
                    int.TryParse(pa[0], out int bt); int.TryParse(pa[pa.Length - 1], out int bb);
                    text = (Mode == GameMode.NightWatch ? "" : TeamInfo.Name(bt) + ":  ") + BoostInfo.Name(bb) + "!";
                    style = (byte)(Local != null && Local.Team == bt ? 5 : 0);
                    break;
                }
                case 14: text = Loc.S("TIME'S UP: THE DEAD ARE RAGING!", "SÜRE DOLDU: ÖLÜLER ÖFKELENDİ!"); break;
                case 11: text = Loc.S("THE HEADLINER IS DOWN!", "SOLİST İNDİ!"); break;
                default: text = Loc.S("ZONE NEUTRAL", "BÖLGE NÖTR"); break;
            }
            GameUI.I?.Announce(text, style);
        }
    }
}
