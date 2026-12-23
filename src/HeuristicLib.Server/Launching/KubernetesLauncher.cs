using System.Globalization;
using System.Net;
using HEAL.HeuristicLib.Worker;
using k8s;
using k8s.Autorest;
using k8s.Models;

namespace HEAL.HeuristicLib.Server;

/// <summary>Starts programs as jobs of a Kubernetes cluster.</summary>
/// <remarks>
/// The cluster chooses the computer, enforces the limits and starts a program again when its computer fails. With Kueue it also
/// decides whose job comes next.
/// </remarks>
public sealed class KubernetesLauncher : ILauncher, IDisposable
{
    private const string ServerLabel = "heuristiclib.github.io/server";
    private const string JobLabel = "batch.kubernetes.io/job-name";
    private const string QueueLabel = "kueue.x-k8s.io/queue-name";
    private const string PriorityLabel = "kueue.x-k8s.io/priority-class";
    private const string ContainerName = "worker";
    private const long User = 1654;

    // How long the cluster keeps an ended job if the server does not remove it.
    private const int KeepSeconds = 3600;

    // How long the server waits for an answer of the cluster, while it cannot look after anything else.
    private static readonly TimeSpan AnswerTime = TimeSpan.FromSeconds(30);

    // How long a program can stay on a computer that does not answer.
    private const long UnreachableSeconds = 30;

    private readonly KubernetesOptions options;
    private readonly ServerIdentity identity;
    private readonly ImageRegistries registries;
    private readonly Kubernetes kubernetes;
    private readonly string space;

    public KubernetesLauncher(ServerOptions options, ServerIdentity identity, ImageRegistries registries)
    {
        this.options = options.Launcher.Kubernetes;
        this.identity = identity;
        this.registries = registries;
        // The account of the server's own pod in a cluster, or the current context of kubectl.
        var configuration = KubernetesClientConfiguration.BuildDefaultConfig();
        configuration.HttpClientTimeout = AnswerTime;
        kubernetes = new Kubernetes(configuration);
        space = this.options.Namespace ?? configuration.Namespace ?? "default";
    }

    // The cluster has its own queue.
    public Task<Capacity> GetCapacityAsync(CancellationToken cancellationToken) => Task.FromResult(Capacity.Unlimited);

    // The nodes load the image themselves, so only the registry has to know it.
    public Task<ResolvedImage> ResolveAsync(string image, CancellationToken cancellationToken) => registries.ResolveAsync(image, cancellationToken);

    public async Task StartAsync(Launch launch, CancellationToken cancellationToken)
    {
        try
        {
            await kubernetes.BatchV1.CreateNamespacedJobAsync(CreateJob(launch), space, cancellationToken: cancellationToken);
        }
        catch (HttpOperationException exception) when (exception.Response.StatusCode == HttpStatusCode.Conflict)
        {
            // The name exists, so the job was created before.
        }
    }

    public async Task<IReadOnlyList<LaunchedProgram>> ListAsync(CancellationToken cancellationToken)
    {
        var selector = $"{ServerLabel}={identity.Name}";
        var jobs = await kubernetes.BatchV1.ListNamespacedJobAsync(space, labelSelector: selector, cancellationToken: cancellationToken);
        var pods = (await kubernetes.CoreV1.ListNamespacedPodAsync(space, labelSelector: selector, cancellationToken: cancellationToken)).Items
            .ToLookup(pod => pod.GetLabel(JobLabel));
        return [.. jobs.Items.Select(job => Describe(job, pods[job.Name()].MaxBy(pod => pod.CreationTimestamp())))];
    }

    public async Task RemoveAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await kubernetes.BatchV1.DeleteNamespacedJobAsync(name, space, propagationPolicy: "Background", cancellationToken: cancellationToken);
        }
        catch (HttpOperationException exception) when (exception.Response.StatusCode == HttpStatusCode.NotFound)
        {
            // Somebody else removed it.
        }
    }

    public void Dispose() => kubernetes.Dispose();

    private V1Job CreateJob(Launch launch)
    {
        var labels = new Dictionary<string, string> { [ServerLabel] = identity.Name };
        var jobLabels = new Dictionary<string, string>(labels);
        if (options.Kueue)
        {
            jobLabels[QueueLabel] = launch.Project;
            jobLabels[PriorityLabel] = launch.Priority.ToString().ToLowerInvariant();
        }

        return new V1Job
        {
            Metadata = new V1ObjectMeta { Name = launch.Name, Labels = jobLabels },
            Spec = new V1JobSpec
            {
                // A program that ends without an outcome would do so again. Only a lost computer is worth another start.
                BackoffLimit = 0,
                PodFailurePolicy = new V1PodFailurePolicy
                {
                    Rules =
                    [
                        new V1PodFailurePolicyRule
                        {
                            Action = "Ignore",
                            OnPodConditions = [new V1PodFailurePolicyOnPodConditionsPattern { Type = "DisruptionTarget", Status = "True" }]
                        }
                    ]
                },
                TtlSecondsAfterFinished = KeepSeconds,
                Template = new V1PodTemplateSpec
                {
                    Metadata = new V1ObjectMeta { Labels = labels },
                    Spec = CreatePod(launch)
                }
            }
        };
    }

    private V1PodSpec CreatePod(Launch launch)
    {
        // The requests equal the limits, so programs on one computer do not slow each other down.
        var resources = new Dictionary<string, ResourceQuantity>
        {
            ["cpu"] = new(launch.Cores.ToString("0.###", CultureInfo.InvariantCulture)),
            ["memory"] = new($"{launch.MemoryMegabytes}Mi")
        };
        return new V1PodSpec
        {
            RestartPolicy = "Never",
            ActiveDeadlineSeconds = (long)Math.Ceiling(launch.MaximumSeconds),
            AutomountServiceAccountToken = false,
            EnableServiceLinks = false,
            ImagePullSecrets = options.PullSecrets.Select(name => new V1LocalObjectReference { Name = name }).ToList(),
            NodeSelector = options.NodeSelector,
            Tolerations =
            [
                new V1Toleration { Key = "node.kubernetes.io/not-ready", OperatorProperty = "Exists", Effect = "NoExecute", TolerationSeconds = UnreachableSeconds },
                new V1Toleration { Key = "node.kubernetes.io/unreachable", OperatorProperty = "Exists", Effect = "NoExecute", TolerationSeconds = UnreachableSeconds }
            ],
            SecurityContext = new V1PodSecurityContext
            {
                RunAsNonRoot = true,
                RunAsUser = User,
                SeccompProfile = new V1SeccompProfile { Type = "RuntimeDefault" }
            },
            Containers =
            [
                new V1Container
                {
                    Name = ContainerName,
                    Image = launch.Reference,
                    Args = [launch.Command],
                    Env =
                    [
                        new V1EnvVar { Name = ServerProtocol.UrlVariable, Value = launch.Address },
                        new V1EnvVar { Name = ServerProtocol.TokenVariable, Value = launch.Token }
                    ],
                    Resources = new V1ResourceRequirements { Requests = resources, Limits = resources },
                    // Puts the end of the error output into the status of the pod.
                    TerminationMessagePolicy = "FallbackToLogsOnError",
                    SecurityContext = new V1SecurityContext
                    {
                        AllowPrivilegeEscalation = false,
                        ReadOnlyRootFilesystem = true,
                        Capabilities = new V1Capabilities { Drop = ["ALL"] }
                    }
                }
            ]
        };
    }

    private static LaunchedProgram Describe(V1Job job, V1Pod? pod)
    {
        var name = job.Name();
        if (job.Status?.Conditions?.FirstOrDefault(condition => condition.Type is "Complete" or "Failed" && condition.Status == "True") is V1JobCondition end)
            return new LaunchedProgram(name, ProgramState.Ended, DescribeEnd(end, pod));
        if (job.Spec.Suspend == true)
            return new LaunchedProgram(name, ProgramState.Waiting, "The run waits for its turn in the queue of the cluster.");
        if (pod is null)
            return new LaunchedProgram(name, ProgramState.Waiting);
        // The cluster cannot confirm that a program on a dead computer has ended, and would wait for this forever.
        if (pod.DeletionTimestamp() is DateTime deadline && deadline.AddSeconds(UnreachableSeconds) < DateTime.UtcNow)
            return new LaunchedProgram(name, ProgramState.Lost, $"The computer '{pod.Spec.NodeName}' does not answer.");
        // The job follows its ended pod a moment later.
        if (pod.Status?.Phase is "Running" or "Succeeded" or "Failed")
            return new LaunchedProgram(name, ProgramState.Running);
        return new LaunchedProgram(name, ProgramState.Waiting, DescribeWaiting(pod));
    }

    private static string DescribeEnd(V1JobCondition end, V1Pod? pod)
    {
        var program = pod?.Status?.ContainerStatuses?.FirstOrDefault()?.State?.Terminated;
        if (program?.Reason == "OOMKilled")
            return "The program needed more memory than the run requested.";
        if (pod?.Status?.Reason == "DeadlineExceeded")
            return "The program did not end at the time limit of the run.";
        return program is not null
            ? ProgramEnd.Describe(program.ExitCode, program.Message)
            : $"The job ended without a program: {end.Reason}. {end.Message}".TrimEnd();
    }

    private static string? DescribeWaiting(V1Pod pod)
    {
        var waiting = pod.Status?.ContainerStatuses?.FirstOrDefault()?.State?.Waiting;
        if (waiting?.Message is not null)
            return $"{waiting.Reason}: {waiting.Message}";
        var unscheduled = pod.Status?.Conditions?.FirstOrDefault(condition => condition.Type == "PodScheduled" && condition.Status == "False");
        return unscheduled is null ? null : $"No computer of the cluster has room: {unscheduled.Message}";
    }
}
