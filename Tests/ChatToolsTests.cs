using AI_Studio;
using AI_Studio.Helpers;
using Microsoft.Extensions.AI;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AI_Studio.Tests;

internal static class ChatToolsTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class CatalogHandler : HttpMessageHandler
    {
        internal string ExpectedHeader { get; set; }
        internal string Payload { get; set; }
        internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Check(request.Method == HttpMethod.Get && request.Content == null, "Model discovery must send no chat content");
            Check(ExpectedHeader == null ? request.Headers.Authorization == null : request.Headers.Contains(ExpectedHeader),
                "Provider authentication");
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Payload) });
        }
    }

    internal static async Task RunAsync()
    {
        var history = new ChatHistory();
        history.Archive([], [], "", false);
        history.Archive([new ChatMessage(ChatRole.Assistant, "partial")], [], "", true);
        Check(history.Entries.Count == 0, "Do not restore incomplete commands or empty chats");
        var context = new ChatMessage(ChatRole.User, "selected code");
        history.Archive([new ChatMessage(ChatRole.Assistant, "answer"), new ChatMessage(ChatRole.User, "interrupted")],
            [context], "", false);
        var chat = history.Entries.Single();
        Check(chat.Messages.Single().Text == "answer" && chat.Draft == "interrupted", "Recover interrupted prompt");
        Check(chat.Context.Single().Text == "selected code" && !ReferenceEquals(context, chat.Context[0]), "Copy command context");
        history.Remove(chat);
        Check(history.Entries.Count == 0, "Remove chat");
        for (int i = 0; i < 21; i++)
        {
            history.Archive([], [], $"draft {i}", false);
        }
        Check(history.Entries.Count == 20 && history.Entries[0].Draft == "draft 20" && history.Entries[19].Draft == "draft 1", "Recency limit");
        history.Clear();
        Check(history.Entries.Count == 0, "Clear history");
        Console.WriteLine("PASS Session history, context, interrupted drafts, eviction and deletion");

        var handler = new CatalogHandler { Payload = """{"data":[{"id":"z"},{"id":"a"},{"id":"z"},{"id":""}]}""" };
        using var client = new HttpClient(handler);
        const string root = "https://example.invalid/v1";
        foreach (var (provider, expected, header) in new[]
        {
            (AIProvider.OpenAI, root + "/models", "Authorization"),
            (AIProvider.AzureAI, "https://example.invalid/openai/v1/models", "api-key"),
            (AIProvider.Anthropic, "https://api.anthropic.com/v1/models?limit=1000", "x-api-key")
        })
        {
            handler.ExpectedHeader = header;
            Check(ModelCatalog.Address(provider, root).AbsoluteUri == expected, "Catalog path");
            var names = await ModelCatalog.LoadAsync(provider, root, "fixture", CancellationToken.None, client);
            Check(names.SequenceEqual(new[] { "a", "z" }), "Sorted distinct model IDs");
        }
        const string local = "http://localhost:11434/api/";
        handler.ExpectedHeader = null;
        handler.Payload = """{"models":[{"name":"local:latest"}]}""";
        Check(ModelCatalog.Address(AIProvider.Ollama, local).AbsolutePath == "/api/tags", "Ollama path");
        var localNames = await ModelCatalog.LoadAsync(AIProvider.Ollama, local, null, CancellationToken.None, client);
        Check(localNames.Single() == "local:latest", "Ollama names");
        handler.Status = HttpStatusCode.Unauthorized;
        try
        {
            await ModelCatalog.LoadAsync(AIProvider.Ollama, local, null, CancellationToken.None, client);
            throw new InvalidOperationException("HTTP failure ignored");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("401"))
        {
            Check(!ex.Message.Contains("local:latest"), "Do not expose provider error bodies");
        }
        handler.Status = HttpStatusCode.OK;
        handler.ExpectedHeader = "Authorization";
        handler.Payload = """{"error":"unexpected response"}""";
        await ExpectFailureAsync<InvalidOperationException>(() =>
            ModelCatalog.LoadAsync(AIProvider.OpenAI, root, "fixture", CancellationToken.None, client),
            "model list");
        await ExpectFailureAsync<ArgumentException>(() =>
            ModelCatalog.LoadAsync(AIProvider.OpenAI, new UriBuilder(Uri.UriSchemeHttp, "example.invalid").Uri.AbsoluteUri, "fixture", CancellationToken.None, client),
            "HTTPS");
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();
        await ExpectFailureAsync<OperationCanceledException>(() =>
            ModelCatalog.LoadAsync(AIProvider.Ollama, local, null, stopped.Token, client), "");
        Console.WriteLine("PASS Four provider catalogs, request headers, invalid responses, insecure endpoints and cancellation");
    }

    private static async Task ExpectFailureAsync<T>(Func<Task> action, string expected)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T ex) when (ex.Message.Contains(expected, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        throw new InvalidOperationException($"Expected {typeof(T).Name} from catalog request");
    }
}
