using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using BepInEx.Logging;
using Silksong.CoopAssist;
using SSMP.Api.Client;

static class TransportLifecycleTests
{
    const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly Assembly Ssmp = typeof(ClientAddon).Assembly;
    static readonly Type Client = Ssmp.GetType("SSMP.Networking.Client.DtlsClient", true);
    static readonly Type Server = Ssmp.GetType("SSMP.Networking.Server.DtlsServer", true);

    static void Main()
    {
        TransportLifecycleRepairs.Install(new ManualLogSource("Transport lifecycle tests"));
        try
        {
            using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var port = ((IPEndPoint)listener.LocalEndPoint).Port;
            var server = Activator.CreateInstance(Server);
            Invoke(server, "Start", port, listener);
            try
            {
                var client = Activator.CreateInstance(Client);
                var delivered = new ConcurrentQueue<byte>();
                using var received = new AutoResetEvent(false);
                Client.GetEvent("DataReceivedEvent").AddEventHandler(client, (Action<byte[], int>)((packet, length) =>
                {
                    if (length == 1)
                    {
                        delivered.Enqueue(packet[0]);
                        received.Set();
                    }
                }));

                using (var blackHole = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    blackHole.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                    try
                    {
                        Invoke(client, "Connect", "127.0.0.1", ((IPEndPoint)blackHole.LocalEndPoint).Port, null);
                        throw new InvalidOperationException("the DTLS handshake with a silent endpoint should fail");
                    }
                    catch (TargetInvocationException e) when (e.InnerException is IOException) { }
                    CheckDetached(client);
                }

                for (byte attempt = 1; attempt <= 6; attempt++)
                {
                    // Hole punching passes a pre-bound socket already connected to the peer to the same DTLS client.
                    using var boundSocket = attempt % 2 == 0 ? new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) : null;
                    boundSocket?.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                    boundSocket?.Connect(new IPEndPoint(IPAddress.Loopback, port));
                    Invoke(client, "Connect", "127.0.0.1", port, boundSocket);
                    var socket = (Socket)Field(client, "_socket");
                    var endPoint = (IPEndPoint)socket.LocalEndPoint;
                    var peers = (IDictionary)Field(server, "_connections");
                    object serverTransport = null;
                    Check(SpinWait.SpinUntil(() =>
                    {
                        var connection = peers[endPoint];
                        var peer = connection == null ? null : Property(connection, "Client");
                        serverTransport = peer == null ? null : Property(peer, "DtlsTransport");
                        return serverTransport != null;
                    }, TimeSpan.FromSeconds(3)), "server completed the handshake");

                    // Send real loopback datagrams that exceed both the protocol budget and socket read capacity,
                    // followed by valid encrypted data from the same socket.
                    listener.SendTo(new byte[1401], endPoint);
                    listener.SendTo(new byte[4096], endPoint);
                    Invoke(serverTransport, "Send", new byte[] { attempt }, 0, 1);
                    Check(received.WaitOne(TimeSpan.FromSeconds(3)), "valid DTLS payload delivered after oversized UDP datagrams");
                    Check(delivered.TryDequeue(out var value) && value == attempt, "packet belongs to this connection");

                    if (attempt == 3) socket.Dispose();
                    Invoke(client, "Disconnect");
                    Invoke(client, "Disconnect");
                    try
                    {
                        _ = socket.RemoteEndPoint;
                        throw new InvalidOperationException("the underlying UDP socket remained open");
                    }
                    catch (ObjectDisposedException) { }
                    CheckDetached(client);
                    Invoke(server, "DisconnectClient", endPoint);
                }
            }
            finally { Invoke(server, "Stop"); }
        }
        finally { TransportLifecycleRepairs.Uninstall(); }
        Console.WriteLine("Passed real DTLS timeout recovery, six loopback handshakes and teardowns, and payloads after oversized UDP datagrams.");
    }

    static object Field(object target, string name) => target.GetType().GetField(name, AllMembers).GetValue(target);
    static object Property(object target, string name) => target.GetType().GetProperty(name, AllMembers).GetValue(target);
    static object Invoke(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, AllMembers).Invoke(target, args);

    static void CheckDetached(object client) =>
        Check(Field(client, "_socket") == null && Field(client, "_clientDatagramTransport") == null &&
            Field(client, "_receiveTaskTokenSource") == null && Property(client, "DtlsTransport") == null,
            "disconnect detached the previous connection state");

    static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
