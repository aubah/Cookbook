using System.Net;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed class HealthTests
{
    [Fact(DisplayName = "Health_ReturnsHealthy")]
    public async Task HealthReturnsHealthy()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldBe("""{"status":"Healthy"}""");
    }
}
