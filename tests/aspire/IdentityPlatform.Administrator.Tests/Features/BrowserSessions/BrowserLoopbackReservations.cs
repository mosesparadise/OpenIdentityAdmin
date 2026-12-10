using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;

namespace IdentityPlatform.Administrator.Tests.Features.BrowserSessions;

/// <summary>Reserves the loopback addresses of a test origin together before the port is published to any caller.</summary>
internal static class BrowserLoopbackReservations
{
    private const int PortCandidates = 8;
    private const int ReservationBacklog = 1;

    /// <summary>Reselects an ephemeral IPv4 port only when its IPv6 counterpart already belongs to another listener.</summary>
    internal static Socket[] Acquire(bool localhost, Func<IPEndPoint, Socket> listen)
    {
        for (var attempt = 1; ; attempt++)
        {
            var ipv4 = listen(new IPEndPoint(IPAddress.Loopback, 0));
            if (!localhost || !Socket.OSSupportsIPv6)
            {
                return [ipv4];
            }
            try
            {
                var port = ((IPEndPoint)ipv4.LocalEndPoint!).Port;
                return [ipv4, listen(new IPEndPoint(IPAddress.IPv6Loopback, port))];
            }
            catch (SocketException error) when (error.SocketErrorCode == SocketError.AddressAlreadyInUse && attempt < PortCandidates)
            {
                ipv4.Dispose();
            }
            catch
            {
                ipv4.Dispose();
                throw;
            }
        }
    }

    /// <summary>Owns a listening socket immediately and releases it if native listening fails after binding.</summary>
    internal static Socket Listen(IPEndPoint endpoint)
    {
        var socket = SocketTransportOptions.CreateDefaultBoundListenSocket(endpoint);
        try
        {
            socket.Listen(ReservationBacklog);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
