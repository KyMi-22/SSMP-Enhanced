using System;
using System.Collections.Generic;
using System.Threading;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace Silksong.CoopAssist
{
    /// <summary>
    /// Wire framing for the Coop Assist extension slots. Every logical update is encoded once,
    /// then either sent as one small frame or split into bounded pieces. The stock SSMP chunk
    /// path is never used, so a small save is never padded to 64 KiB and a re-sent piece is
    /// never confused with a complete update.
    /// </summary>
    internal static class AssistWire
    {
        internal const byte Whole = 0;
        internal const byte Fragment = 1;
        internal const int FragmentHeaderBytes = 11;

        // Two frames fit one SSMP slot together. A 4 MiB snapshot becomes 259 bounded frames
        // instead of one oversized update packet (which SSMP's ushort length could not carry).
        internal const int FragmentBodyBytes = 16 * 1024 - 128;
        internal const int MaxFragments = 600;
        internal const int MaxUnfragmentedBody = CoopAssistPacketData.MaxPayloadBytes - 4 - 1;
        internal const int MaxMessageBytes = HostSnapshotMessage.MaxBytes + 64 * 1024;

        static int nextTransfer;

        internal static byte[] Encode(IPacketData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var packet = new Packet();
            data.WriteData(packet);
            return packet.ToArray();
        }

        internal static T Decode<T>(byte[] body) where T : IPacketData, new()
        {
            var value = new T();
            value.ReadData(new Packet(body));
            return value;
        }

        internal static IPacketData Decode(AssistPacket kind, byte[] body)
        {
            var packet = new Packet(body);
            switch (kind)
            {
                case AssistPacket.HostAnchor:
                {
                    var value = new HostAnchor();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.Appearance:
                {
                    var value = new Appearance();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.TeamTravel:
                {
                    var value = new TeamTravelMessage();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.HostSnapshot:
                {
                    var value = new HostSnapshotMessage();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.NameStyle:
                {
                    var value = new NameStyleMessage();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.SharedMaps:
                {
                    var value = new SharedMapMessage();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.Rosaries:
                {
                    var value = new RosaryMessage();
                    value.ReadData(packet);
                    return value;
                }
                case AssistPacket.Equipment:
                {
                    var value = new EquipmentMessage();
                    value.ReadData(packet);
                    return value;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>Cuts one logical message into bounded wire frames.</summary>
        internal static List<byte[]> Frame(byte[] body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (body.Length == 0) throw new ArgumentException("An empty Coop Assist message cannot be sent", nameof(body));
            if (body.Length > MaxMessageBytes) throw new ArgumentException("Coop Assist message exceeds its size limit", nameof(body));

            var frames = new List<byte[]>();
            if (body.Length <= MaxUnfragmentedBody)
            {
                var whole = new byte[body.Length + 1];
                whole[0] = Whole;
                Buffer.BlockCopy(body, 0, whole, 1, body.Length);
                frames.Add(whole);
                return frames;
            }

            var count = (body.Length + FragmentBodyBytes - 1) / FragmentBodyBytes;
            if (count < 2 || count > MaxFragments) throw new ArgumentException("Coop Assist message needs too many fragments", nameof(body));

            ushort transfer;
            do
            {
                transfer = unchecked((ushort) Interlocked.Increment(ref nextTransfer));
            } while (transfer == 0);

            for (var index = 0; index < count; index++)
            {
                var offset = index * FragmentBodyBytes;
                var length = Math.Min(FragmentBodyBytes, body.Length - offset);
                var frame = new byte[FragmentHeaderBytes + length];
                frame[0] = Fragment;
                frame[1] = (byte) transfer;
                frame[2] = (byte) (transfer >> 8);
                frame[3] = (byte) index;
                frame[4] = (byte) (index >> 8);
                frame[5] = (byte) count;
                frame[6] = (byte) (count >> 8);
                frame[7] = (byte) body.Length;
                frame[8] = (byte) (body.Length >> 8);
                frame[9] = (byte) (body.Length >> 16);
                frame[10] = (byte) (body.Length >> 24);
                Buffer.BlockCopy(body, offset, frame, FragmentHeaderBytes, length);
                frames.Add(frame);
            }

            return frames;
        }
    }

    /// <summary>
    /// Bounded reassembly for incoming frames. Incomplete transfers are dropped after a short
    /// timeout and a peer can only keep a small fixed number of them alive. Nothing in the
    /// public packet handlers is called until the complete logical message is present.
    /// </summary>
    internal sealed class AssistReceiver
    {
        const int MaxPendingTransfers = 4;
        static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);
        readonly object gate = new object();
        readonly Dictionary<ulong, Transfer> transfers = new Dictionary<ulong, Transfer>();

        internal int Pending
        {
            get { lock (gate) return transfers.Count; }
        }

        internal void Reset()
        {
            lock (gate) transfers.Clear();
        }

        internal byte[] Accept(ushort source, AssistPacket kind, byte[] frame)
        {
            if (frame == null || frame.Length == 0) return null;
            lock (gate)
            {
                Sweep();
                if (frame[0] == AssistWire.Whole)
                {
                    var length = frame.Length - 1;
                    if (length <= 0 || length > AssistWire.MaxMessageBytes) return null;
                    var body = new byte[length];
                    Buffer.BlockCopy(frame, 1, body, 0, length);
                    return body;
                }
                if (frame[0] != AssistWire.Fragment || frame.Length <= AssistWire.FragmentHeaderBytes) return null;

                var transferId = (ushort) (frame[1] | frame[2] << 8);
                var index = (ushort) (frame[3] | frame[4] << 8);
                var count = (ushort) (frame[5] | frame[6] << 8);
                var total = frame[7] | frame[8] << 8 | frame[9] << 16 | frame[10] << 24;
                if (total <= AssistWire.MaxUnfragmentedBody || total > AssistWire.MaxMessageBytes) return null;
                if (count < 2 || count > AssistWire.MaxFragments || index >= count) return null;
                if (count != (total + AssistWire.FragmentBodyBytes - 1) / AssistWire.FragmentBodyBytes) return null;

                var expected = index == count - 1 ? total - (count - 1) * AssistWire.FragmentBodyBytes : AssistWire.FragmentBodyBytes;
                if (frame.Length - AssistWire.FragmentHeaderBytes != expected) return null;

                var key = ((ulong) (byte) kind << 48) | ((ulong) source << 32) | transferId;
                if (!transfers.TryGetValue(key, out var transfer))
                {
                    if (transfers.Count >= MaxPendingTransfers) return null;
                    transfer = new Transfer(count, total);
                    transfers[key] = transfer;
                }
                else if (transfer.Count != count || transfer.Total != total)
                {
                    return null;
                }

                if (transfer.Parts[index] != null) return null;
                var part = new byte[expected];
                Buffer.BlockCopy(frame, AssistWire.FragmentHeaderBytes, part, 0, expected);
                transfer.Parts[index] = part;
                transfer.Received++;
                if (transfer.Received != count) return null;

                var bodyOut = new byte[total];
                var at = 0;
                for (var i = 0; i < count; i++)
                {
                    var piece = transfer.Parts[i];
                    Buffer.BlockCopy(piece, 0, bodyOut, at, piece.Length);
                    at += piece.Length;
                }
                if (at != total) return null;
                transfers.Remove(key);
                return bodyOut;
            }
        }

        void Sweep()
        {
            if (transfers.Count == 0) return;
            var now = DateTime.UtcNow;
            List<ulong> expired = null;
            foreach (var pair in transfers)
            {
                if (now - pair.Value.Started <= Timeout) continue;
                (expired ??= new List<ulong>()).Add(pair.Key);
            }
            if (expired != null)
                for (var i = 0; i < expired.Count; i++) transfers.Remove(expired[i]);
        }

        sealed class Transfer
        {
            internal readonly int Count;
            internal readonly int Total;
            internal readonly byte[][] Parts;
            internal readonly DateTime Started = DateTime.UtcNow;
            internal int Received;

            internal Transfer(int count, int total)
            {
                Count = count;
                Total = total;
                Parts = new byte[count][];
            }
        }
    }

    /// <summary>
    /// Per-peer outbox for Coop Assist updates. State-like single values are coalesced to the
    /// latest one; ordered messages are kept in FIFO order. Work that does not fit a bounded
    /// SSMP slot stays here and is retried by Flush(), never by growing an update packet until
    /// its two-byte length overflows. The outbox itself is capped per peer; if the cap is hit,
    /// stale replaceable state goes first and new work is dropped (and counted) rather than
    /// letting memory grow without bound.
    /// </summary>
    internal sealed class AssistSender
    {
        internal const int MaxQueuedBytes = 8 * 1024 * 1024;

        readonly bool clientSide;
        readonly SsmClient client;
        readonly SsmServer server;
        readonly Func<ushort, bool> canDeliver;
        readonly Func<ushort, AssistPacket, byte[], bool, bool> trySend;
        readonly object gate = new object();
        readonly Dictionary<ushort, PeerBox> boxes = new Dictionary<ushort, PeerBox>();
        long droppedMessages, droppedBytes, peakQueuedBytes, blockedFlushes;

        internal AssistSender(SsmClient client, SsmServer server)
        {
            clientSide = client != null;
            this.client = client;
            this.server = server;
            canDeliver = peer => clientSide
                ? client.NetClient.IsConnected
                : server != null && server.NetServer.IsStarted && server.ServerManager.GetPlayer(peer) != null;
            trySend = (peer, kind, frame, replace) =>
            {
                if (clientSide) return client.NetClient.UpdateManager.QueueCoopAssist((byte) kind, frame, replace);
                if (server == null || !server.NetServer.IsStarted) return false;
                var manager = server.NetServer.GetUpdateManagerForClient(peer);
                return manager != null && manager.QueueCoopAssist((byte) kind, frame, replace);
            };
        }

        // Test seam: the outbox policy runs without sockets or Unity. Production always uses
        // the constructor above and therefore the real bounded SSMP update slots.
        internal AssistSender(bool clientSide, Func<ushort, bool> canDeliver,
            Func<ushort, AssistPacket, byte[], bool, bool> trySend)
        {
            this.clientSide = clientSide;
            this.canDeliver = canDeliver;
            this.trySend = trySend;
        }

        internal long DroppedMessages { get { lock (gate) return droppedMessages; } }
        internal long DroppedBytes { get { lock (gate) return droppedBytes; } }
        internal long PeakQueuedBytes { get { lock (gate) return peakQueuedBytes; } }
        internal long BlockedFlushes { get { lock (gate) return blockedFlushes; } }

        internal int QueuedBytes
        {
            get
            {
                lock (gate)
                {
                    var total = 0L;
                    foreach (var box in boxes.Values) total += box.Bytes;
                    return total > int.MaxValue ? int.MaxValue : (int) total;
                }
            }
        }

        internal void Reset()
        {
            lock (gate) boxes.Clear();
        }

        internal void SendSingleData(AssistPacket kind, IPacketData data) => SendClient(kind, data, true);
        internal void SendCollectionData<TPacketData>(AssistPacket kind, TPacketData data) where TPacketData : IPacketData, new()
            => SendClient(kind, data, false);
        internal void SendChunkData(AssistPacket kind, IPacketData data) => SendClient(kind, data, false);

        internal void SendSingleData(AssistPacket kind, IPacketData data, ushort playerId) => SendServer(playerId, kind, data, true);
        internal void SendSingleData(AssistPacket kind, IPacketData data, params ushort[] playerIds)
        {
            if (playerIds == null) return;
            for (var i = 0; i < playerIds.Length; i++) SendServer(playerIds[i], kind, data, true);
        }
        internal void SendCollectionData<TPacketData>(AssistPacket kind, TPacketData data, ushort playerId) where TPacketData : IPacketData, new()
            => SendServer(playerId, kind, data, false);
        internal void SendCollectionData<TPacketData>(AssistPacket kind, TPacketData data, params ushort[] playerIds) where TPacketData : IPacketData, new()
        {
            if (playerIds == null) return;
            for (var i = 0; i < playerIds.Length; i++) SendServer(playerIds[i], kind, data, false);
        }
        internal void BroadcastSingleData(AssistPacket kind, IPacketData data) => Broadcast(kind, data, true);
        internal void BroadcastCollectionData<TPacketData>(AssistPacket kind, TPacketData data) where TPacketData : IPacketData, new()
            => Broadcast(kind, data, false);
        internal void SendChunkData(AssistPacket kind, IPacketData data, ushort playerId) => SendServer(playerId, kind, data, false);
        internal void SendChunkData(AssistPacket kind, IPacketData data, params ushort[] playerIds)
        {
            if (playerIds == null) return;
            for (var i = 0; i < playerIds.Length; i++) SendServer(playerIds[i], kind, data, false);
        }
        internal void BroadcastChunkData(AssistPacket kind, IPacketData data) => Broadcast(kind, data, false);

        void SendClient(AssistPacket kind, IPacketData data, bool replace)
        {
            if (!canDeliver(0)) return;
            var frames = AssistWire.Frame(AssistWire.Encode(data));
            Enqueue(0, kind, frames, replace);
        }

        void SendServer(ushort peer, AssistPacket kind, IPacketData data, bool replace)
        {
            if (!canDeliver(peer)) return;
            var frames = AssistWire.Frame(AssistWire.Encode(data));
            Enqueue(peer, kind, frames, replace);
        }

        void Broadcast(AssistPacket kind, IPacketData data, bool replace)
        {
            if (server == null || !server.NetServer.IsStarted) return;
            var frames = AssistWire.Frame(AssistWire.Encode(data));
            var players = server.ServerManager.Players;
            foreach (var player in players) Enqueue(player.Id, kind, frames, replace);
        }

        void Enqueue(ushort peer, AssistPacket kind, List<byte[]> frames, bool replace)
        {
            var cost = 0L;
            for (var i = 0; i < frames.Count; i++) cost += frames[i].Length;

            lock (gate)
            {
                if (!canDeliver(peer)) return;
                if (!boxes.TryGetValue(peer, out var box))
                {
                    box = new PeerBox();
                    boxes[peer] = box;
                }

                if (box.Bytes + cost > MaxQueuedBytes)
                {
                    // Replaceable state is cheap to recreate and would be refreshed anyway.
                    foreach (var old in box.Replace.Values)
                    {
                        box.Bytes -= old.Cost;
                        droppedBytes += old.Cost;
                        droppedMessages++;
                    }
                    box.Replace.Clear();
                }

                if (box.Bytes + cost > MaxQueuedBytes)
                {
                    droppedBytes += cost;
                    droppedMessages++;
                    return;
                }

                if (replace && frames.Count == 1)
                {
                    var pending = new Pending { Kind = kind, Frame = frames[0], Cost = frames[0].Length };
                    if (box.Replace.TryGetValue(kind, out var old))
                    {
                        box.Bytes -= old.Cost;
                        droppedBytes += old.Cost;
                    }
                    box.Replace[kind] = pending;
                    box.Bytes += pending.Cost;
                }
                else
                {
                    for (var i = 0; i < frames.Count; i++)
                    {
                        var frame = frames[i];
                        box.Ordered.Enqueue(new Pending { Kind = kind, Frame = frame, Cost = frame.Length });
                        box.Bytes += frame.Length;
                    }
                }

                if (box.Bytes > peakQueuedBytes) peakQueuedBytes = box.Bytes;
            }
        }

        /// <summary>Called once a frame from the game's Update loop.</summary>
        internal void Flush()
        {
            if (clientSide)
            {
                if (!canDeliver(0)) return;
                lock (gate)
                {
                    if (boxes.TryGetValue(0, out var box)) Drain(0, box);
                }
                return;
            }
            if (server == null || !server.NetServer.IsStarted) return;
            lock (gate)
            {
                if (boxes.Count == 0) return;
                var peerIds = new List<ushort>(boxes.Keys);
                for (var i = 0; i < peerIds.Count; i++)
                {
                    if (boxes.TryGetValue(peerIds[i], out var box)) Drain(peerIds[i], box);
                }
            }
        }

        void Drain(ushort peer, PeerBox box)
        {
            if (box.Replace.Count > 0)
            {
                var kinds = new List<AssistPacket>(box.Replace.Keys);
                for (var i = 0; i < kinds.Count; i++)
                {
                    if (!box.Replace.TryGetValue(kinds[i], out var pending)) continue;
                    if (!TrySend(peer, pending, true)) continue;
                    box.Bytes -= pending.Cost;
                    box.Replace.Remove(kinds[i]);
                }
            }

            while (box.Ordered.Count > 0)
            {
                var pending = box.Ordered.Peek();
                if (!TrySend(peer, pending, false))
                {
                    blockedFlushes++;
                    break;
                }
                box.Ordered.Dequeue();
                box.Bytes -= pending.Cost;
            }

            if (box.Bytes == 0 && box.Ordered.Count == 0 && box.Replace.Count == 0) boxes.Remove(peer);
        }

        bool TrySend(ushort peer, Pending pending, bool replace)
        {
            return trySend(peer, pending.Kind, pending.Frame, replace);
        }

        sealed class Pending
        {
            internal AssistPacket Kind;
            internal byte[] Frame;
            internal int Cost;
        }

        sealed class PeerBox
        {
            internal readonly Dictionary<AssistPacket, Pending> Replace = new Dictionary<AssistPacket, Pending>();
            internal readonly Queue<Pending> Ordered = new Queue<Pending>();
            internal long Bytes;
        }
    }
}
