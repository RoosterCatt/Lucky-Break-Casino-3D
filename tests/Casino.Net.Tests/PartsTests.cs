using System;
using System.Linq;
using Casino.Net;
using Xunit;

namespace Casino.Net.Tests
{
    public class PartsTests
    {
        private static byte[] Text(int n) => Enumerable.Range(0, n).Select(i => (byte)(i * 31 + i / 256)).ToArray();

        [Theory, InlineData(0), InlineData(1), InlineData(999), InlineData(1000), InlineData(1001), InlineData(1179), InlineData(12000), InlineData(16000)]
        public void Comes_whole(int n)
        {
            var p = new Parts(); var all = Parts.Split(Text(n), 1000); Assert.All(all, x => Assert.True(x.Length <= NetRules.FreeBytes));
            for (int i = 0; i < all.Count - 1; i++) Assert.Null(p.Take(2, all[i]));
            Assert.Equal(Text(n), p.Take(2, all[all.Count - 1]));
        }
        [Fact] public void Two_players_at_the_same_time()
        {
            var p = new Parts(); var a = Parts.Split(Text(2500), 1000); var b = Parts.Split(Text(1500), 1000);
            Assert.Null(p.Take(2, a[0])); Assert.Null(p.Take(3, b[0])); Assert.Null(p.Take(2, a[1])); Assert.Equal(Text(1500), p.Take(3, b[1])); Assert.Equal(Text(2500), p.Take(2, a[2]));
        }
        [Fact] public void Broken_ones_are_dropped_and_the_next_one_comes()
        {
            var p = new Parts(); var a = Parts.Split(Text(2500), 1000);
            Assert.Null(p.Take(2, a[1])); Assert.Null(p.Take(2, a[0])); Assert.Null(p.Take(2, a[2])); Assert.Null(p.Take(2, a[1]));
            foreach (var bad in new[] { new byte[0], new byte[] { 0 }, new byte[] { 0, 0 }, new byte[] { 3, 2 }, new byte[] { 0, 200, 1 }, new byte[] { 255, 255 } }) Assert.Null(p.Take(2, bad));
            Assert.Null(p.Take(2, a[0])); Assert.Null(p.Take(2, a[0])); Assert.Null(p.Take(2, a[1])); Assert.Equal(Text(2500), p.Take(2, a[2]));
        }
        [Fact] public void Too_long_is_refused() => Assert.Throws<ArgumentException>(() => Parts.Split(Text(16001), 1000));
    }
}
