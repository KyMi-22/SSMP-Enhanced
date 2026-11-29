using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace Silksong.CoopAssist
{
    public static class AppearanceWire
    {
        // Addon envelopes do not encode a collection marker. Each direction's factory must match its writer.
        public static IPacketData ServerData(AssistPacket id) => id switch {
            AssistPacket.HostSnapshot=>new HostSnapshotMessage(),
            AssistPacket.TeamTravel=>new PacketDataCollection<TeamTravelMessage>(),
            AssistPacket.HostAnchor=>new HostAnchor(),
            AssistPacket.Appearance=>new Appearance(),
            AssistPacket.NameStyle=>new NameStyleMessage(),
            AssistPacket.SharedMaps=>new PacketDataCollection<SharedMapMessage>(),
            AssistPacket.Rosaries=>new PacketDataCollection<RosaryMessage>(),
            AssistPacket.Equipment=>new PacketDataCollection<EquipmentMessage>(),
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        public static IPacketData ClientData(AssistPacket id) => id switch {
            AssistPacket.HostSnapshot=>new HostSnapshotMessage(),
            AssistPacket.TeamTravel=>new PacketDataCollection<TeamTravelMessage>(),
            AssistPacket.HostAnchor=>new HostAnchor(),
            AssistPacket.Appearance=>new PacketDataCollection<Appearance>(),
            AssistPacket.NameStyle=>new PacketDataCollection<NameStyleMessage>(),
            AssistPacket.SharedMaps=>new PacketDataCollection<SharedMapMessage>(),
            AssistPacket.Rosaries=>new PacketDataCollection<RosaryMessage>(),
            AssistPacket.Equipment=>new PacketDataCollection<EquipmentMessage>(),
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        public static bool CanSend(bool connected, object addonId) => connected && addonId is byte;
    }
    internal sealed class PeerAppearanceRelay<TValue, TPacket>
    {
        readonly Func<ushort, bool> isOnline;
        readonly Func<ushort, TValue, TPacket> createPacket;
        readonly Action<TPacket> broadcast;
        readonly Action<TPacket, ushort> send;
        readonly Dictionary<ushort, TValue> latest = new Dictionary<ushort, TValue>();
        readonly object gate = new object();

        internal PeerAppearanceRelay(Func<ushort, bool> isOnline, Func<ushort, TValue, TPacket> createPacket,
            Action<TPacket> broadcast, Action<TPacket, ushort> send)
        {
            this.isOnline = isOnline;
            this.createPacket = createPacket;
            this.broadcast = broadcast;
            this.send = send;
        }

        internal void Publish(ushort peer, TValue value)
        {
            if (!isOnline(peer)) return;
            bool changed;
            KeyValuePair<ushort, TValue>[] roster;
            lock (gate)
            {
                changed = !latest.TryGetValue(peer, out var previous) ||
                    !EqualityComparer<TValue>.Default.Equals(previous, value);
                if (changed) latest[peer] = value;
                roster = latest.Count > 1 ? latest.ToArray() : Array.Empty<KeyValuePair<ushort, TValue>>();
            }
            if (changed) broadcast(createPacket(peer, value));
            // Each heartbeat refreshes the requester to repair stale UDP resends or missed rows.
            // Only a changed value needs to be sent to the entire room.
            foreach (var saved in roster)
                if (saved.Key != peer && isOnline(saved.Key))
                    send(createPacket(saved.Key, saved.Value), peer);
        }

        internal void Remove(ushort peer) { lock (gate) latest.Remove(peer); }
        internal void Clear() { lock (gate) latest.Clear(); }
    }
}
