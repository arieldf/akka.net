# Akka.NET actor events in Grafana

The [dashboard](akka-actor-events.json) shows restarts by actor group, delivery issues by kind, and starts and stops per second. It combines instances with the same actor system name in the selected Prometheus data source.

## Send metrics to Prometheus

Enable `WithActorTelemetry()` in Akka.Hosting and `AddAkkaInstrumentation()` on the OpenTelemetry metrics builder, or subscribe to the `Akka.Telemetry` meter directly after registering the extension. Export cumulative counters. Give each application instance a unique `service.instance.id` so Prometheus can distinguish replicas.

For a local [Prometheus OTLP receiver](https://prometheus.io/docs/guides/opentelemetry/), enable `--web.enable-otlp-receiver` and keep the default `otlp.translation_strategy` of `UnderscoreEscapingWithSuffixes`. Set the [.NET metrics exporter](https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol/README.md) to HTTP/protobuf and its metrics endpoint to `http://localhost:9090/api/v1/otlp/v1/metrics`. The dashboard expects these names after translation.

| Instrument | Prometheus counter | Labels |
| --- | --- | --- |
| `akka.actor.lifecycle` | `akka_actor_lifecycle_total` | `akka_actor_system`, `akka_actor_group`, `akka_actor_event` |
| `akka.actor.delivery.issues` | `akka_actor_delivery_issues_total` | `akka_actor_system`, `akka_actor_event` |

## Import and verify

1. In Grafana, add Prometheus as a data source. Match its scrape interval to your metric export interval so [`$__rate_interval`](https://grafana.com/docs/grafana/latest/datasources/prometheus/template-variables/#use-__rate_interval) covers enough samples.
2. Under **Dashboards → New → Import**, upload `akka-actor-events.json`. Select the Prometheus data source and actor system at the top of the dashboard.
3. Allow several export intervals for rates to appear. If the actor system list is empty, query `akka_actor_delivery_issues_total` in Explore and check the label names. With `akka.actor.telemetry.enabled = off`, only the delivery panel receives data. Unmapped actor types share the `other` group until you configure `akka.telemetry.actor-groups`.
