//-----------------------------------------------------------------------
// <copyright file="SerializerRegistrationSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using Akka.Actor;
using Akka.Actor.Setup;
using Akka.Configuration;
using Akka.Serialization;
using Akka.TestKit;
using Xunit;

namespace Akka.Tests.Serialization;

public sealed class SerializerRegistrationSpec : AkkaSpec
{
    private const int LegacyId = 17001;
    private const int NativeId = 17002;
    private const int ReaderOnlyId = 17003;
    private const int ByteArrayId = 4;

    public SerializerRegistrationSpec(ITestOutputHelper output)
        : base(ActorSystemSetup.Create(SerializationSetup.Create(CreateSerializers),
            ExtensionsSetup.Create(new SnapshotExtensionId())), output)
    {
    }

    private static ImmutableHashSet<SerializerDetails> CreateSerializers(ExtendedActorSystem system)
        => ImmutableHashSet.Create(
            SerializerDetails.Create("legacy", new LegacySerializer(system), ImmutableHashSet.Create(typeof(Guid))),
            SerializerDetails.Create("native", new NativeSerializer(system, NativeId), ImmutableHashSet.Create(typeof(TimeSpan))),
            SerializerDetails.Create("reader-only", new NativeSerializer(system, ReaderOnlyId), ImmutableHashSet<Type>.Empty),
            SerializerDetails.Create("bytes-reader", new NativeSerializer(system, ByteArrayId), ImmutableHashSet<Type>.Empty));

    [Fact(DisplayName = "A startup extension sees the legacy and V2 instances selected by outbound bindings")]
    public void Should_ExposeWriterInstances_When_StartupExtensionInspectsMatchingBindings()
    {
        var registrations = Sys.GetExtension<SnapshotExtension>().Registrations;
        var legacy = Assert.IsType<LegacySerializer>(Sys.Serialization.FindSerializerFor(Guid.Empty));
        var native = Assert.IsType<NativeSerializer>(Sys.Serialization.FindSerializerForType(typeof(TimeSpan)));

        Assert.Same(legacy, registrations[LegacyId]);
        Assert.Same(native, registrations[NativeId]);
    }

    [Fact(DisplayName = "Reader-only setup registrations appear under new and overridden wire IDs")]
    public void Should_ExposeEffectiveReaders_When_SetupRegistersIdsWithoutBindings()
    {
        var serialization = Sys.Serialization;
        var registrations = serialization.GetRegisteredSerializers();
        Assert.True(registrations.TryGetValue(ReaderOnlyId, out var readerOnly));
        Assert.Same(readerOnly, serialization.Deserialize(ReadOnlySequence<byte>.Empty, ReaderOnlyId, string.Empty));

        var writer = Assert.IsType<ByteArraySerializer>(serialization.FindSerializerFor(Array.Empty<byte>()));
        var reader = Assert.IsType<NativeSerializer>(registrations[writer.Identifier]);
        Assert.NotSame(writer, reader);
        Assert.Same(reader, serialization.Deserialize(ReadOnlySequence<byte>.Empty, writer.Identifier, string.Empty));
    }

    [Fact(DisplayName = "Inspection reads stored IDs, reports misses, and prevents mutation")]
    public void Should_UseReadOnlyRegistrations_When_InspectingSerializers()
    {
        var legacy = Assert.IsType<LegacySerializer>(Sys.Serialization.FindSerializerFor(Guid.Empty));
        var identifierReads = legacy.IdentifierReads;
        var registrations = Sys.Serialization.GetRegisteredSerializers();

        Assert.False(registrations.TryGetValue(int.MinValue, out _));
        Assert.Same(legacy, registrations[LegacyId]);
        Assert.Equal(identifierReads, legacy.IdentifierReads);
        if (registrations is IDictionary<int, Serializer> dictionary)
        {
            Assert.Throws<NotSupportedException>(() => dictionary.Remove(LegacyId));
        }
        Assert.Same(legacy, Sys.Serialization.GetRegisteredSerializers()[LegacyId]);
    }

    [Fact(DisplayName = "A captured snapshot retains its serializer instances across a configuration reload")]
    public void Should_RetainCapturedInstances_When_ConfigurationRebuildsSerialization()
    {
        var originalWriter = Sys.Serialization.FindSerializerForType(typeof(TimeSpan));
        var original = Sys.Serialization.GetRegisteredSerializers();
        Sys.Settings.InjectTopLevelFallback(ConfigurationFactory.ParseString("""
            akka.actor.serialization-bindings."System.Byte[]" = native
            """));

        var current = Sys.Serialization.GetRegisteredSerializers();
        Assert.Same(originalWriter, original[NativeId]);
        Assert.NotSame(originalWriter, current[NativeId]);
        Assert.Same(Sys.Serialization.FindSerializerFor(Array.Empty<byte>()), current[NativeId]);
    }

    private sealed record SnapshotExtension(IReadOnlyDictionary<int, Serializer> Registrations) : IExtension;

    private sealed class SnapshotExtensionId : ExtensionIdProvider<SnapshotExtension>
    {
        public override SnapshotExtension CreateExtension(ExtendedActorSystem system)
            => new(system.Serialization.GetRegisteredSerializers());
    }

    private sealed class LegacySerializer(ExtendedActorSystem system) : Serializer(system)
    {
        public int IdentifierReads { get; private set; }
        public override int Identifier
        {
            get
            {
                IdentifierReads++;
                return LegacyId;
            }
        }
        public override bool IncludeManifest => throw new NotSupportedException();
        public override byte[] ToBinary(object obj) => throw new NotSupportedException();
        public override object FromBinary(byte[] bytes, Type type) => throw new NotSupportedException();
    }

    private sealed class NativeSerializer(ExtendedActorSystem system, int id) : SerializerV2(system)
    {
        public override int Identifier => id;
        public override string Manifest(object obj) => throw new NotSupportedException();
        public override int Serialize(object obj, IBufferWriter<byte> writer) => throw new NotSupportedException();
        public override object Deserialize(ReadOnlySequence<byte> bytes, string manifest) => this;
    }
}
