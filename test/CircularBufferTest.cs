using GdUnit4;
using ZombieBox.Netcode;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class CircularBufferTest
    {
        [TestCase]
        public void EmptyBufferContainsNothing()
        {
            var buffer = new CircularBuffer<int>(4);
            AssertThat(buffer.Contains(0)).IsFalse();
            AssertThat(buffer.TryGet(0, out _)).IsFalse();
        }

        [TestCase]
        public void ReturnsStoredItemByTick()
        {
            var buffer = new CircularBuffer<int>(4);
            buffer.Add(0, 10);
            buffer.Add(7, 70);
            AssertThat(buffer.Get(0)).IsEqual(10);
            AssertThat(buffer.Get(7)).IsEqual(70);
        }

        [TestCase]
        public void OverwritesOldestTickInSameSlot()
        {
            var buffer = new CircularBuffer<int>(4);
            buffer.Add(1, 10);
            buffer.Add(5, 50);
            AssertThat(buffer.Contains(1)).IsFalse();
            AssertThat(buffer.Get(5)).IsEqual(50);
        }

        [TestCase]
        public void ClearRemovesEverything()
        {
            var buffer = new CircularBuffer<int>(4);
            buffer.Add(0, 10);
            buffer.Clear();
            AssertThat(buffer.Contains(0)).IsFalse();
        }
    }
}
