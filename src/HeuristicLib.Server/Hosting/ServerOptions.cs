namespace HEAL.HeuristicLib.Server;

/// <summary>The settings of the server, from the command line, environment variables or a file <c>appsettings.json</c> beside the program.</summary>
public sealed class ServerOptions
{
    public DatabaseOptions Database { get; set; } = new();

    public LauncherOptions Launcher { get; set; } = new();

    public AccessOptions Access { get; set; } = new();

    public LimitOptions Limits { get; set; } = new();

    /// <summary>The registries that need credentials or have no encryption. Public registries need no entry.</summary>
    public List<RegistryOptions> Registries { get; set; } = [];

    /// <summary>The images to approve when the server starts. Administrators can approve others while it runs.</summary>
    public List<string> Images { get; set; } = [];
}

public enum DatabaseProvider
{
    Sqlite,
    Postgres
}

public sealed class DatabaseOptions
{
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.Sqlite;

    /// <summary>The connection string. SQLite without one uses a file in the application data of the user.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// How many connections to PostgreSQL each replica opens at most. PostgreSQL allows 100 in total by default, and a
    /// few connections serve hundreds of programs.
    /// </summary>
    public int Connections { get; set; } = 20;
}

public enum LauncherKind
{
    /// <summary>Containers of a Docker engine.</summary>
    Docker,

    /// <summary>Jobs of a Kubernetes cluster.</summary>
    Kubernetes,

    /// <summary>Normal processes on this computer, without any isolation. Only for programs of your own.</summary>
    Process
}

public sealed class LauncherOptions
{
    public LauncherKind Kind { get; set; } = LauncherKind.Docker;

    /// <summary>The address under which a started program reaches this server.</summary>
#pragma warning disable S5332 // The default does not leave this computer.
    public string WorkerUrl { get; set; } = "http://host.docker.internal:5080";
#pragma warning restore S5332

    /// <summary>
    /// A port only for the started programs, which must be one of the <c>Urls</c>. A network policy can then keep programs away from
    /// the endpoints for clients, and the port that clients use does not offer those for programs. Null serves both at the same port.
    /// </summary>
    public int? WorkerPort { get; set; }

    /// <summary>How many processor cores the running programs share. Null takes all but one of the computer, and no limit in a cluster.</summary>
    public double? Cores { get; set; }

    /// <summary>How much memory the running programs share. Null takes three quarters of the computer, and no limit in a cluster.</summary>
    public double? MemoryMegabytes { get; set; }

    /// <summary>
    /// How many programs of each project can be handed to the platform at once. The other runs wait in the server, which keeps a
    /// large batch from flooding a cluster.
    /// </summary>
    public int Programs { get; set; } = 500;

    /// <summary>The Docker network of the containers. An internal network keeps them away from everything but the server.</summary>
    public string? DockerNetwork { get; set; }

    public KubernetesOptions Kubernetes { get; set; } = new();
}

public sealed class KubernetesOptions
{
    /// <summary>The namespace of the jobs. Null takes the one of the server.</summary>
    public string? Namespace { get; set; }

    /// <summary>Whether Kueue queues the jobs. Each project then needs a local queue with its name.</summary>
    public bool Kueue { get; set; }

    /// <summary>The names of the secrets with registry credentials.</summary>
    public List<string> PullSecrets { get; set; } = [];

    /// <summary>The labels that a node must have to run jobs.</summary>
    public Dictionary<string, string> NodeSelector { get; set; } = [];
}

public enum AccessMode
{
    /// <summary>Everyone who reaches the server can do everything. Only for a server that other computers cannot reach.</summary>
    Anonymous,

    /// <summary>Clients send one of the tokens in the settings.</summary>
    Token,

    /// <summary>Clients sign in at an OpenID Connect provider, such as Keycloak or Microsoft Entra ID.</summary>
    OpenIdConnect
}

public sealed class AccessOptions
{
    /// <summary>The project of clients whose settings name no other, and of administrators.</summary>
    public const string DefaultProject = "default";

    public AccessMode Mode { get; set; } = AccessMode.Anonymous;

    public List<TokenOptions> Tokens { get; set; } = [];

    public OpenIdConnectOptions OpenIdConnect { get; set; } = new();
}

public sealed class TokenOptions
{
    public string Name { get; set; } = "";

    public string Token { get; set; } = "";

    public bool Administrator { get; set; }

    /// <summary>The projects of the client, the one for runs without a project first. None means the default project.</summary>
    public List<string> Projects { get; set; } = [];
}

public sealed class OpenIdConnectOptions
{
    /// <summary>The address of the provider, such as <c>https://login.example.org/realms/research</c>.</summary>
    public string Authority { get; set; } = "";

    /// <summary>Where the server finds the description of the provider, when it cannot use the public address.</summary>
    public string? MetadataAddress { get; set; }

    /// <summary>The audience that an access token must name.</summary>
    public string Audience { get; set; } = "heuristiclib";

    /// <summary>The client that signs users in to the web page. The page needs no sign-in without one.</summary>
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    /// <summary>The public client with which scripts and notebooks sign in. It needs the device authorization grant.</summary>
    public string? DeviceClientId { get; set; }

    /// <summary>
    /// The claim with the name of a user, who owns the runs submitted under it. The provider must keep these names unique, and users
    /// must not be able to change their own. If it cannot, choose <c>sub</c>.
    /// </summary>
    public string NameClaim { get; set; } = "preferred_username";

    /// <summary>The claim that lists the groups or roles of a user.</summary>
    public string GroupClaim { get; set; } = "groups";

    /// <summary>
    /// The group whose members approve images and manage the runs of everyone. Null makes nobody an administrator. Users must not be
    /// able to create a group with this name.
    /// </summary>
    public string? AdministratorGroup { get; set; }

    /// <summary>The start of the names of groups that are projects. The project <c>vision</c> is the group <c>project-vision</c>.</summary>
    public string ProjectPrefix { get; set; } = "project-";

    /// <summary>The project of users without a group for one. Null gives them none, and they cannot submit runs.</summary>
    public string? DefaultProject { get; set; }

    /// <summary>Accepts a provider without encryption, for tests on one computer.</summary>
    public bool AllowHttp { get; set; }
}

public sealed class LimitOptions
{
    /// <summary>The resources of a run that requests none.</summary>
    public RunResources Default { get; set; } = new(Cores: 1, MemoryMegabytes: 1024, MaximumSeconds: 24 * 3600);

    /// <summary>The most that a run can request.</summary>
    public RunResources Maximum { get; set; } = new(Cores: 16, MemoryMegabytes: 65536, MaximumSeconds: 14 * 24 * 3600);

    /// <summary>How often a program can start on one run before the server gives it up.</summary>
    public int Attempts { get; set; } = 3;

    /// <summary>How many unfinished runs one user can have.</summary>
    public int OpenRuns { get; set; } = 20_000;

    /// <summary>The size of the largest request, which limits batches and the data of problems.</summary>
    public int RequestMegabytes { get; set; } = 100;

    /// <summary>After how many days the server deletes a finished run. Null keeps all runs.</summary>
    public int? KeepDays { get; set; }
}

public sealed class RegistryOptions
{
    /// <summary>The host as image names start with it, such as <c>ghcr.io</c> or <c>registry.example.org:5000</c>.</summary>
    public string Host { get; set; } = "";

    public string? Username { get; set; }

    /// <summary>The password or access token.</summary>
    public string? Password { get; set; }

    /// <summary>Whether the registry has no encryption, for tests on one computer.</summary>
    public bool Http { get; set; }
}
