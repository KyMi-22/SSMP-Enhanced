using System;
using System.Buffers;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;

namespace Silksong.CoopAssist
{
    internal static class TransportLifecycleRepairs
    {
        const string HarmonyId = "silksong.coopassist.transportlifecycle";
        static ManualLogSource log;
        static FieldInfo socketField, datagramField, dtlsField, tokenSourceField, tlsClientField, handshakeField;
        static MethodInfo enqueueMethod, receiveMethod, closeDtls, closeDatagram, disposeDatagram, cancelTls;
        static int packetLimit;

        delegate bool EnqueueDatagram(byte[] buffer, int length, CancellationToken token, string source);
        delegate int ReceiveDatagram(byte[] buffer, int offset, int length, int waitMilliseconds);

        internal static void Install(ManualLogSource logger)
        {
            var client = typeof(SSMP.SSMPPlugin).Assembly.GetType("SSMP.Networking.Client.DtlsClient", true);
            socketField = Field(client, "_socket");
            datagramField = Field(client, "_clientDatagramTransport");
            dtlsField = Field(client, "<DtlsTransport>k__BackingField");
            tokenSourceField = Field(client, "_receiveTaskTokenSource");
            tlsClientField = Field(client, "_tlsClient");
            handshakeField = AccessTools.Field(client, "_handshakeThread");
            packetLimit = (int)Field(client, "MaxPacketSize").GetRawConstantValue();
            enqueueMethod = Method(datagramField.FieldType, "TryEnqueueReceivedData",
                typeof(byte[]), typeof(int), typeof(CancellationToken), typeof(string));
            receiveMethod = Method(dtlsField.FieldType, "Receive", typeof(byte[]), typeof(int), typeof(int), typeof(int));
            closeDtls = Method(dtlsField.FieldType, "Close");
            closeDatagram = Method(datagramField.FieldType, "Close");
            disposeDatagram = Method(datagramField.FieldType, "Dispose");
            cancelTls = Method(tlsClientField.FieldType, "Cancel");
            var socketLoop = Method(client, "SocketReceiveLoop", typeof(CancellationToken));
            var dtlsLoop = Method(client, "DtlsReceiveLoop", typeof(CancellationToken));
            var disconnect = Method(client, "InternalDisconnect");
            log = logger;

            var harmony = new Harmony(HarmonyId);
            try
            {
                harmony.Patch(socketLoop, prefix: Patch(nameof(ReceiveSocket)));
                harmony.Patch(dtlsLoop, prefix: Patch(nameof(ReceiveSecure)));
                harmony.Patch(disconnect, prefix: Patch(nameof(Disconnect)));
            }
            catch
            {
                harmony.UnpatchSelf();
                throw;
            }
        }

        internal static void Uninstall() => new Harmony(HarmonyId).UnpatchSelf();

        static FieldInfo Field(Type type, string name) =>
            AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);

        static MethodInfo Method(Type type, string name, params Type[] parameters) =>
            AccessTools.Method(type, name, parameters) ?? throw new MissingMethodException(type.FullName, name);

        static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(TransportLifecycleRepairs), name);

        static bool ReceiveSocket(object __instance, CancellationToken __0)
        {
            // A worker owns the socket and queue captured for its connection, even during teardown.
            var socket = (Socket)socketField.GetValue(__instance);
            var datagram = datagramField.GetValue(__instance);
            if (__0.IsCancellationRequested || socket == null || datagram == null) return false;
            if (!socket.Connected)
            {
                log.LogWarning("[Transport] UDP receive needs a connected peer socket.");
                return false;
            }

            var enqueue = (EnqueueDatagram)enqueueMethod.CreateDelegate(typeof(EnqueueDatagram), datagram);
            var buffer = ArrayPool<byte>.Shared.Rent(packetLimit + 1);
            try
            {
                while (!__0.IsCancellationRequested)
                {
                    int length;
                    try
                    {
                        length = socket.Receive(buffer, 0, packetLimit + 1, SocketFlags.None);
                    }
                    catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset ||
                        e.SocketErrorCode == SocketError.MessageSize || e.SocketErrorCode == SocketError.TimedOut)
                    {
                        // Windows may report an ICMP reset or truncated datagram before the next valid packet.
                        continue;
                    }
                    catch (SocketException e)
                    {
                        if (!__0.IsCancellationRequested)
                            log.LogWarning("[Transport] UDP receive stopped: " + e.SocketErrorCode);
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }

                    if (length == 0 || length > packetLimit || __0.IsCancellationRequested) continue;
                    var packet = new byte[length];
                    Buffer.BlockCopy(buffer, 0, packet, 0, length);
                    try
                    {
                        if (!enqueue(packet, length, __0, nameof(ReceiveSocket))) break;
                    }
                    catch (OperationCanceledException) { break; }
                    catch (ObjectDisposedException) { break; }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
            return false;
        }

        static bool ReceiveSecure(object __instance, CancellationToken __0, ref Action<byte[], int> ___DataReceivedEvent)
        {
            var transport = dtlsField.GetValue(__instance);
            if (__0.IsCancellationRequested || transport == null) return false;

            var receive = (ReceiveDatagram)receiveMethod.CreateDelegate(typeof(ReceiveDatagram), transport);
            while (!__0.IsCancellationRequested)
            {
                var buffer = ReceiveScratch.Buffer(packetLimit);
                int length;
                try
                {
                    length = ReceiveScratch.Received(receive(buffer, 0, buffer.Length, 5));
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                {
                    if (!__0.IsCancellationRequested) log.LogWarning("[Transport] DTLS receive stopped: " + e.Message);
                    break;
                }
                if (length >= 0 && !__0.IsCancellationRequested) ___DataReceivedEvent?.Invoke(buffer, length);
            }
            return false;
        }

        static bool Disconnect(object __instance)
        {
            CancellationTokenSource tokens;
            object transport, datagram, tlsClient;
            Socket socket;
            lock (__instance)
            {
                tokens = (CancellationTokenSource)Detach(tokenSourceField, __instance);
                transport = Detach(dtlsField, __instance);
                datagram = Detach(datagramField, __instance);
                tlsClient = Detach(tlsClientField, __instance);
                socket = (Socket)Detach(socketField, __instance);
            }

            // A failure to send the DTLS close alert must still close the native socket.
            if (tokens != null) Clean(tokens.Cancel);
            Call(closeDtls, transport);
            Call(closeDatagram, datagram);
            if (socket != null) Clean(socket.Dispose);
            Call(cancelTls, tlsClient);
            Call(disposeDatagram, datagram);
            if (tokens != null) Clean(tokens.Dispose);
            // 0.5.38 added this reference to the handshake thread; keep it detached as the
            // stock InternalDisconnect would have done.
            if (handshakeField != null) handshakeField.SetValue(__instance, null);
            return false;
        }

        static object Detach(FieldInfo field, object instance)
        {
            var value = field.GetValue(instance);
            field.SetValue(instance, null);
            return value;
        }

        static void Call(MethodInfo method, object instance)
        {
            if (instance != null) Clean(() => method.Invoke(instance, null));
        }

        static void Clean(Action release)
        {
            try { release(); }
            catch (Exception e)
            {
                var error = e is TargetInvocationException ? e.InnerException ?? e : e;
                log.LogWarning("[Transport] UDP cleanup: " + error.Message);
            }
        }
    }
}
