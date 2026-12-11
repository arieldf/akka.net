using System;
using Akka.Cluster.TestKit;
using Akka.Remote.TestKit;
using Xunit;
using MultiNodeFactAttribute = Akka.MultiNode.TestAdapter.MultiNodeFactAttribute;

namespace Akka.MultiNode.TestAdapter.SampleTests
{
    public class FailedMultiNodeSpecConfig : MultiNodeConfig
    {
        public RoleName First { get; }
        public RoleName Second { get; }

        public FailedMultiNodeSpecConfig()
        {
            First = Role("first");
            Second = Role("second");
            
            CommonConfig = DebugConfig(true)
                .WithFallback(MultiNodeClusterSpec.ClusterConfig());
        }
    }
    
    public class FailedMultiNodeSpec : MultiNodeClusterSpec
    {
        public FailedMultiNodeSpec() : this(new FailedMultiNodeSpecConfig())
        {
        }

        private FailedMultiNodeSpec(FailedMultiNodeSpecConfig config) : base(config, typeof(FailedMultiNodeSpec))
        {
        }

        [MultiNodeFact]
        public void Should_fail()
        {
            throw new Exception("Spec should fail");
        }
    }

    public sealed class FailingClassFixture : IDisposable
    {
        public void Dispose() => throw new InvalidOperationException("Class fixture cleanup failed");
    }

    public sealed class FixtureCleanupMultiNodeSpec : MultiNodeClusterSpec, IClassFixture<FailingClassFixture>
    {
        public FixtureCleanupMultiNodeSpec(FailingClassFixture fixture) : this(new FailedMultiNodeSpecConfig())
        {
        }

        private FixtureCleanupMultiNodeSpec(FailedMultiNodeSpecConfig config)
            : base(config, typeof(FixtureCleanupMultiNodeSpec))
        {
        }

        [MultiNodeFact]
        public void Should_pass_before_class_cleanup_fails()
        {
        }
    }
}