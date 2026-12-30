using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using StoryMixer.Api.Features.Auth;
using StoryMixer.Api.Features.Stories;
using StoryMixer.Api.Features.Users;

namespace StoryMixer.Api.Tests.Features.Stories;

public class StoryEndpointsTests(StoryMixerApiFactory factory) : IClassFixture<StoryMixerApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CreateStoryRequest NewStoryRequest(DateTimeOffset? createdAt = null) =>
        new(
            Guid.NewGuid(),
            "0005",
            "A Moment",
            "Everything was fine until the dog jumped.",
            new Dictionary<string, string> { ["noun1"] = "dog", ["verb1"] = "jumped" },
            createdAt);

    private async Task<string> SignInNewUserAsync()
    {
        var email = $"ada-{Guid.NewGuid()}@example.com";
        await _client.PostAsJsonAsync("/users", new CreateUserRequest("Ada Lovelace", email, "correct-horse-battery"));
        var login = await (await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, "correct-horse-battery")))
            .Content.ReadFromJsonAsync<AccessTokenResponse>();
        return login!.AccessToken;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, object? body = null)
    {
        using var message = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (body is not null)
        {
            message.Content = JsonContent.Create(body);
        }
        return await _client.SendAsync(message);
    }

    private async Task<List<StoryResponse>> ListAsync(string token) =>
        (await (await SendAsync(HttpMethod.Get, "/stories", token)).Content.ReadFromJsonAsync<List<StoryResponse>>())!;

    [Fact]
    public async Task CreateStory_ReturnsCreatedStory()
    {
        var token = await SignInNewUserAsync();
        var request = NewStoryRequest();

        var response = await SendAsync(HttpMethod.Post, "/stories", token, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/stories/{request.Id}", response.Headers.Location?.OriginalString);
        var story = await response.Content.ReadFromJsonAsync<StoryResponse>();
        Assert.NotNull(story);
        Assert.Equal(request.Id, story.Id);
        Assert.Equal(request.TemplateId, story.TemplateId);
        Assert.Equal(request.Title, story.Title);
        Assert.Equal(request.Result, story.Result);
        Assert.Equal(request.Answers, story.Answers);
    }

    [Fact]
    public async Task CreateStory_WithSameIdTwice_ReturnsOkAndKeepsOneStory()
    {
        var token = await SignInNewUserAsync();
        var request = NewStoryRequest();
        await SendAsync(HttpMethod.Post, "/stories", token, request);

        var response = await SendAsync(HttpMethod.Post, "/stories", token, request with { Title = "Changed" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var story = await response.Content.ReadFromJsonAsync<StoryResponse>();
        Assert.Equal(request.Title, story!.Title);
        Assert.Single(await ListAsync(token));
    }

    [Fact]
    public async Task CreateStory_WithIdOwnedByAnotherUser_ReturnsConflict()
    {
        var request = NewStoryRequest();
        await SendAsync(HttpMethod.Post, "/stories", await SignInNewUserAsync(), request);

        var response = await SendAsync(HttpMethod.Post, "/stories", await SignInNewUserAsync(), request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateStory_KeepsPastCreatedAtAndClampsFutureToNow()
    {
        var token = await SignInNewUserAsync();
        var past = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2));
        var future = DateTimeOffset.UtcNow.AddDays(1);

        var pastStory = await (await SendAsync(HttpMethod.Post, "/stories", token, NewStoryRequest(past)))
            .Content.ReadFromJsonAsync<StoryResponse>();
        var futureStory = await (await SendAsync(HttpMethod.Post, "/stories", token, NewStoryRequest(future)))
            .Content.ReadFromJsonAsync<StoryResponse>();

        Assert.Equal(past, pastStory!.CreatedAt);
        Assert.True(futureStory!.CreatedAt <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreateStory_WithMinimumCreatedAt_StoresNow()
    {
        var token = await SignInNewUserAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var story = await (await SendAsync(HttpMethod.Post, "/stories", token, NewStoryRequest(DateTimeOffset.MinValue)))
            .Content.ReadFromJsonAsync<StoryResponse>();

        Assert.InRange(story!.CreatedAt, before, DateTimeOffset.UtcNow);
        Assert.InRange((await ListAsync(token)).Single().CreatedAt, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreateStory_WithoutToken_ReturnsUnauthorized()
    {
        var response = await SendAsync(HttpMethod.Post, "/stories", null, NewStoryRequest());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public static TheoryData<CreateStoryRequest> InvalidRequests()
    {
        var valid = NewStoryRequest();
        return new TheoryData<CreateStoryRequest>
        {
            valid with { Id = Guid.Empty },
            valid with { TemplateId = "" },
            valid with { TemplateId = new string('x', 51) },
            valid with { Title = new string('x', 201) },
            valid with { Result = new string('x', 10_001) },
            valid with { Answers = Enumerable.Range(0, 31).ToDictionary(index => $"input{index}", _ => "word") },
            valid with { Answers = new Dictionary<string, string> { ["noun1"] = new string('x', 101) } },
            valid with { Answers = new Dictionary<string, string> { ["noun1"] = null! } },
            valid with { Title = "A\0Moment" },
            valid with { Answers = new Dictionary<string, string> { ["noun\0"] = "dog" } },
            valid with { Answers = new Dictionary<string, string> { ["noun1"] = "do\0g" } },
        };
    }

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task CreateStory_WithInvalidInput_ReturnsBadRequest(CreateStoryRequest request)
    {
        var response = await SendAsync(HttpMethod.Post, "/stories", await SignInNewUserAsync(), request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListStories_ReturnsOnlyCallersStoriesNewestFirst()
    {
        var token = await SignInNewUserAsync();
        var older = NewStoryRequest(DateTimeOffset.UtcNow.AddDays(-2));
        var newer = NewStoryRequest(DateTimeOffset.UtcNow.AddDays(-1));
        await SendAsync(HttpMethod.Post, "/stories", token, older);
        await SendAsync(HttpMethod.Post, "/stories", token, newer);
        await SendAsync(HttpMethod.Post, "/stories", await SignInNewUserAsync(), NewStoryRequest());

        var stories = await ListAsync(token);

        Assert.Equal([newer.Id, older.Id], stories.Select(story => story.Id));
    }

    [Fact]
    public async Task GetStory_ReturnsOwnStoryAndHidesOthers()
    {
        var token = await SignInNewUserAsync();
        var request = NewStoryRequest();
        await SendAsync(HttpMethod.Post, "/stories", token, request);

        var own = await SendAsync(HttpMethod.Get, $"/stories/{request.Id}", token);
        var other = await SendAsync(HttpMethod.Get, $"/stories/{request.Id}", await SignInNewUserAsync());

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Fact]
    public async Task DeleteStory_RemovesOnlyThatStory()
    {
        var token = await SignInNewUserAsync();
        var kept = NewStoryRequest();
        var removed = NewStoryRequest();
        await SendAsync(HttpMethod.Post, "/stories", token, kept);
        await SendAsync(HttpMethod.Post, "/stories", token, removed);

        var response = await SendAsync(HttpMethod.Delete, $"/stories/{removed.Id}", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([kept.Id], (await ListAsync(token)).Select(story => story.Id));
    }

    [Fact]
    public async Task DeleteStory_OwnedByAnotherUser_ReturnsNotFoundAndKeepsIt()
    {
        var ownerToken = await SignInNewUserAsync();
        var request = NewStoryRequest();
        await SendAsync(HttpMethod.Post, "/stories", ownerToken, request);

        var response = await SendAsync(HttpMethod.Delete, $"/stories/{request.Id}", await SignInNewUserAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single(await ListAsync(ownerToken));
    }

    [Fact]
    public async Task DeleteAllStories_RemovesOnlyCallersStories()
    {
        var token = await SignInNewUserAsync();
        var otherToken = await SignInNewUserAsync();
        await SendAsync(HttpMethod.Post, "/stories", token, NewStoryRequest());
        await SendAsync(HttpMethod.Post, "/stories", token, NewStoryRequest());
        await SendAsync(HttpMethod.Post, "/stories", otherToken, NewStoryRequest());

        var response = await SendAsync(HttpMethod.Delete, "/stories", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ListAsync(token));
        Assert.Single(await ListAsync(otherToken));
    }
}
