using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AI_Studio.Helpers
{
    internal static class ModelCatalog
    {
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 1024 * 1024
        };

        internal static string AzureRoot(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new ArgumentException(
                    "Azure AI endpoint is missing. Use a base URL like https://<resource>.openai.azure.com/openai/v1/.");
            }

            var baseUrl = endpoint.Trim().TrimEnd('/');
            if (baseUrl.IndexOf("api.openai.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new ArgumentException(
                    "Azure AI provider requires an Azure endpoint like https://<resource>.openai.azure.com/openai/v1/.");
            }

            const string chatCompletionsSuffix = "/chat/completions";
            if (baseUrl.EndsWith(chatCompletionsSuffix, StringComparison.OrdinalIgnoreCase))
            {
                baseUrl = baseUrl.Substring(0, baseUrl.Length - chatCompletionsSuffix.Length);
            }

            baseUrl = baseUrl.TrimEnd('/');
            if (!baseUrl.EndsWith("/openai/v1", StringComparison.OrdinalIgnoreCase))
            {
                if (baseUrl.EndsWith("/openai", StringComparison.OrdinalIgnoreCase))
                {
                    baseUrl += "/v1";
                }
                else if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                {
                    baseUrl = baseUrl.Substring(0, baseUrl.Length - 3) + "/openai/v1";
                }
                else
                {
                    baseUrl += "/openai/v1";
                }
            }

            return baseUrl;
        }

        internal static Uri Address(AIProvider provider, string endpoint)
        {
            var root = endpoint?.Trim().TrimEnd('/') ?? "";
            string address;
            switch (provider)
            {
                case AIProvider.Anthropic:
                    address = "https://api.anthropic.com/v1/models?limit=1000";
                    break;
                case AIProvider.Ollama:
                    address = root + (root.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? "/tags" : "/api/tags");
                    break;
                case AIProvider.AzureAI:
                    address = AzureRoot(root) + "/models";
                    break;
                case AIProvider.OpenAI:
                    address = root + "/models";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(provider));
            }
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ||
                uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
                (provider != AIProvider.Anthropic && uri.Query.Length != 0))
            {
                throw new ArgumentException("Use an HTTPS base URL or a local HTTP endpoint without credentials or query parameters.");
            }
            return uri;
        }

        internal static async Task<string[]> LoadAsync(AIProvider provider, string endpoint, string key,
            CancellationToken token, HttpClient client = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Address(provider, endpoint));
            if (string.IsNullOrWhiteSpace(key) && provider != AIProvider.Ollama)
            {
                throw new InvalidOperationException("Set the API key under Tools > Options > AI Studio > General.");
            }
            if (provider == AIProvider.Anthropic)
            {
                request.Headers.Add("x-api-key", key);
                request.Headers.Add("anthropic-version", "2023-06-01");
            }
            else if (provider == AIProvider.AzureAI)
            {
                request.Headers.Add(key.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? "Authorization" : "api-key", key);
            }
            else if (!string.IsNullOrWhiteSpace(key))
            {
                request.Headers.Add("Authorization", "Bearer " + key);
            }

            using var response = await (client ?? Client).SendAsync(request, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Model list returned HTTP {(int)response.StatusCode}. Check the endpoint, key and model-list permissions.");
            }
            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            using var document = JsonDocument.Parse(json);
            var ollama = provider == AIProvider.Ollama;
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty(ollama ? "models" : "data", out var models) ||
                models.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("The endpoint did not return a model list.");
            }
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var model in models.EnumerateArray())
            {
                if (model.ValueKind == JsonValueKind.Object && model.TryGetProperty(ollama ? "name" : "id", out var id)
                    && id.ValueKind == JsonValueKind.String && IsValidName(id.GetString()))
                {
                    names.Add(id.GetString());
                }
            }
            return names.ToArray();
        }

        internal static bool IsValidName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.Length <= 256 && !name.Any(char.IsControl);
    }
}
