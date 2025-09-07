using ProcastiNope.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace ProcastiNope.Utils;

public class TogetherClient
{
    private sealed class ChatCompletionsRequest
    {
        [JsonPropertyName("model")] public string Model { get; set; } = default!;
        [JsonPropertyName("messages")] public ChatMessage[] Messages { get; set; } = default!;
    }

    private sealed class ChatMessage
    {
        [JsonPropertyName("role")] public string Role { get; set; } = default!;
        [JsonPropertyName("content")] public object Content { get; set; } = default!;
    }

    private sealed class ChatCompletionsResponse
    {
        [JsonPropertyName("choices")] public Choice[]? Choices { get; set; }
    }

    private sealed class Choice
    {
        [JsonPropertyName("message")] public ChoiceMessage? Message { get; set; }
    }

    private sealed class ChoiceMessage
    {
        [JsonPropertyName("role")] public string? Role { get; set; }
        [JsonPropertyName("content")] public string? Content { get; set; }
    }
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(60)
    };
    public static async Task<UsageRecord> AnalyzeScreenshotAsync(
        string base64Image,
        List<string> titles,
        string apiKey = "",
        string modelName = "",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Together API key is required. Set TOGETHER_API_KEY or pass apiKey.");

        var payload = new ChatCompletionsRequest
        {
            Model = modelName,
            Messages = new[]
            {
                new ChatMessage
                {
                    Role = "system",
                    Content = SystemPrompt
                },
                new ChatMessage
                {
                    Role = "user",
                    Content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text =
$"Analyze this screenshot according to the system prompt. The opened windows are the following: {string.Join(";", titles)}. Answer with the json object ONLY."
                        },
                        new
                        {
                            type = "image_url",
                            image_url = new {
                                url = base64Image
                            }
                        }
                    }
                }
            }
        };

        var json = JsonSerializer.Serialize(payload, SerializerOptions);
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.together.xyz/v1/chat/completions")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var resp = await Http.SendAsync(req, cancellationToken);
        var body = await resp.Content.ReadAsStringAsync(cancellationToken);

        if (!resp.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Together API error {(int)resp.StatusCode} {resp.ReasonPhrase}: {body}");
        }

        var parsed = JsonSerializer.Deserialize<ChatCompletionsResponse>(body, SerializerOptions);
        var text = parsed?.Choices?[0]?.Message?.Content;
        if (!string.IsNullOrWhiteSpace(text))
        {
            var result = new StringBuilder();
            foreach (var line in text!.Split("\n"))
            {
                if (!line.StartsWith("```"))
                {
                    result.AppendLine(line);
                }
            }
            try
            {

                return ParseResponse(result.ToString());
            }
            catch (Exception ex)
            {
                return new UsageRecord();
            }
        }

        return new UsageRecord();
    }
    private static UsageRecord ParseResponse(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        var record = JsonSerializer.Deserialize<UsageRecord>(json, options)
                     ?? throw new ArgumentException("Invalid JSON");
        return record;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    private const string SystemPrompt =
@"Analyze a provided PC screenshot to identify the main program opened by the user, describe their current activity, and assess their productivity level.

# Steps

1. **Image Processing**: Apply image processing techniques to enhance and normalize the screenshot for analysis.
2. **Window Detection**: Tdentify and extract the title bars or other distinctive features of open windows to determine which program is active, regardless of how many monitors are being used. The input will also include a list of strings—each representing the title of a main window—separated by semicolons to help with this identification.
3. **Activity Recognition**: Analyze the content within the main window to describe the user‛s current activity, such as browsing, typing, or viewing media.
4. **Productivity Assessment**: Evaluate the user‛s activity against a set of predefined productivity criteria, such as engagement with work-related applications or avoidance of distracting content.
5. **JSON Generation**: Compile the analysis results into a JSON object following the specified schema. If the MainProgram is a browser, return the current webpage (e.g. Reddit, Youtube, etc). If a videogame is open (e.g. Balatro, Battlefront, Fortnite, etc.), than ALWAYS set IsTheUserBeingProductive to false.

# Output Format

```json
{
  ""MainProgramOpened"": ""string"",
  ""Description"": ""string"",
  ""Category"": ""gaming|studying|productivity|entertainment""
  ""IsTheUserBeingProductive"": ""boolean""
}
";
}
