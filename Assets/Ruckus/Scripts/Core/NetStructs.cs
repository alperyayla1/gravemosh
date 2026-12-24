using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>One frame of player/bot intent. Button presses are counters so dropped packets never lose a press.</summary>
    public struct BrawlInput : INetworkSerializable, IEquatable<BrawlInput>
    {
        public const byte HeldLight = 1, HeldSkill = 2, HeldDash = 4, HeldJump = 8, HeldSprint = 16, HeldInteract = 32;

        public Vector2 move;
        public Vector3 aim;
        public float yaw;
        public byte held;
        // light = LMB, skill = RMB, jump = SPACE, dash = SHIFT (roll / air dash), ult = R (charges), interact = E; Ctrl held = HeldSprint
        public byte light, skill, jump, dash, ult, interact, item;   // item = Q

        public bool Held(byte bit) => (held & bit) != 0;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref move);
            s.SerializeValue(ref aim);
            s.SerializeValue(ref yaw);
            s.SerializeValue(ref held);
            s.SerializeValue(ref light);
            s.SerializeValue(ref skill);
            s.SerializeValue(ref jump);
            s.SerializeValue(ref dash);
            s.SerializeValue(ref ult);
            s.SerializeValue(ref interact);
            s.SerializeValue(ref item);
        }

        public bool Equals(BrawlInput o) => move == o.move && aim == o.aim && yaw == o.yaw && held == o.held && light == o.light &&
                                            skill == o.skill && jump == o.jump && dash == o.dash && ult == o.ult && interact == o.interact && item == o.item;
    }

    /// <summary>Replicated animation/action state.</summary>
    public struct ActState : INetworkSerializable, IEquatable<ActState>
    {
        public byte id;
        public byte variant;
        public byte seq;
        public float start;
        public float duration;

        public ActId Id => (ActId)id;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref id);
            s.SerializeValue(ref variant);
            s.SerializeValue(ref seq);
            s.SerializeValue(ref start);
            s.SerializeValue(ref duration);
        }

        public bool Equals(ActState o) => id == o.id && variant == o.variant && seq == o.seq && start == o.start && duration == o.duration;
    }

    public struct Cooldowns : INetworkSerializable, IEquatable<Cooldowns>
    {
        public float skillReady, skillTotal, ultReady, ultTotal;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref skillReady);
            s.SerializeValue(ref skillTotal);
            s.SerializeValue(ref ultReady);
            s.SerializeValue(ref ultTotal);
        }

        public bool Equals(Cooldowns o) => skillReady == o.skillReady && skillTotal == o.skillTotal && ultReady == o.ultReady && ultTotal == o.ultTotal;
    }

    /// <summary>Scoreboard row (one per roster slot, players and bots).</summary>
    public struct ScoreRow : INetworkSerializable, IEquatable<ScoreRow>
    {
        public int slot;
        public FixedString32Bytes name;
        public byte hero;
        public byte team;
        public bool bot;
        public ulong client;
        public short kills, deaths, assists;
        public int damage, healing;
        public ulong brawlerId;
        public short slays, revives;   // the dead put down, allies pulled back up
        public uint medals;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref slot);
            s.SerializeValue(ref name);
            s.SerializeValue(ref hero);
            s.SerializeValue(ref team);
            s.SerializeValue(ref bot);
            s.SerializeValue(ref client);
            s.SerializeValue(ref kills);
            s.SerializeValue(ref deaths);
            s.SerializeValue(ref assists);
            s.SerializeValue(ref damage);
            s.SerializeValue(ref healing);
            s.SerializeValue(ref brawlerId);
            s.SerializeValue(ref slays);
            s.SerializeValue(ref revives);
            s.SerializeValue(ref medals);
        }

        public bool Equals(ScoreRow o) => slot == o.slot && name.Equals(o.name) && hero == o.hero && team == o.team && bot == o.bot &&
                                          client == o.client && kills == o.kills && deaths == o.deaths && assists == o.assists &&
                                          damage == o.damage && healing == o.healing && brawlerId == o.brawlerId &&
                                          slays == o.slays && revives == o.revives && medals == o.medals;
    }

    /// <summary>Safe conversion of (possibly Turkish, multi-byte) text into fixed network strings.</summary>
    public static class NetText
    {
        public static FixedString32Bytes F32(string s)
        {
            if (string.IsNullOrEmpty(s)) s = "?";
            while (System.Text.Encoding.UTF8.GetByteCount(s) > 29) s = s.Substring(0, s.Length - 1);
            return new FixedString32Bytes(s);
        }

        public static FixedString128Bytes F128(string s)
        {
            if (string.IsNullOrEmpty(s)) s = "";
            while (System.Text.Encoding.UTF8.GetByteCount(s) > 125) s = s.Substring(0, s.Length - 1);
            return new FixedString128Bytes(s);
        }
    }
}
