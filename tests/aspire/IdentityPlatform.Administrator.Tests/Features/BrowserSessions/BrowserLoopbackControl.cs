using System.Net;
using System.Net.Sockets;

namespace IdentityPlatform.Administrator.Tests.Features.BrowserSessions;

/// <summary>Exercises a real same-port conflict before the browser fixture publishes its login origin.</summary>
internal static class BrowserLoopbackControl
{
    /// <summary>Holds the first IPv6 candidate and requires a fresh, complete pair with the discarded IPv4 reservation closed.</summary>
    internal static void RequireAvailablePair()
    {
        if (!Socket.OSSupportsIPv6)
        {
            return;
        }
        using var occupied = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
        SafeSocketHandle? first = null;
        var attempted = false;

        var listeners = BrowserLoopbackReservations.Acquire(localhost: true, endpoint =>
        {
            if (!attempted && endpoint.Address.Equals(IPAddress.IPv6Loopback))
            {
                attempted = true;
                occupied.Bind(endpoint);
                occupied.Listen();
            }
            var socket = BrowserLoopbackReservations.Listen(endpoint);
            first ??= socket.SafeHandle;
            return socket;
        });
        try
        {
            Assert.True(attempted);
            Assert.NotNull(first);
            Assert.True(first.IsClosed);
            var endpoints = listeners.Select(socket => (IPEndPoint)socket.LocalEndPoint!).ToArray();
            var ipv4 = Assert.Single(endpoints, endpoint => endpoint.Address.Equals(IPAddress.Loopback));
            var ipv6 = Assert.Single(endpoints, endpoint => endpoint.Address.Equals(IPAddress.IPv6Loopback));
            Assert.Equal(ipv4.Port, ipv6.Port);
        }
        finally
        {
            foreach (var listener in listeners)
            {
                listener.Dispose();
            }
        }
    }
}
