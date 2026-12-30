using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using FlowStudio.Application;
using FlowStudio.Domain;
namespace FlowStudio.Infrastructure;

public class BridgeOptions
{
    public int Port { get; set; } = 8765;
    public string Token { get; set; } = "";
    public int PaceSeconds { get; set; } = 20;
    public Dictionary<string, string> Selectors { get; set; } = new();
}

public record Job(int Id, string Stem, string Type, string Prompt, Dictionary<string, string> Selectors);
public record JobResult(int Id, bool Ok, string? Path, string? Error, bool Submitted, bool Blocked);

// Adapter: serves jobs to the Chrome extension over localhost.
public class ExtensionBridge(BridgeOptions options) : IMediaGenerator
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IGenerationSession> OpenAsync(CancellationToken ct)
    {
        string[] required = ["promptBox", "generateButton", "downloadButton", "imageMode", "videoMode"];
        if (options.Token.Length < 16 || required.Any(k =>
                string.IsNullOrWhiteSpace(options.Selectors.GetValueOrDefault(k))))
            throw new BlockedException("Set the token and all five selectors in appsettings.json.");

        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{options.Port}/");
        listener.Start();
        return Task.FromResult<IGenerationSession>(new Session(listener, options));
    }

    private sealed class Session : IGenerationSession
    {
        private readonly HttpListener _listener;
        private readonly BridgeOptions _options;
        private readonly Channel<Job> _jobs = Channel.CreateUnbounded<Job>();
        private TaskCompletionSource _taken = new();
        private TaskCompletionSource<JobResult> _done = new();
        private int _currentId;

        public Session(HttpListener listener, BridgeOptions options)
        {
            (_listener, _options) = (listener, options);
            _ = AcceptAsync();
        }

        public async Task<string> GenerateAsync(Shot shot, CancellationToken ct)
        {
            _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _currentId = shot.Id;
            await _jobs.Writer.WriteAsync(new Job(shot.Id, shot.FileStem,
                shot.Type.ToString(), shot.Prompt, _options.Selectors), ct);

            try { await _taken.Task.WaitAsync(TimeSpan.FromSeconds(60), ct); }
            catch (TimeoutException)
            {
                throw new BlockedException("Extension not connected. Open or reload the Flow tab.");
            }

            JobResult result;
            try { result = await _done.Task.WaitAsync(TimeSpan.FromMinutes(12), ct); }
            catch (TimeoutException ex)
            {
                throw new GenerationException("No result from the extension.", true, ex);
            }

            if (result.Blocked) throw new BlockedException(result.Error ?? "Blocked", result.Submitted);
            if (!result.Ok || !File.Exists(result.Path))
                throw new GenerationException(result.Error ?? "Download missing.", result.Submitted);
            return result.Path!;
        }

        private async Task AcceptAsync()
        {
            while (_listener.IsListening)
            {
                try { _ = HandleAsync(await _listener.GetContextAsync()); }
                catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException) { return; }
            }
        }

        private async Task HandleAsync(HttpListenerContext http)
        {
            var (request, response) = (http.Request, http.Response);
            try
            {
                if (request.HttpMethod != "POST" || request.Headers["X-Token"] != _options.Token)
                {
                    response.StatusCode = 403;
                }
                else if (request.Url!.AbsolutePath == "/next")
                {
                    using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    try
                    {
                        var job = await _jobs.Reader.ReadAsync(wait.Token);
                        await JsonSerializer.SerializeAsync(response.OutputStream, job, Json);
                        _taken.TrySetResult();
                    }
                    catch (OperationCanceledException) { response.StatusCode = 204; }
                }
                else if (request.Url.AbsolutePath == "/result")
                {
                    var result = await JsonSerializer.DeserializeAsync<JobResult>(request.InputStream, Json);
                    if (result?.Id == _currentId) _done.TrySetResult(result);
                }
                else response.StatusCode = 404;
                response.Close();
            }
            catch (Exception ex) when (ex is HttpListenerException or IOException
                                       or JsonException or ObjectDisposedException)
            {
                response.Abort();
            }
        }

        public ValueTask DisposeAsync()
        {
            _listener.Close();
            return ValueTask.CompletedTask;
        }
    }
}
