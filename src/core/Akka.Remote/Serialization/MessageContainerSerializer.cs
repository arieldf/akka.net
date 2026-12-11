//-----------------------------------------------------------------------
// <copyright file="MessageContainerSerializer.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System;
using System.Linq;
using System.Runtime.Serialization;
using Akka.Actor;
using Akka.Serialization;
using Akka.Util;
using Google.Protobuf;

namespace Akka.Remote.Serialization
{
    /// <summary>
    /// This is a special <see cref="Serializer"/> that serializes and deserializes <see cref="ActorSelectionMessage"/> only.
    /// </summary>
    public class MessageContainerSerializer : Serializer
    {
        private readonly WrappedPayloadSupport _payloadSupport;

        /// <summary>
        /// Initializes a new instance of the <see cref="MessageContainerSerializer"/> class.
        /// </summary>
        /// <param name="system">The actor system to associate with this serializer. </param>
        public MessageContainerSerializer(ExtendedActorSystem system) : base(system)
        {
            _payloadSupport = new WrappedPayloadSupport(system);
        }

        /// <inheritdoc />
        /// <remarks>
        /// A subclass keeps resolving its own id from HOCON via <see cref="Serializer.Identifier"/>.
        /// </remarks>
        public override int Identifier => GetType() == typeof(MessageContainerSerializer) ? 6 : base.Identifier;

        /// <inheritdoc />
        public override bool IncludeManifest => false;

        /// <inheritdoc />
        public override byte[] ToBinary(object obj)
        {
            if (obj is ActorSelectionMessage sel)
            {
                var envelope = new Proto.Msg.SelectionEnvelope { WildcardFanOut = sel.WildCardFanOut };
                envelope.Payload = _payloadSupport.PayloadToProto(sel.Message);

                foreach (var element in sel.Elements)
                {
                    var selection = element switch
                    {
                        SelectChildName name => BuildPattern(name.Name, Proto.Msg.Selection.Types.PatternType.ChildName),
                        SelectChildPattern pattern => BuildPattern(pattern.PatternStr, Proto.Msg.Selection.Types.PatternType.ChildPattern),
                        SelectParent => BuildPattern(null, Proto.Msg.Selection.Types.PatternType.Parent),
                        SelectChildRecursive => BuildPattern(null, Proto.Msg.Selection.Types.PatternType.ChildRecursive),
                        _ => throw new SerializationException($"Unknown actor selection element [{element}].")
                    };
                    envelope.Pattern.Add(selection);
                }
                

                return envelope.ToByteArray();
            }

            throw new ArgumentException($"Cannot serialize object of type [{obj.GetType().TypeQualifiedName()}]");
        }

        /// <inheritdoc />
        public override object FromBinary(byte[] bytes, Type type)
        {
            var selectionEnvelope = Proto.Msg.SelectionEnvelope.Parser.ParseFrom(bytes);

            var elements = new SelectionPathElement[selectionEnvelope.Pattern.Count];
            for (var i = 0; i < selectionEnvelope.Pattern.Count; i++)
            {
                var p = selectionEnvelope.Pattern[i];
                elements[i] = p.Type switch
                {
                    Proto.Msg.Selection.Types.PatternType.ChildName => new SelectChildName(p.Matcher),
                    Proto.Msg.Selection.Types.PatternType.ChildPattern => new SelectChildPattern(p.Matcher),
                    Proto.Msg.Selection.Types.PatternType.Parent => new SelectParent(),
                    Proto.Msg.Selection.Types.PatternType.ChildRecursive => SelectChildRecursive.Instance,
                    _ => throw new SerializationException($"Unknown actor selection pattern [{p.Type}].")
                };
            }

            object message;
            try
            {
                message = _payloadSupport.PayloadFrom(selectionEnvelope.Payload);
            }
            catch (Exception ex)
            {
                var payload = selectionEnvelope.Payload;
                
                var manifest = !payload.MessageManifest.IsEmpty
                    ? payload.MessageManifest.ToStringUtf8()
                    : string.Empty;
                
                throw new SerializationException(
                    $"Failed to deserialize payload object when deserializing {nameof(ActorSelectionMessage)} with " +
                    $"payload [SerializerId={payload.SerializerId}, Manifest={manifest}] addressed to [" +
                    $"{string.Join(",", elements.Select(e => e.ToString()))}]. {system.Serialization.GetMissingSerializerHint(payload.SerializerId)}".TrimEnd(), ex);
            }

            return new ActorSelectionMessage(message, elements, selectionEnvelope.WildcardFanOut);
        }

        private static Proto.Msg.Selection BuildPattern(string matcher, Proto.Msg.Selection.Types.PatternType tpe)
        {
            var selection = new Proto.Msg.Selection { Type = tpe };
            if (matcher != null)
                selection.Matcher = matcher;

            return selection;
        }
    }
}
