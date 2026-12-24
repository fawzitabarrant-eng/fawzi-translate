using System.Runtime.InteropServices;
using System.Text.Json;
using Whisper.net;
using Whisper.net.LibraryLoader;

Console.InputEncoding = System.Text.Encoding.UTF8;
Console.OutputEncoding = new System.Text.UTF8Encoding(false);
// Keep the model resident across requests. Prefix protocol messages so native
// library diagnostics cannot be mistaken for JSON responses.
static void Reply(object value) => Console.WriteLine("@FAWZI@" + JsonSerializer.Serialize(value));
if (args.Length > 0 && args[0] == "--describe")
{
    foreach (var t in new[] { typeof(WhisperToken), typeof(SegmentData) })
    {
        foreach (var p in t.GetProperties()) Console.WriteLine($"{t.Name}.{p.Name}: {p.PropertyType}");
        foreach (var f in t.GetFields()) Console.WriteLine($"{t.Name}.{f.Name}: {f.FieldType}");
    }
    return;
}
try
{
    RuntimeOptions.RuntimeLibraryOrder = new() { RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu };
    using var factory = WhisperFactory.FromPath(args[0]);
    Reply(new { ready = true, backend = RuntimeOptions.LoadedLibrary.ToString() });
    string? line;
    while ((line = Console.ReadLine()) != null)
    {
        try
        {
            using var request = JsonDocument.Parse(line);
            var root = request.RootElement;
            string language = root.GetProperty("language").GetString() ?? "auto";
            byte[] bytes = Convert.FromBase64String(root.GetProperty("audio").GetString() ?? "");
            if (bytes.Length % 4 != 0 || bytes.Length > 16000 * 4 * 35) throw new Exception("Invalid audio");
            float[] audio = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, audio, 0, bytes.Length);
            using var processor = factory.CreateBuilder().WithLanguage(language)
                .WithThreads(4).WithTokenTimestamps().Build();
            var segments = new List<object>();
            await foreach (var segment in processor.ProcessAsync(audio))
            {
                segments.Add(new { start = segment.Start.TotalSeconds, end = segment.End.TotalSeconds,
                    text = segment.Text, language = segment.Language, noSpeech = segment.NoSpeechProbability,
                    tokens = segment.Tokens.Select(t => new { start = t.Start, end = t.End, text = t.Text }).ToArray() });
            }
            Reply(new { segments });
        }
        catch (Exception e) { Reply(new { error = e.Message }); }
    }
}
catch (Exception e) { Reply(new { error = e.Message }); Environment.ExitCode = 1; }
