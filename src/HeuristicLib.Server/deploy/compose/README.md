# The server on one computer

Three Compose files start the [server](../../README.md) on your own computer or on one that several people share. They need Docker Compose 2.24 or later. Run all commands from this folder, and choose the image of the server first, as [the first steps](../../README.md#try-it) describe.

| File                      | Content                                                               |
| ------------------------- | --------------------------------------------------------------------- |
| `compose.yaml`            | The server and PostgreSQL. Each run is a container of the same engine |
| `compose.sign-in.yaml`    | Adds Keycloak, to try the sign-in with OpenID Connect                 |
| `compose.monitoring.yaml` | Adds Grafana with a dashboard, metrics, traces and logs               |

The server starts again together with Docker. The containers of runs do not, so after a restart of the computer the server starts their runs again from the beginning.

## Change the settings

Two files hold what differs from one computer to another. Git ignores both, because they can contain passwords.

`server.env` holds [settings of the server](../../README.md#configure-the-server):

```ini
Images__0=standard-problems
Images__1=ghcr.io/your-group/shift-planning:1.0
Launcher__Cores=6
```

`.env` holds the variables of the Compose files:

| Variable            | Meaning                                                                                                                                           |
| ------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| `BIND`, `PORT`      | The address and the port for clients, `127.0.0.1` and `5080` by default                                                                           |
| `POSTGRES_PASSWORD` | The password of the database. Choose it before the first start, because PostgreSQL stores it then                                                 |
| `DOCKER_GROUP`      | The number of the group that can use Docker. On Linux, `getent group docker` shows it. Docker Desktop needs no change                             |
| `SERVER_IMAGE`      | The image of the server, such as `ghcr.io/heal-research/heuristiclib-server` with the version as its tag. The default is the image that you built |

Apply a change with `docker compose up --detach --wait`.

## Share a computer

1. Give each user a token in `server.env`, or let them [sign in](#try-the-sign-in) at your own provider. `openssl rand -hex 32` generates a token:

   ```ini
   Access__Mode=Token
   Access__Tokens__0__Name=ada
   Access__Tokens__0__Token=…
   Access__Tokens__0__Administrator=true
   Access__Tokens__0__Projects__0=scheduling
   Access__Tokens__1__Name=ben
   Access__Tokens__1__Token=…
   Access__Tokens__1__Projects__0=scheduling
   ```

2. Put a proxy with a certificate in front of the server. Without encryption, everyone in the network can read the tokens. With [Caddy](https://caddyserver.com) on the same computer, one command is enough:

   ```bash
   caddy reverse-proxy --from runs.example.org --to 127.0.0.1:5080
   ```

   Caddy gets the certificate by itself when the name is public and the ports 80 and 443 are open. For a name inside your network, add `--internal-certs`, or use a certificate of your organization. Run the proxy as a service of the computer, because this command ends with its terminal.

   Add `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` to `server.env`, so that the server knows the address that the browser used. The proxy must be the only way to the server, which it is as long as `BIND` has its default.

In a network that you trust, `BIND=0.0.0.0` in `.env` makes the server available without a proxy. This needs tokens or a sign-in as well. Without them, the server refuses normal requests from other computers, but somebody with bad intentions gets around that.

Clients then use the new address, such as `python ../../client.py https://runs.example.org --token …`.

## Try the sign-in

```bash
docker compose --file compose.yaml --file compose.sign-in.yaml up --detach --wait
```

Open `http://localhost:5080` and sign in as `ada`, `ben` or `eva`. Each password is the name of the user. Ada is an administrator, Ada and Ben belong to the project `scheduling`, and Eva belongs to `vision`. The console of Keycloak is at `http://localhost:8180`, with the user and password `admin`.

The example works in a browser on the same computer only, and with the port 5080 only. When you [connect your own provider](../../README.md#decide-who-can-use-it), write the settings that `compose.sign-in.yaml` shows into `server.env`.

## Watch the server

```bash
docker compose --file compose.yaml --file compose.monitoring.yaml up --detach --wait
```

Open `http://localhost:3000` and choose the dashboard **HeuristicLib runs**. The image is meant for tests on one computer. In production, leave out `compose.monitoring.yaml` and set `OTEL_EXPORTER_OTLP_ENDPOINT` in `server.env` to the address of your own collector. Import `grafana/runs.json` into your Grafana to have the same dashboard. It expects data sources with the identifiers `prometheus` and `loki`.

> [!IMPORTANT]
> Name the same files in every command, also in `stop` and `down`. Without `compose.sign-in.yaml`, for example, the server starts again without a sign-in, and Keycloak continues to run.

## Stop and clean up

| Command                         | Effect                                                                                                    |
| ------------------------------- | --------------------------------------------------------------------------------------------------------- |
| `docker compose stop`           | Stops the server. Running programs continue and deliver their results when it starts again within an hour |
| `docker compose down`           | Removes the server and keeps the database. Programs continue as above                                     |
| `docker compose down --volumes` | Removes the database as well, with all runs and results                                                   |

Programs that a removed server left behind end by themselves about an hour later. These commands end them at once and remove their network:

```bash
docker rm --force $(docker ps --all --quiet --filter network=heuristiclib-workers)
docker compose down
```

A backup of the database contains everything that the server knows. The last two commands restore it, before the server has started for the first time:

```bash
docker compose exec --no-TTY postgres pg_dump --username runs runs > runs.sql

docker compose up --detach --wait postgres
docker compose exec --no-TTY postgres psql --quiet --username runs runs < runs.sql
```
