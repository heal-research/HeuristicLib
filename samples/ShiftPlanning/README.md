# Shift planning

Plans the shifts of nurses with a candidate type, a problem and operators of its own. The program uses [HeuristicLib.Worker](../../src/HeuristicLib.Worker/README.md), so it can be published as an image and run by a [server](../../src/HeuristicLib.Server/README.md) that knows nothing about shifts.

```bash
dotnet publish samples/ShiftPlanning --os linux --arch x64 -c Release -t:PublishContainer
dotnet run --project src/HeuristicLib.Server -- --Images:0=shift-planning
python samples/ShiftPlanning/client.py
```

The first command builds the image and hands it to the local Docker engine. It needs no Dockerfile. In Git Bash, keep the `-t:` spelling, because the shell rewrites `/t:` as a path. The second command starts a server on this computer until you end it with Ctrl+C. Run the client in another terminal. On Linux, containers cannot reach a server that is started like this. Approve the image at a server from the [Compose file](../../src/HeuristicLib.Server/deploy/compose/README.md#change-the-settings) instead.

The program offers the problem `clinic` with fixed data and the problem `ward`, whose data comes with each job:

```json
{ "nurses": 12, "days": 7, "demand": { "early": 3, "late": 3, "night": 2 } }
```

A plan costs 10 for each missing nurse, 1 for each surplus one, 5 for each shift that starts earlier than the one of the previous day, and 1 for each day of difference between the busiest and the least busy nurse.
