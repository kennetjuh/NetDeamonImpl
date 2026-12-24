using Microsoft.Reactive.Testing;
using NetDaemonImpl;
using System.Collections.Generic;
using System.Linq;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest
{
    public class ModeCyclerTest
    {
        private readonly TestScheduler scheduler = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();

        [Fact]
        public void ModeCycler_2ActionsCycle2Times_BothActionsExecuted()
        {
            // Arrange
            var ModesTest = new List<int>();

            var modeCycler = new ModeCycler(scheduler, TimeSpan.FromMilliseconds(10),
                () =>
                {
                    ModesTest.Add(1);
                },
                () =>
                {
                    ModesTest.Add(2);
                });

            // Act
            modeCycler.Cycle();
            modeCycler.Cycle();

            // Assert
            Assert.Equal(1, ModesTest.Count(x => x == 1));
            Assert.Equal(1, ModesTest.Count(x => x == 2));
        }

        [Fact]
        public void ModeCycler_2ActionsCycle2TimesAfterTimeout_FirstActionExecutedTwice()
        {
            // Arrange
            var ModesTest = new List<int>();

            var modeCycler = new ModeCycler(scheduler, TimeSpan.FromMilliseconds(1),
                () =>
                {
                    ModesTest.Add(1);
                },
                () =>
                {
                    ModesTest.Add(2);
                });

            // Act
            modeCycler.Cycle();
            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(50).Ticks);
            modeCycler.Cycle();

            // Assert
            Assert.Equal(2, ModesTest.Count(x => x == 1));
            Assert.Equal(0, ModesTest.Count(x => x == 2));
        }

        [Fact]
        public void ModeCycler_1ActionCycle2Times_FirstActionExecutedTwice()
        {
            // Arrange
            var ModesTest = new List<int>();

            var modeCycler = new ModeCycler(scheduler, TimeSpan.FromMilliseconds(10),
                () =>
                {
                    ModesTest.Add(1);
                }
              );

            // Act
            modeCycler.Cycle();
            modeCycler.Cycle();

            // Assert
            Assert.Equal(2, ModesTest.Count(x => x == 1));
        }

        [Theory]
        [InlineData(9, new[] { 1, 2 })]
        [InlineData(10, new[] { 1, 2 })]  // exactly the timeout still goes on
        [InlineData(11, new[] { 1, 1 })]
        public void ModeCycler_3Actions_StartsAtFirst_AndAgainOnlyAfterTimeout(int milliseconds, int[] expected)
        {
            // Arrange
            var modes = new List<int>();
            var modeCycler = new ModeCycler(scheduler, TimeSpan.FromMilliseconds(10), () => modes.Add(1), () => modes.Add(2), () => modes.Add(3));

            // Act
            modeCycler.Cycle();
            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(milliseconds).Ticks);
            modeCycler.Cycle();

            // Assert
            Assert.Equal(expected, modes);
        }
    }
}
