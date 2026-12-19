using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DotNet8.WebApi.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;

namespace DotNet8.ScalarWebApi.Tests;

public class PublicShareEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PublicShareEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment(Environments.Development)
            .UseSetting("Auth:SelfSignupEnabled", "true"));
    }

    private async Task<HttpClient> CreateLoggedInClientAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N");
        var user = new UserDto { Username = $"share-{suffix}", Password = "P@ssword123!", Email = $"share-{suffix}@example.com" };
        (await client.PostAsJsonAsync("/api/Auth/Register", user)).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/Auth/Login", user);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<Dictionary<string, object>>())!
            .First(pair => pair.Key.Equals("token", StringComparison.OrdinalIgnoreCase) || pair.Key.Equals("accessToken", StringComparison.OrdinalIgnoreCase))
            .Value.ToString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task UnknownToken_Returns404_WithoutLogin()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/Public/Share/unknown-token");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ManagingLinks_RequiresLogin()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/ShareLinks/ByGreenArea/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreatedLink_CanBeOpenedAnonymously_UntilRevoked()
    {
        using var owner = await CreateLoggedInClientAsync();
        var areaResponse = await owner.PostAsJsonAsync("/api/GreenAreas/Create", new CreateGreenAreaDto { Name = "Kita Sonnenschein", Latitude = 1, Longitude = 2 });
        areaResponse.EnsureSuccessStatusCode();
        var area = await areaResponse.Content.ReadFromJsonAsync<DotNet8.WebApi.Entities.GreenArea>();

        var createResponse = await owner.PostAsJsonAsync("/api/ShareLinks/Create", new CreateShareLinkDto { GreenAreaId = area!.Id, ExpiresInDays = 90 });
        createResponse.EnsureSuccessStatusCode();
        var link = await createResponse.Content.ReadFromJsonAsync<ShareLinkDto>();

        using var anonymous = _factory.CreateClient();
        var publicResponse = await anonymous.GetAsync($"/api/Public/Share/{link!.Token}");
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);
        var view = await publicResponse.Content.ReadFromJsonAsync<PublicGreenAreaDto>();
        Assert.Equal("Kita Sonnenschein", view!.Name);

        var revokeResponse = await owner.DeleteAsync($"/api/ShareLinks/{link.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);

        var afterRevoke = await anonymous.GetAsync($"/api/Public/Share/{link.Token}");
        Assert.Equal(HttpStatusCode.NotFound, afterRevoke.StatusCode);
    }
}
