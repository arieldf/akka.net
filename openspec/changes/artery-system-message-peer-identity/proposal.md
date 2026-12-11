# Identify the peer incarnation for reliable Artery system messages

**Status** — proposed for maintainer review. This proposal covers the delayed-handshake and sender-numbering cases in [issue 9032](https://github.com/akkadotnet/akka.net/issues/9032).

## Why

An Artery address can be reused by an actor system with a different UID. Today a handshake request carries the sender’s unique address and the destination address. The reply carries the sender’s unique address. A delayed handshake can therefore make an association record its predecessor again. When the recorded incarnation changes, the sender can clear its unacknowledged queue and restart numbering at one while the live receiver still remembers the earlier sequence. A legitimate new system message can then be acknowledged as a duplicate. [Handshake messages](../../../src/core/Akka.Remote/Artery/HandshakeMessages.cs) · [Association state](../../../src/core/Akka.Remote/Artery/AssociationState.cs) · [Delivery state](../../../src/core/Akka.Remote/Artery/SystemMessageDeliveryStage.cs)

Two separately testable corrections cover dispatch order across connections and the disposition of a numbered envelope retained through a restart. Both use the existing wire format. This proposal addresses how new peers agree *which incarnation owns* the numbering and acknowledgements.

## Proposed protocol

1. Negotiate support for correlated handshakes using a backwards-compatible handshake exchange. Associate a fresh request identifier with a dial to the canonical peer address. A matching response to the current request can establish a replacement UID. A delayed response to an earlier request cannot replace an active peer.
2. Bind outgoing sequence numbers, unacknowledged messages and the receiver’s highest accepted sequence number to the pair of unique addresses. A reconnect between the same two incarnations retains that state. A confirmed restart starts a new pair.
3. Carry both incarnation identities with reliable system messages and their positive and negative acknowledgements. Validate the pair before dispatching a message or advancing the send queue. An acknowledgement for an old pair cannot remove an entry for the current pair.
4. Retire a replaced pair once queued work can no longer reach it. Bound the number and lifetime of unconfirmed handshakes. A limit on bookkeeping must preserve sequence state for a live pair. The existing delivery buffer and quarantine rules should bound pending work during negotiation.

## Rolling upgrades

| Peers | Proposed behavior |
| --- | --- |
| Both support correlated handshakes | Enable pair-bound numbering, reconnect and acknowledgement handling after negotiation. |
| Either peer uses the existing format | Continue with the existing delivery semantics and expose the negotiated mode for diagnostics. The old protocol cannot disambiguate all delayed handshakes. |
| A capable pair receives an older-format message | Preserve the established session. A downgrade requires fresh negotiation with the current peer. |

Maintainers should select a wire encoding that existing readers accept and decide whether to offer an opt-in mode that requires upgraded peers. The implementation PR should record the capability, rollout requirements, and resulting wire behavior in the v1.6 ledger. [Artery remoting design](../artery-tcp-remoting/design.md)

## Acceptance criteria

- Run two real processes for old-to-new, new-to-old and new-to-new combinations. Verify both rolling-upgrade directions with the existing control-message golden vectors.
- Reconnect the same pair with an acknowledgement still outstanding. Verify redelivery, a single recipient dispatch and a single removal from the send queue.
- Replace a peer and let an earlier handshake response or acknowledgement arrive afterwards. Verify that the replacement retains its UID and its first valid system message is delivered.
- Exercise concurrent watches and unwatches across reconnects. Verify ordering and cleanup of retired state, and check that active sequence state survives memory-pressure limits.
