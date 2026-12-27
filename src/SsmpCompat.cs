using SSMP.Game.Client;
using SSMP.Game.Server;
using SSMP.Networking.Client;
using SSMP.Networking.Packet;
using SSMP.Networking.Server;
using SSMP.Ui;

namespace Silksong.CoopAssist
{
    // The bundled SSMP 0.5.38.1 build is compiled with InternalsVisibleTo for this assembly.
    // These two small facades keep the Coop Assist feature code on the same names it used
    // before upstream removed its public addon API, without turning all of SSMP public again.
    internal sealed class SsmClient
    {
        internal readonly ClientManager ClientManager;
        internal readonly NetClient NetClient;
        internal readonly UiManager UiManager;
        internal readonly PacketManager Packets;

        internal SsmClient(ClientManager clientManager, NetClient netClient, UiManager uiManager, PacketManager packets)
        {
            ClientManager = clientManager;
            NetClient = netClient;
            UiManager = uiManager;
            Packets = packets;
        }
    }

    internal sealed class SsmServer
    {
        internal readonly ServerManager ServerManager;
        internal readonly NetServer NetServer;
        internal readonly PacketManager Packets;

        internal SsmServer(ServerManager serverManager, NetServer netServer, PacketManager packets)
        {
            ServerManager = serverManager;
            NetServer = netServer;
            Packets = packets;
        }
    }
}
