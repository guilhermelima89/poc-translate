using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ChatGPTTranslator
{
    internal class Program
    {
        private static readonly HttpClient httpClient = new();

        static async Task Main(string[] args)
        {
            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("API key not found. Set the OPENAI_API_KEY environment variable.");
                return;
            }

            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            Console.WriteLine("Enter the path to the folder containing .cs files:");
            // var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "project");
            var folderPath = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                Console.WriteLine($"Folder not found: {folderPath}");
                return;
            }

            var csFiles = Directory.GetFiles(folderPath, "*.cs", SearchOption.AllDirectories);
            if (csFiles.Length == 0)
            {
                Console.WriteLine("No .cs files found in the specified folder.");
                return;
            }

            Console.WriteLine($"Found {csFiles.Length} .cs files. Press Ctrl+C to cancel at any time.");

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
                Console.WriteLine("Cancellation requested...");
            };

            foreach (var file in csFiles)
            {
                if (cts.IsCancellationRequested)
                    break;

                try
                {
                    Console.WriteLine($"Translating: {file}");

                    var inputCode = await File.ReadAllTextAsync(file, cts.Token);

                    var prompt =
                                $@"Translate the following C# code from Portuguese to English.

                                - Translate all identifiers (classes, methods, variables, generics) to English.
                                - Rename generic type parameters to clearer names (e.g., TV → TValidator, TE → TEntity).
                                - Use standard naming conventions for clean and readable code (e.g., 'Notificador' becomes 'NotificationService').
                                - Keep the logic and structure exactly the same.
                                - Do not add explanations. Return only the translated and improved code:

                                {inputCode}";

                    var requestBody = new
                    {
                        model = "gpt-4-turbo",
                        messages = new[]
                        {
                            new { role = "user", content = prompt }
                        },
                        temperature = 0
                    };

                    var content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

                    var response = await httpClient.PostAsync("https://api.openai.com/v1/chat/completions", content, cts.Token);
                    response.EnsureSuccessStatusCode();

                    var responseBody = await response.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(responseBody);

                    var translatedCode = doc.RootElement
                        .GetProperty("choices")[0]
                        .GetProperty("message")
                        .GetProperty("content")
                        .GetString()?
                        .Replace("```csharp", "")
                        .Replace("```", "")
                        .Trim() ?? "// Translation failed";

                    // Backup original
                    var backupFile = file + ".bak";
                    File.Copy(file, backupFile, overwrite: true);

                    // Write translated content
                    await File.WriteAllTextAsync(file, translatedCode, cts.Token);

                    Console.WriteLine($"File translated and saved: {file}");
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine("Operation canceled by user.");
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing {file}: {ex.Message}");
                }
            }

            Console.WriteLine("Translation process completed.");
        }
    }
}
