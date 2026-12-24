using System.Net;

namespace Api.Tests;

internal static class HttpResponseAssertions
{
    extension(HttpResponseMessage response)
    {
        public async Task ShouldHaveStatusAsync(HttpStatusCode expected)
        {
            if (response.StatusCode == expected)
            {
                return;
            }

            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.Fail(
                $"Expected {(int)expected} {expected}, got {(int)response.StatusCode} {response.StatusCode}:\n{body}"
            );
        }

        public async Task<T> ShouldHaveBodyAsync<T>(HttpStatusCode expected)
        {
            await response.ShouldHaveStatusAsync(expected);

            var body = await response.Content.ReadFromJsonAsync<T>(Ct);
            Assert.NotNull(body);
            return body;
        }

        public async Task ShouldBeProblemAsync(HttpStatusCode expected, string expectedCode)
        {
            var problem = await response.ShouldHaveBodyAsync<ProblemCode>(expected);

            Assert.Equal(expectedCode, problem.Code);
        }

        public async Task ShouldBeUnauthorizedAsync()
        {
            await response.ShouldBeProblemAsync(
                HttpStatusCode.Unauthorized,
                "session.unauthorized"
            );
            Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
        }

        public async Task ShouldBeValidationProblemAsync(Dictionary<string, string[]> expectedCodes)
        {
            var problem = await response.ShouldHaveBodyAsync<ValidationProblemCodes>(
                HttpStatusCode.BadRequest
            );

            Assert.Equivalent(expectedCodes, problem.Codes, strict: true);
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record ProblemCode(string Code);

    private sealed record ValidationProblemCodes(Dictionary<string, string[]> Codes);
}
