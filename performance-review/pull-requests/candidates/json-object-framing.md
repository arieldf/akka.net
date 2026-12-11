# Simplify whitespace checks in the JSON object scanner

In `JsonObjectParser.Proceed`, check the string state before calling `IsWhitespace`. Replace the four-byte collection lookup with a direct match for space, tab, carriage return and newline. Both edits were timed together. [Scanner](../../../src/core/Akka.Streams/Implementation/JsonObjectParser.cs#L193)

For a contiguous object of about 4 KiB, the scanner fell from 50.4 to 35.1 µs with a large string and from 49.3 to 39.6 µs with numeric data. Each variant allocated 65 B. Build the review probe and run it with `--filter '*JsonFrame*'`. The probe constructs a parser, offers the data, polls it and verifies the framed bytes during setup. [Preparation and workload](../../rescan/streams-hosting/README.md) · [Raw results](../../rescan/streams-hosting/results.csv)

Exercise fragmented input through public `JsonFraming.ObjectScanner`, including whitespace and escaped quotes spanning chunks. Extend the existing multi-chunk graph benchmark before attributing the parser gain to stream throughput. PR #8132 migrated the byte representation and #8202 established framing benchmarks. [JSON framing tests](../../../src/core/Akka.Streams.Tests/Dsl/JsonFramingSpec.cs) · [PR #8132](https://github.com/akkadotnet/akka.net/pull/8132) · [PR #8202](https://github.com/akkadotnet/akka.net/pull/8202)
