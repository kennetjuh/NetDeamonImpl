using Moq;

namespace NetDaemonTest
{
    /// <summary>
    /// Base for tests of the singleton modules, which get the shared IHaContext directly.
    /// </summary>
    public abstract class HaContextTestBase
    {
        internal readonly Mock<IHaContext> haContextMock = new();
        internal readonly IEntities entities;

        public HaContextTestBase()
        {
            entities = new Entities(haContextMock.Object);
            SetupMocks();
        }

        internal virtual void SetupMocks()
        {
            haContextMock.Reset();
        }

        internal virtual void VerifyAllMocks()
        {
            haContextMock.VerifyAll();
        }
    }
}
