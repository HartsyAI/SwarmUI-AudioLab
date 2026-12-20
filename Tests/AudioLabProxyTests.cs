using Hartsy.Extensions.AudioLab.AudioAPI;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public sealed class AudioLabProxyTests
{
    private static DefaultHttpContext Browser(string path = "/audiolab/api/session", string method = "GET")
    {
        DefaultHttpContext context = new();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("swarm.example", 7801);
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    [Theory]
    [InlineData("/audiolab/api/projects", "", false)]
    [InlineData("/audiolab/api/projects", "audio_app_access", true)]
    [InlineData("/audiolab/api/hub", "audio_process", false)]
    [InlineData("/audiolab/api/generation", "audio_process", false)]
    [InlineData("/audiolab/api/generation", "audio_app_access", false)]
    [InlineData("/audiolab/api/generation", "audio_app_access audio_process", true)]
    [InlineData("/audiolab/api/decoder/install", "audio_manage_backends", false)]
    [InlineData("/audiolab/api/decoder/install", "audio_app_access audio_process", false)]
    [InlineData("/audiolab/api/decoder/install", "audio_app_access audio_manage_backends", true)]
    public void AppAccessIsRequiredAlongsideOperationPermissions(string path, string grants, bool allowed)
    {
        string[] ids = grants.Split(' ');
        Assert.Equal(allowed, AudioLabProxyAccess.Allows(path, permission => ids.Contains(permission.ID)));
    }

    [Theory]
    [InlineData("X-SWARM-USER_ID")]
    [InlineData("X-Audiolab-User")]
    [InlineData("X-AudioLab-Secret")]
    [InlineData("X-AudioLab-Child-Secret")]
    public async Task RefuseSpoofingBeforeLookingUpLoginOrProcess(string header)
    {
        DefaultHttpContext context = Browser();
        context.Request.Headers[header] = "untrusted";
        await AudioLabProxy.HandleAsync(context, null);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("/audiolab/internal/vram/release")]
    [InlineData("/audiolab/Internal")]
    [InlineData("/audiolab//other")]
    [InlineData("/audiolab/api/../internal")]
    [InlineData("/audiolab/%2finternal")]
    [InlineData("/audiolab/..%2finternal")]
    [InlineData("/audiolab/api\\internal")]
    [InlineData("/audiolab-other/")]
    [InlineData("//external/")]
    public void OnlyUnambiguousPublicPaths(string path)
    {
        Assert.Equal(404, AudioLabProxyAccess.Validate(Browser(path).Request, false));
    }

    [Theory]
    [InlineData("https://swarm.example:7801", "same-origin", 0)]
    [InlineData("http://swarm.example:7801", "same-origin", 403)]
    [InlineData("https://other.example", "same-origin", 403)]
    [InlineData("https://swarm.example:7801", "cross-site", 403)]
    [InlineData("null", "none", 403)]
    [InlineData(null, "same-origin", 403)]
    public void MutationsAndSocketCheckOrigin(string origin, string site, int expected)
    {
        HttpRequest request = Browser("/audiolab/api/media", "POST").Request;
        request.Headers.Origin = origin;
        request.Headers["Sec-Fetch-Site"] = site;
        Assert.Equal(expected, AudioLabProxyAccess.Validate(request, false));
        request.Method = "GET";
        request.Path = AudioLabProxyAccess.Hub;
        Assert.Equal(expected, AudioLabProxyAccess.Validate(request, true));
    }

    [Fact]
    public void LoopbackLoginRequiresLocalHost()
    {
        DefaultHttpContext context = Browser();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        Assert.Equal(403, AudioLabProxyAccess.Validate(context.Request, false));
        context.Request.Host = new HostString("localhost", 7801);
        Assert.Equal(0, AudioLabProxyAccess.Validate(context.Request, false));
        context.Request.Host = new HostString("127.0.0.1", 7801);
        Assert.Equal(0, AudioLabProxyAccess.Validate(context.Request, false));
    }

    [Fact]
    public void OnlyTheHubMayUpgrade()
    {
        HttpRequest request = Browser().Request;
        request.Headers.Origin = "https://swarm.example:7801";
        Assert.Equal(404, AudioLabProxyAccess.Validate(request, true));
        Assert.Equal(0, AudioLabProxyAccess.Validate(request, false));
        request.Path = AudioLabProxyAccess.Hub;
        Assert.Equal(404, AudioLabProxyAccess.Validate(request, false));
        Assert.Equal(0, AudioLabProxyAccess.Validate(request, true));
    }

    [Fact]
    public void AStatelessMcpRequestCannotOfferASession()
    {
        HttpRequest request = Browser("/audiolab/api/mcp", "POST").Request;
        request.Headers.Origin = "https://swarm.example:7801";
        request.Headers["Mcp-Session-Id"] = "old-session";
        Assert.Equal(400, AudioLabProxyAccess.Validate(request, false));
    }

    [Fact]
    public void RejectUnusableSubjects()
    {
        Assert.True(AudioLabProxyAccess.ValidUser("user_01"));
        Assert.False(AudioLabProxyAccess.ValidUser("two names"));
        Assert.False(AudioLabProxyAccess.ValidUser(new string('a', 129)));
        Assert.False(AudioLabProxyAccess.ValidUser(""));
        Assert.False(AudioLabProxyAccess.ValidUser(null));
    }

    [Theory]
    [InlineData("/audiolab/api/media/id/transcription", true)]
    [InlineData("/audiolab/api/media/id/TRANSCRIPTION/resume", true)]
    [InlineData("/audiolab/api/transcription/speech-model", true)]
    [InlineData("/audiolab/api/mcp", true)]
    [InlineData("/audiolab/api/generation/sound", true)]
    [InlineData("/audiolab/API/Generation/Speech/", true)]
    [InlineData("/audiolab/api/stems/models", true)]
    [InlineData("/audiolab/api/media/id/stems", true)]
    [InlineData("/audiolab/api/Media/id/STEMS/", true)]
    [InlineData("/audiolab/api/projects/id/export/stems", false)]
    [InlineData("/audiolab/api/media/stems/content", false)]
    [InlineData("/audiolab/api/media/stems", false)]
    [InlineData("/audiolab/api/media", false)]
    [InlineData("/audiolab/api/generation-note", false)]
    [InlineData("/audiolab/api/projects", false)]
    public void CheckProcessingPermission(string path, bool expected)
    {
        Assert.Equal(expected, AudioLabProxyAccess.NeedsProcessing(path));
    }

    [Fact]
    public async Task UploadCarriesTheBodyAndOnlyTheApprovedHeaders()
    {
        HttpRequest request = Browser("/audiolab/api/media", "POST").Request;
        request.Headers.Authorization = "Bearer fake";
        request.Headers.Cookie = "swarm_token=fixture";
        request.Headers["X-Forwarded-For"] = "fake";
        request.Headers["X-AudioLab-Child-Secret"] = "control";
        request.Headers.Range = "bytes=1-2";
        request.ContentLength = 3;
        request.ContentType = "audio/wav";
        request.Body = new MemoryStream([1, 2, 3]);
        using HttpRequestMessage message = AudioLabProxy.CreateRequest(request, new Uri("http://127.0.0.1/audiolab/api/media"), "alice", "proxy");
        Assert.Equal("alice", message.Headers.GetValues("X-AudioLab-User").Single());
        Assert.Equal("proxy", message.Headers.GetValues("X-AudioLab-Secret").Single());
        Assert.Equal("bytes=1-2", message.Headers.Range.ToString());
        Assert.Equal(3, message.Headers.Count());
        Assert.Equal("audio/wav", message.Content.Headers.ContentType.MediaType);
        Assert.Equal(3, message.Content.Headers.ContentLength);
        Assert.Equal(new byte[] { 1, 2, 3 }, await message.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("GET", 2)]
    [InlineData("HEAD", 0)]
    public async Task RangesAndRevisionSurviveWithoutRedirectCookieOrSharedCache(string method, int length)
    {
        DefaultHttpContext context = Browser("/audiolab/api/media/id/content", method);
        using HttpResponseMessage reply = new(HttpStatusCode.PartialContent) { Content = new ByteArrayContent([5, 6]) };
        reply.Headers.Add("X-AudioLab-Revision", "7");
        reply.Headers.Add("Set-Cookie", "fake=value");
        reply.Headers.Location = new Uri("https://external.example");
        reply.Headers.CacheControl = new CacheControlHeaderValue { Public = true };
        reply.Content.Headers.ContentRange = new ContentRangeHeaderValue(4, 5, 8);
        await AudioLabProxy.WriteAsync(context, reply);
        Assert.Equal(206, context.Response.StatusCode);
        Assert.Equal("bytes 4-5/8", context.Response.Headers.ContentRange.ToString());
        Assert.Equal("7", context.Response.Headers["X-AudioLab-Revision"].ToString());
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));
        Assert.False(context.Response.Headers.ContainsKey("Location"));
        Assert.Equal(length, context.Response.Body.Length);
    }
}
