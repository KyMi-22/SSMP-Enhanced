using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using Silksong.CoopAssist;

static class AppearanceEnvelopeTests
{
    static int checks;
    static void Check(bool value, string why) { if (!value) throw new Exception(why); checks++; }

    static T ThroughWire<T>(T message, AssistPacket kind) where T : IPacketData
    {
        var body = AssistWire.Encode(message);
        var frames = AssistWire.Frame(body);
        var receiver = new AssistReceiver();
        byte[] assembled = null;
        for (var i = 0; i < frames.Count; i++)
        {
            var part = receiver.Accept(7, kind, frames[i]);
            if (i == frames.Count - 1) assembled = part;
            else Check(part == null, "partial message is not delivered");
        }
        Check(assembled != null && receiver.Pending == 0, "all frames reassemble exactly once");
        return (T)AssistWire.Decode(kind, assembled);
    }

    static Appearance CheckAppearanceRelay(Appearance received, out List<NameStyleMessage> styles)
    {
        var online = new HashSet<ushort> { 0, 1 };
        var broadcasts = new List<Appearance>();
        var replays = new List<(Appearance Data, ushort Recipient)>();
        var failBroadcast = false;
        var colours = new PeerAppearanceRelay<string, Appearance>(online.Contains,
            (peer, colour) => new Appearance { Id = peer, Colour = colour },
            data =>
            {
                if (failBroadcast) throw new InvalidOperationException("Native send queue is full");
                broadcasts.Add(data);
            },
            (data, peer) => replays.Add((data, peer)));
        colours.Publish(0, received.Colour);
        var forwarded = broadcasts.Single();
        Check(forwarded.Id == 0 && forwarded.Colour == received.Colour, "relay uses authenticated sender despite a claimed ID");
        colours.Publish(0, received.Colour);
        Check(broadcasts.Count == 1 && replays.Count == 0, "single-player heartbeat sends no duplicate data");
        colours.Publish(65535, "00000000");
        Check(broadcasts.Count == 1, "disconnected players cannot publish");
        colours.Publish(1, "FF3300FF");
        var join = replays.Single();
        Check(broadcasts.Count == 2 && join.Recipient == 1 && join.Data.Id == 0 &&
            join.Data.Colour == received.Colour, "first publication announces joiner and replays the existing roster");

        colours.Publish(0, "FFFFFFFF");
        Check(broadcasts.Count == 3 && broadcasts.Last().Colour == "FFFFFFFF", "changed colour immediately reaches the room");
        replays.Clear();
        colours.Publish(1, "FF3300FF");
        var repair = replays.Single();
        Check(broadcasts.Count == 3 && repair.Recipient == 1 && repair.Data.Id == 0 &&
            repair.Data.Colour == "FFFFFFFF", "requester's next heartbeat repairs a stale resend without a room broadcast");
        failBroadcast = true;
        try
        {
            colours.Publish(0, "11111111");
            Check(false, "failed broadcast must throw");
        }
        catch (InvalidOperationException) { }
        failBroadcast = false;
        replays.Clear();
        colours.Publish(1, "FF3300FF");
        Check(broadcasts.Count == 3 && replays.Single().Data.Colour == "11111111",
            "a recipient heartbeat replays the latest value after a failed broadcast");

        online.Remove(0);
        replays.Clear();
        colours.Publish(1, "FF3300FF");
        Check(replays.Count == 0, "replay skips peers that have already left");
        colours.Remove(0);
        online.Add(0);
        colours.Publish(0, "11111111");
        Check(broadcasts.Count == 4 && replays.Single().Recipient == 0, "reused player ID starts with a fresh relay");
        colours.Clear();
        replays.Clear();
        colours.Publish(1, "FF3300FF");
        Check(broadcasts.Count == 5 && replays.Count == 0, "room shutdown drops all previous identities");

        styles = new List<NameStyleMessage>();
        var nameStyles = new PeerAppearanceRelay<byte, NameStyleMessage>(online.Contains,
            (peer, flags) => new NameStyleMessage { Id = peer, Flags = flags },
            styles.Add, (_, _) => { });
        nameStyles.Publish(0, 0);
        nameStyles.Publish(0, 1);
        nameStyles.Publish(0, 1);
        Check(styles.Count == 2 && styles.All(data => data.Id == 0) &&
            !styles[0].Bold && styles[1].Bold, "regular and bold name styles broadcast only on change");
        return forwarded;
    }

    static void TestWireLimitsAndFragments()
    {
        var small = new Appearance { Id = 5, Colour = "00FF11FF" };
        var smallBody = AssistWire.Encode(small);
        var smallFrames = AssistWire.Frame(smallBody);
        Check(smallFrames.Count == 1 && smallFrames[0][0] == AssistWire.Whole, "small appearance uses one frame, no chunk path");

        var save = "{\"playerData\":{\"note\":\"" + new string('x', 200000) + "\"}}";
        var token = Guid.NewGuid().ToString("N");
        var snapshot = HostSnapshotMessage.FromJson(token, save);
        Check(snapshot.Payload.Length == Encoding.UTF8.GetByteCount(save), "small/normal snapshots are not padded to 64 KiB");
        Check(snapshot.Json() == save && snapshot.Valid, "unpadded snapshot text survives");
        var body = AssistWire.Encode(snapshot);
        var frames = AssistWire.Frame(body);
        var expectedFrames = (body.Length + AssistWire.FragmentBodyBytes - 1) / AssistWire.FragmentBodyBytes;
        Check(frames.Count == expectedFrames && frames.Count > 1, "large snapshot is split into the expected bounded frames");
        Check(frames.All(f => f.Length <= CoopAssistPacketData.MaxItemBytes), "every fragment fits the native update slot");
        var receiver = new AssistReceiver();
        byte[] assembled = null;
        int complete = 0;
        for (var i = 0; i < frames.Count; i++)
        {
            var part = receiver.Accept(3, AssistPacket.HostSnapshot, frames[i]);
            if (part != null) { assembled = part; complete++; }
        }
        Check(complete == 1 && assembled != null, "fragment stream completes exactly once");
        var decoded = (HostSnapshotMessage)AssistWire.Decode(AssistPacket.HostSnapshot, assembled);
        Check(decoded.Token == token && decoded.Json() == save, "reassembled snapshot is byte-identical");

        // Missing, out-of-order and duplicate fragments must not produce a partial update.
        receiver = new AssistReceiver();
        Check(receiver.Accept(3, AssistPacket.HostSnapshot, frames[0]) == null, "first part buffers only");
        for (var i = 2; i < frames.Count; i++) Check(receiver.Accept(3, AssistPacket.HostSnapshot, frames[i]) == null, "still missing one part");
        Check(receiver.Accept(3, AssistPacket.HostSnapshot, frames[0]) == null, "duplicate part is ignored");
        var recovered = receiver.Accept(3, AssistPacket.HostSnapshot, frames[1]);
        Check(recovered != null && recovered.SequenceEqual(body), "missing middle part completes after retransmission");

        // A malformed/truncated frame is dropped without consuming a transfer slot forever.
        var malformed = new byte[frames[1].Length - 1];
        Array.Copy(frames[1], malformed, malformed.Length);
        var badReceiver = new AssistReceiver();
        Check(badReceiver.Accept(3, AssistPacket.HostSnapshot, malformed) == null && badReceiver.Pending == 0,
            "malformed frame is dropped without throwing or reserving a transfer");
        badReceiver.Reset();
        Check(badReceiver.Pending == 0, "reset releases partial transfer memory");

        // At most four incomplete transfers per receiver. Starting a fifth is refused, not buffered forever.
        var ids = new HashSet<ushort>();
        var tinyLarge = "{\"x\":\"" + new string('y', 200000) + "\"}";
        var another = new AssistReceiver();
        for (var n = 0; n < 5; n++)
        {
            var f = AssistWire.Frame(AssistWire.Encode(HostSnapshotMessage.FromJson(Guid.NewGuid().ToString("N"), tinyLarge)))[0];
            var id = (ushort)(f[1] | f[2] << 8);
            ids.Add(id);
            var result = another.Accept((ushort)n, AssistPacket.HostSnapshot, f);
            if (n < 4) Check(result == null && another.Pending == n + 1, "incomplete transfer retained up to the cap");
            else Check(another.Pending == 4 && ids.Count == 5, "fifth incomplete transfer is refused");
        }
        another.Reset();
    }

    static void TestPacketSlotBounds()
    {
        var slot = new CoopAssistPacketData(false);
        var one = new byte[1024];
        var count = 0;
        while (slot.TryAdd(one)) count++;
        Check(count <= CoopAssistPacketData.MaxItems && slot.PayloadBytes <= CoopAssistPacketData.MaxPayloadBytes,
            "slot respects bounded payload");
        Check(!slot.TryAdd(one), "slot refuses overflow instead of failing packet serialization");
        var wire = new Packet();
        slot.WriteData(wire);
        var bytes = wire.ToArray();
        var read = new CoopAssistPacketData(false);
        read.ReadData(new Packet(bytes));
        Check(read.Count == slot.Count && read.PayloadBytes == slot.PayloadBytes, "slot round-trips frame list");

        var oversized = new CoopAssistPacketData(false);
        Check(!oversized.TryAdd(new byte[CoopAssistPacketData.MaxItemBytes + 1]), "single frame above bound is rejected");
        Check(!oversized.TryAdd(null) && !oversized.TryAdd(new byte[0]), "empty frame rejected");
    }

    static void TestUpdatePacketSlots()
    {
        Check(Enum.GetValues(typeof(ClientUpdatePacketId)).Length == 31, "client update flag still has 31 enum values (one uint)");
        Check(Enum.GetValues(typeof(ServerUpdatePacketId)).Length == 27, "server update flag still has 27 enum values (one uint)");
        for (byte index = 0; index < 8; index++)
        {
            var sample = new byte[] { 9, 7, 5, index };
            var clientSlot = new CoopAssistPacketData(index == 0);
            Check(clientSlot.TryAdd(sample), "slot accepts sample");
            var clientPacket = new ClientUpdatePacket();
            var clientId = (ClientUpdatePacketId)(26 + index);
            clientPacket.SetSendingPacketData(clientId, clientSlot);
            var clientWire = new Packet();
            clientPacket.CreatePacket(clientWire);
            var clientReadParts = PacketManager.HandleReceivedData(clientWire.ToArray(), clientWire.Length, new PacketPieces());
            Check(clientReadParts.Count == 1, "client wire packet has one native length-prefixed part");
            var clientRead = new ClientUpdatePacket();
            Check(clientRead.ReadPacket(clientReadParts[0]), "native client update packet reads extension slot");
            var clientGot = clientRead.GetPacketData()[clientId] as CoopAssistPacketData;
            Check(clientGot != null && clientGot.Count == 1 && clientGot.Items[0].SequenceEqual(sample) &&
                  clientGot.DropReliableDataIfNewerExists == (index == 0), "client slot kind/state survives the native packet");

            var serverSlot = new CoopAssistPacketData(index == 0);
            Check(serverSlot.TryAdd(sample), "server slot accepts sample");
            var serverPacket = new ServerUpdatePacket();
            var serverId = (ServerUpdatePacketId)(22 + index);
            serverPacket.SetSendingPacketData(serverId, serverSlot);
            var serverWire = new Packet();
            serverPacket.CreatePacket(serverWire);
            var serverReadParts = PacketManager.HandleReceivedData(serverWire.ToArray(), serverWire.Length, new PacketPieces());
            Check(serverReadParts.Count == 1, "server wire packet has one native length-prefixed part");
            var serverRead = new ServerUpdatePacket();
            Check(serverRead.ReadPacket(serverReadParts[0]), "native server update packet reads extension slot");
            var serverGot = serverRead.GetPacketData()[serverId] as CoopAssistPacketData;
            Check(serverGot != null && serverGot.Count == 1 && serverGot.Items[0].SequenceEqual(sample) &&
                  serverGot.DropReliableDataIfNewerExists == (index == 0), "server slot kind/state survives the native packet");
        }

        var full = new CoopAssistPacketData(false);
        while (full.TryAdd(new byte[1024])) { }
        var fullPacket = new ClientUpdatePacket();
        fullPacket.SetSendingPacketData(ClientUpdatePacketId.CoopAssistEquipment, full);
        var fullWire = new Packet();
        fullPacket.CreatePacket(fullWire);
        Check(fullWire.Length <= ushort.MaxValue, "bounded full slot still fits the native two-byte packet length");
        Check(!full.TryAdd(new byte[1024]), "full slot refuses an extra item instead of failing packet creation");
    }

    static void TestQueueHonorsBounds()
    {
        var manager = new SSMP.Networking.Client.ClientUpdateManager();
        var id = ServerUpdatePacketId.CoopAssistEquipment;
        var one = new byte[1024];
        var added = 0;
        while (manager.QueueCoopAssist((byte)AssistPacket.Equipment, one, false)) added++;
        Check(added > 1, "queue collects multiple same-kind frames into one slot");
        Check(!manager.QueueCoopAssist((byte)AssistPacket.Equipment, one, false), "queue refuses a frame that no longer fits");
        var prop = typeof(SSMP.Networking.Client.ClientUpdateManager).GetProperty("CurrentUpdatePacket",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var packet = (ServerUpdatePacket)prop.GetValue(manager);
        Check(packet.TryGetSendingPacketData(id, out var raw) && raw is CoopAssistPacketData slot &&
              slot.Count == added && slot.PayloadBytes <= CoopAssistPacketData.MaxPayloadBytes,
            "bounded native slot keeps exactly the accepted frames");
        var wire = new Packet();
        packet.CreatePacket(wire);
        Check(wire.Length <= ushort.MaxValue, "native queue output remains a valid two-byte length packet");

        // Replacing a single state slot must discard the older value, not append a stale burst.
        var before = new byte[] { 1, 1, 1 };
        var after = new byte[] { 2, 2, 2 };
        Check(manager.QueueCoopAssist((byte)AssistPacket.HostAnchor, before, true), "replace first state");
        Check(manager.QueueCoopAssist((byte)AssistPacket.HostAnchor, after, true), "replace latest state");
        var hostId = ServerUpdatePacketId.CoopAssistHostAnchor;
        // GetPacketData exposes the slot dictionary without an out parameter.
        var packetMap = (Dictionary<ServerUpdatePacketId, IPacketData>)prop.GetValue(manager).GetType()
            .GetMethod("GetPacketData").Invoke(prop.GetValue(manager), null);
        Check(packetMap[hostId] is CoopAssistPacketData replacedSlot && replacedSlot.Count == 1 &&
              replacedSlot.Items[0].SequenceEqual(after) && replacedSlot.DropReliableDataIfNewerExists,
            "single state slot is replaced by the newest frame and carries drop-older reliability");
    }

    static void TestOutbox()
    {
        var delivered = new List<(ushort Peer, AssistPacket Kind, byte[] Frame, bool Replace)>();
        var accept = true;
        var sender = new AssistSender(true, _ => true, (peer, kind, frame, replace) =>
        {
            if (!accept) return false;
            delivered.Add((peer, kind, frame, replace));
            return true;
        });
        var first = new Appearance { Id = 0, Colour = "11111111" };
        var second = new Appearance { Id = 0, Colour = "22222222" };
        sender.SendSingleData(AssistPacket.Appearance, first);
        sender.SendSingleData(AssistPacket.Appearance, second);
        sender.Flush();
        Check(delivered.Count == 1 && delivered[0].Replace, "single state is coalesced before a flush");
        var receiver = new AssistReceiver();
        var coalesced = (Appearance)AssistWire.Decode(AssistPacket.Appearance,
            receiver.Accept(0, AssistPacket.Appearance, delivered[0].Frame));
        Check(coalesced.Colour == "22222222", "coalesced single state is the newest value");
        delivered.Clear();
        sender.Flush();
        Check(delivered.Count == 0, "delivered single state is not sent again");

        accept = false;
        for (int i = 0; i < 20; i++)
            sender.SendCollectionData(AssistPacket.TeamTravel, new TeamTravelMessage
            {
                Kind = TravelKind.Request, Peer = (ushort)(i % 7), Token = Guid.NewGuid().ToString("N")
            });
        Check(sender.QueuedBytes > 0 && sender.BlockedFlushes == 0, "ordered messages wait in the bounded outbox");
        sender.Flush();
        Check(delivered.Count == 0 && sender.BlockedFlushes > 0, "a full native slot leaves the outbox intact");
        accept = true;
        sender.Flush();
        Check(delivered.Count == 20 && delivered.All(row => !row.Replace), "backpressured collection drains in order, without replacement");
        var ids = new List<ushort>();
        foreach (var row in delivered)
        {
            receiver = new AssistReceiver();
            ids.Add(((TeamTravelMessage)AssistWire.Decode(AssistPacket.TeamTravel,
                receiver.Accept(0, AssistPacket.TeamTravel, row.Frame))).Peer);
        }
        Check(ids.SequenceEqual(Enumerable.Range(0, 20).Select(i => (ushort)(i % 7))), "collection messages retain FIFO order");

        // Queue cap: 100 large snapshots far exceed 8 MiB. The outbox reports drops instead
        // of growing without bound, and always stays within its declared budget.
        accept = false;
        delivered.Clear();
        var large = HostSnapshotMessage.FromJson(Guid.NewGuid().ToString("N"), "{\"blob\":\"" + new string('q', 100000) + "\"}");
        for (int i = 0; i < 100; i++) sender.SendCollectionData(AssistPacket.HostSnapshot, large);
        Check(sender.QueuedBytes <= AssistSender.MaxQueuedBytes && sender.DroppedMessages > 0,
            "outbox enforces its byte cap and records dropped work");
        Check(sender.QueuedBytes > AssistSender.MaxQueuedBytes - 110000, "outbox fills close to its cap rather than dropping all work");
        sender.Reset();
        Check(sender.QueuedBytes == 0, "reset releases all queued messages");
        accept = true;
        sender.Flush();
        Check(delivered.Count == 0, "reset outbox does not flush stale session messages");
    }

    static void Main()
    {
        Check(AppearanceWire.CanSend(true), "connected transport can send without an addon id");
        Check(AppearanceWire.CanSend(true, null), "compatibility overload ignores the old addon id");
        Check(!AppearanceWire.CanSend(false), "disconnected sender is blocked");
        var original = new Appearance { Id = 65535, Colour = "00FF11FF" };
        var received = ThroughWire(original, AssistPacket.Appearance);
        Check(received.Colour == original.Colour, "appearance codec");
        var forwarded = CheckAppearanceRelay(received, out var styles);
        Check(styles.Count == 2, "name style relay");
        foreach (var style in styles) Check(ThroughWire(style, AssistPacket.NameStyle).Flags == style.Flags, "name style wire codec");

        for (int i = 0; i < 20; i++)
        {
            var sent = new NameStyleMessage { Id = 65535, Flags = (byte)(i % 2) };
            var atPeer = (NameStyleMessage)AssistWire.Decode(AssistPacket.NameStyle, AssistWire.Encode(sent));
            Check(atPeer.Id == sent.Id && atPeer.Flags == sent.Flags && atPeer.Valid, "name style round-trip");
        }
        for (int flags = 2; flags < 256; flags++)
            Check(!new NameStyleMessage { Flags = (byte)flags }.Valid, "reject unsupported style bits");

        var anchor = new HostAnchor { Session = "0123456789abcdef0123456789abcdef", Sequence = 8, Host = 2, Scene = "Bone_11", Gate = "left1", X = 2, Y = 3 };
        var anchorBack = ThroughWire(anchor, AssistPacket.HostAnchor);
        Check(anchorBack.Scene == anchor.Scene && anchorBack.Sequence == 8 && anchorBack.X == 2 && anchorBack.Y == 3, "anchor codec");

        // Wide map flag set: old 28 maps plus the six Bay DLC maps and the drawing-tool bit.
        var mapState = new SharedMapProgress { Flags = (1UL << 34) | (1UL << 33) | (1UL << 28) | (1UL << 20) | 17UL, Quill = 2 };
        for (int i = 0; i < 80; i++) mapState.Rooms[1].Add("Mapped_Room_" + i);
        Check(SharedMapProgress.OwnershipFields.Length == 35 && SharedMapProgress.OwnershipFields.Contains("HasBayKelpForestMap"),
            "all 34 map ownership flags plus hasQuill are present");
        Check(SharedMapProgress.ValidFlags == (1UL << 35) - 1, "valid mask covers all 35 bits");
        var mapToken = Guid.NewGuid().ToString("N"); var mapEpoch = Guid.NewGuid().ToString("N");
        var restored = new SharedMapProgress();
        foreach (var message in SharedMapMessage.Batches(SharedMapKind.State, mapToken, mapEpoch, mapState))
        {
            foreach (var flag in new[] { true, false })
            {
                var mapped = ThroughWire(message, AssistPacket.SharedMaps);
                Check(mapped.Token == mapToken && mapped.Epoch == mapEpoch && mapped.Valid, "wide map message survives codec");
                restored.Merge(mapped.Progress());
            }
        }
        Check(restored.Same(mapState), "all wide-map flag bits and batches survive");

        TestWireLimitsAndFragments();
        TestPacketSlotBounds();
        TestUpdatePacketSlots();
        TestQueueHonorsBounds();
        TestOutbox();
        TestRosaries();
        Console.WriteLine("Passed " + checks + " Coop Assist wire, fragmentation, bounded-slot, DLC map and rosary checks. No sockets or Unity runtime.");
    }

    static void TestRosaries()
    {
        var debtor = new RosaryLedger();
        var lender = new RosaryLedger();
        var id = Guid.NewGuid().ToString("N");
        var amount = 40;
        var debt = new RosaryTransfer { Id = id, Amount = amount, Remaining = RosaryLedger.OverdueSeconds,
            Mode = RosaryMode.Loan, State = RosaryTransferState.Accepted, Peer = lender.Owner };
        var credit = new RosaryTransfer { Id = id, Amount = amount, Remaining = RosaryLedger.OverdueSeconds,
            Mode = RosaryMode.Loan, State = RosaryTransferState.Accepted, Peer = debtor.Owner, Outgoing = true };
        debtor.Transfers.Add(id, debt);
        lender.Transfers.Add(id, credit);
        var early = debtor.Repay(debt, 12);
        Check(!early.Interest && early.Amount == 12, "early manual payment carries no interest");
        Check(lender.CanReceive(credit, early), "the lender accepts the principal payment");
        lender.Receive(credit, early);
        Check(debt.Advance(300) == 0 && debt.Remaining == 300 && !debt.Overdue,
            "the clock counts down only while it is ticked");
        Check(debt.Advance(300) == 3 && debt.Remaining == 0 && debt.Overdue,
            "reaching the deadline adds the first 3-rosary period");
        Check(debt.Advance(0) == 0 && debt.Remaining == 0, "a zero tick freezes the clock");
        var overdue = debtor.Repay(debt, 10);
        Check(overdue.Interest && debt.Balance == 21, "an overdue payment carries the period interest");
        Check(lender.CanReceive(credit, overdue), "can receive overdue payment after an older payment");
        lender.Receive(credit, overdue);
        Check(!lender.CanReceive(credit, overdue), "duplicate payment is idempotent");
        var remainder = debtor.Repay(debt, 99);
        Check(remainder.Amount == 21 && debt.Balance == 0, "remaining debt drains only its balance");
        Check(debt.Advance(RosaryLedger.OverdueSeconds * 5) == 0 && debt.Balance == 0,
            "a settled loan never accrues interest again");

        var second = new RosaryTransfer { Id = Guid.NewGuid().ToString("N"), Amount = 40,
            Remaining = RosaryLedger.OverdueSeconds, Mode = RosaryMode.Loan, State = RosaryTransferState.Accepted };
        debtor.Transfers[second.Id] = second;
        Check(second.Advance(RosaryLedger.OverdueSeconds) == 3 && second.Interest == 3, "first period adds three rosaries");
        Check(second.Advance(RosaryLedger.OverdueSeconds) == 3 && second.Interest == 6, "second overdue period adds another three");
        Check(second.Balance == 46, "compounding interest stays on the balance");

        var mirror = new RosaryTransfer { Id = Guid.NewGuid().ToString("N"), Amount = 10, Outgoing = true,
            Remaining = RosaryLedger.OverdueSeconds, Mode = RosaryMode.Loan, State = RosaryTransferState.Accepted };
        lender.Transfers[mirror.Id] = mirror;
        var overpay = new RosaryPayment { Id = Guid.NewGuid().ToString("N"), Transfer = mirror.Id, Amount = 99 };
        Check(lender.CanReceive(mirror, overpay), "an over-large payment is accepted rather than lost");
        lender.Receive(mirror, overpay);
        Check(mirror.Balance == 0 && mirror.Repaid == 10, "receiving clamps to the outstanding debt");
        lender.Receive(credit, remainder);
        Check(credit.Balance == 0 && credit.Repaid == 43, "both ends agree on principal and interest");
        Check(debtor.Refund(debt) == null, "duplicate refund does not cancel previous repayments");
        var bench = new RosaryTransfer { Id = Guid.NewGuid().ToString("N"), Amount = 15, Mode = RosaryMode.Bench,
            State = RosaryTransferState.Accepted };
        var refund = debtor.Refund(bench);
        Check(refund.Amount == 15 && refund.Refund && debtor.Refund(bench) == null, "bench refunds exact contribution once");
        Check(!debtor.Debts.Contains(bench), "bench never appears as loan");
        var race = new TollPaymentRace();
        Check(race.TrySettle("bench", "first", "a", 100, 100, 0, out bool refundFirst) && !refundFirst, "first bench payment wins");
        Check(race.TrySettle("bench", "second", "b", 102, 102, 2, out bool refundSecond) && refundSecond, "crossed payment is refunded");
        Check(race.TrySettle("bench", "second", "b", 102, 300, 200, out bool refundRetry) && refundRetry, "duplicate report retains refund result");
        Check(race.TrySettle("bench", "old", "c", 80, 300, 200, out bool refundOld) && !refundOld, "stale payment stays separate");

        var ask = new RosaryMessage { Kind = RosaryKind.Ask, Mode = RosaryMode.Loan, From = debtor.Owner,
            To = lender.Owner, Id = id, Amount = amount, Label = "商店", Ref = "圣堡" };
        var payment = new RosaryMessage { Kind = RosaryKind.Payment, Mode = RosaryMode.Loan, From = debtor.Owner,
            To = lender.Owner, Id = overdue.Id, Ref = id, Amount = overdue.Amount, Flag = true };
        var askBack = ThroughWire(ask, AssistPacket.Rosaries);
        var paymentBack = ThroughWire(payment, AssistPacket.Rosaries);
        Check(askBack.Valid && paymentBack.Valid, "same-frame economy messages survive wire codec");
        Check(askBack.Amount == amount && askBack.Label == "商店" && askBack.Ref == "圣堡" &&
            paymentBack.Flag && paymentBack.Ref == id, "approval and repayment identity survive the wire");
        ask.Amount = -1;
        Check(!ask.Valid, "invalid negative amount rejected");
        var owner = RosaryMessage.Identity(id, "original-auth-key");
        Check(owner == RosaryMessage.Identity(id, "original-auth-key") &&
            owner != RosaryMessage.Identity(id, "another-auth-key"), "save identity is stable and bound to auth key");
    }
}
