using FluentAssertions;

namespace PoTraffic.Unit.Features.Auth;

/// <summary>The dev-only fake sign-in URL (GET /api/auth/guest-login?returnUrl=) only returns to a local path.</summary>
public sealed class GuestSignInUrlTests
{
    [Fact]
    public void Return_url_is_a_local_path_or_the_dashboard()
    {
        (string? ReturnUrl, string Expected)[] cases =
        [
            ("/dashboard", "/dashboard"),
            ("/routes/create?x=1", "/routes/create?x=1"),
            ("/", "/"),
            (null, "/dashboard"),
            ("", "/dashboard"),
            ("https://evil.example", "/dashboard"),
            ("//evil.example", "/dashboard"),
            (@"/\evil.example", "/dashboard"),
            ("dashboard", "/dashboard"),
        ];

        foreach ((string? returnUrl, string expected) in cases)
            GuestAuthExtensions.SafeReturnUrl(returnUrl).Should().Be(expected, $"input '{returnUrl ?? "<null>"}'");
    }
}
