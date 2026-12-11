"""Extract the actual routing class; edit its cache lookup and one miss-path copy."""
from pathlib import Path
import sys

source = Path(__file__).resolve().parents[3] / "src/contrib/cluster/Akka.Cluster.Metrics/Routing/ClusterMetricsRouting.cs"
code = source.read_text(encoding="utf-8-sig")
start = code.index("    public sealed class AdaptiveLoadBalancingRoutingLogic")
end = code.index("\n    }", start) + len("\n    }")
code = code[:code.index("    public interface IClusterMetricsRoutingLogic")] + code[start:end] + "\n}\n"
code = code.replace("AdaptiveLoadBalancingRoutingLogic", "CandidateAdaptiveLogic")
edits = [
    ("private readonly ActorSystem _system;", "private readonly ActorSystem _system;\n        private readonly bool _cacheWeights;"),
    ("_cluster = Cluster.Get(system);",
     """_cluster = Cluster.Get(system);
            _cacheWeights = ReferenceEquals(_metricsSelector, MixMetricsSelector.Instance)
                || ReferenceEquals(_metricsSelector, CpuMetricsSelector.Instance)
                || ReferenceEquals(_metricsSelector, MemoryMetricsSelector.Instance);"""),
    ("if (oldRoutees.Equals(routees.ToImmutableArray()))",
     "if (_cacheWeights && SameRoutees(oldRoutees, routees))"),
    ("var weightedRoutees = new WeightedRoutees(routees.ToImmutableArray(), _cluster.SelfAddress,",
     """var snapshot = routees.ToImmutableArray();
                var weightedRoutees = new WeightedRoutees(snapshot, _cluster.SelfAddress,"""),
    ("Tuple.Create(routees.ToImmutableArray(), oldMetrics, weightedRoutees.AsOption())",
     "Tuple.Create(snapshot, oldMetrics, weightedRoutees.AsOption())"),
    ("        public override Routee Select",
     """        private static bool SameRoutees(ImmutableArray<Routee> old, Routee[] current)
        {
            if (old.Length != current.Length) return false;
            for (var i = 0; i < current.Length; i++)
                if (!ReferenceEquals(old[i], current[i])) return false;
            return true;
        }

        public override Routee Select"""),
]
for old, new in edits:
    if code.count(old) != 1:
        raise ValueError(f"Source changed or fragment ambiguous: {old}")
    code = code.replace(old, new)
Path(sys.argv[1]).write_text(code)
