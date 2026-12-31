using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using StadensFall.Application.Dialogue;

namespace StadensFall.DialogueEvaluation;

// Read-only measurement probes (OD-08 section 4.2). BCL only, no new tool, nothing is installed, started or stopped. The runtime probe asks the local Ollama for its version,
// the model digest and quantisation, and what is loaded (GET /api/version, /api/tags, /api/ps). It talks to a validated loopback endpoint only, never follows a redirect and
// never uses a proxy. The resource probe reads the working set and CPU time of processes whose name starts with "ollama", and the system memory load.

public sealed record RuntimeInfo(
    string? Version,
    string? ModelDigest,
    string? Quantisation,
    string? ParameterSize,
    bool? ModelLoaded,
    long? LoadedSizeBytes,
    long? LoadedVramBytes,
    IReadOnlyList<string> NotReported)
{
    public static RuntimeInfo Unavailable(string reason) => new(null, null, null, null, null, null, null, [reason]);
}

public interface IRuntimeProbe
{
    Task<RuntimeInfo> QueryAsync(string modelId, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the runtime reports the model as loaded right now (read-only, <c>/api/ps</c>). Null when that cannot be observed. The runner asks before every call so that a
    /// latency sample is classified cold only when the model was not loaded immediately before it.
    /// </summary>
    Task<bool?> IsModelLoadedAsync(string modelId, CancellationToken cancellationToken);
}

/// <summary>For providers without a runtime to ask (the canned wiring provider, tests). The loaded state is never observable, so samples are labelled unknown.</summary>
public sealed class NoRuntimeProbe(string reason) : IRuntimeProbe
{
    public Task<RuntimeInfo> QueryAsync(string modelId, CancellationToken cancellationToken) => Task.FromResult(RuntimeInfo.Unavailable(reason));

    public Task<bool?> IsModelLoadedAsync(string modelId, CancellationToken cancellationToken) => Task.FromResult<bool?>(null);
}

public sealed class OllamaRuntimeProbe : IRuntimeProbe, IDisposable
{
    private readonly HttpClient _http;

    private OllamaRuntimeProbe(Uri endpoint)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ConnectCallback = ConnectToLoopbackAsync,
        };
        _http = new HttpClient(handler, disposeHandler: true) { BaseAddress = endpoint, Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 1024 * 1024 };
    }

    /// <summary>Fails with the policy message when the endpoint is not an approved local endpoint (the same allow-list as the provider, R36.2).</summary>
    public static ProviderResult<OllamaRuntimeProbe> Create(string endpoint)
    {
        var validated = LocalEndpointPolicy.Validate(endpoint);
        return validated.IsSuccess
            ? ProviderResult<OllamaRuntimeProbe>.Success(new OllamaRuntimeProbe(validated.Value!))
            : ProviderResult<OllamaRuntimeProbe>.Fail(validated.Failure!.Kind, validated.Failure.Message);
    }

    public void Dispose() => _http.Dispose();

    public async Task<RuntimeInfo> QueryAsync(string modelId, CancellationToken cancellationToken)
    {
        var notReported = new List<string>();
        var version = await TryGetAsync("api/version", notReported, cancellationToken).ConfigureAwait(false) is { } versionJson ? ParseVersion(versionJson) : null;
        (string? Digest, string? Quantisation, string? ParameterSize) details = default;
        if (await TryGetAsync("api/tags", notReported, cancellationToken).ConfigureAwait(false) is { } tagsJson)
        {
            details = ParseTags(tagsJson, modelId);
            if (details.Digest is null)
            {
                notReported.Add($"the runtime lists no model named '{modelId}' (digest and quantisation not reported)");
            }
        }

        (bool Loaded, long? Size, long? Vram)? loaded = null;
        if (await TryGetAsync("api/ps", notReported, cancellationToken).ConfigureAwait(false) is { } psJson)
        {
            loaded = ParsePs(psJson, modelId);
        }

        return new RuntimeInfo(version, details.Digest, details.Quantisation, details.ParameterSize, loaded?.Loaded, loaded?.Size, loaded?.Vram, notReported);
    }

    public async Task<bool?> IsModelLoadedAsync(string modelId, CancellationToken cancellationToken) =>
        await TryGetAsync("api/ps", [], cancellationToken).ConfigureAwait(false) is { } psJson ? TryParseLoaded(psJson, modelId) : null;

    /// <summary>Loaded or not, or null when the answer does not have the expected shape (never "not loaded" by assumption).</summary>
    public static bool? TryParseLoaded(string json, string modelId) =>
        Deserialise<ModelsDto>(json)?.Models is { } models ? models.Any(m => Matches(m, modelId)) : null;

    private async Task<string?> TryGetAsync(string path, List<string> notReported, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _http.GetAsync(new Uri(path, UriKind.Relative), cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            notReported.Add($"/{path} answered HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            notReported.Add($"/{path} could not be read: {ex.Message}");
        }

        return null;
    }

    private sealed record VersionDto([property: JsonPropertyName("version")] string? Version);

    private sealed record DetailsDto(
        [property: JsonPropertyName("parameter_size")] string? ParameterSize,
        [property: JsonPropertyName("quantization_level")] string? QuantizationLevel);

    private sealed record ModelDto(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("model")] string? Model,
        [property: JsonPropertyName("digest")] string? Digest,
        [property: JsonPropertyName("size")] long? Size,
        [property: JsonPropertyName("size_vram")] long? SizeVram,
        [property: JsonPropertyName("details")] DetailsDto? Details);

    private sealed record ModelsDto([property: JsonPropertyName("models")] List<ModelDto>? Models);

    public static string? ParseVersion(string json) => Deserialise<VersionDto>(json)?.Version;

    public static (string? Digest, string? Quantisation, string? ParameterSize) ParseTags(string json, string modelId)
    {
        var model = Deserialise<ModelsDto>(json)?.Models?.FirstOrDefault(m => Matches(m, modelId));
        return model is null ? default : (model.Digest, model.Details?.QuantizationLevel, model.Details?.ParameterSize);
    }

    /// <summary>Whether the model is loaded now, and how large it is in memory and how much of it Ollama placed in GPU memory (size_vram).</summary>
    public static (bool Loaded, long? Size, long? Vram) ParsePs(string json, string modelId)
    {
        var model = Deserialise<ModelsDto>(json)?.Models?.FirstOrDefault(m => Matches(m, modelId));
        return model is null ? (false, null, null) : (true, model.Size, model.SizeVram);
    }

    private static bool Matches(ModelDto model, string modelId) =>
        string.Equals(model.Name, modelId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(model.Model, modelId, StringComparison.OrdinalIgnoreCase)
        || (!modelId.Contains(':', StringComparison.Ordinal) && string.Equals(model.Name, modelId + ":latest", StringComparison.OrdinalIgnoreCase));

    private static T? Deserialise<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static async ValueTask<Stream> ConnectToLoopbackAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var literal = host.TrimStart('[').TrimEnd(']');
        IPAddress[] addresses;
        if (IPAddress.TryParse(literal, out var ip) && IPAddress.IsLoopback(ip))
        {
            addresses = [ip];
        }
        else if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            addresses = [IPAddress.Loopback, IPAddress.IPv6Loopback];
        }
        else
        {
            throw new HttpRequestException($"Host '{host}' is not a loopback address. No connection was attempted.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

public interface IResourceProbe
{
    ResourceSample Sample();
}

public sealed class ProcessResourceProbe : IResourceProbe
{
    public ResourceSample Sample()
    {
        // GCMemoryInfo describes the last collection, so a cheap gen-0 collection refreshes the system memory load. The load has a granularity of one percent of physical memory.
        GC.Collect(0, GCCollectionMode.Forced, blocking: true);
        var load = GC.GetGCMemoryInfo().MemoryLoadBytes;

        long workingSet = 0;
        double cpuSeconds = 0;
        var count = 0;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (!process.ProcessName.StartsWith("ollama", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    workingSet += process.WorkingSet64;
                    cpuSeconds += process.TotalProcessorTime.TotalSeconds;
                    count++;
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // The process ended or is not readable. It is skipped and the sample is lower than the true value.
                }
            }
        }

        return new ResourceSample(DateTimeOffset.UtcNow, load, count == 0 ? null : workingSet, count == 0 ? null : cpuSeconds, count);
    }
}

/// <summary>Takes samples while a run is in progress and summarises them.</summary>
public sealed class ResourceSampler(IResourceProbe probe, TimeSpan interval)
{
    private readonly List<ResourceSample> _samples = [];
    private CancellationTokenSource? _stop;
    private Task? _loop;

    public ResourceSample? Before { get; private set; }

    public void Start()
    {
        Before = probe.Sample();
        _samples.Add(Before);
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        _loop = Task.Run(
            async () =>
            {
                using var timer = new PeriodicTimer(interval);
                try
                {
                    while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                    {
                        lock (_samples)
                        {
                            _samples.Add(probe.Sample());
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Stopped by Stop().
                }
            },
            CancellationToken.None);
    }

    public async Task<ResourceSummary> StopAsync(string gpuNote)
    {
        if (_stop is not null && _loop is not null)
        {
            await _stop.CancelAsync().ConfigureAwait(false);
            await _loop.ConfigureAwait(false);
        }

        var after = probe.Sample();
        List<ResourceSample> all;
        lock (_samples)
        {
            _samples.Add(after);
            all = [.. _samples];
        }

        double? cpuPercent = null;
        if (Before?.RuntimeCpuSeconds is { } start && after.RuntimeCpuSeconds is { } end && Before.RuntimeProcessCount == after.RuntimeProcessCount)
        {
            var wall = (after.At - Before.At).TotalSeconds;
            if (wall > 0)
            {
                cpuPercent = 100.0 * (end - start) / (wall * Environment.ProcessorCount);
            }
        }

        return new ResourceSummary(
            Before,
            after,
            all.Max(s => s.SystemMemoryLoadBytes),
            all.Where(s => s.RuntimeWorkingSetBytes is not null).Select(s => s.RuntimeWorkingSetBytes).DefaultIfEmpty(null).Max(),
            all.Count,
            cpuPercent,
            gpuNote,
            "System memory load has a granularity of one percent of physical memory. Runtime figures are the sum over processes named ollama*; a memory-mapped model may not show in a process working set, so the loaded model size that the runtime reports (/api/ps) is recorded separately. CPU is the average of the runtime's CPU time over the whole run divided by wall time and logical processors, and is not given when the process count changed during the run.");
    }
}

public static class MachineInfo
{
    public static MachineRecord Collect(string label, string? specification)
    {
        var info = GC.GetGCMemoryInfo();
        return new MachineRecord(
            label,
            specification,
            Cpu(),
            Environment.ProcessorCount,
            info.TotalAvailableMemoryBytes,
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription,
            "not applicable: the harness does not run Godot",
            "not measured: no read-only query without a new tool. Record the GPU and driver version by hand (OD-08 section 2.1).");
    }

    private static string Cpu()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (key?.GetValue("ProcessorNameString") is string name && name.Length > 0)
                {
                    return name.Trim();
                }
            }
            else if (File.Exists("/proc/cpuinfo"))
            {
                var line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
                if (line is not null)
                {
                    return line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Fall through to the environment value.
        }

        return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "not reported";
    }
}
