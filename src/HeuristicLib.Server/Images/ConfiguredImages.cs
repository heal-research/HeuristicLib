namespace HEAL.HeuristicLib.Server;

/// <summary>Approves the images from the settings when the server starts, except for those that an administrator withdrew.</summary>
public sealed partial class ConfiguredImages(ImageStore images, ServerOptions options, ILogger<ConfiguredImages> logger) : BackgroundService
{
    private static readonly TimeSpan RetryTime = TimeSpan.FromSeconds(30);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.WhenAll(options.Images.Select(image => ApproveAsync(image, stoppingToken)));
    }

    // The registry can be unreachable at the moment, and the server is useful without the image.
    private async Task ApproveAsync(string name, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (await images.IsWithdrawnAsync(name, cancellationToken))
                    return;
                var image = await images.ApproveAsync(name, cancellationToken);
                LogApproved(name, image.Id);
                return;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogFailed(exception, name);
                await Task.Delay(RetryTime, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    [LoggerMessage(LogLevel.Information, "Approved the image '{Name}' as {Id}.")]
    private partial void LogApproved(string name, string id);

    [LoggerMessage(LogLevel.Warning, "The image '{Name}' from the settings is not available yet.")]
    private partial void LogFailed(Exception exception, string name);
}
