using Hartsy.Extensions.AudioLab.AudioServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

/// <summary>One same-origin bridge to the owned DAW process. No request supplies the target, the user or either secret.</summary>
internal static class AudioLabProxy
{
    private static readonly HttpMessageInvoker Transport = new(new SocketsHttpHandler
    {
        UseProxy = false,
        UseCookies = false,
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(5),
    });

    private static readonly string[] RequestFields = ["Accept", "Accept-Encoding", "Range", "If-Range", "If-None-Match", "If-Modified-Since"];
    private static readonly string[] ResponseFields =
    [
        "Accept-Ranges", "Allow", "Content-Disposition", "Content-Encoding", "Content-Length", "Content-Range", "Content-Security-Policy",
        "Content-Type", "ETag", "Last-Modified", "Retry-After", "Vary", "X-AudioLab-Revision", "X-Content-Type-Options", "X-Frame-Options",
    ];

    /// <summary>Handle a request at its original path, before stripping the mount prefix. Only forward after authorization.</summary>
    internal static async Task HandleAsync(HttpContext context, AudioLabChildHost host)
    {
        int refusal = AudioLabProxyAccess.Authorize(context, out string user);
        if (refusal != 0)
        {
            context.Response.StatusCode = refusal;
            return;
        }
        await ServeAsync(context, host, user);
    }

    internal static async Task ServeAsync(HttpContext context, AudioLabChildHost host, string user)
    {
        IAudioLabChild child;
        try
        {
            child = await host.GetAsync(context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }
        if (child is null || !child.IsRunning)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        HttpRequest request = context.Request;
        Uri target = new(child.Address, request.Path.ToUriComponent() + request.QueryString.ToUriComponent());
        try
        {
            if (context.WebSockets.IsWebSocketRequest)
            {
                using ClientWebSocket upstream = new();
                upstream.Options.SetRequestHeader("X-AudioLab-User", user);
                upstream.Options.SetRequestHeader("X-AudioLab-Secret", child.ProxySecret);
                await upstream.ConnectAsync(new UriBuilder(target) { Scheme = "ws" }.Uri, Transport, context.RequestAborted);
                using WebSocket browser = await context.WebSockets.AcceptWebSocketAsync();
                await BridgeAsync(browser, upstream, context.RequestAborted);
                return;
            }
            using HttpRequestMessage outgoing = CreateRequest(request, target, user, child.ProxySecret);
            using HttpResponseMessage reply = await Transport.SendAsync(outgoing, context.RequestAborted);
            await WriteAsync(context, reply);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or WebSocketException or OperationCanceledException)
        {
            if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
            {
                context.Abort();
                return;
            }
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
        }
    }

    internal static HttpRequestMessage CreateRequest(HttpRequest request, Uri target, string user, string secret)
    {
        HttpRequestMessage message = new(new HttpMethod(request.Method), target);
        message.Headers.Add("X-AudioLab-User", user);
        message.Headers.Add("X-AudioLab-Secret", secret);
        foreach (string name in RequestFields)
        {
            if (request.Headers.TryGetValue(name, out StringValues value))
            {
                message.Headers.TryAddWithoutValidation(name, value.ToArray());
            }
        }
        if (HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method))
        {
            message.Content = new StreamContent(request.Body);
            message.Content.Headers.ContentLength = request.ContentLength;
            if (request.ContentType is not null)
            {
                message.Content.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
            }
        }
        return message;
    }

    internal static async Task WriteAsync(HttpContext context, HttpResponseMessage reply)
    {
        HttpResponse response = context.Response;
        response.StatusCode = (int)reply.StatusCode;
        // Never reuse projects or byte ranges across Swarm logins on a shared browser.
        response.Headers.CacheControl = context.Request.Path.StartsWithSegments(AudioLabProxyAccess.Prefix + "/api") ? "no-store" : "no-cache";
        foreach (string name in ResponseFields)
        {
            if (reply.Headers.TryGetValues(name, out IEnumerable<string> values) || reply.Content.Headers.TryGetValues(name, out values))
            {
                response.Headers[name] = new StringValues(values.ToArray());
            }
        }
        if (!HttpMethods.IsHead(context.Request.Method) && reply.StatusCode is not (HttpStatusCode.NotModified or HttpStatusCode.NoContent))
        {
            await reply.Content.CopyToAsync(response.Body, context.RequestAborted);
        }
    }

    internal static async Task BridgeAsync(WebSocket browser, WebSocket upstream, CancellationToken abort)
    {
        using CancellationTokenSource lifetime = CancellationTokenSource.CreateLinkedTokenSource(abort);
        Task toChild = PumpAsync(browser, upstream, lifetime.Token);
        Task toBrowser = PumpAsync(upstream, browser, lifetime.Token);
        Task first = await Task.WhenAny(toChild, toBrowser);
        if (first.IsCompletedSuccessfully)
        {
            lifetime.CancelAfter(TimeSpan.FromSeconds(3));
        }
        else
        {
            lifetime.Cancel();
        }
        await Task.WhenAll(toChild, toBrowser);
    }

    private static async Task PumpAsync(WebSocket source, WebSocket destination, CancellationToken cancellationToken)
    {
        Memory<byte> buffer = new byte[32 * 1024];
        while (true)
        {
            ValueWebSocketReceiveResult frame = await source.ReceiveAsync(buffer, cancellationToken);
            if (frame.MessageType == WebSocketMessageType.Close)
            {
                await destination.CloseOutputAsync(source.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                    source.CloseStatusDescription, cancellationToken);
                return;
            }
            await destination.SendAsync(buffer[..frame.Count], frame.MessageType, frame.EndOfMessage, cancellationToken);
        }
    }
}
