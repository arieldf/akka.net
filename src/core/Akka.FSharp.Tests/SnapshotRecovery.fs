module Akka.FSharp.Tests.SnapshotRecovery

open System
open System.Threading.Tasks
open Akka.Actor
open Akka.Configuration
open Akka.Persistence
open Akka.Persistence.FSharp
open Xunit

[<Theory(DisplayName = "Recover typed aggregate state without skipping events at a checkpoint")>]
[<InlineData(false)>]
[<InlineData(true)>]
let ``recover the snapshot or replay the covered events`` (delivery: bool) = task {
    use sys = ActorSystem.Create("snapshots", ConfigurationFactory.ParseString(
        "akka.persistence.snapshot-store.plugin = akka.persistence.snapshot-store.inmem"))
    let timeout = TimeSpan.FromSeconds(8.)
    let saved = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)
    let mutable replayCount = 0
    let aggregate : Aggregate<obj,int,int> =
        { state = 0
          apply = fun _ state event -> replayCount <- replayCount + 1; state + event
          exec = fun mailbox state cmd ->
              match cmd with
              | :? int as n ->
                  let reply = mailbox.Sender()
                  mailbox.PersistEvent (fun e -> reply.Tell(state + e); state + e) [n]
              | :? SaveSnapshotSuccess -> saved.TrySetResult(()) |> ignore
              | :? SaveSnapshotFailure as failed -> saved.TrySetException(failed.Cause) |> ignore
              | :? string as action when action = "save" -> mailbox.SaveSnapshot state
              | _ -> mailbox.Sender().Tell(state) }
    let pid = "typed"
    let props = Props.Create(typeof<FunPersistentActor<obj,int,int>>, [| box aggregate; box pid |])
    let writer = sys.ActorOf(props)
    let! _ = writer.Ask<int>(2, timeout)
    writer.Tell("save")
    do! saved.Task.WaitAsync(timeout)
    let! _ = writer.Ask<int>(3, timeout)
    let! _ = writer.GracefulStop(timeout)

    let reader =
        if delivery then
            let deliverer : DeliveryAggregate<obj,int,int> =
                { state = 0
                  apply = fun _ state event -> replayCount <- replayCount + 1; state + event
                  exec = fun mailbox state _ -> mailbox.Sender().Tell(state) }
            sys.ActorOf(Props.Create(typeof<Deliverer<obj,int,int>>, [| box deliverer; box pid |]))
        else sys.ActorOf(props)
    let! recovered = reader.Ask<int>("read", timeout)
    Assert.Equal(5, recovered)
    Assert.Equal((if delivery then 2 else 1), replayCount)
}

[<Fact(DisplayName = "Recover an unconfirmed delivery across a state-only checkpoint")>]
let ``recover the delivery state by replaying its event`` () = task {
    use sys = ActorSystem.Create("delivery-snapshots", ConfigurationFactory.ParseString(
        "akka.persistence.snapshot-store.plugin = akka.persistence.snapshot-store.inmem"))
    let destination = sys.ActorOf(Props.Empty)
    let timeout = TimeSpan.FromSeconds(8.)
    let saved = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)
    let apply (mailbox: Delivery<obj,int,int>) state amount =
        mailbox.Deliver box destination.Path
        state + amount
    let aggregate : DeliveryAggregate<obj,int,int> =
        { state = 0
          apply = apply
          exec = fun mailbox state cmd ->
              match cmd with
              | :? int as amount ->
                  let reply = mailbox.Sender()
                  mailbox.PersistEvent (fun event ->
                      let updated = apply mailbox state event
                      reply.Tell(updated)
                      updated) [amount]
              | :? SaveSnapshotSuccess -> saved.TrySetResult(()) |> ignore
              | :? SaveSnapshotFailure as failure -> saved.TrySetException(failure.Cause) |> ignore
              | :? string as action when action = "save" -> mailbox.SaveSnapshot state
              | _ -> mailbox.Sender().Tell(mailbox.UnconfirmedCount()) }
    let props = Props.Create(typeof<Deliverer<obj,int,int>>, [| box aggregate; box "pending-delivery" |])
    let writer = sys.ActorOf(props)
    let! state = writer.Ask<int>(4, timeout)
    Assert.Equal(4, state)
    writer.Tell("save")
    do! saved.Task.WaitAsync(timeout)
    let! _ = writer.GracefulStop(timeout)
    let reader = sys.ActorOf(props)
    let! pending = reader.Ask<int>("pending", timeout)
    Assert.Equal(1, pending)
}
