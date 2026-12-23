# The server on a cluster

These files install the [server](../../README.md) on a Kubernetes cluster. The cluster chooses the computer of each run, enforces its limits and starts it again when a computer fails. [Kueue](https://kueue.sigs.k8s.io) decides whose run is next.

| Folder    | Content                                                                                                         |
| --------- | --------------------------------------------------------------------------------------------------------------- |
| `server`  | The server with two replicas, its rights and its network rules. It needs a database and settings from elsewhere |
| `kueue`   | The queue that shares the cluster between projects, and the priorities                                          |
| `example` | Both together with a small PostgreSQL, an ingress, two projects and tokens                                      |

## Install it

The files are tested with Kubernetes 1.35 and Kueue 0.21. Older versions work as long as Kueue offers the version `v1beta2` of its interface.

1. Install [Kueue](https://kueue.sigs.k8s.io/docs/installation/). Its configuration is the entry `controller_manager_config.yaml` of the config map `kueue-manager-config` in the namespace `kueue-system`. Add this to it:

   ```yaml
   admissionFairSharing:
     usageHalfLifeTime: "168h"
     usageSamplingInterval: "5m"
   ```

   Restart its controller afterwards with `kubectl rollout restart deployment/kueue-controller-manager --namespace kueue-system`.

2. Choose the image of the server. Each release publishes `ghcr.io/heal-research/heuristiclib-server` with the version as its tag. To use a version of your own, publish it to a registry that the cluster can reach. `docker login` gives .NET access to a private one:

   ```bash
   docker login registry.example.org
   dotnet publish src/HeuristicLib.Server --os linux --arch x64 -c Release -t:PublishContainer -p:ContainerRegistry=registry.example.org -p:ContainerRepository=your-group/heuristiclib-server -p:ContainerImageTag=1.0
   ```

3. Copy the folder `example` and keep the copy beside `server` and `kueue`, because it refers to them. Then change the copy:

   | File                 | Change                                                                                                                                                                                                                                         |
   | -------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
   | `kustomization.yaml` | The name and the tag of the image                                                                                                                                                                                                              |
   | `settings.env`       | The password of the database, the tokens and all other [settings of the server](../../README.md#configure-the-server). Do not commit it                                                                                                        |
   | `postgres.yaml`      | The same password. The volume uses the default storage class of the cluster. If you have a database server already, remove the line `- postgres.yaml` from `kustomization.yaml`                                                                |
   | `ingress.yaml`       | The host name, and a certificate as your ingress controller expects it. Without one, tokens travel unencrypted. Name its class if the cluster has no default one, and allow requests of 100 MB, because some controllers refuse more than 1 MB |
   | `projects.yaml`      | [One queue per project](#share-the-cluster)                                                                                                                                                                                                    |

4. Set the cores and the memory that all runs together can use in `kueue/queues.yaml`. Repeat them in `settings.env` as `Limits__Maximum__…`, because a run that needs more than the queue has would block it.
5. If your registry is private, [create its secrets](#use-a-private-registry).
6. Apply the copy and wait for the server:

   ```bash
   kubectl apply --kustomize src/HeuristicLib.Server/deploy/kubernetes/your-copy
   kubectl rollout status deployment/heuristiclib-server --namespace heuristiclib
   ```

7. Check the installation from the outside. Publish `test/Fixtures/FaultyImage` to your registry as `your-group/faulty-image`, approve it as an administrator on the page **Images**, and run:

   ```bash
   python src/HeuristicLib.Server/deploy/check.py https://runs.example.org --token …
   ```

Apply the copy again after each change. For an update, enter the tag of the new version and apply. The replicas change one after the other, and the runs continue meanwhile. If the new version needs other tables, its replicas refuse to start and the old ones stay. It then needs an [empty database](../../README.md#limits).

## Use a private registry

The server asks the registry for the exact image behind a name, and the computers of the cluster load it. Both need the credentials, best a token that can only read. Create a secret in both namespaces, which must exist before:

```bash
kubectl apply --filename src/HeuristicLib.Server/deploy/kubernetes/server/namespaces.yaml
for space in heuristiclib heuristiclib-runs; do
  kubectl create secret docker-registry registry --namespace $space --docker-server=registry.example.org --docker-username=… --docker-password=…
done
```

The secret in `heuristiclib` is for the image of the server itself. Add a patch to `kustomization.yaml`:

```yaml
patches:
  - target:
      kind: Deployment
      name: heuristiclib-server
    patch: |-
      - op: add
        path: /spec/template/spec/imagePullSecrets
        value:
          - name: registry
```

The secret in `heuristiclib-runs` is for the images of runs. Name it in `settings.env`, together with the credentials for the server:

```ini
Launcher__Kubernetes__PullSecrets__0=registry
Registries__0__Host=registry.example.org
Registries__0__Username=…
Registries__0__Password=…
```

## Share the cluster

Kueue starts the runs of the project first that used the least in the last days. Within a project, a higher priority comes first. `kueue/queues.yaml` describes the whole share for runs, whatever else the cluster does.

Each project needs a `LocalQueue` with its name, as in `projects.yaml`. The runs of a project without one wait forever. The queue `default` must stay, because the server checks new images there. A weight gives a project a larger share than the others:

```yaml
spec:
  clusterQueue: heuristiclib
  fairSharing:
    weight: "2"
```

A run never makes place for another one by default, because it would lose its work. Set `preemption` in `kueue/queues.yaml` if urgent runs are worth that. The interrupted run waits, starts again from its beginning and loses none of its [attempts](../../README.md#configure-the-server).

To reserve computers for runs, give their nodes a label and name it in `settings.env`, such as `Launcher__Kubernetes__NodeSelector__purpose=runs`.

### Work without Kueue

Remove the entry `components` and the line `- projects.yaml` from `kustomization.yaml`. Then tell the server how much all runs together can use:

```ini
Launcher__Cores=64
Launcher__MemoryMegabytes=262144
```

The server then hands over only as many runs as fit. Projects share the cores equally at every moment, but nobody counts what a project used before. Without these two settings, the server hands over up to 500 runs of each project, and the cluster starts them in any order.

## Know the network rules

The programs of runs reach the worker port of the server and the names of the cluster, and nothing else. They need a network plugin that enforces `NetworkPolicy`, which most distributions have. `server/network.yaml` expects the DNS of the cluster in the namespace `kube-system` at port 53. Change it if yours is elsewhere, because programs find the server by its name.

## Remove it

```bash
kubectl delete --kustomize src/HeuristicLib.Server/deploy/kubernetes/your-copy
```

This removes both namespaces, and with them the database of the example and all runs. A database elsewhere stays. The priorities `low`, `normal` and `high` of Kueue belong to the whole cluster, so check first that nobody else uses them.
