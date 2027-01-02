//-----------------------------------------------------------------------
// <copyright file="AtomicCounterSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Akka.Util.Internal;
using FluentAssertions;
using Xunit;

namespace Akka.Tests.Util.Internal
{
    public sealed class AtomicCounterSpec
    {
        private const int MaxIterations = 1_000_000;
        private const int MaxDurationMs = 500;

        [Fact(DisplayName = "AtomicCounter.CompareAndSet should return true and set the value when expected matches")]
        public void Should_SwapAndReturnTrue_When_ExpectedMatches()
        {
            var counter = new AtomicCounter(5);

            counter.CompareAndSet(5, 7).Should().BeTrue();
            counter.Current.Should().Be(7);
        }

        [Fact(DisplayName = "AtomicCounter.CompareAndSet should return false and keep the value when expected does not match")]
        public void Should_ReturnFalseAndKeepValue_When_ExpectedDoesNotMatch()
        {
            var counter = new AtomicCounter(5);

            counter.CompareAndSet(4, 7).Should().BeFalse();
            counter.Current.Should().Be(5);
        }

        [Theory(DisplayName = "AtomicCounter.CompareAndSet should return true when expected equals new value and matches")]
        [InlineData(0)]
        [InlineData(42)]
        public void Should_ReturnTrue_When_ExpectedEqualsNewValueAndMatches(int value)
        {
            var counter = new AtomicCounter(value);

            counter.CompareAndSet(value, value).Should().BeTrue();
            counter.Current.Should().Be(value);
        }

        [Fact(DisplayName = "AtomicCounter.CompareAndSet should never return true when expected can never match under contention")]
        public async Task Should_NeverReturnTrue_When_ExpectedNeverMatchesUnderContention()
        {
            // The writer only stores 0 or 1, so CompareAndSet(-1, ...) can never swap.
            var counter = new AtomicCounter(0);
            using var cts = new CancellationTokenSource();

            var writer = Task.Run(() =>
            {
                var i = 0;
                while (!cts.IsCancellationRequested)
                    counter.GetAndSet(i++ & 1);
            });

            var falsePositives = await Task.Run(() =>
            {
                var count = 0;
                var sw = Stopwatch.StartNew();
                for (var i = 0; i < MaxIterations && sw.ElapsedMilliseconds < MaxDurationMs; i++)
                {
                    if (counter.CompareAndSet(-1, 2))
                        count++;
                }
                return count;
            });

            cts.Cancel();
            await writer;

            falsePositives.Should().Be(0);
            counter.Current.Should().BeInRange(0, 1);
        }

        [Fact(DisplayName = "AtomicCounterLong.CompareAndSet should return true and set the value when expected matches")]
        public void Long_Should_SwapAndReturnTrue_When_ExpectedMatches()
        {
            var counter = new AtomicCounterLong(5L);

            counter.CompareAndSet(5L, 7L).Should().BeTrue();
            counter.Current.Should().Be(7L);
        }

        [Fact(DisplayName = "AtomicCounterLong.CompareAndSet should return false and keep the value when expected does not match")]
        public void Long_Should_ReturnFalseAndKeepValue_When_ExpectedDoesNotMatch()
        {
            var counter = new AtomicCounterLong(5L);

            counter.CompareAndSet(4L, 7L).Should().BeFalse();
            counter.Current.Should().Be(5L);
        }

        [Theory(DisplayName = "AtomicCounterLong.CompareAndSet should return true when expected equals new value and matches")]
        [InlineData(0L)]
        [InlineData(42L)]
        public void Long_Should_ReturnTrue_When_ExpectedEqualsNewValueAndMatches(long value)
        {
            var counter = new AtomicCounterLong(value);

            counter.CompareAndSet(value, value).Should().BeTrue();
            counter.Current.Should().Be(value);
        }

        [Fact(DisplayName = "AtomicCounterLong.CompareAndSet should never return true when expected can never match under contention")]
        public async Task Long_Should_NeverReturnTrue_When_ExpectedNeverMatchesUnderContention()
        {
            // The writer only stores 0 or 1, so CompareAndSet(-1, ...) can never swap.
            var counter = new AtomicCounterLong(0L);
            using var cts = new CancellationTokenSource();

            var writer = Task.Run(() =>
            {
                var i = 0L;
                while (!cts.IsCancellationRequested)
                    counter.GetAndSet(i++ & 1L);
            });

            var falsePositives = await Task.Run(() =>
            {
                var count = 0;
                var sw = Stopwatch.StartNew();
                for (var i = 0; i < MaxIterations && sw.ElapsedMilliseconds < MaxDurationMs; i++)
                {
                    if (counter.CompareAndSet(-1L, 2L))
                        count++;
                }
                return count;
            });

            cts.Cancel();
            await writer;

            falsePositives.Should().Be(0);
            counter.Current.Should().BeInRange(0L, 1L);
        }
    }
}
