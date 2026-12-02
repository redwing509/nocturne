using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Nocturne.API.Tests.Infrastructure;
using Xunit;

namespace Nocturne.API.Tests.Controllers;

/// <summary>
/// The address a device is told to open comes from configuration and the resolved site, never
/// from a header the caller wrote.
/// </summary>
public sealed class OAuthDeviceVerificationUriTests
    : IClassFixture<AuthenticationTestFactory>,
        IClassFixture<WellKnownControllerTests.SingleSiteFactory>,
        IClassFixture<WellKnownControllerTests.MultiSiteFactory>
{
    private const string BaseDomain = "nocturne.test";
    private const string SiteSlug = "default";
    private const string ForeignOrigin = "https://attacker.example";

    private readonly AuthenticationTestFactory _noBaseDomain;
    private readonly WellKnownControllerTests.SingleSiteFactory _singleSite;
    private readonly WellKnownControllerTests.MultiSiteFactory _multiSite;

    public OAuthDeviceVerificationUriTests(
        AuthenticationTestFactory noBaseDomain,
        WellKnownControllerTests.SingleSiteFactory singleSite,
        WellKnownControllerTests.MultiSiteFactory multiSite
    )
    {
        _noBaseDomain = noBaseDomain;
        _singleSite = singleSite;
        _multiSite = multiSite;
    }

    [Fact]
    public async Task Site_host_among_several_sites_names_that_site_whatever_the_origin_header_says()
    {
        using var client = _multiSite.CreateClientOn($"{SiteSlug}.{BaseDomain}");

        var verificationUri = await RequestVerificationUriAsync(client, ForeignOrigin);

        verificationUri.Should().Be($"https://{SiteSlug}.{BaseDomain}/oauth/device");
    }

    [Fact]
    public async Task Apex_of_a_single_site_install_names_the_apex_whatever_the_origin_header_says()
    {
        using var client = _singleSite.CreateClientOn(BaseDomain);

        var verificationUri = await RequestVerificationUriAsync(client, ForeignOrigin);

        verificationUri.Should().Be($"https://{BaseDomain}/oauth/device");
    }

    [Fact]
    public async Task Site_host_names_the_same_address_without_an_origin_header()
    {
        using var client = _multiSite.CreateClientOn($"{SiteSlug}.{BaseDomain}");

        var verificationUri = await RequestVerificationUriAsync(client, origin: null);

        verificationUri.Should().Be($"https://{SiteSlug}.{BaseDomain}/oauth/device");
    }

    [Fact]
    public async Task Without_a_base_domain_the_request_host_is_named_whatever_the_origin_header_says()
    {
        using var client = _noBaseDomain.CreateClient();

        var verificationUri = await RequestVerificationUriAsync(client, ForeignOrigin);

        verificationUri.Should().Be("http://localhost/oauth/device");
    }

    [Fact]
    public async Task Complete_address_carries_the_user_code_on_the_same_origin()
    {
        using var client = _multiSite.CreateClientOn($"{SiteSlug}.{BaseDomain}");

        using var body = await RequestDeviceAuthorizationAsync(client, ForeignOrigin);

        var root = body.RootElement;
        var userCode = root.GetProperty("user_code").GetString()!;
        root.GetProperty("verification_uri_complete")
            .GetString()
            .Should()
            .Be(
                $"https://{SiteSlug}.{BaseDomain}/oauth/device?user_code={Uri.EscapeDataString(userCode)}"
            );
    }

    private static async Task<string> RequestVerificationUriAsync(HttpClient client, string? origin)
    {
        using var body = await RequestDeviceAuthorizationAsync(client, origin);

        return body.RootElement.GetProperty("verification_uri").GetString()!;
    }

    private static async Task<JsonDocument> RequestDeviceAuthorizationAsync(
        HttpClient client,
        string? origin
    )
    {
        using var registration = await client.PostAsJsonAsync(
            "/api/oauth/register",
            new { client_name = "device", scope = "glucose.read" }
        );
        registration.EnsureSuccessStatusCode();
        using var registered = JsonDocument.Parse(await registration.Content.ReadAsStringAsync());
        var clientId = registered.RootElement.GetProperty("client_id").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/oauth/device")
        {
            Content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["client_id"] = clientId,
                    ["scope"] = "glucose.read",
                }
            ),
        };
        if (origin is not null)
            request.Headers.Add("Origin", origin);

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
