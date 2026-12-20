using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using SwarmUI.Accounts;
using SwarmUI.Core;
using System.Net;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

/// <summary>Check the browser request before resolving a Swarm user or attaching a child credential.</summary>
internal static class AudioLabProxyAccess
{
    internal const string Prefix = "/audiolab";
    internal const string Hub = Prefix + "/api/hub";

    /// <summary>Use the same login as the SwarmUI page, including Swarm's own localhost policy.</summary>
    internal static int Authorize(HttpContext context, out string userId)
    {
        userId = null;
        int refusal = Validate(context.Request, context.WebSockets.IsWebSocketRequest);
        if (refusal != 0)
        {
            return refusal;
        }
        User user = WebServer.GetUserFor(context);
        if (user is null || !ValidUser(user.UserID))
        {
            return StatusCodes.Status401Unauthorized;
        }
        if (!Allows(context.Request.Path, user.HasPermission))
        {
            return StatusCodes.Status403Forbidden;
        }
        userId = user.UserID;
        return 0;
    }

    internal static bool Allows(PathString path, Func<PermInfo, bool> hasPermission) =>
        hasPermission(AudioLabPermissions.PermAppAccess)
        && (!NeedsProcessing(path) || hasPermission(AudioLabPermissions.PermProcessAudio))
        && (!path.StartsWithSegments(Prefix + "/api/decoder/install") || hasPermission(AudioLabPermissions.PermManageBackends));

    internal static bool ValidUser(string name) => name is { Length: >= 1 and <= 128 } && name.All(c => c >= '!' && c <= '~');

    internal static bool NeedsProcessing(PathString path) =>
        path.StartsWithSegments(Prefix + "/api/mcp")
        || path.StartsWithSegments(Prefix + "/api/generation")
        || path.StartsWithSegments(Prefix + "/api/stems")
        || path.StartsWithSegments(Prefix + "/api/media", out PathString media) && IsSeparation(media)
        || path.Value.Contains("/transcription", StringComparison.OrdinalIgnoreCase);

    // Only separation uses a model. A project's /export/stems is a local mixdown.
    private static bool IsSeparation(PathString media)
    {
        string[] parts = media.Value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && parts[1].Equals("stems", StringComparison.OrdinalIgnoreCase);
    }

    internal static int Validate(HttpRequest request, bool socket)
    {
        IHeaderDictionary headers = request.Headers;
        if (request.Path.StartsWithSegments(Prefix + "/api/mcp") && headers.ContainsKey("Mcp-Session-Id"))
        {
            return StatusCodes.Status400BadRequest;
        }
        // In local mode WebServer.GetUserFor would accept a caller-selected account from this header.
        if (headers.ContainsKey("X-SWARM-USER_ID") || headers.ContainsKey("X-AudioLab-User")
            || headers.ContainsKey("X-AudioLab-Secret") || headers.ContainsKey("X-AudioLab-Child-Secret"))
        {
            return StatusCodes.Status403Forbidden;
        }
        bool read = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        if (!request.Host.HasValue || request.Scheme is not ("http" or "https") || !TrustedLocalHost(request)
            || headers.TryGetValue("Sec-Fetch-Site", out StringValues site) && site.ToString() is not ("same-origin" or "none")
            || (socket || !read || headers.ContainsKey("Origin"))
                && !string.Equals(headers.Origin.ToString(), $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status403Forbidden;
        }
        if (!socket && !read && !HttpMethods.IsPost(request.Method) && !HttpMethods.IsPut(request.Method) && !HttpMethods.IsDelete(request.Method))
        {
            return StatusCodes.Status405MethodNotAllowed;
        }
        // User-supplied names go in the query or body. Do not allow re-interpretation of the path by Uri or the child.
        string path = request.Path.Value;
        if (path is null || !path.StartsWith(Prefix + "/", StringComparison.Ordinal)
            || path.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('/' or '-' or '_' or '.'))
            || path.Contains("//", StringComparison.Ordinal) || path.Split('/').Any(part => part is "." or "..")
            || request.Path.StartsWithSegments(Prefix + "/internal")
            || socket && path != Hub || !socket && request.Path.StartsWithSegments(Hub))
        {
            return StatusCodes.Status404NotFound;
        }
        return 0;
    }

    // A loopback request may obtain Swarm's local account automatically. Do not accept a foreign DNS name on that connection.
    private static bool TrustedLocalHost(HttpRequest request)
    {
        IPAddress peer = request.HttpContext.Connection.RemoteIpAddress;
        if (peer is null || !IPAddress.IsLoopback(peer))
        {
            return true;
        }
        string host = request.Host.Host;
        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host, out IPAddress address) && IPAddress.IsLoopback(address)
            || host.Equals(WebServer.Host, StringComparison.OrdinalIgnoreCase);
    }
}
