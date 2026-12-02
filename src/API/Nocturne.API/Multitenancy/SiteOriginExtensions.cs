using Nocturne.API.Extensions;

namespace Nocturne.API.Multitenancy;

/// <summary>Origins of the site a request resolved to, built from configuration.</summary>
public static class SiteOriginExtensions
{
    /// <summary>
    /// The origin that serves the endpoints of the site this request resolved to.
    /// </summary>
    /// <remarks>
    /// A site answers <c>/api/oauth/*</c> on its own host. The apex answers them only as the sole
    /// site of a single-site install, which may serve no subdomain, so a request there keeps the
    /// apex. The request host only chooses between the two: the origin is the configured base
    /// domain and the resolved site's slug. A public share host advertises its site's origin
    /// too, since it honours no credential and no authorization can complete on it. Without a
    /// base domain the request host is all there is. No request header names the origin.
    /// </remarks>
    public static string GetSiteOrigin(this HttpContext context, BaseDomainOptions baseDomain)
    {
        var request = context.Request;
        var onSubdomain =
            SubdomainParser.Extract(request.Host.Host, baseDomain.BaseDomain) is not null;
        var origin =
            onSubdomain && context.GetTenantContext() is { } site
                ? baseDomain.TenantOrigin(site.Slug)
                : baseDomain.PublicOrigin;

        return origin ?? $"{request.PublicScheme()}://{request.Host}";
    }
}
