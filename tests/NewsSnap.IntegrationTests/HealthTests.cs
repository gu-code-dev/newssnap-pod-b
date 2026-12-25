
using Microsoft.AspNetCore.Mvc.Testing;

namespace NewsSnap.IntegrationTests;

public class HealthTests
{
    [Fact]
    public async Task Live_ReturnsOk()
    {
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__Default",
            "Server=localhost;Database=NewsSnapTest;Trusted_Connection=True;TrustServerCertificate=True");

        using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
    }
}