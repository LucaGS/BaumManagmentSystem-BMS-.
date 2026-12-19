using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Dtos;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotNet8.ScalarWebApi.Tests;

public class AdminEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "P@ssword123!";
    private readonly WebApplicationFactory<Program> _factory;

    public AdminEndpointTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private WebApplicationFactory<Program> Factory() =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Development);
            // Selbst registrieren ist in Produktion aus; die Tests legen Konten so an.
            builder.UseSetting("Auth:SelfSignupEnabled", "true");
            builder.UseSetting("AppSettings:Token", new string('k', 80));
        });

    private sealed record TestUser(int Id, string Username, string Token);

    private static async Task<TestUser> Register(HttpClient client, object? extra = null)
    {
        var name = "admin-test-" + Guid.NewGuid().ToString("N");
        var payload = new Dictionary<string, object?> { ["username"] = name, ["password"] = Password, ["email"] = name + "@example.com" };
        if (extra is IDictionary<string, object?> more) foreach (var (k, v) in more) payload[k] = v;
        var response = await client.PostAsJsonAsync("/api/Auth/Register", payload);
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        var id = int.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Subject);
        return new TestUser(id, name, token);
    }

    private static async Task<string> Login(HttpClient client, string username)
    {
        var response = await client.PostAsJsonAsync("/api/Auth/Login", new UserDto { Username = username, Password = Password, Email = "" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    /// <summary>Macht den Nutzer direkt in der Datenbank zum Admin und meldet ihn neu an.</summary>
    private static async Task<TestUser> RegisterAdmin(WebApplicationFactory<Program> factory, HttpClient client)
    {
        var user = await Register(client);
        await SetRole(factory, user.Id, Roles.Admin);
        return user with { Token = await Login(client, user.Username) };
    }

    private static async Task SetRole(WebApplicationFactory<Program> factory, int userId, string role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.Role = role;
        await db.SaveChangesAsync();
        factory.Services.GetRequiredService<UserAccessCache>().Invalidate();
    }

    private static HttpRequestMessage Authed(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static string? RoleClaim(string token) =>
        new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.FirstOrDefault(c => c.Type == "role")?.Value;

    [Fact]
    public async Task Jwt_ContainsRoleClaim_UserByDefault_AdminAfterPromotion()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var user = await Register(client);
        Assert.Equal("User", RoleClaim(user.Token));

        await SetRole(factory, user.Id, Roles.Admin);
        Assert.Equal("Admin", RoleClaim(await Login(client, user.Username)));
    }

    [Fact]
    public async Task Register_CannotSelfAssignAdminRole()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var user = await Register(client, new Dictionary<string, object?> { ["role"] = "Admin", ["Role"] = "Admin" });

        Assert.Equal("User", RoleClaim(user.Token));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(Roles.User, (await db.Users.AsNoTracking().FirstAsync(u => u.Id == user.Id)).Role);

        var admin = await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Stats", user.Token));
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
    }

    [Theory]
    [InlineData("/api/Admin/Me")]
    [InlineData("/api/Admin/Stats")]
    [InlineData("/api/Admin/Users")]
    [InlineData("/api/Admin/ShareLinks")]
    [InlineData("/api/Admin/AuditLog")]
    [InlineData("/api/Admin/Plans")]
    [InlineData("/api/Admin/Invoices")]
    [InlineData("/api/Admin/FeatureFlags")]
    [InlineData("/api/Admin/Announcements")]
    [InlineData("/api/Admin/AiUsage")]
    [InlineData("/api/Admin/System/Status")]
    [InlineData("/api/Admin/AccountRequests")]
    [InlineData("/api/Admin/Demo")]
    public async Task AdminEndpoints_Return401WithoutToken_403ForUsers_200ForAdmins(string url)
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var user = await Register(client);
        var admin = await RegisterAdmin(factory, client);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Authed(HttpMethod.Get, url, user.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, url, admin.Token))).StatusCode);
    }

    [Fact]
    public async Task RevokedAdminRole_TakesEffectWithOldToken()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await RegisterAdmin(factory, client);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Me", admin.Token))).StatusCode);

        await SetRole(factory, admin.Id, Roles.User);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Me", admin.Token))).StatusCode);
    }

    [Fact]
    public async Task AdminRoleEndpoint_PromotesUsers_ButAdminCannotDemoteSelf_AndIsAudited()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await RegisterAdmin(factory, client);
        var user = await Register(client);

        var promote = await client.SendAsync(Authed(HttpMethod.Put, $"/api/Admin/Users/{user.Id}/Role", admin.Token, new { role = "Admin" }));
        var demoteSelf = await client.SendAsync(Authed(HttpMethod.Put, $"/api/Admin/Users/{admin.Id}/Role", admin.Token, new { role = "User" }));
        var invalid = await client.SendAsync(Authed(HttpMethod.Put, $"/api/Admin/Users/{user.Id}/Role", admin.Token, new { role = "Root" }));
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, demoteSelf.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Me", await Login(client, user.Username)))).StatusCode);

        var audit = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/AuditLog?action=user.role", admin.Token)))
            .Content.ReadFromJsonAsync<JsonElement>();
        var entry = audit.EnumerateArray().First(a => a.GetProperty("target").GetString() == $"user:{user.Id}");
        Assert.Equal(admin.Id, entry.GetProperty("adminUserId").GetInt32());
        Assert.Equal(admin.Username, entry.GetProperty("adminUsername").GetString());
    }

    [Fact]
    public async Task SuspendedUser_CannotLoginAndTokenIsRejected()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await RegisterAdmin(factory, client);
        var user = await Register(client);

        var suspend = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/Users/{user.Id}/Suspend", admin.Token, new { reason = "Test" }));
        Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Authed(HttpMethod.Get, "/api/GreenAreas/GetAll", user.Token))).StatusCode);
        var login = await client.PostAsJsonAsync("/api/Auth/Login", new UserDto { Username = user.Username, Password = Password, Email = "" });
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);

        await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/Users/{user.Id}/Unsuspend", admin.Token));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, "/api/GreenAreas/GetAll", user.Token))).StatusCode);

        var selfSuspend = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/Users/{admin.Id}/Suspend", admin.Token, new { reason = "x" }));
        Assert.Equal(HttpStatusCode.Conflict, selfSuspend.StatusCode);
    }

    [Fact]
    public async Task Admin_CanListAndRevokeShareLinks_WithoutSeeingTokens()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await RegisterAdmin(factory, client);
        var user = await Register(client);

        var area = await (await client.SendAsync(Authed(HttpMethod.Post, "/api/GreenAreas/Create", user.Token,
            new { name = "Park", latitude = 49.0, longitude = 8.0 }))).Content.ReadFromJsonAsync<JsonElement>();
        var link = await (await client.SendAsync(Authed(HttpMethod.Post, "/api/ShareLinks/Create", user.Token,
            new { greenAreaId = area.GetProperty("id").GetInt32() }))).Content.ReadFromJsonAsync<JsonElement>();
        var linkId = link.GetProperty("id").GetInt32();
        var token = link.GetProperty("token").GetString()!;

        var listBody = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/ShareLinks", admin.Token))).Content.ReadAsStringAsync();
        Assert.Contains($"\"id\":{linkId}", listBody);
        Assert.DoesNotContain(token, listBody);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/Public/Share/{token}")).StatusCode);
        var revoke = await client.SendAsync(Authed(HttpMethod.Delete, $"/api/Admin/ShareLinks/{linkId}", admin.Token));
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/Public/Share/{token}")).StatusCode);
    }

    [Fact]
    public async Task Subscription_Invoices_FeatureFlags_And_Announcements_Work()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await RegisterAdmin(factory, client);
        var user = await Register(client);

        var plans = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Plans", admin.Token))).Content.ReadFromJsonAsync<JsonElement>();
        var proId = plans.EnumerateArray().Select(p => p.GetProperty("plan")).First(p => p.GetProperty("key").GetString() == "pro").GetProperty("id").GetInt32();

        var sub = await client.SendAsync(Authed(HttpMethod.Put, $"/api/Admin/Users/{user.Id}/Subscription", admin.Token,
            new { planId = proId, status = SubscriptionStatus.Active, billingInterval = BillingInterval.Monthly, discountPercent = 10 }));
        Assert.Equal(HttpStatusCode.OK, sub.StatusCode);

        var detail = await (await client.SendAsync(Authed(HttpMethod.Get, $"/api/Admin/Users/{user.Id}", admin.Token))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pro", detail.GetProperty("user").GetProperty("planKey").GetString());
        Assert.Equal(2610, detail.GetProperty("user").GetProperty("monthlyRevenueCents").GetInt32());

        var now = DateTime.UtcNow;
        var generated = await (await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Invoices/Generate", admin.Token, new { year = now.Year, month = now.Month })))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(generated.GetProperty("created").GetInt32() >= 1);
        var again = await (await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Invoices/Generate", admin.Token, new { year = now.Year, month = now.Month })))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, again.GetProperty("created").GetInt32());

        var flagKey = "beta-" + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/FeatureFlags", admin.Token,
            new { key = flagKey, enabled = true, rolloutPercent = 0, planKeys = "", userIds = user.Id.ToString() }))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Announcements", admin.Token,
            new { title = "Wartung " + flagKey, body = "Kurz offline", level = "maintenance", isPublished = true, planKeys = "pro" }))).StatusCode);

        var features = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Features", user.Token))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pro", features.GetProperty("plan").GetProperty("key").GetString());
        Assert.Contains(features.GetProperty("flags").EnumerateArray(), f => f.GetString() == flagKey);

        var active = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Announcements/Active", user.Token))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(active.EnumerateArray(), a => a.GetProperty("title").GetString() == "Wartung " + flagKey);

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/Stats/Activity?days=30", admin.Token))).StatusCode);
        var audit = await (await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/AuditLog", admin.Token))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(audit.EnumerateArray(), a => a.GetProperty("action").GetString() == "subscription.create");
    }

    [Fact]
    public async Task Bootstrap_PromotesOnlyExistingListedUsers_AndAudits()
    {
        using var db = TestingHelpers.CreateContext();
        db.Users.AddRange(
            new User { Username = "luca", Email = "a@example.com" },
            new User { Username = "andere", Email = "b@example.com" });
        await db.SaveChangesAsync();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [AdminBootstrap.EnvVar] = "luca, fehlt" })
            .Build();

        var promoted = await AdminBootstrap.RunAsync(db, config, NullLogger.Instance);

        Assert.Equal(new[] { "luca" }, promoted);
        Assert.Equal(Roles.Admin, db.Users.Single(u => u.Username == "luca").Role);
        Assert.Equal(Roles.User, db.Users.Single(u => u.Username == "andere").Role);
        Assert.Single(db.AdminAuditLogs);
        Assert.Empty(await AdminBootstrap.RunAsync(db, config, NullLogger.Instance));
    }

    [Fact]
    public void FeatureFlagEvaluator_RespectsPlansUsersAndRollout()
    {
        var flag = new FeatureFlag { Key = "x", Enabled = true, RolloutPercent = 100, PlanKeys = "pro", UserIds = "7" };
        Assert.True(FeatureFlagEvaluator.IsEnabledFor(flag, 1, "pro"));
        Assert.False(FeatureFlagEvaluator.IsEnabledFor(flag, 1, "free"));
        Assert.True(FeatureFlagEvaluator.IsEnabledFor(flag, 7, "free"));
        flag.Enabled = false;
        Assert.False(FeatureFlagEvaluator.IsEnabledFor(flag, 7, "pro"));
        Assert.False(FeatureFlagEvaluator.IsEnabledFor(new FeatureFlag { Key = "y", Enabled = true, RolloutPercent = 0 }, 1, "free"));
    }
}
