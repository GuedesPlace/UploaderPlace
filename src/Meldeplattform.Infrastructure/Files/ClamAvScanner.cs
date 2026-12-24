using System.Diagnostics;
using Meldeplattform.Application.Files;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace Meldeplattform.Infrastructure.Files;

public sealed class ClamAvScannerOptions
{
    public const string SectionName = "Meldeplattform:ClamAv";

    public string ExecutablePath { get; init; } = "/usr/bin/clamscan";
    public int TimeoutSeconds { get; init; } = 120;
}

public sealed class ClamAvScanner : IMalwareScanner
{
    private readonly ClamAvScannerOptions _options;
    private readonly ILogger<ClamAvScanner> _logger;

    public ClamAvScanner(
        IOptions<ClamAvScannerOptions> options,
        ILogger<ClamAvScanner> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MalwareScanResult> ScanAsync(
        string quarantineAbsolutePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_options.ExecutablePath))
        {
            return new MalwareScanResult(MalwareScanStatus.Error, "ClamAV executable is unavailable.");
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _options.ExecutablePath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        process.StartInfo.ArgumentList.Add("--stdout");
        process.StartInfo.ArgumentList.Add("--no-summary");
        process.StartInfo.ArgumentList.Add("--infected");
        process.StartInfo.ArgumentList.Add(quarantineAbsolutePath);

        try
        {
            process.Start();
        }
        catch
        {
            return new MalwareScanResult(MalwareScanStatus.Error, "ClamAV could not be started.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                if (!process.WaitForExit(5_000))
                {
                    _logger.LogError("ClamAV timeout handling could not confirm process termination.");
                    return new MalwareScanResult(
                        MalwareScanStatus.Error,
                        "ClamAV scan timed out and process termination could not be confirmed.");
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    "ClamAV timeout handling failed to terminate scanner process. Error type: {ErrorType}.",
                    exception.GetType().Name);
                return new MalwareScanResult(
                    MalwareScanStatus.Error,
                    "ClamAV scan timed out and process termination failed.");
            }
            return new MalwareScanResult(MalwareScanStatus.Error, "ClamAV scan timed out.");
        }

        var output = (await process.StandardOutput.ReadToEndAsync(cancellationToken)).Trim();
        var error = (await process.StandardError.ReadToEndAsync(cancellationToken)).Trim();

        return process.ExitCode switch
        {
            0 => new MalwareScanResult(MalwareScanStatus.Clean, null),
            1 => new MalwareScanResult(MalwareScanStatus.Infected, "Malware signature detected."),
            _ => new MalwareScanResult(
                MalwareScanStatus.Error,
                string.IsNullOrWhiteSpace(error) ? output : error)
        };
    }
}
