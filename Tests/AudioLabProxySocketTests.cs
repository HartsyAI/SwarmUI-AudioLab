using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using Hartsy.Extensions.AudioLab.AudioAPI;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public sealed class AudioLabProxySocketTests
{
    [Fact]
    public async Task ForwardsInBothDirectionsAcrossBufferBoundariesAndClosesBothPeers()
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        CancellationToken ct = timeout.Token;
        using TcpListener server = new(IPAddress.Loopback, 0);
        server.Start();
        IPEndPoint endpoint = (IPEndPoint)server.LocalEndpoint;
        using TcpClient left = new();
        await left.ConnectAsync(endpoint, ct);
        using TcpClient right = await server.AcceptTcpClientAsync(ct);
        using TcpClient next = new();
        await next.ConnectAsync(endpoint, ct);
        using TcpClient last = await server.AcceptTcpClientAsync(ct);
        server.Stop();
        using WebSocket browser = Open(left, false);
        using WebSocket downstream = Open(right, true);
        using WebSocket upstream = Open(next, false);
        using WebSocket child = Open(last, true);
        Task bridge = AudioLabProxy.BridgeAsync(downstream, upstream, ct);
        byte[] body = new byte[75000];
        new Random(1).NextBytes(body);
        await browser.SendAsync(body.AsMemory(0, 9), WebSocketMessageType.Binary, false, ct);
        await browser.SendAsync(body.AsMemory(9), WebSocketMessageType.Binary, true, ct);
        Assert.Equal(body, await ReadMessageAsync(child, WebSocketMessageType.Binary, ct));
        byte[] reply = "connected"u8.ToArray();
        await child.SendAsync(reply.AsMemory(), WebSocketMessageType.Text, true, ct);
        Assert.Equal(reply, await ReadMessageAsync(browser, WebSocketMessageType.Text, ct));
        await browser.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "finished", ct);
        Assert.Equal(WebSocketMessageType.Close, (await child.ReceiveAsync(new byte[64].AsMemory(), ct)).MessageType);
        Assert.Equal("finished", child.CloseStatusDescription);
        await child.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "confirmed", ct);
        Assert.Equal(WebSocketMessageType.Close, (await browser.ReceiveAsync(new byte[64].AsMemory(), ct)).MessageType);
        Assert.Equal("confirmed", browser.CloseStatusDescription);
        await bridge.WaitAsync(ct);
    }

    private static WebSocket Open(TcpClient client, bool server) =>
        WebSocket.CreateFromStream(client.GetStream(), server, null, Timeout.InfiniteTimeSpan);

    private static async Task<byte[]> ReadMessageAsync(WebSocket socket, WebSocketMessageType type, CancellationToken ct)
    {
        byte[] buffer = new byte[8192];
        using MemoryStream message = new();
        while (true)
        {
            ValueWebSocketReceiveResult frame = await socket.ReceiveAsync(buffer.AsMemory(), ct);
            Assert.Equal(type, frame.MessageType);
            message.Write(buffer, 0, frame.Count);
            if (frame.EndOfMessage)
            {
                return message.ToArray();
            }
        }
    }
}
