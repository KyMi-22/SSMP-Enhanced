using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using Silksong.CoopAssist;

static class AppearanceEnvelopeTests
{
    static readonly Assembly Native=typeof(IPacket).Assembly;
    static readonly Type Packet=Native.GetType("SSMP.Networking.Packet.Packet",true);
    static readonly Type Addon=Native.GetType("SSMP.Networking.Packet.AddonPacketData",true);
    static readonly Type Info=Native.GetType("SSMP.Networking.Packet.AddonPacketInfo",true);
    static int checks;
    static void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
    static MethodInfo Method(Type t,string name)
    {for(;t!=null;t=t.BaseType){var m=t.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly);if(m!=null)return m;}throw new Exception(name);}
    static Type Shell(string name)=>Native.GetType("SSMP.Networking.Packet.Update."+name,true);
    static IPacketData ThroughEnvelope(string type,IPacketData data,Func<byte,IPacketData> factory,bool includeAnchor=false,AssistPacket kind=AssistPacket.Appearance)
    {
        var shell=Activator.CreateInstance(Shell(type));
        var count=(byte)Enum.GetValues(typeof(AssistPacket)).Length;
        var addon=Activator.CreateInstance(Addon,new object[]{count});
        var records=(IDictionary)Addon.GetProperty("PacketData").GetValue(addon);
        records.Add((byte)kind,data);
        if(includeAnchor)records.Add((byte)0,new HostAnchor{Session="abcd",Sequence=8,Host=0,Scene="Bone_11",Gate="left1",X=2,Y=3});
        var dictionaryType=typeof(System.Collections.Generic.Dictionary<,>).MakeGenericType(typeof(byte),Addon);
        var input=(IDictionary)Activator.CreateInstance(dictionaryType);input.Add((byte)0,addon);
        var writer=(IPacket)Activator.CreateInstance(Packet);
        Method(shell.GetType(),"WriteAddonDataDict").Invoke(shell,new object[]{writer,input});
        var bytes=(byte[])Packet.GetMethod("ToArray").Invoke(writer,null);
        var reader=(IPacket)Activator.CreateInstance(Packet,new object[]{bytes});
        var infoTable=(IDictionary)Method(shell.GetType(),"get_AddonPacketInfoDict").Invoke(null,null);
        infoTable[(byte)0]=Activator.CreateInstance(Info,new object[]{factory,count});
        var output=(IDictionary)Activator.CreateInstance(dictionaryType);
        Method(shell.GetType(),"ReadAddonDataDict").Invoke(shell,new object[]{reader,output});
        var result=(IDictionary)Addon.GetProperty("PacketData").GetValue(output[(byte)0]);
        if(includeAnchor)Check(((HostAnchor)result[(byte)0]).Scene=="Bone_11","anchor survives colour relay");
        return (IPacketData)result[(byte)kind];
    }
    static Appearance CheckAppearanceRelay(Appearance received)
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
            repair.Data.Colour == "FFFFFFFF", "requester's next heartbeat repairs a stale UDP resend without a room broadcast");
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

        var styleBroadcasts = new List<NameStyleMessage>();
        var styles = new PeerAppearanceRelay<byte, NameStyleMessage>(online.Contains,
            (peer, flags) => new NameStyleMessage { Id = peer, Flags = flags },
            styleBroadcasts.Add, (_, _) => { });
        styles.Publish(0, 0);
        styles.Publish(0, 1);
        styles.Publish(0, 1);
        Check(styleBroadcasts.Count == 2 && styleBroadcasts.All(data => data.Id == 0) &&
            !styleBroadcasts[0].Bold && styleBroadcasts[1].Bold, "regular and bold name styles broadcast only on change");
        return forwarded;
    }

    static void Main()
    {
        Check(!AppearanceWire.CanSend(true,null),"transport connected before addon auth is not ready");
        Check(AppearanceWire.CanSend(true,(byte)0),"addon ID zero is valid");
        Check(!AppearanceWire.CanSend(false,(byte)0),"disconnected sender is blocked");
        var original=new Appearance{Id=65535,Colour="00FF11FF"};
        var received=(Appearance)ThroughEnvelope("ServerUpdatePacket",original,id=>AppearanceWire.ServerData((AssistPacket)id));
        Check(received.Colour==original.Colour,"client to server single envelope");
        var forwarded=CheckAppearanceRelay(received);
        var batch=new PacketDataCollection<Appearance>();batch.DataInstances.Add(forwarded);
        var old=(Appearance)ThroughEnvelope("ClientUpdatePacket",batch,id=>id==0?(IPacketData)new HostAnchor():new Appearance());
        Check(!Appearance.Valid(old.Colour),"reproduce 0.2.0 collection/single decoder mismatch");
        for(ushort n=0;n<100;n++)
        {
            var both=new PacketDataCollection<Appearance>();
            both.DataInstances.Add(new Appearance{Id=0,Colour="00FF11FF"});
            both.DataInstances.Add(new Appearance{Id=1,Colour="FF3300FF"});
            var decoded=(RawPacketDataCollection)ThroughEnvelope("ClientUpdatePacket",both,id=>AppearanceWire.ClientData((AssistPacket)id),true);
            var rows=decoded.DataInstances.Cast<Appearance>().ToArray();
            Check(rows.Length==2&&rows[0].Id==0&&rows[1].Id==1,"multiple players remain distinct");
            Check(rows[0].Colour=="00FF11FF"&&rows[1].Colour=="FF3300FF","server to clients colour batch");
        }
        for(int i=0;i<20;i++)
        {
            var sent=new NameStyleMessage{Id=65535,Flags=(byte)(i%2)};
            var atServer=(NameStyleMessage)ThroughEnvelope("ServerUpdatePacket",sent,id=>AppearanceWire.ServerData((AssistPacket)id),false,AssistPacket.NameStyle);
            Check(atServer.Valid && atServer.Bold==(i%2==1),"name style client-to-server codec");
            var rows=new PacketDataCollection<NameStyleMessage>();
            rows.DataInstances.Add(new NameStyleMessage{Id=0,Flags=atServer.Flags});
            rows.DataInstances.Add(new NameStyleMessage{Id=1,Flags=(byte)(1-atServer.Flags)});
            var atClient=(RawPacketDataCollection)ThroughEnvelope("ClientUpdatePacket",rows,id=>AppearanceWire.ClientData((AssistPacket)id),true,AssistPacket.NameStyle);
            var decoded=atClient.DataInstances.Cast<NameStyleMessage>().ToArray();
            Check(decoded.Length==2 && decoded[0].Id==0 && decoded[1].Id==1,"style collection preserves separate peers");
            Check(decoded[0].Bold!=decoded[1].Bold,"peer bold settings remain independent");
        }
        for(int flags=2;flags<256;flags++)
            Check(!new NameStyleMessage{Flags=(byte)flags}.Valid,"reject unsupported style bits");
        var mapState=new SharedMapProgress{Flags=17,Quill=2};
        for(int i=0;i<80;i++)mapState.Rooms[1].Add("Mapped_Room_"+i);
        var mapToken=Guid.NewGuid().ToString("N");var mapEpoch=Guid.NewGuid().ToString("N");
        foreach(var direction in new[]{"ServerUpdatePacket","ClientUpdatePacket"})
        {
            var mapBatch=new PacketDataCollection<SharedMapMessage>();
            foreach(var message in SharedMapMessage.Batches(SharedMapKind.State,mapToken,mapEpoch,mapState))mapBatch.DataInstances.Add(message);
            var mapped=(RawPacketDataCollection)ThroughEnvelope(direction,mapBatch,
                id=>direction=="ServerUpdatePacket"?AppearanceWire.ServerData((AssistPacket)id):AppearanceWire.ClientData((AssistPacket)id),true,AssistPacket.SharedMaps);
            var restored=new SharedMapProgress();
            foreach(var message in mapped.DataInstances.Cast<SharedMapMessage>())
            {Check(message.Token==mapToken && message.Epoch==mapEpoch,"map nonce and epoch survive native envelope");restored.Merge(message.Progress());}
            Check(restored.Same(mapState),"all map batches survive native addon framing in both directions");
        }
        TestRosaries();
        Console.WriteLine("Passed "+checks+" native addon-envelope and rosary ledger checks. No sockets or Unity.");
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
        Check(debt.Advance(0) == 0 && debt.Remaining == 0, "a zero tick (both players apart) freezes the clock");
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
        Check(second.Advance(RosaryLedger.OverdueSeconds) == 3 && second.Interest == 3,
            "first period adds three rosaries");
        Check(second.Advance(RosaryLedger.OverdueSeconds) == 3 && second.Interest == 6,
            "second overdue period adds another three, on top of the first");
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
        Check(debtor.Refund(debt) == null, "native duplicate refund does not cancel previous repayments");
        var bench = new RosaryTransfer { Id = Guid.NewGuid().ToString("N"), Amount = 15, Mode = RosaryMode.Bench,
            State = RosaryTransferState.Accepted };
        var refund = debtor.Refund(bench);
        Check(refund.Amount == 15 && refund.Refund && debtor.Refund(bench) == null, "bench refunds exact contribution once");
        Check(!debtor.Debts.Contains(bench), "bench never appears as loan");
        var race = new TollPaymentRace();
        Check(race.TrySettle("bench", "first", "a", 100, 100, 0, out bool refundFirst) && !refundFirst,
            "first bench payment wins");
        Check(race.TrySettle("bench", "second", "b", 102, 102, 2, out bool refundSecond) && refundSecond,
            "crossed payment is refunded");
        Check(race.TrySettle("bench", "second", "b", 102, 300, 200, out bool refundRetry) && refundRetry,
            "duplicate report retains its refund result");
        Check(race.TrySettle("bench", "old", "c", 80, 300, 200, out bool refundOld) && !refundOld,
            "reconnect does not group a stale payment with a new bench rental");

        var ask = new RosaryMessage { Kind = RosaryKind.Ask, Mode = RosaryMode.Loan, From = debtor.Owner,
            To = lender.Owner, Id = id, Amount = amount, Label = "商店", Ref = "圣堡" };
        var payment = new RosaryMessage { Kind = RosaryKind.Payment, Mode = RosaryMode.Loan, From = debtor.Owner,
            To = lender.Owner, Id = overdue.Id, Ref = id, Amount = overdue.Amount, Flag = true };
        foreach (var direction in new[] {"ServerUpdatePacket", "ClientUpdatePacket"})
        {
            var batch = new PacketDataCollection<RosaryMessage>();
            batch.DataInstances.Add(ask);
            batch.DataInstances.Add(payment);
            var decoded = (RawPacketDataCollection)ThroughEnvelope(direction, batch,
                packetId => direction == "ServerUpdatePacket" ? AppearanceWire.ServerData((AssistPacket)packetId) :
                    AppearanceWire.ClientData((AssistPacket)packetId), true, AssistPacket.Rosaries);
            var rows = decoded.DataInstances.Cast<RosaryMessage>().ToArray();
            Check(rows.Length == 2 && rows.All(row => row.Valid), "same-frame economy messages survive native collection");
            Check(rows[0].Amount == amount && rows[0].Label == "商店" && rows[0].Ref == "圣堡" &&
                rows[1].Flag && rows[1].Ref == id,
                "approval and repayment identity survive the wire");
        }
        ask.Amount = -1;
        Check(!ask.Valid, "invalid negative amount rejected");
        var owner = RosaryMessage.Identity(id, "original-auth-key");
        Check(owner == RosaryMessage.Identity(id, "original-auth-key") &&
            owner != RosaryMessage.Identity(id, "another-auth-key"), "save identity stable across reconnect, bound to auth key");
    }

}
