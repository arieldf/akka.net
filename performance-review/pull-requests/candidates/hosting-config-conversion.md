# Enumerate configuration children once per section in the HOCON adapter

In `ConfigurationHoconAdapter.ToHoconElement`, reuse one snapshot of a section's children for array detection, object detection and traversal. Keep numeric ordering of array keys, dotted-key expansion and the current treatment of a section that has both a scalar value and children. [Adapter](../../../src/contrib/hosting/Akka.Hosting/Configuration/ConfigurationHoconAdapter.cs#L78)

Converting 150 nested service sections through public `ToHocon` fell from 20.75 to 8.93 ms and from 2.11 to 1.28 MB. The fixture uses a single in-memory provider and checks rendered HOCON. Benefits depend on provider cost, hierarchy shape and the frequency of host configuration conversion. Build the review probe and filter to `*ConfigConversion*`. [Preparation command](../../rescan/streams-hosting/README.md) · [Raw results](../../rescan/streams-hosting/results.csv)

Run the adapter tests with arrays containing nonconsecutive numeric keys, mixed scalar/object sections and both key-normalization modes. Each section snapshot represents one provider enumeration during a reload. PR #8594 imported the hosting module. [Adapter tests](../../../src/contrib/hosting/Akka.Hosting.Tests/Configuration/ConfigurationHoconAdapterTest.cs) · [PR #8594](https://github.com/akkadotnet/akka.net/pull/8594)
