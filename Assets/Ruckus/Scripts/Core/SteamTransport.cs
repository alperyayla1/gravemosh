using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>
    /// Netcode transport over Steam networking: players connect by Steam ID through Valve's relays,
    /// so nobody needs an IP address or a forwarded port. The host listens, clients connect to the lobby owner.
    /// </summary>
    public class SteamTransport : NetworkTransport
    {
        /// <summary>Who to connect to as a client: the Steam lobby's owner.</summary>
        public CSteamID HostId;

        struct Ev
        {
            public NetworkEvent type;
            public ulong id;
            public byte[] data;
        }

        readonly Queue<Ev> events = new Queue<Ev>();
        readonly Dictionary<ulong, HSteamNetConnection> idToConn = new Dictionary<ulong, HSteamNetConnection>();
        readonly Dictionary<HSteamNetConnection, ulong> connToId = new Dictionary<HSteamNetConnection, ulong>();
        readonly IntPtr[] inbox = new IntPtr[256];
        Callback<SteamNetConnectionStatusChangedCallback_t> statusCb;
        HSteamListenSocket listen = HSteamListenSocket.Invalid;
        HSteamNetPollGroup poll = HSteamNetPollGroup.Invalid;
        HSteamNetConnection server = HSteamNetConnection.Invalid;
        bool isServer, running;
        ulong nextId = 1;

        public override ulong ServerClientId => 0;
        public override bool IsSupported => SteamNet.Available;

        public override void Initialize(NetworkManager networkManager = null) { }

        void Begin(bool asServer)
        {
            if (statusCb == null) statusCb = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus);
            SteamNetworkingUtils.InitRelayNetworkAccess();
            events.Clear();
            idToConn.Clear();
            connToId.Clear();
            nextId = 1;
            isServer = asServer;
        }

        public override bool StartServer()
        {
            if (!SteamNet.Available) return false;
            Begin(true);
            listen = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            poll = SteamNetworkingSockets.CreatePollGroup();
            running = listen != HSteamListenSocket.Invalid;
            Debug.Log("[Steam] server listening=" + running);
            return running;
        }

        public override bool StartClient()
        {
            if (!SteamNet.Available || !HostId.IsValid()) return false;
            Begin(false);
            var who = new SteamNetworkingIdentity();
            who.SetSteamID(HostId);
            server = SteamNetworkingSockets.ConnectP2P(ref who, 0, 0, null);
            running = server != HSteamNetConnection.Invalid;
            Debug.Log("[Steam] connecting to " + HostId.m_SteamID + " ok=" + running);
            return running;
        }

        void OnStatus(SteamNetConnectionStatusChangedCallback_t cb)
        {
            if (!running) return;
            var conn = cb.m_hConn;
            var state = cb.m_info.m_eState;
            bool closed = state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer ||
                          state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally;
            if (isServer)
            {
                if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting)
                {
                    if (cb.m_info.m_hListenSocket != listen) return;
                    if (SteamNetworkingSockets.AcceptConnection(conn) != EResult.k_EResultOK)
                        SteamNetworkingSockets.CloseConnection(conn, 0, "accept failed", false);
                }
                else if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
                {
                    if (connToId.ContainsKey(conn)) return;
                    ulong id = nextId++;
                    idToConn[id] = conn;
                    connToId[conn] = id;
                    SteamNetworkingSockets.SetConnectionPollGroup(conn, poll);
                    events.Enqueue(new Ev { type = NetworkEvent.Connect, id = id });
                }
                else if (closed)
                {
                    if (connToId.TryGetValue(conn, out ulong gone))
                    {
                        connToId.Remove(conn);
                        idToConn.Remove(gone);
                        events.Enqueue(new Ev { type = NetworkEvent.Disconnect, id = gone });
                    }
                    SteamNetworkingSockets.CloseConnection(conn, 0, null, false);
                }
            }
            else
            {
                if (conn != server) return;
                if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
                    events.Enqueue(new Ev { type = NetworkEvent.Connect, id = ServerClientId });
                else if (closed)
                {
                    Debug.Log("[Steam] connection closed: " + cb.m_info.m_szEndDebug);
                    events.Enqueue(new Ev { type = NetworkEvent.Disconnect, id = ServerClientId });
                    SteamNetworkingSockets.CloseConnection(conn, 0, null, false);
                    server = HSteamNetConnection.Invalid;
                }
            }
        }

        HSteamNetConnection ConnOf(ulong clientId)
        {
            if (!isServer) return server;
            return idToConn.TryGetValue(clientId, out var c) ? c : HSteamNetConnection.Invalid;
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery delivery)
        {
            var conn = ConnOf(clientId);
            if (!running || conn == HSteamNetConnection.Invalid || payload.Count == 0) return;
            int flags = delivery == NetworkDelivery.Unreliable || delivery == NetworkDelivery.UnreliableSequenced
                ? Constants.k_nSteamNetworkingSend_UnreliableNoNagle
                : Constants.k_nSteamNetworkingSend_ReliableNoNagle;
            var pin = GCHandle.Alloc(payload.Array, GCHandleType.Pinned);
            try
            {
                var r = SteamNetworkingSockets.SendMessageToConnection(conn, IntPtr.Add(pin.AddrOfPinnedObject(), payload.Offset), (uint)payload.Count, flags, out long _);
                if (r != EResult.k_EResultOK && r != EResult.k_EResultNoConnection) Debug.LogWarning("[Steam] send failed: " + r);
            }
            finally { pin.Free(); }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            if (events.Count == 0 && running) Receive();
            receiveTime = Time.realtimeSinceStartup;
            if (events.Count == 0)
            {
                clientId = 0;
                payload = default;
                return NetworkEvent.Nothing;
            }
            var e = events.Dequeue();
            clientId = e.id;
            payload = e.data != null ? new ArraySegment<byte>(e.data) : default;
            return e.type;
        }

        void Receive()
        {
            int n = 0;
            if (isServer) { if (poll != HSteamNetPollGroup.Invalid) n = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(poll, inbox, inbox.Length); }
            else if (server != HSteamNetConnection.Invalid) n = SteamNetworkingSockets.ReceiveMessagesOnConnection(server, inbox, inbox.Length);
            for (int i = 0; i < n; i++)
            {
                var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(inbox[i]);
                var data = new byte[msg.m_cbSize];
                if (msg.m_cbSize > 0) Marshal.Copy(msg.m_pData, data, 0, msg.m_cbSize);
                ulong id = ServerClientId;
                bool known = !isServer || connToId.TryGetValue(msg.m_conn, out id);
                SteamNetworkingMessage_t.Release(inbox[i]);
                if (known) events.Enqueue(new Ev { type = NetworkEvent.Data, id = id, data = data });
            }
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            var conn = ConnOf(clientId);
            if (!running || conn == HSteamNetConnection.Invalid) return 0;
            var st = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            if (SteamNetworkingSockets.GetConnectionRealTimeStatus(conn, ref st, 0, ref lanes) != EResult.k_EResultOK) return 0;
            return (ulong)Mathf.Max(0, st.m_nPing);
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (!idToConn.TryGetValue(clientId, out var conn)) return;
            idToConn.Remove(clientId);
            connToId.Remove(conn);
            SteamNetworkingSockets.CloseConnection(conn, 0, "kicked", true);
        }

        public override void DisconnectLocalClient()
        {
            if (server == HSteamNetConnection.Invalid) return;
            SteamNetworkingSockets.CloseConnection(server, 0, "left", true);
            server = HSteamNetConnection.Invalid;
        }

        public override void Shutdown()
        {
            if (!SteamNet.Available) { running = false; return; }
            foreach (var c in idToConn.Values) SteamNetworkingSockets.CloseConnection(c, 0, "server closed", false);
            idToConn.Clear();
            connToId.Clear();
            if (server != HSteamNetConnection.Invalid) SteamNetworkingSockets.CloseConnection(server, 0, "left", false);
            server = HSteamNetConnection.Invalid;
            if (listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(listen);
            listen = HSteamListenSocket.Invalid;
            if (poll != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(poll);
            poll = HSteamNetPollGroup.Invalid;
            events.Clear();
            running = false;
        }
    }
}
