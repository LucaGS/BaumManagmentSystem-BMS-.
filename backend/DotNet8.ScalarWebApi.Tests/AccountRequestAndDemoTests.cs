using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Dtos;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Services;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DotNet8.ScalarWebApi.Tests;

/// <summary>Konto anfragen statt registrieren, Konten im Dashboard anlegen und das Demo-Konto.</summary>
public class AccountRequestAndDemoTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AccountRequestAndDemoTests(WebApplicationFactory<Program> factory) => _factory = factory;

    /// <summary>Wie in Produktion: Selbst registrieren ist aus.</summary>
    private WebApplicationFactory<Program> Factory() =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Development);
            builder.UseSetting("AppSettings:Token", new string('k', 80));
        });

    private static HttpRequestMessage Authed(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string> Login(HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/api/Auth/Login", new UserDto { Username = username, Password = password });
        response.EnsureSuccessStatusCode();
        return (await Json(response)).GetProperty("token").GetString()!;
    }

    /// <summary>Legt einen Admin direkt in der Datenbank an, wie es ADMIN_BOOTSTRAP_USERNAMES täte.</summary>
    private static async Task<string> AdminToken(WebApplicationFactory<Program> factory, HttpClient client)
    {
        var name = "demo-admin-" + Guid.NewGuid().ToString("N");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var user = new User { Username = name, Email = name + "@example.com", Role = Roles.Admin, CreatedAt = DateTime.UtcNow };
            auth.SetPassword(user, "P@ssword123!");
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<UserAccessCache>().Invalidate();
        return await Login(client, name, "P@ssword123!");
    }

    private static async Task<(int Id, string Username, string Password)> CreateUser(HttpClient client, string adminToken)
    {
        var name = "kunde-" + Guid.NewGuid().ToString("N")[..10];
        var response = await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Users", adminToken, new { username = name, email = name + "@example.com" }));
        response.EnsureSuccessStatusCode();
        var body = await Json(response);
        return (body.GetProperty("id").GetInt32(), name, body.GetProperty("password").GetString()!);
    }

    private static async Task<string> DemoToken(HttpClient client)
    {
        var response = await client.PostAsync("/api/Auth/Demo", null);
        response.EnsureSuccessStatusCode();
        return (await Json(response)).GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Register_IsDisabledByDefault()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var name = "self-" + Guid.NewGuid().ToString("N");

        var response = await client.PostAsJsonAsync("/api/Auth/Register", new UserDto { Username = name, Password = "P@ssword123!", Email = name + "@example.com" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(u => u.Username == name));
    }

    [Fact]
    public async Task Options_OfferAccountRequestAndDemo_NotSelfSignup()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();

        var body = await Json(await client.GetAsync("/api/Auth/Options"));

        Assert.False(body.GetProperty("selfSignup").GetBoolean());
        Assert.True(body.GetProperty("accountRequests").GetBoolean());
        Assert.True(body.GetProperty("demo").GetBoolean());
    }

    [Fact]
    public async Task AccountRequest_IsListedAndApprovingCreatesWorkingLogin()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var email = $"anfrage-{Guid.NewGuid():N}@example.com";

        var sent = await client.PostAsJsonAsync("/api/Auth/RequestAccount", new { name = "Erika Muster", email, company = "Baumpflege Muster", message = "Bitte ein Konto" });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        // Zweimal abgeschickt: bleibt eine Anfrage.
        (await client.PostAsJsonAsync("/api/Auth/RequestAccount", new { name = "Erika Muster", email })).EnsureSuccessStatusCode();

        var admin = await AdminToken(factory, client);
        var list = await Json(await client.SendAsync(Authed(HttpMethod.Get, "/api/Admin/AccountRequests?status=open", admin)));
        var entries = list.GetProperty("items").EnumerateArray().Where(r => r.GetProperty("email").GetString() == email).ToList();
        Assert.Single(entries);
        var id = entries[0].GetProperty("id").GetInt32();

        var username = "erika-" + Guid.NewGuid().ToString("N")[..8];
        var approved = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/AccountRequests/{id}/Approve", admin, new { username }));
        approved.EnsureSuccessStatusCode();
        var password = (await Json(approved)).GetProperty("password").GetString()!;
        Assert.True(password.Length >= 12);

        var token = await Login(client, username, password);
        Assert.Equal("User", new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.First(c => c.Type == "role").Value);

        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AccountRequests.AsNoTracking().FirstAsync(r => r.Id == id);
        Assert.Equal(AccountRequestStatus.Approved, stored.Status);
        Assert.NotNull(stored.CreatedUserId);

        var again = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/AccountRequests/{id}/Approve", admin, new { username = username + "x" }));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task AccountRequest_ValidatesEmailAndDropsHoneypot()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var botEmail = $"bot-{Guid.NewGuid():N}@example.com";

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Auth/RequestAccount", new { name = "X", email = "kein-mail" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/Auth/RequestAccount", new { name = "Bot", email = botEmail, website = "http://spam" })).StatusCode);

        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().AccountRequests.AnyAsync(r => r.Email == botEmail));
    }

    [Fact]
    public async Task AdminCanResetPassword_OldPasswordStopsWorking()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await AdminToken(factory, client);
        var user = await CreateUser(client, admin);

        var reset = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/Users/{user.Id}/ResetPassword", admin));
        reset.EnsureSuccessStatusCode();
        var newPassword = (await Json(reset)).GetProperty("password").GetString()!;

        var old = await client.PostAsJsonAsync("/api/Auth/Login", new UserDto { Username = user.Username, Password = user.Password });
        Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        await Login(client, user.Username, newPassword);
    }

    [Fact]
    public async Task UserCanChangeOwnPassword()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await AdminToken(factory, client);
        var user = await CreateUser(client, admin);
        var token = await Login(client, user.Username, user.Password);

        var wrong = await client.SendAsync(Authed(HttpMethod.Post, "/api/Auth/ChangePassword", token, new { currentPassword = "falsch", newPassword = "NeuesPasswort1" }));
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var ok = await client.SendAsync(Authed(HttpMethod.Post, "/api/Auth/ChangePassword", token, new { currentPassword = user.Password, newPassword = "NeuesPasswort1" }));
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        await Login(client, user.Username, "NeuesPasswort1");
    }

    [Fact]
    public async Task Demo_LoginWithoutPassword_HasExampleData_AndNoAccountManagement()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();

        var token = await DemoToken(client);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("true", jwt.Claims.First(c => c.Type == DemoAccountService.DemoClaim).Value);
        Assert.True(jwt.ValidTo <= DateTime.UtcNow.AddHours(25));

        var me = await Json(await client.SendAsync(Authed(HttpMethod.Get, "/api/Auth/Me", token)));
        Assert.True(me.GetProperty("isDemo").GetBoolean());

        var areas = await Json(await client.SendAsync(Authed(HttpMethod.Get, "/api/GreenAreas/GetAll", token)));
        Assert.True(areas.GetArrayLength() >= 3);

        var change = await client.SendAsync(Authed(HttpMethod.Post, "/api/Auth/ChangePassword", token, new { currentPassword = "x", newPassword = "NeuesPasswort1" }));
        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);

        // Mit Passwort kommt niemand ins Demo-Konto.
        var login = await client.PostAsJsonAsync("/api/Auth/Login", new UserDto { Username = DemoAccountService.DemoUsername, Password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
    }

    [Fact]
    public async Task DemoReset_RestoresExampleData_AndLeavesRealUsersAlone()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await AdminToken(factory, client);
        var realUser = await CreateUser(client, admin);
        var realToken = await Login(client, realUser.Username, realUser.Password);
        (await client.SendAsync(Authed(HttpMethod.Post, "/api/GreenAreas/Create", realToken, new { name = "Echte Fläche", latitude = 48.1, longitude = 11.5 }))).EnsureSuccessStatusCode();

        var demoToken = await DemoToken(client);
        (await client.SendAsync(Authed(HttpMethod.Post, "/api/GreenAreas/Create", demoToken, new { name = "Vom Besucher angelegt", latitude = 48.1, longitude = 11.5 }))).EnsureSuccessStatusCode();

        var reset = await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Demo/Reset", admin));
        reset.EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var demoUser = await db.Users.AsNoTracking().SingleAsync(u => u.IsDemo);
        var demoAreas = await db.GreenAreas.AsNoTracking().Where(g => g.UserId == demoUser.Id).Select(g => g.Name).ToListAsync();
        Assert.DoesNotContain("Vom Besucher angelegt", demoAreas);
        Assert.Equal(3, demoAreas.Count);
        Assert.True(await db.Trees.CountAsync(t => t.UserId == demoUser.Id) >= 10);
        Assert.True(await db.Inspections.CountAsync(i => i.UserId == demoUser.Id) >= 8);

        Assert.True(await db.GreenAreas.AnyAsync(g => g.UserId == realUser.Id && g.Name == "Echte Fläche"));
        // Der Demo-Token gilt nach dem Zurücksetzen weiter.
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Authed(HttpMethod.Get, "/api/GreenAreas/GetAll", demoToken))).StatusCode);
    }

    [Fact]
    public async Task DemoAccount_CannotBecomeAdmin_AndNameIsReserved()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await AdminToken(factory, client);
        await DemoToken(client);
        int demoId;
        using (var scope = factory.Services.CreateScope())
        {
            demoId = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.IsDemo)).Id;
        }

        var role = await client.SendAsync(Authed(HttpMethod.Put, $"/api/Admin/Users/{demoId}/Role", admin, new { role = "Admin" }));
        Assert.Equal(HttpStatusCode.Conflict, role.StatusCode);

        var create = await client.SendAsync(Authed(HttpMethod.Post, "/api/Admin/Users", admin, new { username = "Demo", email = "x@example.com" }));
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);

        var reset = await client.SendAsync(Authed(HttpMethod.Post, $"/api/Admin/Users/{demoId}/ResetPassword", admin));
        Assert.Equal(HttpStatusCode.Conflict, reset.StatusCode);
    }

    [Fact]
    public async Task Settings_SwitchesAcceptOnlyZeroOrOne()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        var admin = await AdminToken(factory, client);

        var bad = await client.SendAsync(Authed(HttpMethod.Put, "/api/Admin/System/Settings", admin,
            new Dictionary<string, string> { [SystemSettingsService.SelfSignupEnabled] = "2" }));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }
}
