using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VIUUniversity.Controllers;
using VIUUniversity.Data;
using VIUUniversity.Models;
using VIUUniversity.Services;
using VIUUniversity.Services.Chat;
using VIUUniversity.Services.Interfaces;

namespace VIUUniversity.Tests;

public class SecurityPatchTests : DatabaseTestBase
{
    [Fact]
    public async Task SubmitLeadAsync_ResetsServerControlledFields()
    {
        var service = new AdmissionService(Db);
        var lead = new AdmissionLead
        {
            Id = 999,
            FullName = "Test User",
            PhoneNumber = "0123456789",
            IsProcessed = true,
            IsDeleted = true,
            IsActive = false,
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };

        var ok = await service.SubmitLeadAsync(lead);

        Assert.True(ok);
        var saved = Db.AdmissionLeads.Single();
        Assert.NotEqual(999, saved.Id);
        Assert.False(saved.IsProcessed);
        Assert.False(saved.IsDeleted);
        Assert.True(saved.IsActive);
        Assert.Null(saved.UpdatedAt);
    }

    [Fact]
    public async Task SubmitContactMessageAsync_ResetsServerControlledFields()
    {
        var service = new ContactService(Db);
        var msg = new ContactMessage
        {
            Id = 999,
            FullName = "Test User",
            Email = "test@example.com",
            Subject = "Hello",
            Message = "World",
            IsRead = true,
            IsDeleted = true,
            IsActive = false,
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };

        await service.SubmitContactMessageAsync(msg);

        var saved = Db.ContactMessages.Single();
        Assert.NotEqual(999, saved.Id);
        Assert.False(saved.IsRead);
        Assert.False(saved.IsDeleted);
        Assert.True(saved.IsActive);
        Assert.Null(saved.UpdatedAt);
    }

    [Fact]
    public async Task ChatService_IgnoresNullContentHistoryTurns()
    {
        var provider = new FakeChatProvider();
        var settings = new FakeSiteSettingService();
        var knowledge = new KnowledgeService(Db, settings);
        var options = Options.Create(new ChatOptions { Provider = "openai", ApiKey = "test-key", Model = "test-model" });
        var chat = new ChatService(provider, knowledge, options, NullLogger<ChatService>.Instance);

        var history = new List<ChatTurn>
        {
            new("user", "hello"),
            new("assistant", null!),
            null!,
            new("user", "   ")
        };

        var answer = await chat.AskAsync("điểm chuẩn CNTT", history, CancellationToken.None);

        Assert.NotNull(answer);
        Assert.Contains("ok", answer.Reply);
    }

    [Fact]
    public async Task ChatController_RejectsTooLongHistory()
    {
        var controller = new ChatController(new FakeChatService(), NullLogger<ChatController>.Instance);
        var req = new ChatController.ChatRequest
        {
            Message = "hello",
            History = Enumerable.Range(0, 31).Select(i => new ChatTurn("user", "x")).ToList()
        };

        var result = await controller.Ask(req, CancellationToken.None);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.NotNull(bad.Value);
    }

    [Fact]
    public async Task ChatController_RejectsTooLongMessage()
    {
        var controller = new ChatController(new FakeChatService(), NullLogger<ChatController>.Instance);
        var req = new ChatController.ChatRequest
        {
            Message = new string('a', 2001),
            History = new List<ChatTurn>()
        };

        var result = await controller.Ask(req, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void CalculateScoreView_DoesNotUseUnsafeRelaxedJsonEscaping()
    {
        var root = RepoRoot();
        var view = File.ReadAllText(Path.Combine(root, "Views", "Admissions", "CalculateScore.cshtml"));

        Assert.DoesNotContain("UnsafeRelaxedJsonEscaping", view, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "VIUUniversity.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root not found");
    }

    private sealed class FakeChatProvider : IChatProvider
    {
        public string Name => "fake";
        public Task<string?> CompleteAsync(IReadOnlyList<ChatTurn> messages, CancellationToken ct)
            => Task.FromResult<string?>("ok");
    }

    private sealed class FakeSiteSettingService : ISiteSettingService
    {
        public Task<string> GetAsync(string key, string fallback = "") => Task.FromResult(fallback);
        public Task<Dictionary<string, string>> GetAllAsync() => Task.FromResult(new Dictionary<string, string>());
        public Task<List<SiteSetting>> GetAllEntitiesAsync() => Task.FromResult(new List<SiteSetting>());
        public Task UpsertAsync(IEnumerable<SiteSetting> settings) => Task.CompletedTask;
    }

    private sealed class FakeChatService : IChatService
    {
        public bool IsConfigured => true;
        public string Endpoint => "/api/chat";
        public Task<ChatAnswer> AskAsync(string question, IReadOnlyList<ChatTurn> history, CancellationToken ct)
            => Task.FromResult(new ChatAnswer { Reply = "ok", Source = AnswerSource.General });
    }
}
