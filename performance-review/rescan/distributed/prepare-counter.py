"""Build a renamed candidate directly from the counter at the revision being measured."""
from pathlib import Path
import sys

source = Path(__file__).resolve().parents[3] / "src/contrib/cluster/Akka.DistributedData/GCounter.cs"
code = source.read_text(encoding="utf-8-sig").replace("GCounter", "CandidateGCounter")
edits = [
    ("internal CandidateGCounter(ImmutableDictionary<UniqueAddress, ulong> state, CandidateGCounter delta = null)\n",
     """internal CandidateGCounter(ImmutableDictionary<UniqueAddress, ulong> state, CandidateGCounter delta = null)
            : this(state, delta, state.Aggregate(Zero, (v, acc) => v + acc.Value)) { }

        private CandidateGCounter(ImmutableDictionary<UniqueAddress, ulong> state, CandidateGCounter delta, ulong value)
"""),
    ("Value = State.Aggregate(Zero, (v, acc) => v + acc.Value);", "Value = value;"),
    ("State.SetItem(node, nextValue), newDelta));",
     "State.SetItem(node, nextValue), newDelta, unchecked(Value + n)));"),
    ("AssignAncestor(new CandidateGCounter(State));", "AssignAncestor(new CandidateGCounter(State, null, Value));"),
]
for old, new in edits:
    if code.count(old) != 1:
        raise ValueError(f"Source changed or fragment ambiguous: {old}")
    code = code.replace(old, new)
Path(sys.argv[1]).write_text(code)
