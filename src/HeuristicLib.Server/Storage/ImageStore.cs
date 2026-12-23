using System.Collections.Concurrent;
using System.Text.Json;
using HEAL.HeuristicLib.Worker;
using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>The images that an administrator approved. A client cannot run any other.</summary>
public sealed class ImageStore(IDbContextFactory<RunDatabase> databases, ILauncher launcher, DispatcherSignal signal, TimeProvider clock)
{
    // A description belongs to the exact content of an image, so it never changes.
    private readonly ConcurrentDictionary<string, WorkerDescription> descriptions = new();

    /// <summary>Approves the image that a name refers to at the moment, and asks it what it can run.</summary>
    /// <exception cref="InvalidOperationException">The image does not exist or is not accessible.</exception>
    public async Task<ImageInfo> ApproveAsync(string name, CancellationToken cancellationToken)
    {
        var resolved = await launcher.ResolveAsync(name, cancellationToken);
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        if (await database.Images.FindAsync([resolved.Id], cancellationToken) is not StoredImage image)
        {
            image = new StoredImage { Id = resolved.Id, Name = name, Reference = resolved.Reference };
            database.Images.Add(image);
        }

        image.Name = name;
        image.Reference = resolved.Reference;
        image.Created = clock.GetUtcNow().UtcDateTime;
        image.Message = null;
        if (image.Description is not null)
        {
            image.Status = ImageStatus.Ready;
        }
        else if (image.Status != ImageStatus.Checking || image.Launches == 0)
        {
            // Also asks an image again that failed before, but not one that is about to answer.
            image.Status = ImageStatus.Checking;
            image.Launched = null;
        }
        await database.SaveChangesAsync(cancellationToken);
        signal.Wake();
        return ToInfo(image);
    }

    /// <summary>Lists the approved images. When a name was approved again, its latest image comes first.</summary>
    public async Task<IReadOnlyList<ImageInfo>> ListAsync(CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var images = await database.Images.AsNoTracking().Where(image => image.Status != ImageStatus.Withdrawn)
            .OrderByDescending(image => image.Created).ToListAsync(cancellationToken);
        return [.. images.Select(ToInfo)];
    }

    public async Task<ImageInfo?> FindAsync(string id, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Images.AsNoTracking().SingleOrDefaultAsync(image => image.Id == id, cancellationToken) is StoredImage found ? ToInfo(found) : null;
    }

    /// <summary>Finds what an image says about one of its problems, also after somebody withdrew the image.</summary>
    public async Task<ProblemDescription?> FindProblemAsync(string id, string problem, CancellationToken cancellationToken)
    {
        if (!descriptions.TryGetValue(id, out var description))
        {
            description = (await FindAsync(id, cancellationToken))?.Description;
            if (description is not null)
                descriptions[id] = description;
        }
        return description?.Problems.FirstOrDefault(offered => offered.Id == problem);
    }

    /// <summary>Tells whether an administrator withdrew the image that had a name last.</summary>
    public async Task<bool> IsWithdrawnAsync(string name, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Images.Where(image => image.Name == name).OrderByDescending(image => image.Created)
            .Select(image => image.Status == ImageStatus.Withdrawn).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Withdraws the approval. Runs that a program already works on continue.</summary>
    public async Task<bool> WithdrawAsync(string id, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Images.Where(image => image.Id == id && image.Status != ImageStatus.Withdrawn)
            .ExecuteUpdateAsync(set => set.SetProperty(image => image.Status, ImageStatus.Withdrawn), cancellationToken) > 0;
    }

    /// <summary>Tells whether the server waits for the description of an image from the program with a token.</summary>
    public async Task<bool> IsAskedAsync(string id, string tokenHash, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Images.AnyAsync(image => image.Id == id && image.TokenHash == tokenHash && image.Status == ImageStatus.Checking, cancellationToken);
    }

    /// <summary>Stores what the program of an image says about itself.</summary>
    /// <returns>False when nobody asked this program.</returns>
    public async Task<bool> DescribeAsync(string id, string tokenHash, WorkerDescription description, CancellationToken cancellationToken)
    {
        var isKnownVersion = description.Version == WorkerDescription.CurrentVersion;
        var message = isKnownVersion
            ? null
            : $"The image uses version {description.Version} of the worker formats instead of {WorkerDescription.CurrentVersion}.";
        var text = JsonSerializer.Serialize(description, ServerJson.Options);
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var changed = await database.Images
            .Where(image => image.Id == id && image.TokenHash == tokenHash && image.Status == ImageStatus.Checking)
            .ExecuteUpdateAsync(set => set
                .SetProperty(image => image.Status, isKnownVersion ? ImageStatus.Ready : ImageStatus.Failed)
                .SetProperty(image => image.Message, message)
                .SetProperty(image => image.Description, isKnownVersion ? text : null), cancellationToken);
        signal.Wake();
        return changed > 0;
    }

    private static ImageInfo ToInfo(StoredImage image)
    {
        var description = image.Description is null ? null : JsonSerializer.Deserialize<WorkerDescription>(image.Description, ServerJson.Options);
        return new ImageInfo(image.Id, image.Name, image.Status, image.Message, description);
    }
}
