// Template: AuthenticationHandler for functional tests.
// Drop into: tests/{MyApp}.FunctionalTests/Fixtures/TestAuthHandler.cs
//
// Reads the TestUser from HttpContext.Items (set by InsertTestUserStartupFilter)
// and produces a ClaimsPrincipal so [Authorize] actions can be exercised
// without a real JWT issuer.

using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MyApp.FunctionalTests.Fixtures;

public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    internal const string TestUserKey = "__app_test_user__";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Context.Items.TryGetValue(TestUserKey, out var raw) || raw is not TestUser user)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(SchemeName);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));

        foreach (var role in user.Roles)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }

        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
