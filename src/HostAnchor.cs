using SSMP.Networking.Packet;

namespace Silksong.CoopAssist
{
    // The numeric order is shared with SSMP's appended CoopAssist* update slots.
    public enum AssistPacket : byte
    {
        HostAnchor = 0, Appearance = 1, TeamTravel = 2, HostSnapshot = 3,
        NameStyle = 4, SharedMaps = 5, Rosaries = 6, Equipment = 7
    }
    public sealed class HostAnchor : IPacketData
    {
        public string Session = "", Scene = "", Gate = "";
        public ulong Sequence;
        public ushort Host;
        public float X, Y;
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => true;
        public void WriteData(IPacket p)
        { p.Write(Session); p.Write(Sequence); p.Write(Host); p.Write(Scene); p.Write(Gate); p.Write(X); p.Write(Y); }
        public void ReadData(IPacket p)
        { Session = p.ReadString(); Sequence = p.ReadULong(); Host = p.ReadUShort(); Scene = p.ReadString(); Gate = p.ReadString(); X = p.ReadFloat(); Y = p.ReadFloat(); }
    }
}
