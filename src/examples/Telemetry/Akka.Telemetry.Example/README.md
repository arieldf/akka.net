# Collect actor metrics with a .NET listener

Run this .NET 10 console example from the repository root. It uses a plain actor system and `MeterListener`, so no collector or exporter is required.

```shell
dotnet run --project src/examples/Telemetry/Akka.Telemetry.Example -c Release
```

[Program.cs](Program.cs) registers the extension with `ExtensionsSetup` and enables lifecycle events through `ActorTelemetry.DefaultConfig`. Two workers each receive an unsupported message. After both workers stop, the listener reads the cumulative counters once.

```text
akka.actor.delivery.issues akka.actor.system=example akka.actor.event=unhandled 2
akka.actor.lifecycle akka.actor.system=example akka.actor.group=workers akka.actor.event=started 2
akka.actor.lifecycle akka.actor.system=example akka.actor.group=workers akka.actor.event=stopped 2
```

Both worker instances share one configured group. You may also see counts for `other`, which includes system actors. Setting `akka.actor.telemetry.enabled = off` in the application configuration disables lifecycle events while leaving delivery metrics enabled.
